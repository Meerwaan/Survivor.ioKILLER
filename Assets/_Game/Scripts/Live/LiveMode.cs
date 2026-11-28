using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Survivor
{
    /// <summary>
    /// SURVIS, the TikTok LIVE mode (Docs/ModeLive.md). Runs inside the normal Game scene: it hides the player, turns off
    /// the solo systems (director, arena events, solo HUDs), fixes the camera on the arena and starts the rounds.
    /// Started by the editor menu "Survivor > Live > Jouer le mode live", or by a build launched with "-live".
    ///
    /// Admin console (Docs/ModeLive.md section 9, Docs/PremierLive.md): F1 take / give back the Patron, 1-4 his attacks
    /// while you play him (drone strike, airdrop, strafe, container), F2 show / hide the operator panel, F3 giant horde,
    /// F4 everyone back on their feet, F5 pause the rounds, F6 next moment (when LiveRound has SkipPhase), F7 game sound
    /// off / on, F11 the commentator normal / discreet / off, Ctrl+F12 unlock / lock the fake viewers (LiveSimulator: F8, F9, G, L...).
    ///
    /// The fake viewers never reach a real audience by accident: when TikTok or Twitch is set in survis_config.json,
    /// the simulator is added LOCKED (no key does anything) and only Ctrl+F12 unlocks it, with a "MODE TEST" line on
    /// screen for as long as it is unlocked.
    ///
    /// The operator panel (top-left, inside the strip TikTok's own top bar covers on the phones) tells the owner what
    /// the HUD's connection chip can't: TikFinity not found, found but no live yet, silent for minutes, sound off,
    /// test mode on.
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
        LiveSimulator simulator;
        TikTokBridge tiktok;
        LiveCommentator commentator;
        /// <summary>A real platform is set: the simulator stays locked unless Ctrl+F12 unlocked it.</summary>
        bool guardSimulator;
        bool muted;
        float nextAdminKey;
        /// <summary>LiveRound.SkipPhase() when that version of LiveRound has it (F6), found once at start.</summary>
        MethodInfo skipPhase;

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
            KeepAwake(true); // a live left running all day: Windows must not sleep or turn the screen off under it
            var config = LiveConfig.Load();
            SetUpWindow(config.windowHeight);
            SetUpStage(player);
            gm.StartLive();

            LiveProfiles.BeginLive();

            round = gameObject.AddComponent<LiveRound>();
            gameObject.AddComponent<LiveGifts>();
            gameObject.AddComponent<LiveHUD>();
            gameObject.AddComponent<LiveRivalry>(); // version 8: weapon war, streaks, duels, golden ticket (ModeLive.md 20)
            commentator = gameObject.AddComponent<LiveCommentator>(); // the show's voice-over (ModeLive.md 21), F11
            if (config.tiktok) tiktok = gameObject.AddComponent<TikTokBridge>();
            if (!string.IsNullOrWhiteSpace(config.twitchChannel)) gameObject.AddComponent<TwitchChat>();
            if (config.simulator)
            {
                simulator = gameObject.AddComponent<LiveSimulator>();
                guardSimulator = config.HasRealPlatform;
                // A real audience is plugged in: no fake viewer, like or gift may reach it through a stray key.
                if (guardSimulator) simulator.enabled = false;
            }
            gameObject.AddComponent<LiveStats>(); // the live's data recorder, Application.persistentDataPath/lives (ModeLive.md 22)
            skipPhase = typeof(LiveRound).GetMethod("SkipPhase", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
            BuildOperatorPanel();

            Debug.Log("[SURVIS] Mode live lancé. F1 = jouer le Patron (1-4), F2 panneau opérateur, F3 horde, F4 relever, F5 pause, " +
                      "F6 moment suivant, F7 son, F11 commentateur. " + (guardSimulator
                          ? "Faux spectateurs verrouillés (vraie plateforme réglée) : Ctrl+F12 pour un test."
                          : "F8 = un spectateur, Maj+F8 = dix, F9 = remplissage auto."));
        }

        void OnApplicationQuit()
        {
            // Forced: a round that just ended saved less than 5 s ago, and the throttled write would be lost on quit
            // (the last round's duels, war wins and best streaks).
            if (Active) LiveProfiles.Save(true);
            if (LiveStats.Instance) LiveStats.Instance.Close("quit"); // last minute, report, clean-quit marker
            KeepAwake(false);
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern uint SetThreadExecutionState(uint flags);
#endif

        /// <summary>
        /// While the live runs, asks Windows not to sleep nor blank the screen (only for as long as SURVIS.exe is open;
        /// no Windows setting is changed). The screen capture of LIVE Studio stops when the screen is off.
        /// </summary>
        static void KeepAwake(bool on)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            const uint Continuous = 0x80000000, SystemRequired = 0x00000001, DisplayRequired = 0x00000002;
            try
            {
                SetThreadExecutionState(on ? Continuous | SystemRequired | DisplayRequired : Continuous);
                if (on) Debug.Log("[SURVIS] Veille Windows et extinction de l'écran bloquées tant que le jeu tourne.");
            }
            catch (Exception e) { Debug.LogWarning($"[SURVIS] Impossible de bloquer la veille : {e.Message}"); }
#endif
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

        // ---------- The window ----------

        /// <summary>
        /// A built game opens in a portrait 9:16 window that TikTok LIVE Studio / OBS capture: as tall as the screen's
        /// work area allows (taskbar and title bar left out, Windows display scaling counted), 1920 at most, or exactly
        /// <paramref name="wantedHeight"/> (survis_config.json "windowHeight"). No mouse cursor over it (the capture
        /// would show it), 60 images a second whether the window has the focus or not.
        /// </summary>
        static void SetUpWindow(int wantedHeight)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            if (Application.isEditor) return;
            Cursor.visible = false;
            int h = wantedHeight > 0 ? wantedHeight : Mathf.Min(1920, AvailableHeight());
            h = Mathf.Max(480, h);
            int w = Mathf.RoundToInt(h * 9f / 16f);
            Screen.SetResolution(w, h, FullScreenMode.Windowed);
            Debug.Log($"[SURVIS] Fenêtre {w}x{h} (windowHeight dans survis_config.json pour la changer).");
        }

        /// <summary>Client height that fits on the screen: its work area (no taskbar) minus a title bar.</summary>
        static int AvailableHeight()
        {
            int screen = Display.main.systemHeight;
            float scale = Screen.dpi > 0f ? Mathf.Clamp(Screen.dpi / 96f, 1f, 3f) : 1f;
            int titleBar = Mathf.CeilToInt(40f * scale);
            try
            {
                int work = Screen.mainWindowDisplayInfo.workArea.height;
                // In pixels like the screen (a taskbar never takes a fifth of it): otherwise the plain formula below.
                if (work >= screen * 0.8f && work <= screen) return work - titleBar;
            }
            catch (Exception) { /* no display info on this platform layer */ }
            return screen - 80;
        }

        // ---------- Admin keys ----------

        void Update()
        {
            LiveEvents.Pump(); // what the platform threads received, on the main thread
            if (!round) return;
            TrackSmoothness();
            UpdateOperatorPanel();
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.f1Key.wasPressedThisFrame) round.TogglePatronControl();
            if (kb.f2Key.wasPressedThisFrame)
            {
                panelHidden = !panelHidden;
                Toast(panelHidden ? "Panneau opérateur masqué (F2 pour le remettre)" : "Panneau opérateur affiché");
            }
            if (kb.f3Key.wasPressedThisFrame) round.Horde(2f);
            if (kb.f4Key.wasPressedThisFrame) round.ReviveAll();
            if (kb.f5Key.wasPressedThisFrame) round.Paused = !round.Paused;
            if (kb.f6Key.wasPressedThisFrame) SkipPhase();
            if (kb.f7Key.wasPressedThisFrame) ToggleSound();
            if (kb.f11Key.wasPressedThisFrame && commentator) Toast(commentator.CycleMode());
            if (kb.f12Key.wasPressedThisFrame && kb.ctrlKey.isPressed) ToggleSimulator();

            if (!round.ManualPatron || Time.unscaledTime < nextAdminKey) return;
            bool fired = true;
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) round.DroneStrike();
            else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) round.Airdrop();
            else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) round.Strafe();
            else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) round.Container();
            else fired = false;
            if (fired) nextAdminKey = Time.unscaledTime + 1.2f;
        }

        /// <summary>F6: the next moment of the round now, when this LiveRound offers it (public void SkipPhase()).</summary>
        void SkipPhase()
        {
            if (skipPhase == null)
            {
                Toast("F6 : pas disponible dans cette version");
                return;
            }
            // B7 (28/11): F6 did nothing, silently, in these cases (LiveRound.SkipPhase refuses them): say why.
            if (round.Paused)
            {
                Toast("F6 : les manches sont en pause (F5 pour reprendre)");
                return;
            }
            if (round.Phase == LivePhase.Patron)
            {
                Toast("F6 : pas pendant le combat du Patron");
                return;
            }
            if (round.Phase == LivePhase.Inscriptions && round.Total == 0)
            {
                Toast("F6 : personne d'inscrit");
                return;
            }
            try { skipPhase.Invoke(round, null); }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>F7: every game sound off / on (not saved: the next launch has its sound).</summary>
        void ToggleSound()
        {
            muted = !muted;
            AudioListener.volume = muted ? 0f : 1f;
            Toast(muted ? "Son du jeu coupé" : "Son du jeu remis");
        }

        /// <summary>Ctrl+F12: the fake viewers for a test, when a real platform is set (otherwise they are always on).</summary>
        void ToggleSimulator()
        {
            if (!simulator)
            {
                Toast("Pas de simulateur (\"simulator\": false dans survis_config.json)");
                return;
            }
            if (!guardSimulator)
            {
                Toast("Aucune vraie plateforme réglée : le simulateur reste actif");
                return;
            }
            simulator.enabled = !simulator.enabled;
            Debug.Log($"[SURVIS] Faux spectateurs {(simulator.enabled ? "DÉVERROUILLÉS (test)" : "verrouillés")}.");
            Toast(simulator.enabled
                ? "Test : F9 = faux spectateurs auto, F8 = un, G = cadeau, L = likes"
                : "Faux spectateurs coupés. Relance le jeu pour vider l'arène");
        }

        // ---------- Smoothness (owner: "que ça lag pas") ----------

        /// <summary>Under this many images a second for two windows of 2 s in a row, the operator panel says the game lags.</summary>
        const float SlowFps = 45f;
        int perfFrames, perfSlowWindows, perfMinuteFrames, perfMinuteHitches;
        float perfWindow, perfFps = 60f, perfMinuteTime, perfMinuteWorst, perfNextLog, perfNextHitchLog;

        /// <summary>
        /// Measures what the stream gets: the images a second over 2 s (the panel warns under <see cref="SlowFps"/>), and
        /// one line a minute in Player.log (images a second, worst image, freezes over 0.1 s, the round's load), plus a
        /// line for any freeze over 0.25 s (one every 5 s at most): a lag seen on the live can be found in the log after.
        /// </summary>
        void TrackSmoothness()
        {
            float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
            if (now < 5f) return; // the first seconds load the set
            perfFrames++;
            perfWindow += dt;
            perfMinuteFrames++;
            perfMinuteTime += dt;
            if (dt > perfMinuteWorst) perfMinuteWorst = dt;
            if (dt > 0.1f) perfMinuteHitches++;
            if (dt > 0.25f && now >= perfNextHitchLog)
            {
                perfNextHitchLog = now + 5f;
                Debug.Log($"[SURVIS] À-coup : une image de {dt * 1000f:0} ms ({PerfContext()}).");
            }
            if (perfWindow >= 2f)
            {
                perfFps = perfFrames / perfWindow;
                perfSlowWindows = perfFps < SlowFps ? perfSlowWindows + 1 : 0;
                perfFrames = 0;
                perfWindow = 0f;
            }
            if (perfNextLog <= 0f) perfNextLog = now + 60f;
            if (now < perfNextLog) return;
            perfNextLog = now + 60f;
            Debug.Log($"[SURVIS] Fluidité : {perfMinuteFrames / Mathf.Max(0.001f, perfMinuteTime):0} images/s, pire image " +
                      $"{perfMinuteWorst * 1000f:0} ms, {perfMinuteHitches} à-coup(s) de plus de 0,1 s ({PerfContext()}).");
            perfMinuteFrames = perfMinuteHitches = 0;
            perfMinuteTime = perfMinuteWorst = 0f;
        }

        string PerfContext() => round
            ? $"manche {round.Round}, {round.Phase}, {round.Total} candidats, {round.Waiting} en attente, {round.EnemiesAlive} ennemis"
            : "avant la première manche";

        // ---------- Operator panel ----------

        const float PanelLineHeight = 34f;
        const string Warn = "FFB347", Bad = "FF5A4E", Good = "5FD08A";

        RectTransform panel;
        Text panelText;
        readonly StringBuilder panelSb = new(256);
        string panelShown = "";
        int panelLines;
        float panelNext, toastUntil;
        string toast;
        bool panelHidden;

        /// <summary>
        /// Top-left, under the HUD's connection chip (y 12-94): still inside TikTok's top bar on the phones (y 0-280,
        /// Docs/ModeLive.md 14.7), so it speaks to the operator looking at the game window or the LIVE Studio preview.
        /// </summary>
        void BuildOperatorPanel()
        {
            var canvas = UIKit.Canvas("Live Operator Canvas", transform, 40);
            panel = UIKit.Rect("Operator", canvas);
            panel.anchorMin = panel.anchorMax = panel.pivot = UIKit.TopLeft;
            panel.anchoredPosition = new Vector2(14f, -100f);
            var bg = UIKit.Image(panel, new Color(0.02f, 0.03f, 0.045f, 0.88f), UIKit.RoundSprite);
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 1.6f;
            bg.raycastTarget = false;
            panelText = UIKit.Label(panel, "", 26, UIKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Stretch(panelText.rectTransform);
            panelText.rectTransform.offsetMin = new Vector2(14f, 0f);
            panelText.rectTransform.offsetMax = new Vector2(-14f, 0f);
            panelText.horizontalOverflow = HorizontalWrapMode.Overflow;
            panelText.verticalOverflow = VerticalWrapMode.Overflow;
            panelText.supportRichText = true;
            panel.gameObject.SetActive(false);
        }

        void Toast(string text)
        {
            toast = text;
            toastUntil = Time.unscaledTime + 3f;
            panelNext = 0f;
        }

        void UpdateOperatorPanel()
        {
            float now = Time.unscaledTime;
            if (!panel || now < panelNext) return;
            panelNext = now + 0.25f;

            panelSb.Clear();
            panelLines = 0;
            // Always shown, even with the panel hidden: fake viewers must never be forgotten on a real live.
            if (guardSimulator && simulator && simulator.enabled)
                PanelLine($"<color=#{Bad}>MODE TEST : faux spectateurs actifs</color> · Ctrl+F12 pour couper");
            if (!panelHidden)
            {
                if (muted) PanelLine($"<color=#{Warn}>SON DU JEU COUPÉ</color> · F7 pour le remettre");
                if (commentator && commentator.CurrentMode == LiveCommentator.Mode.Coupe)
                    PanelLine($"<color=#{Warn}>COMMENTATEUR COUPÉ</color> · F11 pour le remettre");
                else if (commentator && commentator.Problem != null)
                    PanelLine($"<color=#{Warn}>COMMENTATEUR : {commentator.Problem}</color>");
                if (tiktok) PanelLine(TikTokLine());
                if (perfSlowWindows >= 2)
                    PanelLine($"<color=#{Warn}>LE JEU RAME : {perfFps:0} images/s</color> · ferme les programmes inutiles (F5 = pause)");
            }
            if (toast != null && now < toastUntil) PanelLine(toast);

            string text = panelSb.ToString();
            if (text == panelShown) return;
            panelShown = text;
            panel.gameObject.SetActive(panelLines > 0);
            if (panelLines == 0) return;
            panelText.text = text;
            panel.sizeDelta = new Vector2(Mathf.Min(1052f, panelText.preferredWidth + 30f), 8f + PanelLineHeight * panelLines);
        }

        void PanelLine(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            if (panelLines++ > 0) panelSb.Append('\n');
            panelSb.Append(line);
        }

        /// <summary>The TikTok source as the owner needs it (null when all is well: the HUD chip said "connecté").</summary>
        string TikTokLine()
        {
            string source = tiktok.SourceName.StartsWith("TikFinity") ? "TikFinity" : "le pont LiveBridge";
            if (tiktok.Connected)
            {
                float quiet = tiktok.SecondsSinceLastEvent;
                if (quiet < 120f) return null;
                return $"<color=#{Warn}>TikTok : rien reçu depuis {Mathf.FloorToInt(quiet / 60f)} min</color> · normal si personne n'écrit, sinon regarde {source}";
            }
            if (tiktok.SourceOpen) return $"<color=#{Good}>{source} trouvé</color> · en attente du live : écris un commentaire pour tester";
            if (tiktok.SourceMissing) return $"<color=#{Bad}>{source} introuvable</color> ({tiktok.Url}) · ouvre-le, le jeu réessaie seul";
            return $"Connexion à {source}…";
        }

        void OnDestroy()
        {
            if (!Active) return;
            LiveProfiles.Save(true);
            Active = false;
            SFX.LiveMix = false;
            EnemyTargets.Custom = false;
            Loot.Disabled = false;
            Weapon.QuietEvolutions = false;
            AudioListener.volume = 1f;
            Cursor.visible = true;
        }
    }
}
