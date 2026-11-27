using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Survivor.EditorTools
{
    /// <summary>
    /// Visual checks of the live mode (Docs/ModeLive.md 16): while it is on, every moment of the round is saved to
    /// Captures/ at 1080x1920 WITH the interface (the live's overlay canvases are switched to the camera for it):
    /// inscriptions (3 s before the start), the show (8 s and 35 s in), the Patron (8 s in), COUPEZ (podium, then the
    /// table), and up to three big alerts per round. Files: Captures/live_r{round}_{moment}.png. Editor only, off by
    /// default, off again when the editor restarts.
    /// </summary>
    [InitializeOnLoad]
    static class LiveAutoCapture
    {
        const string Flag = "survis_autocapture";
        const string MenuPath = "Survivor/Live/Captures automatiques de chaque moment";

        struct Shot
        {
            public LivePhase phase;
            public float atElapsed;
            public string label;
        }

        static readonly Shot[] Shots =
        {
            new() { phase = LivePhase.Inscriptions, atElapsed = -3f, label = "1_inscriptions" },
            new() { phase = LivePhase.Show, atElapsed = 8f, label = "2_show" },
            new() { phase = LivePhase.Show, atElapsed = 35f, label = "3_show_late" },
            new() { phase = LivePhase.Patron, atElapsed = 8f, label = "4_patron" },
            new() { phase = LivePhase.Coupez, atElapsed = 3.2f, label = "5_coupez_podium" },
            new() { phase = LivePhase.Coupez, atElapsed = 7f, label = "6_coupez_classement" },
        };

        static readonly HashSet<string> taken = new();
        /// <summary>Since when the big alert banner (gifts, the round's banners) has been on screen (realtime, -1 = off).</summary>
        static float alertSince = -1f;

        static LiveAutoCapture() => EditorApplication.update += Tick;

        [MenuItem(MenuPath)]
        static void Toggle()
        {
            bool on = !SessionState.GetBool(Flag, false);
            SessionState.SetBool(Flag, on);
            taken.Clear();
            Debug.Log(on ? "[SURVIS] Captures automatiques : ON (Captures/live_r*_*.png)." : "[SURVIS] Captures automatiques : OFF.");
        }

        [MenuItem(MenuPath, true)]
        static bool ToggleCheck()
        {
            Menu.SetChecked(MenuPath, SessionState.GetBool(Flag, false));
            return true;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying || !SessionState.GetBool(Flag, false)) return;
            var round = LiveRound.Instance;
            if (!round || round.Paused) return;
            float duration = round.Phase switch
            {
                LivePhase.Inscriptions => round.inscriptionsTime,
                LivePhase.Show => round.showTime,
                LivePhase.Patron => round.patronTime,
                _ => round.coupezTime,
            };
            float elapsed = duration - round.TimeLeft;

            // The big alerts (the round's banners, gifts), up to three per round, 0.7 s after each opens (slid in,
            // still fully opaque).
            var hud = Object.FindFirstObjectByType<LiveHUD>();
            var alert = hud ? hud.transform.Find("Live HUD Canvas/Alert") : null;
            bool alertOn = alert && alert.gameObject.activeInHierarchy;
            if (!alertOn) alertSince = -1f;
            else if (alertSince < 0f) alertSince = Time.realtimeSinceStartup;
            else if (alertSince > 0f && Time.realtimeSinceStartup - alertSince > 0.7f)
            {
                var group = alert.GetComponent<CanvasGroup>();
                if (!group || group.alpha > 0.99f)
                {
                    alertSince = 0f; // this one is done
                    for (int i = 0; i < 3; i++)
                        if (taken.Add(round.Round + "_alert" + i))
                        {
                            Capture($"Captures/live_r{round.Round}_7_alerte_{i + 1}.png");
                            break;
                        }
                }
            }
            foreach (var s in Shots)
            {
                if (s.phase != round.Phase) continue;
                bool due = s.atElapsed >= 0f ? elapsed >= s.atElapsed : round.TimeLeft <= -s.atElapsed && round.Total > 0;
                if (!due) continue;
                string key = round.Round + "_" + s.label;
                if (!taken.Add(key)) continue;
                Capture($"Captures/live_r{round.Round}_{s.label}.png");
            }
        }

        /// <summary>Renders the main camera with every overlay canvas on it, at the stream's 1080x1920.</summary>
        static void Capture(string path)
        {
            var cam = Camera.main;
            if (!cam) return;
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = 1f + 0.01f * (100 - Mathf.Clamp(c.sortingOrder, 0, 99));
            }
            Canvas.ForceUpdateCanvases();
            const int w = 1080, h = 1920;
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var previous = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = previous;
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(rt);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Debug.Log("[SURVIS] Capture : " + path);
        }
    }
}
