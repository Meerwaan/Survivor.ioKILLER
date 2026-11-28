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
    /// window titled "SURVIS" that TikTok LIVE Studio / OBS capture. Next to the .exe: survis_config.json (TikTok through
    /// TikFinity on), "LANCER LE LIVE.txt" (the short version) and PremierLive.md (Docs/PremierLive.md, the full
    /// checklist), both in French for the owner.
    /// </summary>
    static class LiveBuild
    {
        const string GameScene = "Assets/_Game/Scenes/Game.unity";
        const string Folder = "Builds/SURVIS";
        const string ExeName = "SURVIS.exe";
        const string LiveProductName = "SURVIS";
        /// <summary>The owner's checklist for a live (French), copied next to the .exe.</summary>
        const string Checklist = "Assets/_Game/Docs/PremierLive.md";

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

            // A fixed portrait window; LiveMode.SetUpWindow sizes it to the screen at start (or to "windowHeight").
            // Not resizable and no Alt+Enter: a maximized or fullscreen window on a landscape monitor is a landscape
            // game, and the whole HUD is laid out for 9:16. Small at first so it fits any screen before that resize.
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.defaultScreenWidth = 540;
            PlayerSettings.defaultScreenHeight = 960;
            PlayerSettings.resizableWindow = false;
            PlayerSettings.allowFullscreenSwitch = false;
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

            // The program is called SURVIS: its window title (what TikTok LIVE Studio / OBS list in "window capture")
            // and its data folder (AppData/LocalLow/<company>/SURVIS: the viewers' profiles, Player.log), apart from
            // the editor's tests. Only for this build: the mobile game keeps its own name.
            string productName = PlayerSettings.productName;
            BuildReport report;
            try
            {
                PlayerSettings.productName = LiveProductName;
                report = BuildPipeline.BuildPlayer(options);
            }
            finally
            {
                PlayerSettings.productName = productName;
            }
            var s = report.summary;
            if (s.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[SURVIS] Construction ratée ({s.result}, {s.totalErrors} erreur(s)). Regarde la Console.");
                return report;
            }

            WriteConfig();
            File.WriteAllText(Path.Combine(Folder, "LANCER LE LIVE.txt"), Guide, new UTF8Encoding(true));
            CopyChecklist();
            // ANSI/OEM-safe text only (cmd.exe reads .cmd files in the console code page): no accents in it.
            File.WriteAllText(Path.Combine(Folder, "LANCER_SANS_SURVEILLANCE.cmd"), UnattendedLauncher.Replace("\n", "\r\n"), new UTF8Encoding(false));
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

        /// <summary>Docs/PremierLive.md next to the .exe (overwritten: the doc in the project is the reference).</summary>
        static void CopyChecklist()
        {
            try
            {
                if (File.Exists(Checklist)) File.Copy(Checklist, Path.Combine(Folder, "PremierLive.md"), true);
            }
            catch (IOException e)
            {
                Debug.LogWarning($"[SURVIS] PremierLive.md non copié : {e.Message}");
            }
        }

        /// <summary>
        /// A live left running all day: if SURVIS.exe ever closes (crash), this relaunches it after 10 s and writes the time
        /// in relances.log. Close this black window first to stop for good, then the game.
        /// </summary>
        const string UnattendedLauncher =
@"@echo off
title SURVIS - relance automatique (ferme CETTE fenetre pour arreter, puis le jeu)
cd /d ""%~dp0""
echo SURVIS tourne. Si le jeu se ferme tout seul, il est relance dans 10 secondes.
echo Pour arreter : ferme d'abord cette fenetre, puis le jeu.
:boucle
echo %date% %time% lancement de SURVIS.exe>> relances.log
start """" /wait SURVIS.exe
echo %date% %time% SURVIS.exe s'est ferme, relance dans 10 s>> relances.log
echo %time% SURVIS.exe s'est ferme. Relance dans 10 secondes (ferme cette fenetre pour annuler).
rem ping, not timeout: timeout fails at once when the window has no keyboard input (started from a script).
ping -n 11 127.0.0.1 >nul
goto boucle
";

        const string Guide =
@"SURVIS — LANCER UN LIVE TIKTOK (version courte : tout est dans PremierLive.md, à côté)
=====================================================================================

COMMENT ÇA MARCHE
TikTok LIVE Studio diffuse l'image du jeu sur ton compte. TikFinity lit les commentaires, likes et cadeaux de ton
live et les passe au jeu. Le jeu ne touche jamais à ton compte ni à ton mot de passe.

UNE SEULE FOIS
1. Installe l'application Windows TikFinity (gratuite) : https://tikfinity.zerody.one/app/
   Crée ton compte TikFinity (e-mail ou Google), puis entre ton nom TikTok (le @pseudo de ton adresse tiktok.com/@...).
2. survis_config.json (à côté de SURVIS.exe) : ""tiktok"": true et ""tiktokSource"": ""tikfinity"". Déjà réglé.

À CHAQUE LIVE
1. Ouvre TikFinity, puis double-clique sur SURVIS.exe (fenêtre verticale « SURVIS »).
2. TikTok LIVE Studio : source « Capture de fenêtre » -> SURVIS, étirée sur tout le cadre vertical.
3. Lance le live, PUIS dans TikFinity clique sur « Connect to TikTok LIVE ».
4. Depuis ton téléphone, écris « pompe » dans ton live : ton perso doit entrer dans l'arène.
   En haut à gauche (caché par TikTok sur les téléphones) : « TikTok connecté », ou ce qui ne va pas.
5. TU dois être là, au micro, et animer. Dis-le souvent : « écrivez pompe, machette, tesla ou revolver pour jouer ».
   Les cadeaux sont un bonus, jamais une obligation.
   Si personne n'arrive à s'inscrire : ""inscriptionParArme"": false dans survis_config.json, puis relance le jeu.

TOUCHES (clique d'abord sur la fenêtre du jeu ; sur un portable, parfois avec Fn)
F1        prendre / rendre le Patron (puis 1 à 4 : ses attaques, elles ne partent plus toutes seules)
F2        cacher / montrer le panneau opérateur (en haut à gauche)
F3        horde géante
F4        tout le monde debout
F5        pause des manches
F6        passer au moment suivant (pas pendant le combat du Patron)
F7        couper / remettre le son du jeu
Ctrl+F12  MODE TEST : faux spectateurs (F8, F9, G, L...) ; relance le jeu avant le vrai live
Alt+F4    quitter (les profils des spectateurs sont enregistrés)

EN CAS DE PROBLÈME
- « TikFinity introuvable » : ouvre TikFinity. Le jeu réessaie tout seul, pas besoin de le relancer.
- « TikFinity trouvé · en attente du live » : le live n'a pas commencé, TikFinity n'est pas branché dessus
  (« Connect to TikTok LIVE »), ou personne n'a encore rien fait.
- « LE JEU RAME » : ferme les programmes inutiles ; F5 met les manches en pause le temps que ça passe.
- Le jeu fige : Alt+F4, relance SURVIS.exe (les profils sont gardés ; le score de la soirée repart à zéro).
- Profils et journal : %USERPROFILE%\AppData\LocalLow\DefaultCompany\SURVIS\ (survis_profiles.json, Player.log).
";
    }
}
