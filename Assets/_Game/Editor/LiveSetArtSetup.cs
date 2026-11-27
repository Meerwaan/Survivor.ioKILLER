using UnityEditor;
using UnityEngine;

namespace Survivor.EditorTools
{
    /// <summary>
    /// Keeps Resources/Live/LiveSetArt.asset pointing at the live set's Blender pieces (Art/Props/LiveSet.fbx) and the
    /// palette material, so the runtime set (LiveStage) finds them in the editor and in SURVIS.exe. Runs after every
    /// script reload (cheap: it only writes when something is missing) and from the menu.
    /// </summary>
    [InitializeOnLoad]
    static class LiveSetArtSetup
    {
        const string AssetPath = "Assets/_Game/Resources/Live/LiveSetArt.asset";
        const string PiecesPath = "Assets/_Game/Art/Props/LiveSet.fbx";
        const string PalettePath = "Assets/_Game/Art/Materials/M_Cordon.mat";

        static LiveSetArtSetup() => EditorApplication.delayCall += () => Ensure(false);

        [MenuItem("Survivor/Live/Relier le décor du plateau (LiveSet.fbx)")]
        static void Menu() => Ensure(true);

        static void Ensure(bool log)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var pieces = AssetDatabase.LoadAssetAtPath<GameObject>(PiecesPath);
            var palette = AssetDatabase.LoadAssetAtPath<Material>(PalettePath);
            var art = AssetDatabase.LoadAssetAtPath<LiveSetArt>(AssetPath);
            if (!art)
            {
                if (!AssetDatabase.IsValidFolder("Assets/_Game/Resources/Live")) AssetDatabase.CreateFolder("Assets/_Game/Resources", "Live");
                art = ScriptableObject.CreateInstance<LiveSetArt>();
                AssetDatabase.CreateAsset(art, AssetPath);
            }
            if (art.setPieces != pieces || art.palette != palette)
            {
                art.setPieces = pieces;
                art.palette = palette;
                EditorUtility.SetDirty(art);
                AssetDatabase.SaveAssets();
            }
            if (log) Debug.Log($"[SURVIS] Décor du plateau : {(pieces ? "LiveSet.fbx" : "LiveSet.fbx manquant")}, {(palette ? "M_Cordon" : "M_Cordon manquant")}.");
        }
    }
}
