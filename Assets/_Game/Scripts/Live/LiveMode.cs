using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Survivor
{
    /// <summary>
    /// SURVIS, the TikTok LIVE mode (Docs/ModeLive.md). Runs inside the normal Game scene: it hides the player, turns off
    /// the solo systems (director, arena events, solo HUDs), fixes the camera on the arena and starts the rounds.
    /// Started by the editor menu "Survivor > Live > Jouer le mode live", or by a build launched with "-live".
    ///
    /// Admin console (Docs/ModeLive.md section 9): F1 take / give back the Patron, 1-4 his attacks while you play him
    /// (drone strike, airdrop, strafe, container), F3 giant horde, F4 everyone back on their feet, F5 pause the rounds.
    /// F8 / Shift+F8 / F9: the fake viewers (LiveSimulator).
    /// </summary>
    public class LiveMode : MonoBehaviour
    {
        public static bool Active { get; private set; }

        /// <summary>The editor menu sets this flag in SessionState before entering Play mode.</summary>
        public const string EditorFlag = "survis_live";

        /// <summary>Camera framing of the live: a bit wider than the solo game, but close enough that a phone sees who is who.</summary>
        const float VisibleWidth = 12.5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!Requested() || Active || !FindAnyObjectByType<GameManager>()) return;
            new GameObject("SURVIS Live Mode").AddComponent<LiveMode>();
        }

        static bool Requested()
        {
#if SURVIS_LIVE
            return true; // SURVIS.exe (Editor/LiveBuild.cs) always opens straight into the live
#endif
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool(EditorFlag, false)) return true;
#endif
            return Array.IndexOf(Environment.GetCommandLineArgs(), "-live") >= 0;
        }

        LiveRound round;
        float nextAdminKey;

        IEnumerator Start()
        {
            // One frame: every scene object has run its Start (the GameManager is in its Menu state).
            yield return null;
            var gm = GameManager.Instance;
            var player = PlayerController.Instance;
            if (!gm || !player)
            {
                Debug.LogError("[SURVIS] Mode live : il faut la scène Game (GameManager + Player).");
                yield break;
            }

            Active = true;
            SFX.LiveMix = true; // sparse, quiet weapons; the show's beats duck the rest (Audio/SFX.cs)
            Application.runInBackground = true; // the streaming PC clicks other windows all the time
            FitWindow();
            SetUpStage(player);
            gm.StartLive();

            var config = LiveConfig.Load();
            LiveProfiles.BeginLive();

            round = gameObject.AddComponent<LiveRound>();
            gameObject.AddComponent<LiveGifts>();
            gameObject.AddComponent<LiveHUD>();
            if (config.tiktok) gameObject.AddComponent<TikTokBridge>();
            if (!string.IsNullOrWhiteSpace(config.twitchChannel)) gameObject.AddComponent<TwitchChat>();
            if (config.simulator) gameObject.AddComponent<LiveSimulator>();
            Debug.Log("[SURVIS] Mode live lancé. F8 = un spectateur, Maj+F8 = dix, F9 = remplissage auto, F1 = jouer le Patron (1-4), F3 horde, F4 relever, F5 pause.");
        }

        void OnApplicationQuit()
        {
            if (Active) LiveProfiles.Save();
        }

        /// <summary>Hides the player, turns the solo systems off, fixes the camera on the arena.</summary>
        void SetUpStage(PlayerController player)
        {
            Candidate.SetTemplates(player);
            LiveArena.Center = new Vector3(player.Position.x, 0f, player.Position.z);

            EnemyTargets.Custom = true;
            EnemyTargets.Idle = new LiveIdleTarget();
            Loot.Disabled = true;
            // Readability on a phone (owner: "on ne comprend rien, il y a beaucoup trop de trucs à l'écran"):
            // no damage numbers, no evolution rings from dozens of candidates.
            Weapon.QuietEvolutions = true;
            if (DamageNumbers.Instance) DamageNumbers.Instance.show = false;

            var anchor = new GameObject("Live Camera Anchor").transform;
            anchor.position = LiveArena.Center;
            var cam = CameraFollow.Instance;
            if (cam)
            {
                cam.target = anchor;
                cam.minVisibleWidth = VisibleWidth;
            }

            player.gameObject.SetActive(false);

            if (RunDirector.Instance) RunDirector.Instance.enabled = false;
            Disable<ArenaEvents>();
            Disable<WorldEvents>();
            Disable<ComfortMeter>();
            Disable<RunHUD>();
            Disable<TutorialHints>();

            // The solo HUDs stay alive (other scripts call them) but are not drawn.
            var hidden = new HashSet<string> { "HUD Canvas", "Run HUD Canvas", "Mode HUD Canvas", "Hints Canvas", "Menu Canvas" };
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (hidden.Contains(c.gameObject.name)) c.enabled = false;

            // The arena becomes the show's TV set (Docs/ModeLive.md 16): stage, pit, LED wall, lights, grade.
            LiveStage.Build(LiveArena.Center);
        }

        static void Disable<T>() where T : Behaviour
        {
            foreach (var b in FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None)) b.enabled = false;
        }

        /// <summary>A built game opens in a portrait window that fits the screen (TikTok LIVE Studio captures it).</summary>
        static void FitWindow()
        {
            if (Application.isEditor) return;
            int h = Mathf.Min(1920, Display.main.systemHeight - 80);
            int w = Mathf.RoundToInt(h * 9f / 16f);
            Screen.SetResolution(w, h, FullScreenMode.Windowed);
        }

        void Update()
        {
            LiveEvents.Pump(); // what the platform threads received, on the main thread
            if (!round) return;
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.f1Key.wasPressedThisFrame) round.TogglePatronControl();
            if (kb.f5Key.wasPressedThisFrame) round.Paused = !round.Paused;
            if (kb.f4Key.wasPressedThisFrame) round.ReviveAll();
            if (kb.f3Key.wasPressedThisFrame) round.Horde(2f);

            if (!round.ManualPatron || Time.unscaledTime < nextAdminKey) return;
            bool fired = true;
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) round.DroneStrike();
            else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) round.Airdrop();
            else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) round.Strafe();
            else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) round.Container();
            else fired = false;
            if (fired) nextAdminKey = Time.unscaledTime + 1.2f;
        }

        void OnDestroy()
        {
            if (!Active) return;
            LiveProfiles.Save();
            Active = false;
            SFX.LiveMix = false;
            EnemyTargets.Custom = false;
            Loot.Disabled = false;
            Weapon.QuietEvolutions = false;
        }
    }
}
