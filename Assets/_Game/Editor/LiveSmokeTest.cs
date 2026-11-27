using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Survivor.EditorTools
{
    /// <summary>
    /// Automatic check of the live mode without anyone at the keyboard: plays rounds at 3x speed with the fake viewers,
    /// logs "[SMOKE]" lines in the Console (phase, candidates, enemies, score, kill board, recap, gifts) and every error,
    /// then stops Play mode. It also sends a scripted show of every viewer action — a gift of each tier, a like burst,
    /// a follow, a share, a fan club join, a sub, a raid, a weapon change by chat — so all of version 4 runs at least once.
    /// Menu "Survivor > Live > Test automatique (4 manches)". In batch mode it quits Unity instead (exit code 1 on errors):
    /// Unity.exe -batchmode -projectPath . -executeMethod Survivor.EditorTools.LiveSmokeTest.Run -logFile smoke.log
    /// (needs an activated license: a Personal license without the Hub signed in refuses batch mode).
    /// </summary>
    [InitializeOnLoad]
    static class LiveSmokeTest
    {
        const string Key = "survis_smoke";
        const int Rounds = 4;
        const float MaxSeconds = 480f;
        /// <summary>The test's fake viewers never go into the real profiles file.</summary>
        const string ProfilesFile = "survis_profiles_smoke.json";

        static float started = -1f, nextLog;
        static int errors, alerts, lastRoundLogged, scriptStep;
        static bool hooked;

        static LiveSmokeTest()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false)) LiveProfiles.FileName = ProfilesFile;
            };
            if (!SessionState.GetBool(Key, false)) return;
            EditorApplication.update += Tick;
            Application.logMessageReceived += OnLog;
        }

        [MenuItem("Survivor/Live/Test automatique (4 manches)", priority = 1)]
        public static void Run()
        {
            if (EditorApplication.isPlaying) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            started = -1f;
            errors = alerts = lastRoundLogged = scriptStep = 0;
            hooked = false;
            try { System.IO.File.Delete(System.IO.Path.Combine(Application.persistentDataPath, ProfilesFile)); }
            catch (System.Exception) { /* not there yet */ }
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Game.unity");
            if (!Application.isBatchMode) EditorApplication.ExecuteMenuItem("Survivor/Game View Portrait (1080x1920)"); // the live's real framing
            SessionState.SetBool(LiveMode.EditorFlag, true);
            SessionState.SetBool(Key, true);
            EditorApplication.update += Tick;
            Application.logMessageReceived += OnLog;
            EditorApplication.isPlaying = true;
        }

        static void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (message.StartsWith("[SMOKE]")) return;
            errors++;
            if (errors <= 20) Debug.Log($"[SMOKE] ERREUR {type}: {message}\n{stack}");
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            float now = Time.realtimeSinceStartup;
            if (started < 0f)
            {
                LiveProfiles.FileName = ProfilesFile; // before LiveMode's BeginLive (it waits a frame), in case the play-mode event came late
                started = now;
                nextLog = now + 3f;
                hooked = false;
            }

            var gm = GameManager.Instance;
            if (gm && gm.State == GameState.Playing && Time.timeScale > 0.5f) Time.timeScale = 3f;

            var round = LiveRound.Instance;
            Hook(round);
            if (round) Script(round);

            if (now >= nextLog)
            {
                nextLog = now + 4f;
                if (!round) Debug.Log($"[SMOKE] t={now - started:0}s pas encore de manche (état {(gm ? gm.State.ToString() : "pas de GameManager")}, live {LiveMode.Active})");
                else
                {
                    var b = LiveArena.Bounds;
                    string patron = round.PatronAlive ? Mathf.RoundToInt(round.Patron.HealthFraction * 100f) + "%" : "-";
                    var gifts = LiveGifts.Instance;
                    Debug.Log($"[SMOKE] t={now - started:0}s manche {round.Round} {round.Phase} reste {round.TimeLeft:0}s | candidats {round.Standing}/{round.Total} " +
                              $"niv moyen {round.AverageLevel:0.0} | ennemis {Enemy.Active.Count} | patron {patron} niv {round.PatronLevel} " +
                              $"| CHAT {round.ChatWins} - {round.PatronWins} PATRON | top {Top(round)} | audimat {(gifts ? gifts.Audimat01 : 0f):0.00} " +
                              $"file {(gifts ? gifts.QueuedSpectacles : 0)} | alertes {alerts} | arène {b.width:0.0}x{b.height:0.0} m | erreurs {errors}");
                }
            }

            bool done = round && round.Round > Rounds;
            if (done || now - started > MaxSeconds)
            {
                Debug.Log($"[SMOKE] FIN : {(done ? "manches jouées" : "temps écoulé")} | CHAT {(round ? round.ChatWins : 0)} - {(round ? round.PatronWins : 0)} PATRON | alertes {alerts} | erreurs {errors}");
                SessionState.SetBool(Key, false);
                SessionState.SetBool(LiveMode.EditorFlag, false);
                EditorApplication.update -= Tick;
                Application.logMessageReceived -= OnLog;
                if (Application.isBatchMode) EditorApplication.Exit(errors == 0 ? 0 : 1);
                else EditorApplication.isPlaying = false;
            }
        }

        /// <summary>Listens to the round's end (recap) and the gift alerts once the live objects exist.</summary>
        static void Hook(LiveRound round)
        {
            if (hooked || !round || !LiveGifts.Instance) return;
            hooked = true;
            round.RoundEnded += won =>
            {
                var sb = new System.Text.StringBuilder($"[SMOKE] RÉCAP manche {round.Round} ({(won ? "chat" : "patron")}) :");
                for (int i = 0; i < round.Recap.Count && i < 5; i++)
                {
                    var e = round.Recap[i];
                    sb.Append($" {i + 1}.{(e.viewer != null ? e.viewer.name : "?")} {e.kills}k {e.weaponFamily} niv{e.weaponLevel}{(e.mvp ? " MVP" : "")}{(e.contract ? " contrat" : "")}");
                }
                if (round.LastStanding != null) sb.Append($" | dernier debout {round.LastStanding.name}");
                if (round.BestRookie != null) sb.Append($" | meilleur nouveau {round.BestRookie.name}");
                if (round.NewRecord) sb.Append(" | NOUVEAU RECORD");
                Debug.Log(sb.ToString());
            };
            LiveGifts.Instance.Alert += a =>
            {
                alerts++;
                if (a.big || a.tier >= 1) Debug.Log($"[SMOKE] ALERTE {a.title} | {a.subtitle}");
            };
        }

        static string Top(LiveRound round)
        {
            var board = round.Board;
            if (board == null || board.Count == 0) return "-";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < board.Count && i < 3; i++)
            {
                var c = board[i];
                if (!c) continue;
                sb.Append($"{c.Viewer.name}:{c.RoundKills}k/niv{c.WeaponLevel} ");
            }
            if (round.Crowned) sb.Append($"(couronne {round.Crowned.Viewer.name})");
            return sb.ToString().Trim();
        }

        /// <summary>
        /// The scripted show: each step fires once, at a moment of a given round and phase, from an existing fake viewer
        /// (the auto-fill keeps ~16 of them). Every viewer action of version 4 happens at least once in 4 rounds.
        /// </summary>
        static void Script(LiveRound round)
        {
            var step = Steps.Count > scriptStep ? Steps[scriptStep] : null;
            if (step == null) return;
            if (round.Round < step.round) return;
            // Same round: wait for its phase and moment (a phase already passed fires it at once, so a step never blocks).
            if (round.Round == step.round && (round.Phase < step.phase || (round.Phase == step.phase && PhaseElapsed(round) < step.after))) return;
            var who = Pick(scriptStep);
            if (who == null) return;
            scriptStep++;
            var user = new LiveUserInfo(who.platform, who.id.Substring(who.id.IndexOf(':') + 1), who.name);
            Debug.Log($"[SMOKE] ACTION {step.label} par {who.name}");
            step.act(user);
        }

        /// <summary>Seconds since the current phase started (the round only exposes the time left).</summary>
        static float PhaseElapsed(LiveRound round)
        {
            float length = round.Phase switch
            {
                LivePhase.Inscriptions => round.inscriptionsTime,
                LivePhase.Show => round.showTime,
                LivePhase.Patron => round.patronTime,
                _ => round.coupezTime,
            };
            return length - round.TimeLeft;
        }

        static LiveViewer Pick(int salt)
        {
            var list = new List<LiveViewer>();
            foreach (var v in LiveEvents.Viewers)
                if (v.playing) list.Add(v);
            if (list.Count == 0) return null;
            return list[(salt * 7 + 3) % list.Count];
        }

        class Step
        {
            public int round;
            public LivePhase phase;
            public float after;
            public string label;
            public System.Action<LiveUserInfo> act;
        }

        static readonly List<Step> Steps = new()
        {
            new Step { round = 1, phase = LivePhase.Inscriptions, after = 6f, label = "chat 'pompe'", act = u => LiveEvents.Comment(u, "pompe") },
            new Step { round = 1, phase = LivePhase.Show, after = 4f, label = "Rose x5 (BOOST)", act = u => LiveEvents.Gift(u, "Rose", 1, 5) },
            new Step { round = 1, phase = LivePhase.Show, after = 8f, label = "likes x80", act = u => LiveEvents.Like(u, 80) },
            new Step { round = 1, phase = LivePhase.Show, after = 12f, label = "Donut (GÉANT)", act = u => LiveEvents.Gift(u, "Doughnut", 30, 1) },
            new Step { round = 1, phase = LivePhase.Show, after = 18f, label = "follow", act = u => LiveEvents.Follow(u) },
            new Step { round = 1, phase = LivePhase.Show, after = 24f, label = "Hand Hearts (FRAPPE ORBITALE)", act = u => LiveEvents.Gift(u, "Hand Hearts", 100, 1) },
            new Step { round = 1, phase = LivePhase.Show, after = 26f, label = "Confetti (file d'attente)", act = u => LiveEvents.Gift(u, "Confetti", 100, 1) },
            new Step { round = 1, phase = LivePhase.Show, after = 34f, label = "partage", act = u => LiveEvents.Share(u) },
            new Step { round = 1, phase = LivePhase.Patron, after = 6f, label = "Money Gun (BOMBARDEMENT)", act = u => LiveEvents.Gift(u, "Money Gun", 500, 1) },
            new Step { round = 2, phase = LivePhase.Inscriptions, after = 3f, label = "fan club (Heart Me)", act = u =>
                {
                    u.fanClub = true;
                    u.fanClubLevel = 1;
                    LiveEvents.Gift(u, "Heart Me", 1, 1);
                } },
            new Step { round = 2, phase = LivePhase.Inscriptions, after = 6f, label = "Galaxy pendant les inscriptions (doit attendre le show)", act = u => LiveEvents.Gift(u, "Galaxy", 1000, 1) },
            new Step { round = 2, phase = LivePhase.Show, after = 15f, label = "abonnement", act = u =>
                {
                    LiveEvents.Subscribe(u, 3);
                    LiveEvents.Gift(u, "Abonnement", 500, 1);
                } },
            new Step { round = 2, phase = LivePhase.Show, after = 30f, label = "likes x300", act = u => LiveEvents.Like(u, 300) },
            new Step { round = 3, phase = LivePhase.Show, after = 10f, label = "raid", act = u => LiveEvents.Raid(u, 42) },
            new Step { round = 3, phase = LivePhase.Show, after = 20f, label = "chat 'tesla' (manche suivante)", act = u => LiveEvents.Comment(u, "tesla") },
            new Step { round = 3, phase = LivePhase.Patron, after = 4f, label = "Galaxy pendant le Patron", act = u => LiveEvents.Gift(u, "Galaxy", 1000, 1) },
        };
    }
}
