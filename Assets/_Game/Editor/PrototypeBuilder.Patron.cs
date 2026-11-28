using UnityEditor;
using UnityEngine;

namespace Survivor.EditorTools
{
    /// <summary>
    /// Le Patron (Konrad Vell, CEO of REGEN), the live mode's boss (Docs/ModeLive.md 3): his own body instead of the solo
    /// boss's. Model Art/Characters/Patron.fbx (Tools/Blender/assets/patron.py: tailored suit, gold tie, REGEN
    /// exoskeleton), prefab Prefabs/Enemy_Patron, enemy type Data/Patron.asset = a copy of the solo boss's numbers, so his
    /// fight (charge, ring, swings) is unchanged. Linked into Resources/Live/LiveSetArt.asset, where LiveRound finds him;
    /// while the model is missing the live keeps the solo boss (the Boucher).
    /// Rebuilt by "Build Prototype Scene", by the menu below, and automatically when the data is missing (LiveSetArtSetup).
    /// </summary>
    public static partial class PrototypeBuilder
    {
        public const string PatronDataPath = Root + "/Data/Patron.asset";
        const string PatronPrefab = "Enemy_Patron";

        /// <summary>The model is built at human scale (1.95 m with the exoskeleton): x1.6 here (3.1 m), then the live's own
        /// body multiplier (LiveRound.patronScale, 1.45 since 2026-11-28: about 4.5 m, 2.2 candidates tall; at 1.9 his head
        /// reached the HUD and the right edge cut him). His zone keeps his whole body in the picture (LiveArena.PatronZone).</summary>
        const float PatronModelScale = 1.6f;

        [MenuItem("Survivor/Live/Construire le Patron (Patron.fbx)")]
        static void BuildPatronMenu() => BuildPatron(true);

        /// <summary>Builds the Patron's prefab and enemy type from Patron.fbx and the solo boss's data. Null (and the live
        /// keeps the Boucher) when the model or the solo boss's data doesn't exist yet.</summary>
        public static EnemyData BuildPatron(bool log)
        {
            var boss = AssetDatabase.LoadAssetAtPath<EnemyData>(Root + "/Data/Boss.asset");
            if (!boss || !Model("Patron"))
            {
                if (log) Debug.LogWarning("[SURVIS] Patron : " + (!boss ? "Data/Boss.asset manquant (lancer Build Prototype Scene)" : "Art/Characters/Patron.fbx manquant (Tools/Blender/assets/patron.py)") + ".");
                return null;
            }
            // Fresh materials and controller cache: a re-exported Patron.fbx (new clips) gets a rebuilt controller.
            artMats = CreateArtMaterials();
            if (artMats == null) return null;
            var prefab = ArtEnemy(PatronPrefab, "Patron", null, 6.25f, 1f, 5f, Speed("Patron"), Gore.Machine, null, PatronModelScale);
            if (!prefab) return null;

            var data = AssetDatabase.LoadAssetAtPath<EnemyData>(PatronDataPath);
            if (!data)
            {
                data = ScriptableObject.CreateInstance<EnemyData>();
                AssetDatabase.CreateAsset(data, PatronDataPath);
            }
            EditorUtility.CopySerialized(boss, data); // the solo boss's balance, re-applied on every build
            data.name = "Patron";
            data.displayName = "Le Patron";
            data.prefab = prefab;
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset($"{ArtRoot}/Animators/Patron.controller", ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset($"{Root}/Prefabs/{PatronPrefab}.prefab", ImportAssetOptions.ForceUpdate);
            LiveSetArtSetup.Relink();
            if (log) Debug.Log("[SURVIS] Patron construit : Prefabs/Enemy_Patron + Data/Patron.asset, relié au plateau (LiveSetArt).");
            return data;
        }
    }
}
