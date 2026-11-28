using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Survivor.EditorTools
{
    /// <summary>
    /// "Survivor > Promo > Tourner les clips promo" (Docs/Promo.md): enters Play mode in the live with the promo
    /// director (Scripts/Live/Promo), records each clip it marks as Promo/Clips/date_time/id.mp4 (+ id.png cover), writes
    /// LEGENDES.txt (the description to paste with each video), opens the folder and leaves Play mode. About 5 minutes.
    /// Nothing reaches TikTok and the real viewers' profiles are not touched.
    /// </summary>
    [InitializeOnLoad]
    static class PromoStudio
    {
        const string GameScene = "Assets/_Game/Scenes/Game.unity";
        const string FolderKey = "survis_promo_folder";
        const string Root = "Promo/Clips";

        static PromoStudio()
        {
            PromoDirector.ClipStarted += OnClipStarted;
            PromoDirector.ClipEnded += OnClipEnded;
            PromoDirector.Finished += OnFinished;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingPlayMode) PromoRecorder.Stop();
                if (state == PlayModeStateChange.EnteredEditMode) SessionState.SetBool(PromoDirector.EditorFlag, false);
            };
        }

        static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);

        [MenuItem("Survivor/Promo/Tourner les clips promo (5 clips, ~5 min)", priority = 0)]
        static void Shoot()
        {
            if (EditorApplication.isPlaying) return;
            if (EditorSceneManager.GetActiveScene().path != GameScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(GameScene);
            }
            PrototypeBuilder.SetPortraitGameView(); // the recorder takes the Game view: 1080x1920
            string folder = Path.Combine(ProjectRoot, Root, DateTime.Now.ToString("yyyyMMdd_HHmm"));
            SessionState.SetString(FolderKey, folder);
            SessionState.SetBool(LiveMode.EditorFlag, true);
            SessionState.SetBool(PromoDirector.EditorFlag, true);
            Debug.Log("[PROMO] Tournage : garde la fenêtre Game visible (pas réduite), le son du jeu allumé. Clips dans " + folder);
            EditorApplication.isPlaying = true;
        }

        [MenuItem("Survivor/Promo/Tourner les clips promo (5 clips, ~5 min)", true)]
        static bool ShootValid() => !EditorApplication.isPlaying;

        [MenuItem("Survivor/Promo/Ouvrir le dossier des clips", priority = 1)]
        static void OpenFolder()
        {
            string dir = Path.Combine(ProjectRoot, Root);
            Directory.CreateDirectory(dir);
            EditorUtility.RevealInFinder(dir);
        }

        [MenuItem("Survivor/Promo/Modifier les textes des clips (survis_promo.json)", priority = 2)]
        static void EditTexts()
        {
            PromoConfig.Load(); // writes the defaults the first time
            EditorUtility.OpenWithDefaultApp(PromoConfig.FilePath);
        }

        static string Folder => SessionState.GetString(FolderKey, Path.Combine(ProjectRoot, Root, "sans_date"));

        static void OnClipStarted(string id)
        {
            if (!SessionState.GetBool(PromoDirector.EditorFlag, false)) return;
            PromoRecorder.Begin(Path.Combine(Folder, id + ".mp4"));
        }

        static void OnClipEnded(string id) => PromoRecorder.Stop();

        static void OnFinished()
        {
            PromoRecorder.Stop();
            if (!SessionState.GetBool(PromoDirector.EditorFlag, false)) return;
            WriteCaptions();
            EditorUtility.RevealInFinder(Folder);
            EditorApplication.delayCall += () => EditorApplication.isPlaying = false;
        }

        /// <summary>LEGENDES.txt: for each video, the description and hashtags to paste on TikTok.</summary>
        static void WriteCaptions()
        {
            var config = PromoConfig.Load();
            var sb = new StringBuilder();
            sb.AppendLine("SURVIS — clips promo du " + DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
            sb.AppendLine("Rendez-vous écrit sur les clips : " + config.rendezVous + " · " + config.compte);
            sb.AppendLine("Mode d'emploi : Assets/_Game/Docs/Promo.md");
            sb.AppendLine();
            foreach (var clip in config.clips ?? PromoConfig.Defaults())
            {
                if (clip == null) continue;
                string video = Path.Combine(Folder, clip.id + ".mp4");
                sb.AppendLine("=== " + clip.id + ".mp4" + (File.Exists(video) ? "" : "  (PAS TOURNÉ CETTE FOIS)"));
                sb.AppendLine(clip.legende);
                sb.AppendLine();
            }
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "LEGENDES.txt"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}
