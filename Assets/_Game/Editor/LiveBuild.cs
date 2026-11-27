using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Survivor.EditorTools
{
    /// <summary>
    /// "Survivor > Live > Construire SURVIS.exe (Windows)": builds the live game as a Windows program in Builds/SURVIS.
    /// The build gets the SURVIS_LIVE define, so it opens straight into the live mode (Live/LiveMode.cs), in a portrait
    /// window that TikTok LIVE Studio / OBS capture. Next to the .exe: survis_config.json (TikTok through TikFinity on)
    /// and "LANCER LE LIVE.txt", the owner's checklist in French.
    /// </summary>
    static class LiveBuild
    {
        const string GameScene = "Assets/_Game/Scenes/Game.unity";
        const string Folder = "Builds/SURVIS";
        const string ExeName = "SURVIS.exe";

        [MenuItem("Survivor/Live/Construire SURVIS.exe (Windows)", priority = 20)]
        static void BuildMenu()
        {
            var report = Build();
            if (report == null) return;
            if (report.summary.result == BuildResult.Succeeded)
                EditorUtility.RevealInFinder(Path.Combine(Folder, ExeName));
        }

        [MenuItem("Survivor/Live/Construire SURVIS.exe (Windows)", true)]
        static bool BuildMenuValid() => !EditorApplication.isPlaying && !EditorApplication.isCompiling;

        /// <summary>Builds the program; returns the report (null when it could not start). Also callable from scripts.</summary>
        public static BuildReport Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[SURVIS] Quitte le mode Play avant de construire SURVIS.exe.");
                return null;
            }

            // Only the Mono player is installed on this PC (no IL2CPP module): make sure the Standalone build uses it.
            var standalone = NamedBuildTarget.Standalone;
            if (PlayerSettings.GetScriptingBackend(standalone) != ScriptingImplementation.Mono2x)
                PlayerSettings.SetScriptingBackend(standalone, ScriptingImplementation.Mono2x);

            // A portrait window that can be resized; LiveMode.FitWindow sizes it to the screen at start.
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.defaultScreenWidth = 608;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.forceSingleInstance = true;

            Directory.CreateDirectory(Folder);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { GameScene },
                locationPathName = Path.Combine(Folder, ExeName),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
                extraScriptingDefines = new[] { "SURVIS_LIVE" },
            };

            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            if (s.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[SURVIS] Construction ratée ({s.result}, {s.totalErrors} erreur(s)). Regarde la Console.");
                return report;
            }

            WriteConfig();
            File.WriteAllText(Path.Combine(Folder, "LANCER LE LIVE.txt"), Guide, new UTF8Encoding(true));
            Debug.Log($"[SURVIS] SURVIS.exe prêt : {Path.GetFullPath(Path.Combine(Folder, ExeName))} " +
                      $"({s.totalSize / (1024 * 1024)} Mo, {s.totalTime.TotalSeconds:0} s).");
            return report;
        }

        /// <summary>The build's settings file: TikTok through TikFinity on. An existing file (the owner's edits) is kept.</summary>
        static void WriteConfig()
        {
            string path = Path.Combine(Folder, LiveConfig.FileName);
            if (File.Exists(path)) return;
            var config = new LiveConfig { tiktok = true, tiktokSource = "tikfinity", simulator = true };
            File.WriteAllText(path, JsonUtility.ToJson(config, true), new UTF8Encoding(false));
        }

        const string Guide =
@"SURVIS — LANCER UN LIVE TIKTOK
================================

AVANT LE LIVE (une seule fois)
1. Installe TikFinity (gratuit, tikfinity.zerody.one) et connecte-le à ton compte TikTok.
2. Dans survis_config.json (à côté de SURVIS.exe) : ""tiktok"": true et ""tiktokSource"": ""tikfinity"".
   C'est déjà réglé comme ça. Pour Twitch : mets le nom de ta chaîne dans ""twitchChannel"".

À CHAQUE LIVE
1. Ouvre TikTok LIVE Studio et lance ton live.
2. Ouvre TikFinity : il doit afficher que ton live est connecté.
3. Double-clique sur SURVIS.exe. La fenêtre s'ouvre en vertical, directement dans le jeu.
4. Dans TikTok LIVE Studio : ajoute une source ""Capture de fenêtre"" -> SURVIS, en plein cadre vertical.
5. Le jeu écrit en haut quand les vrais événements TikTok arrivent (commentaires, likes, cadeaux).
6. Mets ton micro (et ta caméra en petit si tu veux) : TU dois être là et animer.
   Un live qui tourne tout seul ne touche pas l'argent des cadeaux et peut être coupé par TikTok.

TOUCHES (clic sur la fenêtre du jeu d'abord)
F1        prendre / rendre le Patron (puis 1 à 4 : ses attaques)
F3        horde géante
F4        tout le monde debout
F5        pause des manches
F8        un faux spectateur (test)   Maj+F8 : dix
F9        remplissage automatique de faux spectateurs (test)
Alt+F4    quitter (les profils des spectateurs sont enregistrés)

EN CAS DE PROBLÈME
- Rien n'arrive de TikTok : vérifie que TikFinity est ouvert et connecté, puis relance SURVIS.exe.
  Si ça ne marche toujours pas, essaie les ports 21214 à 21222 dans ""tikfinityUrl"".
- Les profils des spectateurs sont dans %USERPROFILE%\AppData\LocalLow\ (dossier du jeu), fichier survis_profiles.json.
";
    }
}
