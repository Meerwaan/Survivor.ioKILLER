using UnityEngine;

namespace Survivor
{
    /// <summary>
    /// What the live mode's TV set is built from (Docs/ModeLive.md 16): the Blender set pieces (Art/Props/LiveSet.fbx,
    /// made by Tools/Blender/assets/live_set.py) and the shared palette material. One small asset in Resources
    /// (Resources/Live/LiveSetArt.asset, kept up to date by Editor/LiveSetArtSetup.cs), so the runtime set builder
    /// (<see cref="LiveStage"/>) finds them in the editor and in SURVIS.exe without touching the Game scene.
    /// </summary>
    public class LiveSetArt : ScriptableObject
    {
        public const string ResourcePath = "Live/LiveSetArt";

        [Tooltip("Art/Props/LiveSet.fbx: one child per set piece (Tower, TVCam, Jib, Rail, Barrier, Case, Case_Tall, Par, Screen, Speaker, Gate).")]
        public GameObject setPieces;
        [Tooltip("The shared palette material (Art/Materials/M_Cordon).")]
        public Material palette;

        static LiveSetArt cached;

        public static LiveSetArt Load()
        {
            if (!cached) cached = Resources.Load<LiveSetArt>(ResourcePath);
            return cached;
        }

        /// <summary>
        /// The mesh of one set piece and its import rotation (the FBX keeps Blender's Z-up mesh under a rotated node),
        /// or null when the art is missing (the set then builds without it).
        /// </summary>
        public Mesh Piece(string name, out Quaternion rotation)
        {
            rotation = Quaternion.identity;
            if (!setPieces) return null;
            var t = setPieces.transform.Find(name);
            if (!t) return null;
            rotation = t.localRotation;
            var mf = t.GetComponent<MeshFilter>();
            return mf ? mf.sharedMesh : null;
        }
    }
}
