using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Survivor
{
    /// <summary>
    /// The live arena as a TV set (Docs/ModeLive.md 16), built at runtime in the live mode only (LiveMode.SetUpStage):
    /// the solo game's scene and look are untouched.
    ///
    /// The camera is fixed (LiveMode): the candidates' band (viewport 33-67 %, world z -4 .. +4.8 around the center)
    /// must stay calm and dark so the viewer-colored rings and the enemies' red discs read. So:
    ///   the STAGE   a dark glossy studio floor of 2 m panels, a faint center ring, gold-lipped edges (z -5.4 .. 6.6).
    ///   the PIT     (bottom of the picture, under TikTok's comments): the stage's LED lip, floor par cans, a dolly
    ///               camera on its rail, a pedestal camera, a jib, the SURVIS logo painted on the floor, REGEN barriers,
    ///               flight cases and speakers.
    ///   the BACK    (top of the picture, under the HUD and TikTok's bar): the LED wall with the show's logo, floodlight
    ///               towers, REGEN containers and the closed city beyond.
    ///   the LIGHT   a night broadcast: darker ambient, a warm key on the stage, searchlight beams sweeping from the
    ///               towers, a broadcast grade (Volume) on top of the game's own. Each moment of the round has its mood:
    ///               inscriptions gold, the show cool white, the Patron red alarm, COUPEZ gold flashes.
    /// Everything is a handful of meshes and materials (no shadows from the set's lights): 24 candidates and 150 enemies
    /// keep their frame rate.
    /// </summary>
    public class LiveStage : MonoBehaviour
    {
        // ---------- Layout (meters, relative to LiveArena.Center; z grows away from the camera) ----------

        const float StageHalfWidth = 10f, StageNear = -5.4f, StageFar = 6.6f;
        const float PitNear = -11.5f;

        /// <summary>URP lights fall off with the square of the distance: these are for lamps 15-19 m away.</summary>
        // Beauty pass 2026-11-27: the models now take these lights (Cordon/Character reads additional lights), so the key
        // is the main light of the stage and the colored rims cut the silhouettes out of the dark floor.
        const float KeyPower = 420f, RimPower = 130f, AccentPower = 160f;

        // ---------- Colors ----------

        static readonly Color Gold = new(1f, 0.76f, 0.24f);
        static readonly Color Cyan = new(0.24f, 0.82f, 0.92f);
        static readonly Color Red = new(1f, 0.16f, 0.12f);
        static readonly Color WarmWhite = new(1f, 0.93f, 0.82f);
        static readonly Color CoolWhite = new(0.82f, 0.9f, 1f);

        public static LiveStage Instance { get; private set; }

        Vector3 c;
        Transform root;
        LiveSetArt art;
        Material palette, ledMat, beamMat, poolMat, flareMat;
        Camera cam;

        class Strip
        {
            public Material mat;
            public float speed, phase;
            public bool front;
        }

        class Beam
        {
            public Vector3 source, center;
            public float radiusX, radiusZ, speed, phase, width;
            public Mesh mesh;
            public Transform pool;
            public Material mat, poolMat;
            public Vector3 target;
        }

        readonly List<Strip> strips = new();
        readonly List<Beam> beams = new();
        readonly List<Material> tallies = new();
        Light key, rimLeft, rimRight, accent;
        Volume volume;
        ScreenContent wall;

        // The current mood, eased toward the phase's.
        Color moodLed = Gold, moodBeam = WarmWhite, moodAccent = Gold, moodRimL = Cyan, moodRimR = Gold;
        float moodBeamAlpha = 0.5f, moodAccentPower, moodSweep = 0.25f, flashUntil;
        LivePhase shownPhase = (LivePhase)(-1);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        /// <summary>Builds the set around <paramref name="center"/> (the arena's center).</summary>
        public static LiveStage Build(Vector3 center)
        {
            var go = new GameObject("SURVIS Live Stage");
            var stage = go.AddComponent<LiveStage>();
            stage.c = new Vector3(center.x, 0f, center.z);
            stage.BuildAll();
            return stage;
        }

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void BuildAll()
        {
            root = transform;
            art = LiveSetArt.Load();
            palette = art && art.palette ? art.palette : null;
            cam = CameraFollow.Instance ? CameraFollow.Instance.GetComponent<Camera>() : Camera.main;
            MakeMaterials();
            HideSoloDecor();
            BuildStageFloor();
            BuildPit();
            BuildBack();
            BuildCity();
            BuildLights();
            BuildGrade();
            BuildBeams();
        }

        // ---------- Materials ----------

        void MakeMaterials()
        {
            var fx = GameFX.Instance;
            var glow = fx ? fx.glowMaterial : null;
            if (glow)
            {
                ledMat = new Material(glow) { name = "Live LED (runtime)" };
                ledMat.SetTexture("_BaseMap", DashTexture());
                beamMat = new Material(glow) { name = "Live Beam (runtime)", renderQueue = 3050 };
                beamMat.SetTexture("_BaseMap", BeamTexture());
                beamMat.SetFloat("_Cull", 0f); // a billboard: both sides
                poolMat = new Material(glow) { name = "Live Light Pool (runtime)", renderQueue = 3010 };
                poolMat.SetTexture("_BaseMap", DiscTexture());
            }
            flareMat = fx && fx.flareMaterial ? fx.flareMaterial : glow;
        }

        // ---------- The solo game's street dressing goes (the set replaces it) ----------

        static void HideSoloDecor()
        {
            foreach (var d in FindObjectsByType<WorldDresser>(FindObjectsInactive.Include))
            {
                d.enabled = false;
                foreach (Transform child in d.transform) child.gameObject.SetActive(false);
            }
        }

        // ---------- The stage floor ----------

        void BuildStageFloor()
        {
            var baseMat = GroundMaterial();
            // The studio floor: dark glossy panels (the texture's alpha drives the smoothness).
            var floor = FlatQuad("Stage Floor", new Rect(-StageHalfWidth, StageNear, StageHalfWidth * 2f, StageFar - StageNear), 0.004f,
                LitMaterial(baseMat, StageTexture(), "Live Stage Floor (runtime)", 1f));
            floor.GetComponent<MeshRenderer>().receiveShadows = true;

            // The lips: a low dark curb on both edges, an LED line on top (gold at the front, cyan at the back).
            var curb = LitMaterial(baseMat, null, "Live Stage Curb (runtime)", 0.35f, new Color(0.075f, 0.08f, 0.09f));
            Box("Front Lip", new Vector3(0f, 0.09f, StageNear - 0.15f), new Vector3(StageHalfWidth * 2f, 0.18f, 0.3f), curb);
            Box("Back Lip", new Vector3(0f, 0.09f, StageFar + 0.15f), new Vector3(StageHalfWidth * 2f, 0.18f, 0.3f), curb);
            AddStrip("Front LED", new Vector3(0f, 0.185f, StageNear - 0.03f), new Vector3(StageHalfWidth * 2f, 0.035f, 0.07f), 26f, 1.6f, true);
            AddStrip("Back LED", new Vector3(0f, 0.185f, StageFar + 0.03f), new Vector3(StageHalfWidth * 2f, 0.035f, 0.07f), 26f, -1.2f, false);
        }

        // ---------- The pit: bottom of the picture ----------

        void BuildPit()
        {
            var baseMat = GroundMaterial();
            FlatQuad("Pit Floor", new Rect(-14f, PitNear, 28f, StageNear - 0.3f - PitNear), 0.003f,
                LitMaterial(baseMat, PitTexture(), "Live Pit Floor (runtime)", 1f));

            // Par cans along the lip, aimed at the stage.
            for (int i = 0; i < 7; i++)
            {
                float x = -4.8f + i * 1.6f;
                var p = Piece("Par", new Vector3(x, 0f, StageNear - 0.62f), 0f);
                if (p) Flare(new Vector3(x, 0.42f, StageNear - 0.54f), 0.55f, WarmWhite * 1.1f, 0.5f);
            }

            // The dolly track and its camera, a pedestal camera, the jib reaching over the lip.
            for (int i = -1; i <= 1; i++) Piece("Rail", new Vector3(i * 4f, 0f, -7.05f), 90f);
            Camera3D(new Vector3(-2.1f, 0f, -7.05f), 6f);
            // The pedestal camera and the jib keep clear of the set's monitor (the pit's right third, LiveScreen): the
            // camera moves in toward the middle, the jib goes to the left corner (under TikTok's comments: decor only).
            Camera3D(new Vector3(0.8f, 0f, -7.9f), -8f);
            Piece("Jib", new Vector3(-6.4f, 0f, -10.2f), 38f);
            Tally(new Vector3(-6.4f, 0f, -10.2f), 38f, new Vector3(0f, 2.36f, 4.65f));

            // The show's logo painted on the pit floor.
            FloorLogo(new Vector3(-0.4f, 0.012f, -8.75f));

            // REGEN barriers along the bottom edge, flight cases and speakers in the corners.
            for (int i = 0; i < 5; i++) Piece("Barrier", new Vector3(-4.1f + i * 2.05f, 0f, -10.55f), 0f);
            Piece("Case", new Vector3(-4.35f, 0f, -8.1f), 12f);
            Piece("Case_Tall", new Vector3(-4.95f, 0f, -7.3f), -6f);
            Piece("Case", new Vector3(-3.6f, 0f, -9.2f), 81f);
            Piece("Case", new Vector3(4.55f, 0f, -6.6f), -8f);
            Piece("Speaker", new Vector3(-5.9f, 0f, -6.3f), 18f);
            Piece("Speaker", new Vector3(6.1f, 0f, -6.6f), -20f);

            // The set's monitor (Docs/ModeLive.md 17.2): the right third of the pit, out of TikTok's comments. It shows
            // the K.O. who must write, the big gifts' thanks, how to join.
            var frame = LitMaterial(baseMat, null, "Live Monitor Frame (runtime)", 0.45f, new Color(0.05f, 0.055f, 0.065f));
            LiveScreen.Build(root, cam, LiveSafeZone.PitMonitor, frame);
        }

        void Camera3D(Vector3 pos, float yaw)
        {
            if (!Piece("TVCam", pos, yaw)) return;
            Tally(pos, yaw, new Vector3(0f, 1.84f, 0.2f));
        }

        /// <summary>A small red light on a camera, blinking now and then ("on air").</summary>
        void Tally(Vector3 pos, float yaw, Vector3 local)
        {
            var world = pos + Quaternion.Euler(0f, yaw, 0f) * local;
            var m = Flare(world, 0.5f, Red * 1.6f, 0.9f);
            if (m) tallies.Add(m);
        }

        // ---------- The back: top of the picture ----------

        void BuildBack()
        {
            var screen = Piece("Screen", new Vector3(0f, 0f, 10.6f), 0f);
            if (screen) wall = ScreenContent.Build(root, c + new Vector3(0f, 3.05f, 10.6f - 0.14f), new Vector2(7.1f, 3.9f));
            Piece("Speaker", new Vector3(-4.9f, 0f, 10.1f), 0f);
            Piece("Speaker", new Vector3(4.9f, 0f, 10.1f), 0f);
            Piece("Tower", new Vector3(-7.9f, 0f, 12.4f), 18f);
            Piece("Tower", new Vector3(7.9f, 0f, 12.4f), -18f);
            Piece("Case_Tall", new Vector3(-6.2f, 0f, 9.3f), 10f);
            Piece("Case", new Vector3(-5.6f, 0f, 8.6f), -15f);
            Piece("Case", new Vector3(6.0f, 0f, 8.9f), 25f);
        }

        /// <summary>The closed city around the set: the solo game's own decor models, placed by hand.</summary>
        void BuildCity()
        {
            var dresser = FindAnyObjectByType<WorldDresser>(FindObjectsInactive.Include);
            if (!dresser || dresser.items == null) return;
            void Place(string name, Vector3 pos, float yaw)
            {
                foreach (var item in dresser.items)
                {
                    if (item == null || !item.prefab || !item.prefab.name.Contains(name)) continue;
                    var go = Instantiate(item.prefab, c + pos, Quaternion.Euler(0f, yaw, 0f), root);
                    go.name = "City " + name;
                    foreach (var col in go.GetComponentsInChildren<Collider>()) col.enabled = false;
                    return;
                }
            }
            Place("Container_Regen", new Vector3(-10.2f, 0f, 15.5f), 90f);
            Place("Container_Regen", new Vector3(10.6f, 0f, 16.2f), 84f);
            Place("Container_Regen", new Vector3(-3.6f, 0f, 19.4f), 3f);
            Place("Barrier_Checkpoint", new Vector3(3.2f, 0f, 14.6f), 0f);
            Place("Barrier_Jersey", new Vector3(-1.8f, 0f, 14.4f), 0f);
            Place("Barrier_Jersey", new Vector3(0.4f, 0f, 14.5f), 0f);
            Place("Car_Burnt", new Vector3(6.1f, 0f, 19.5f), 30f);
            Place("Wall_Ruin_A", new Vector3(-8.8f, 0f, 20.5f), 0f);
            Place("Fence_Chain", new Vector3(-7.4f, 0f, -12.6f), 0f);
            Place("Fence_Chain", new Vector3(7.4f, 0f, -12.6f), 0f);
        }

        // ---------- Light ----------

        void BuildLights()
        {
            // The game's sun becomes a cooler, dimmer moon: the set's own lights carry the stage.
            foreach (var l in FindObjectsByType<Light>())
            {
                if (l.type != LightType.Directional) continue;
                l.intensity *= 0.62f;
                l.color = Color.Lerp(l.color, new Color(0.7f, 0.78f, 0.95f), 0.5f);
            }
            RenderSettings.ambientSkyColor *= 0.62f;
            RenderSettings.ambientEquatorColor *= 0.58f;
            RenderSettings.ambientGroundColor *= 0.5f;
            RenderSettings.fogColor = new Color(0.07f, 0.09f, 0.13f);

            key = Spot("Key Light", new Vector3(0f, 17f, -7f), new Vector3(0f, 0f, 0.6f), 74f, 34f, KeyPower, WarmWhite);
            rimLeft = Spot("Rim Left", new Vector3(-11f, 9f, 6f), new Vector3(-1f, 0f, 0f), 70f, 26f, RimPower, Cyan);
            rimRight = Spot("Rim Right", new Vector3(11f, 9f, 6f), new Vector3(1f, 0f, 0f), 70f, 26f, RimPower, Gold);
            accent = Spot("Accent", new Vector3(0f, 14f, 9f), new Vector3(0f, 0f, 0f), 90f, 30f, 0f, Red);
        }

        Light Spot(string name, Vector3 pos, Vector3 target, float angle, float range, float intensity, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = c + pos;
            go.transform.rotation = Quaternion.LookRotation((c + target) - (c + pos));
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = angle;
            l.innerSpotAngle = angle * 0.45f;
            l.range = range;
            l.intensity = intensity;
            l.color = color;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            return l;
        }

        /// <summary>A broadcast grade over the game's own: more contrast and color, punchier LEDs, darker corners.</summary>
        void BuildGrade()
        {
            var go = new GameObject("Live Grade");
            go.transform.SetParent(root, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 20f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Live Grade (runtime)";
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.5f);
            color.contrast.Override(20f);
            color.saturation.Override(-2f);
            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(-2f);
            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.9f, 0.96f, 1.12f, -0.02f));
            smh.highlights.Override(new Vector4(1.06f, 1.02f, 0.94f, 0f));
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.85f);
            bloom.scatter.Override(0.68f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.3f);
            vignette.smoothness.Override(0.5f);
            vignette.color.Override(new Color(0.01f, 0.015f, 0.03f));
            // No film grain (the solo profile's is off too): the stream's re-encode turns it into blocky noise.
            volume.sharedProfile = profile;
        }

        // ---------- Beams ----------

        void BuildBeams()
        {
            if (!beamMat) return;
            // Searchlights on the towers (off the top of the picture) and two from the sides.
            AddBeam(new Vector3(-7.9f, 16f, 13.2f), new Vector3(-2.5f, 0f, 1f), 4.5f, 3.4f, 0.21f, 0f, 1.1f);
            AddBeam(new Vector3(7.9f, 16f, 13.2f), new Vector3(2.5f, 0f, 1f), 4.5f, 3.4f, 0.17f, 2.1f, 1.1f);
            AddBeam(new Vector3(-12f, 12f, -4f), new Vector3(-1.5f, 0f, -7.6f), 3.8f, 1.6f, 0.26f, 4.2f, 0.9f);
            AddBeam(new Vector3(12f, 12f, -4f), new Vector3(1.5f, 0f, -7.6f), 3.8f, 1.6f, 0.23f, 1.3f, 0.9f);
        }

        void AddBeam(Vector3 source, Vector3 center, float rx, float rz, float speed, float phase, float width)
        {
            var b = new Beam
            {
                source = c + source, center = c + center, radiusX = rx, radiusZ = rz, speed = speed, phase = phase, width = width,
                mat = new Material(beamMat), mesh = new Mesh { name = "Live Beam" },
            };
            b.mesh.MarkDynamic();
            var go = new GameObject("Beam", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            go.GetComponent<MeshFilter>().sharedMesh = b.mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = b.mat;
            Quiet(r);
            if (poolMat)
            {
                b.poolMat = new Material(poolMat);
                var pool = FlatQuad("Beam Pool", new Rect(-0.5f, -0.5f, 1f, 1f), 0f, b.poolMat, false);
                b.pool = pool.transform;
                b.pool.localScale = new Vector3(width * 2.6f, 1f, width * 2.2f);
            }
            beams.Add(b);
        }

        // ---------- Every frame: the moods and the moving lights ----------

        void Update()
        {
            float now = Time.time;
            var round = LiveRound.Instance;
            var phase = round ? round.Phase : LivePhase.Inscriptions;
            if (phase != shownPhase)
            {
                shownPhase = phase;
                if (phase == LivePhase.Coupez || phase == LivePhase.Patron) flashUntil = now + 0.9f;
            }

            // The mood of each moment.
            Color led, beam, rimL, rimR, acc;
            float beamAlpha, sweep, accPower;
            switch (phase)
            {
                case LivePhase.Show:
                    led = Cyan; beam = CoolWhite; rimL = Cyan; rimR = Gold; acc = Cyan;
                    beamAlpha = 0.34f; sweep = 0.55f; accPower = 0f;
                    break;
                case LivePhase.Patron:
                    led = Red; beam = new Color(1f, 0.55f, 0.45f); rimL = Red; rimR = Gold; acc = Red;
                    // A slow, shallow breath (owner's rule: nothing blinks; it pulsed from 10 % to 100 % about once a second).
                    beamAlpha = 0.4f; sweep = 0.9f; accPower = 0.6f + 0.1f * Mathf.Sin(now * 1.6f);
                    break;
                case LivePhase.Coupez:
                    led = Gold; beam = Gold; rimL = Gold; rimR = Gold; acc = Gold;
                    beamAlpha = 0.55f; sweep = 1.5f; accPower = 0.4f;
                    break;
                default:
                    led = Gold; beam = WarmWhite; rimL = Cyan; rimR = Gold; acc = Gold;
                    beamAlpha = 0.5f; sweep = 0.35f; accPower = 0.15f;
                    break;
            }
            float k = 1f - Mathf.Exp(-Time.deltaTime * 2.5f);
            moodLed = Color.Lerp(moodLed, led, k);
            moodBeam = Color.Lerp(moodBeam, beam, k);
            moodRimL = Color.Lerp(moodRimL, rimL, k);
            moodRimR = Color.Lerp(moodRimR, rimR, k);
            moodAccent = Color.Lerp(moodAccent, acc, k);
            moodBeamAlpha = Mathf.Lerp(moodBeamAlpha, beamAlpha, k);
            moodSweep = Mathf.Lerp(moodSweep, sweep, k);
            moodAccentPower = Mathf.Lerp(moodAccentPower, accPower, k);
            float flash = Mathf.Clamp01((flashUntil - now) / 0.9f);

            // LED strips: a chase that runs along the lips, brighter on a flash.
            foreach (var s in strips)
            {
                s.phase += Time.deltaTime * s.speed * (0.6f + moodSweep);
                s.mat.SetTextureOffset(BaseMapId, new Vector2(s.phase, 0f));
                var col = s.front ? moodLed : Color.Lerp(moodLed, Cyan, 0.5f);
                s.mat.SetColor(BaseColorId, col * (2.2f + 2.5f * flash));
            }

            if (key) key.intensity = KeyPower * (1f + 0.25f * flash);
            if (rimLeft) rimLeft.color = moodRimL;
            if (rimRight) rimRight.color = moodRimR;
            if (accent)
            {
                accent.color = moodAccent;
                accent.intensity = AccentPower * (Mathf.Max(0f, moodAccentPower) + 1.4f * flash);
            }

            // Tally lights: on, with a short blink every few seconds.
            float tally = Mathf.Repeat(now, 3.7f) < 0.18f ? 0.15f : 1f;
            foreach (var m in tallies) m.SetColor(BaseColorId, Red * 1.6f * tally);

            UpdateBeams(now, flash);
            if (wall != null) wall.Tick(round, now);
        }

        void UpdateBeams(float now, float flash)
        {
            if (!cam) cam = CameraFollow.Instance ? CameraFollow.Instance.GetComponent<Camera>() : Camera.main;
            if (!cam) return;
            Vector3 eye = cam.transform.position;
            foreach (var b in beams)
            {
                float t = now * b.speed * (0.5f + moodSweep) + b.phase;
                b.target = b.center + new Vector3(Mathf.Sin(t) * b.radiusX, 0f, Mathf.Sin(t * 0.71f + 1.3f) * b.radiusZ);
                // A trapezoid from the lamp to the floor, turned around its axis to face the camera.
                Vector3 axis = b.target - b.source;
                Vector3 side = Vector3.Cross(axis, eye - (b.source + b.target) * 0.5f).normalized;
                Vector3 s0 = side * 0.12f, s1 = side * b.width;
                b.mesh.vertices = new[] { b.source - s0, b.source + s0, b.target - s1, b.target + s1 };
                b.mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
                b.mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
                b.mesh.RecalculateBounds();
                var col = moodBeam * 1.1f;
                col.a = moodBeamAlpha * 0.5f * (1f + flash);
                b.mat.SetColor(BaseColorId, col);
                if (b.pool)
                {
                    b.pool.position = new Vector3(b.target.x, c.y + 0.02f, b.target.z);
                    var pc = moodBeam * 0.9f;
                    pc.a = 0.16f + 0.2f * flash;
                    b.poolMat.SetColor(BaseColorId, pc);
                }
            }
        }

        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        // ---------- Builders ----------

        /// <summary>One Blender set piece (LiveSet.fbx) with the palette material, no collider. Null when the art is missing.</summary>
        GameObject Piece(string name, Vector3 pos, float yaw)
        {
            if (!art || !palette) return null;
            var mesh = art.Piece(name, out var import);
            if (!mesh) return null;
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(c + pos, Quaternion.Euler(0f, yaw, 0f) * import);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = palette;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        void AddStrip(string name, Vector3 pos, Vector3 size, float tiles, float speed, bool front)
        {
            if (!ledMat) return;
            var mat = new Material(ledMat);
            mat.SetTextureScale(BaseMapId, new Vector2(tiles, 1f));
            var go = Box(name, pos, size, mat);
            Quiet(go.GetComponent<MeshRenderer>());
            strips.Add(new Strip { mat = mat, speed = speed * 0.25f, front = front });
        }

        GameObject Box(string name, Vector3 pos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(root, false);
            go.transform.position = c + pos;
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>A flat rectangle on the ground (x, z in meters from the center), UV 0..1 over it.</summary>
        GameObject FlatQuad(string name, Rect area, float y, Material mat, bool lit = true)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            go.transform.position = c + new Vector3(0f, y, 0f);
            var mesh = new Mesh { name = name };
            mesh.vertices = new[]
            {
                new Vector3(area.xMin, 0f, area.yMin), new Vector3(area.xMax, 0f, area.yMin),
                new Vector3(area.xMin, 0f, area.yMax), new Vector3(area.xMax, 0f, area.yMax),
            };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.tangents = new[] { new Vector4(1f, 0f, 0f, 1f), new Vector4(1f, 0f, 0f, 1f), new Vector4(1f, 0f, 0f, 1f), new Vector4(1f, 0f, 0f, 1f) };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            mesh.RecalculateBounds();
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            if (lit)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = true;
            }
            else Quiet(r);
            return go;
        }

        /// <summary>A soft light sprite facing the camera (lamp lenses, tally lights). Returns its material.</summary>
        Material Flare(Vector3 pos, float size, Color color, float alpha)
        {
            if (!flareMat) return null;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Flare";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(root, false);
            go.transform.position = c + pos;
            // Faces the live camera (its fixed angle, not wherever the menu camera is while the set is built).
            var follow = CameraFollow.Instance;
            Vector3 forward = follow ? -follow.offset.normalized : new Vector3(0f, -0.87f, 0.49f);
            go.transform.rotation = Quaternion.LookRotation(forward, Vector3.Cross(forward, Vector3.right));
            go.transform.localScale = Vector3.one * size;
            var mat = new Material(flareMat);
            color.a = alpha;
            mat.SetColor(BaseColorId, color);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            Quiet(r);
            return mat;
        }

        static void Quiet(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>The ground's own material (URP Lit, already in every build), or a fresh URP Lit.</summary>
        static Material GroundMaterial()
        {
            foreach (var r in FindObjectsByType<MeshRenderer>())
                if (r.sharedMaterial && r.sharedMaterial.name.StartsWith("M_GroundOstrov")) return r.sharedMaterial;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            return shader ? new Material(shader) : null;
        }

        static Material LitMaterial(Material source, Texture2D tex, string name, float smoothness, Color? color = null)
        {
            if (!source) return null;
            var m = new Material(source) { name = name };
            m.SetTexture(BaseMapId, tex ? tex : Texture2D.whiteTexture);
            m.SetTextureScale(BaseMapId, Vector2.one);
            m.SetTextureOffset(BaseMapId, Vector2.zero);
            m.SetColor(BaseColorId, color ?? Color.white);
            m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        // ---------- The painted floor logo ----------

        void FloorLogo(Vector3 pos)
        {
            var canvasRoot = WorldCanvas("Floor Logo", c + pos, Quaternion.Euler(90f, 0f, 0f), new Vector2(760f, 230f));
            // Painted, not lit: it sits under TikTok's comments, it must not fight them for the eye.
            var logo = UIKit.Label(canvasRoot, "SURVIS", 170, new Color(0.9f, 0.68f, 0.2f, 0.42f), TextAnchor.MiddleCenter, FontStyle.Italic);
            logo.font = UIKit.Display;
            logo.fontSize = 176;
            logo.fontStyle = FontStyle.Italic;
            logo.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.Place(logo.rectTransform, UIKit.Top, new Vector2(0f, 0f), new Vector2(760f, 180f));
            Object.Destroy(logo.GetComponent<Shadow>());
            var by = UIKit.Label(canvasRoot, "UNE PRODUCTION  REGEN", 40, new Color(0.24f, 0.78f, 0.88f, 0.45f), TextAnchor.MiddleCenter, FontStyle.Bold);
            by.font = UIKit.Heading;
            by.fontSize = 40;
            by.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.Place(by.rectTransform, UIKit.Bottom, new Vector2(0f, 0f), new Vector2(760f, 48f));
            Object.Destroy(by.GetComponent<Shadow>());
            // Two gold rules on each side of the line under the logo.
            for (int s = -1; s <= 1; s += 2)
            {
                var rule = UIKit.Rect("Rule", canvasRoot);
                UIKit.Place(rule, UIKit.Bottom, new Vector2(s * 300f, 22f), new Vector2(150f, 5f));
                UIKit.Image(rule, new Color(0.96f, 0.75f, 0.24f, 0.35f)).raycastTarget = false;
            }
        }

        /// <summary>A world-space canvas of <paramref name="size"/> centimeters (1 canvas unit = 1 cm).</summary>
        RectTransform WorldCanvas(string name, Vector3 pos, Quaternion rot, Vector2 size)
        {
            var go = new GameObject(name, typeof(Canvas));
            go.transform.SetParent(root, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = size;
            rt.position = pos;
            rt.rotation = rot;
            rt.localScale = Vector3.one * 0.01f;
            return rt;
        }

        // ---------- Procedural textures ----------

        /// <summary>
        /// The studio floor (20 x 12 m, 64 px per meter): dark blue-charcoal 2 m panels with bevelled seams, a faint
        /// center ring, a gold-and-black safety band along both lips. Alpha = smoothness (seams are matte).
        /// </summary>
        static Texture2D StageTexture()
        {
            const int ppm = 48;
            int w = Mathf.RoundToInt(StageHalfWidth * 2f * ppm), h = Mathf.RoundToInt((StageFar - StageNear) * ppm);
            var px = new Color32[w * h];
            var rnd = new System.Random(17);
            const int tiles = 20;
            var tileShade = new float[tiles * tiles];
            for (int i = 0; i < tileShade.Length; i++) tileShade[i] = (float)(rnd.NextDouble() * 2.0 - 1.0);
            var baseCol = new Color(0.085f, 0.095f, 0.115f);
            for (int y = 0; y < h; y++)
            {
                float wz = StageNear + (y + 0.5f) / ppm;
                for (int x = 0; x < w; x++)
                {
                    float wx = -StageHalfWidth + (x + 0.5f) / ppm;
                    // 2 m panels, the seams on even meters.
                    float fx = Mathf.Repeat(wx, 2f), fz = Mathf.Repeat(wz - StageNear, 2f);
                    int tx = Mathf.FloorToInt((wx + StageHalfWidth) / 2f), tz = Mathf.FloorToInt((wz - StageNear) / 2f);
                    float shade = 1f + 0.05f * tileShade[(tz * tiles + tx) % tileShade.Length];
                    var col = baseCol * shade;
                    float smooth = 0.62f;
                    float seam = Mathf.Min(Mathf.Min(fx, 2f - fx), Mathf.Min(fz, 2f - fz));
                    if (seam < 0.035f)
                    {
                        col *= 0.45f;
                        smooth = 0.15f;
                    }
                    else if (seam < 0.06f) col *= 1.18f; // the bevel catches the light
                    // A faint ring around the center (radius 3.2 m) and a small cross.
                    float r = Mathf.Sqrt(wx * wx + wz * wz);
                    float ring = Mathf.Abs(r - 3.3f);
                    if (ring < 0.04f) col += new Color(0.05f, 0.05f, 0.055f);
                    float ring2 = Mathf.Abs(r - 3.55f);
                    if (ring2 < 0.015f) col += new Color(0.03f, 0.03f, 0.035f);
                    // Safety bands along both lips: gold and black chevrons (the back one dimmer: it sits under the HUD).
                    float lip = Mathf.Min(wz - StageNear, StageFar - wz);
                    if (lip < 0.4f)
                    {
                        bool stripe = Mathf.Repeat(wx + wz, 0.6f) < 0.3f;
                        bool back = wz > 0f;
                        col = stripe ? (back ? new Color(0.17f, 0.14f, 0.06f) : new Color(0.36f, 0.28f, 0.08f)) : new Color(0.05f, 0.05f, 0.055f);
                        smooth = 0.3f;
                        if (lip < 0.06f) col *= 0.5f;
                    }
                    // The panels fade toward the sides (out of the key light anyway).
                    float side = Mathf.InverseLerp(7f, 10f, Mathf.Abs(wx));
                    col *= 1f - 0.45f * side;
                    px[y * w + x] = new Color(col.r, col.g, col.b, smooth);
                }
            }
            return Bake(px, w, h, "Live Stage Floor");
        }

        /// <summary>The pit (28 x 6 m): black rubber mat with gaffer tape marks and a cable channel.</summary>
        static Texture2D PitTexture()
        {
            const int ppm = 32;
            float depth = StageNear - 0.3f - PitNear;
            int w = 28 * ppm, h = Mathf.RoundToInt(depth * ppm);
            var px = new Color32[w * h];
            var rnd = new System.Random(5);
            var noise = new float[64];
            for (int i = 0; i < noise.Length; i++) noise[i] = (float)rnd.NextDouble();
            for (int y = 0; y < h; y++)
            {
                float wz = PitNear + (y + 0.5f) / ppm;
                for (int x = 0; x < w; x++)
                {
                    float wx = -14f + (x + 0.5f) / ppm;
                    float n = noise[(x * 7 + y * 13) & 63] * 0.012f;
                    var col = new Color(0.045f + n, 0.05f + n, 0.058f + n);
                    float smooth = 0.25f;
                    // A rubber cable channel running across.
                    if (Mathf.Abs(wz + 9.8f) < 0.16f)
                    {
                        col = new Color(0.03f, 0.032f, 0.035f);
                        if (Mathf.Abs(wz + 9.8f) < 0.03f) col = new Color(0.28f, 0.22f, 0.07f);
                    }
                    // Gaffer tape: camera marks (white T) and a cyan line for the floor manager.
                    if (Mark(wx, wz, -2.1f, -7.9f) || Mark(wx, wz, 3.3f, -8.8f) || Mark(wx, wz, 0.8f, -6.2f))
                    {
                        col = new Color(0.5f, 0.5f, 0.48f);
                        smooth = 0.1f;
                    }
                    if (Mathf.Abs(wz + 6.25f) < 0.03f && Mathf.Abs(wx) < 6.5f && Mathf.Repeat(wx, 0.8f) < 0.55f) col = new Color(0.1f, 0.4f, 0.46f);
                    px[y * w + x] = new Color(col.r, col.g, col.b, smooth);
                }
            }
            return Bake(px, w, h, "Live Pit Floor");
        }

        /// <summary>A "T" of white tape at (mx, mz), 0.5 m wide.</summary>
        static bool Mark(float x, float z, float mx, float mz)
        {
            float dx = x - mx, dz = z - mz;
            bool bar = Mathf.Abs(dz) < 0.035f && Mathf.Abs(dx) < 0.25f;
            bool stem = Mathf.Abs(dx) < 0.035f && dz < 0f && dz > -0.3f;
            return bar || stem;
        }

        static Texture2D Bake(Color32[] px, int w, int h, string name)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>LED chase: bright dashes with dim gaps (scrolled along the strip).</summary>
        static Texture2D DashTexture()
        {
            const int w = 32;
            var tex = new Texture2D(w, 2, TextureFormat.RGBA32, false) { name = "Live LED Dash", wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[w * 2];
            for (int x = 0; x < w; x++)
            {
                float t = x / (float)w;
                float a = 0.35f + 0.65f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI)), 3f);
                byte v = (byte)(a * 255f);
                px[x] = px[w + x] = new Color32(v, v, v, 255);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>A light shaft: soft across, bright near the lamp, fading toward the floor.</summary>
        static Texture2D BeamTexture()
        {
            const int w = 64, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Live Beam", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h;
                float across = Mathf.Exp(-u * u * 3.2f);
                float along = Mathf.Lerp(1f, 0.35f, v) * Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, v * 12f));
                float a = across * along;
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D DiscTexture()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = "Live Light Pool", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        // ---------- The LED wall's picture ----------

        /// <summary>
        /// What the LED wall shows: the show's logo, a blinking "EN DIRECT", and a line that follows the round
        /// (inscriptions, the score, the Patron's arrival, COUPEZ). A world-space canvas in front of the panel.
        /// </summary>
        class ScreenContent
        {
            Text line, live;
            Image dot, scan;
            RectTransform logoRoot;
            int shownKey = int.MinValue;
            /// <summary>
            /// The line stays inside the panel, clear of the truss poles at its edges (owner, 28/11: "MA|NCHE", "AR|ME"
            /// were crossed by them): this far from each side, shrunk to fit (70 down to <see cref="LineMin"/>), else the
            /// short version of the line.
            /// </summary>
            const float LinePad = 45f;
            const int LineMax = 70, LineMin = 46;
            float lineRoom;

            public static ScreenContent Build(Transform parent, Vector3 pos, Vector2 meters)
            {
                var s = new ScreenContent();
                var go = new GameObject("LED Wall Picture", typeof(Canvas));
                go.transform.SetParent(parent, false);
                go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                var rt = (RectTransform)go.transform;
                rt.sizeDelta = meters * 100f;
                rt.position = pos;
                rt.rotation = Quaternion.identity;
                rt.localScale = Vector3.one * 0.01f;
                float w = meters.x * 100f, h = meters.y * 100f;

                var bg = UIKit.Rect("Bg", rt);
                UIKit.Stretch(bg);
                UIKit.Image(bg, new Color(0.03f, 0.04f, 0.07f, 1f)).raycastTarget = false;
                var glow = UIKit.Rect("Glow", rt);
                UIKit.Stretch(glow);
                UIKit.Image(glow, new Color(0.95f, 0.7f, 0.2f, 0.16f), UIKit.FadeUpSprite).raycastTarget = false;

                s.logoRoot = UIKit.Rect("Logo", rt);
                UIKit.Place(s.logoRoot, UIKit.Center, new Vector2(0f, 40f), new Vector2(w, 200f));
                var plate = UIKit.Rect("Plate", s.logoRoot);
                UIKit.Place(plate, UIKit.Center, Vector2.zero, new Vector2(560f, 170f));
                var plateImg = UIKit.Image(plate, new Color(0.98f, 0.77f, 0.26f, 1f), UIKit.SlantSprite);
                plateImg.type = Image.Type.Sliced;
                plateImg.pixelsPerUnitMultiplier = UIKit.SlantMultiplier(170f);
                var logo = UIKit.Label(plate, "SURVIS", 150, new Color(0.07f, 0.06f, 0.04f), TextAnchor.MiddleCenter, FontStyle.Italic);
                logo.font = UIKit.Display;
                logo.fontSize = 150;
                logo.fontStyle = FontStyle.Italic;
                logo.horizontalOverflow = HorizontalWrapMode.Overflow;
                UIKit.Stretch(logo.rectTransform);
                logo.GetComponent<Shadow>().enabled = false;

                var liveRoot = UIKit.Rect("Live", rt);
                UIKit.Place(liveRoot, UIKit.Top, new Vector2(0f, -26f), new Vector2(360f, 64f));
                var dotRect = UIKit.Rect("Dot", liveRoot);
                UIKit.Place(dotRect, UIKit.Left, new Vector2(40f, 0f), new Vector2(34f, 34f));
                s.dot = UIKit.Image(dotRect, new Color(1f, 0.2f, 0.15f), UIKit.Circle);
                s.live = UIKit.Label(liveRoot, "EN DIRECT", 50, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                s.live.font = UIKit.Display;
                s.live.fontSize = 50;
                UIKit.Place(s.live.rectTransform, UIKit.Left, new Vector2(90f, 0f), new Vector2(280f, 64f));

                s.line = UIKit.Label(rt, "", 70, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                s.line.font = UIKit.Display;
                s.line.fontSize = 70;
                s.line.horizontalOverflow = HorizontalWrapMode.Overflow;
                UIKit.Place(s.line.rectTransform, UIKit.Bottom, new Vector2(0f, 34f), new Vector2(w, 90f));

                s.lineRoom = w - 2f * LinePad;

                // Scanlines over everything, rolling slowly (an LED wall, not a poster), clipped to the wall: the band
                // used to hang above and below the panel.
                var scanClip = UIKit.Rect("Scan Clip", rt);
                UIKit.Stretch(scanClip);
                scanClip.gameObject.AddComponent<RectMask2D>();
                var scanRect = UIKit.Rect("Scan", scanClip);
                UIKit.Stretch(scanRect);
                s.scan = UIKit.Image(scanRect, new Color(1f, 1f, 1f, 0.05f), UIKit.FadeUpSprite);
                s.scan.raycastTarget = false;
                return s;
            }

            public void Tick(LiveRound round, float now)
            {
                dot.color = new Color(1f, 0.2f, 0.15f, Mathf.Repeat(now, 1.2f) < 0.8f ? 1f : 0.25f);
                float pulse = 1f + 0.03f * Mathf.Sin(now * 2.2f);
                logoRoot.localScale = new Vector3(pulse, pulse, 1f);
                var sr = scan.rectTransform;
                sr.anchoredPosition = new Vector2(0f, Mathf.Repeat(now * 120f, 520f) - 260f);
                if (!round) return;
                int key = (int)round.Phase * 100000 + round.Round * 1000 + round.ChatWins * 31 + round.PatronWins * 7 + round.PatronLevel;
                if (key == shownKey) return;
                shownKey = key;
                switch (round.Phase)
                {
                    case LivePhase.Inscriptions:
                        string call = LiveRound.JoinByWeapon ? "ÉCRIS TON ARME" : "ÉCRIS POUR JOUER";
                        Fit($"MANCHE {round.Round}  ·  {call}", call);
                        line.color = new Color(0.98f, 0.8f, 0.3f);
                        break;
                    case LivePhase.Show:
                        Fit($"LE CHAT {round.ChatWins}  –  {round.PatronWins} LE PATRON", $"CHAT {round.ChatWins} – {round.PatronWins} PATRON");
                        line.color = Color.white;
                        break;
                    case LivePhase.Patron:
                        Fit($"LE PATRON  ·  NIVEAU {round.PatronLevel}", $"PATRON NIV. {round.PatronLevel}");
                        line.color = new Color(1f, 0.35f, 0.3f);
                        break;
                    default:
                        Fit("COUPEZ !", "COUPEZ !");
                        line.color = new Color(0.98f, 0.8f, 0.3f);
                        break;
                }
            }

            /// <summary>The line at the biggest size that fits the panel's room; too long even at the smallest: the short one.</summary>
            void Fit(string text, string shortText)
            {
                line.text = text;
                for (int size = LineMax; size >= LineMin; size -= 2)
                {
                    line.fontSize = size;
                    if (line.preferredWidth <= lineRoom) return;
                }
                line.text = shortText;
                for (int size = LineMax; size >= LineMin; size -= 2)
                {
                    line.fontSize = size;
                    if (line.preferredWidth <= lineRoom) return;
                }
            }
        }
    }
}
