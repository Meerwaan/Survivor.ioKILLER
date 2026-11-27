using UnityEditor;
using UnityEditor.SceneManagement;

namespace Survivor.EditorTools
{
    /// <summary>
    /// "Survivor > Live > Jouer le mode live (SURVIS)": opens the Game scene if needed and enters Play mode in the live
    /// mode (Scripts/Live/LiveMode.cs). The flag lives in SessionState and is cleared when Play mode ends, so the
    /// normal Play button still starts the solo game.
    /// </summary>
    [InitializeOnLoad]
    static class LiveModeMenu
    {
        const string GameScene = "Assets/_Game/Scenes/Game.unity";

        static LiveModeMenu()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode) SessionState.SetBool(LiveMode.EditorFlag, false);
            };
        }

        [MenuItem("Survivor/Live/Jouer le mode live (SURVIS)", priority = 0)]
        static void PlayLive()
        {
            if (EditorApplication.isPlaying) return;
            if (EditorSceneManager.GetActiveScene().path != GameScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(GameScene);
            }
            SessionState.SetBool(LiveMode.EditorFlag, true);
            EditorApplication.isPlaying = true;
        }

        [MenuItem("Survivor/Live/Jouer le mode live (SURVIS)", true)]
        static bool PlayLiveValid() => !EditorApplication.isPlaying;
    }
}
