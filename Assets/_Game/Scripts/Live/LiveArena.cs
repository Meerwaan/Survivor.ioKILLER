using UnityEngine;

namespace Survivor
{
    /// <summary>
    /// Where the live mode plays: a fixed camera on <see cref="Center"/>, and the band of ground the candidates keep to.
    /// The band leaves the top of the screen to the HUD and the bottom to TikTok's own overlay (comments, buttons).
    /// Also: the Patron's zone (<see cref="PatronBounds"/>), the "stage" the candidates' weapons may aim at
    /// (<see cref="OnStage"/>: only what the viewers can see), and the side entries the enemies walk in from.
    /// </summary>
    public static class LiveArena
    {
        public static Vector3 Center;

        /// <summary>Screen band (viewport height, 0 = bottom) the candidates stay in: under the HUD, above TikTok's comments.</summary>
        public const float BandBottom = 0.33f, BandTop = 0.67f;
        /// <summary>Side margin (viewport width) at the bottom of the band, where the tilted view is narrowest.</summary>
        public const float SideMargin = 0.1f;

        /// <summary>
        /// Viewport band the Patron's FEET keep to. His body is about 2.2 times a candidate's: feet at 0.58 put his head
        /// near 0.70, just under the HUD block (0.68-0.87); feet at 0.37 keep him clear of TikTok's comments (14.7).
        /// </summary>
        public const float PatronBottom = 0.37f, PatronTop = 0.58f, PatronSide = 0.17f;

        /// <summary>
        /// The stage (viewport): where the candidates' weapons may aim. The band and a little around it, the whole width:
        /// nobody shoots at what is behind the HUD, under the comments or off screen.
        /// </summary>
        public const float StageBottom = 0.27f, StageTop = 0.73f, StageSide = 0.015f;

        /// <summary>Viewport heights at which the enemies walk in from the left and right edges of the picture.</summary>
        public const float EntryBottom = 0.33f, EntryTop = 0.66f;

        static Rect cached, cachedPatron;
        static int cachedFrame = -1, patronFrame = -1, stageFrame = -1;
        static float stageZMin, stageZMax, stageLeftX, stageLeftK, stageRightX, stageRightK;
        static Camera camera;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Center = Vector3.zero;
            cachedFrame = patronFrame = stageFrame = bodyZoneFrame = -1;
            camera = null;
        }

        static Camera Cam
        {
            get
            {
                if (!camera) camera = CameraFollow.Instance ? CameraFollow.Instance.GetComponent<Camera>() : Camera.main;
                return camera;
            }
        }

        /// <summary>Ground rectangle (x, z) the candidates stay in.</summary>
        public static Rect Bounds
        {
            get
            {
                if (cachedFrame == Time.frameCount) return cached;
                cachedFrame = Time.frameCount;
                var cam = Cam;
                if (!cam)
                {
                    cached = new Rect(Center.x - 4f, Center.z - 4f, 8f, 8f);
                    return cached;
                }
                // The bottom of the band is the narrowest part of the tilted view: its width holds for the whole band.
                Vector3 bl = Ground(cam, SideMargin, BandBottom);
                Vector3 br = Ground(cam, 1f - SideMargin, BandBottom);
                Vector3 top = Ground(cam, 0.5f, BandTop);
                cached = Rect.MinMaxRect(bl.x, bl.z, br.x, top.z);
                if (cached.width < 2f || cached.height < 2f) cached = new Rect(Center.x - 4f, Center.z - 4f, 8f, 8f);
                return cached;
            }
        }

        /// <summary>Ground rectangle (x, z) the Patron's feet keep to (Enemy.SetLeash): always seen, never under the HUD.</summary>
        public static Rect PatronBounds
        {
            get
            {
                if (patronFrame == Time.frameCount) return cachedPatron;
                patronFrame = Time.frameCount;
                var cam = Cam;
                if (!cam)
                {
                    cachedPatron = new Rect(Center.x - 3f, Center.z - 2f, 6f, 4f);
                    return cachedPatron;
                }
                Vector3 bl = Ground(cam, PatronSide, PatronBottom);
                Vector3 br = Ground(cam, 1f - PatronSide, PatronBottom);
                Vector3 top = Ground(cam, 0.5f, PatronTop);
                cachedPatron = Rect.MinMaxRect(bl.x, bl.z, br.x, top.z);
                if (cachedPatron.width < 1f || cachedPatron.height < 1f) cachedPatron = new Rect(Center.x - 3f, Center.z - 2f, 6f, 4f);
                return cachedPatron;
            }
        }

        /// <summary>
        /// Viewport limits for the Patron's WHOLE BODY (owner, 28/11: his head reached the AUDIMAT row and the right edge
        /// cut his body): his top under the HUD (0.67 = y 634 of 1920, the HUD ends at 610), his front foot above
        /// <see cref="PatronBottom"/> (TikTok's comments, 14.7), 24 px from each side of the picture.
        /// </summary>
        public const float PatronBodyTop = 0.67f, PatronBodySide = 0.022f;

        static Rect cachedBodyZone;
        static int bodyZoneFrame = -1;
        static float bodyZoneRadius, bodyZoneHeight;

        /// <summary>
        /// Ground rectangle (x, z) the Patron's feet keep to so that his WHOLE body, as the camera sees it, stays inside
        /// the picture and under the HUD (Enemy.SetLeash). His body is a column <paramref name="radius"/> wide around his
        /// feet, <paramref name="height"/> tall (LiveRound measures both on his model): the head and the pack near the
        /// middle, the shoulder plates and the arms out to the radius. The tilted camera sees his top higher than his feet
        /// and his shoulders wider than his feet: the margins come from projecting those points, not from fixed shares.
        /// Too big for the band (never with the live's sizes): the middle line.
        /// </summary>
        public static Rect PatronZone(float radius, float height)
        {
            var cam = Cam;
            if (!cam || radius <= 0.05f || height <= 0.1f) return PatronBounds;
            if (bodyZoneFrame == Time.frameCount && Mathf.Approximately(radius, bodyZoneRadius) && Mathf.Approximately(height, bodyZoneHeight))
                return cachedBodyZone;
            bodyZoneFrame = Time.frameCount;
            bodyZoneRadius = radius;
            bodyZoneHeight = height;

            // Searched over the ground the picture shows (everything there is in front of the camera).
            float cx = Center.x, lo = Ground(cam, 0.5f, 0.02f).z, hi = Ground(cam, 0.5f, 0.98f).z;
            if (hi - lo < 1f) return PatronBounds;
            // Further away (higher z) = higher on the picture: the top limit gives zMax, the bottom one zMin.
            float zMax = Search(lo, hi, z => BodyTop(cam, cx, z, radius, height) <= PatronBodyTop);
            float zMin = Search(hi, lo, z => cam.WorldToViewportPoint(new Vector3(cx, 0f, z - radius * LungeReach)).y >= PatronBottom);
            if (zMin > zMax) zMin = zMax = (zMin + zMax) * 0.5f;

            // The sides: the shoulders, near the camera, are seen widest; checked at both ends of the zone.
            float xMax = float.MaxValue, xMin = float.MinValue;
            for (int i = 0; i < 2; i++)
            {
                float z = i == 0 ? zMin : zMax;
                float reach = radius * ArmReach;
                xMax = Mathf.Min(xMax, Search(cx - 20f, cx + 20f, x => BodySide(cam, x + reach, z, radius, height) <= 1f - PatronBodySide));
                xMin = Mathf.Max(xMin, Search(cx + 20f, cx - 20f, x => BodySide(cam, x - reach, z, radius, height) >= PatronBodySide));
            }
            if (xMin > xMax) xMin = xMax = cx;
            cachedBodyZone = Rect.MinMaxRect(xMin, zMin, xMax, zMax);
            return cachedBodyZone;
        }

        /// <summary>
        /// His moves reach past his standing size (measured on his animated mesh, 28/11: the gauntlet's lunge 0.6 m past his
        /// arms, the gold pistol raised over his head, the deep lunge's front foot): x his radius to the sides and in front,
        /// x his height upward.
        /// </summary>
        const float ArmReach = 1.35f, LungeReach = 1f, RaisedArm = 1.12f;

        /// <summary>Highest point of his body on the picture (viewport y): the top of his head and pack (his raised arm), or his shoulders.</summary>
        static float BodyTop(Camera cam, float x, float z, float radius, float height)
        {
            float head = cam.WorldToViewportPoint(new Vector3(x, height * RaisedArm, z + radius * 0.45f)).y;
            float shoulders = cam.WorldToViewportPoint(new Vector3(x, height * 0.9f, z + radius)).y;
            return Mathf.Max(head, shoulders);
        }

        /// <summary>Viewport x of his side at <paramref name="sideX"/>: the nearest point to the camera at shoulder height, and his feet.</summary>
        static float BodySide(Camera cam, float sideX, float z, float radius, float height)
        {
            float shoulders = cam.WorldToViewportPoint(new Vector3(sideX, height * 0.85f, z - radius)).x;
            float feet = cam.WorldToViewportPoint(new Vector3(sideX, 0f, z - radius)).x;
            return sideX >= Center.x ? Mathf.Max(shoulders, feet) : Mathf.Min(shoulders, feet);
        }

        /// <summary>
        /// The value nearest <paramref name="to"/>, going from <paramref name="from"/> (where <paramref name="ok"/> holds),
        /// for which <paramref name="ok"/> still holds (it holds on one side of a single limit). Bisection.
        /// </summary>
        static float Search(float from, float to, System.Func<float, bool> ok)
        {
            if (!ok(from)) return from;
            if (ok(to)) return to;
            for (int i = 0; i < 24; i++)
            {
                float mid = (from + to) * 0.5f;
                if (ok(mid)) from = mid;
                else to = mid;
            }
            return from;
        }

        static Vector3 Ground(Camera cam, float vx, float vy)
        {
            var ray = cam.ViewportPointToRay(new Vector3(vx, vy, 0f));
            if (ray.direction.y > -0.01f) return Center;
            return ray.origin + ray.direction * (-ray.origin.y / ray.direction.y);
        }

        // ---------- The stage (what the weapons may aim at) ----------

        /// <summary>
        /// True when a ground point is inside the stage: the visible picture between <see cref="StageBottom"/> and
        /// <see cref="StageTop"/>. The tilted view makes it a trapezoid (wider at the top): its two side edges are lines.
        /// Weapons call it for every enemy they consider in the live mode, so it is a few compares (cached per frame).
        /// </summary>
        public static bool OnStage(Vector3 p)
        {
            if (stageFrame != Time.frameCount) CacheStage();
            if (p.z < stageZMin || p.z > stageZMax) return false;
            float dz = p.z - stageZMin;
            return p.x >= stageLeftX + stageLeftK * dz && p.x <= stageRightX + stageRightK * dz;
        }

        static void CacheStage()
        {
            stageFrame = Time.frameCount;
            var cam = Cam;
            if (!cam)
            {
                stageZMin = Center.z - 8f;
                stageZMax = Center.z + 8f;
                stageLeftX = Center.x - 6f;
                stageRightX = Center.x + 6f;
                stageLeftK = stageRightK = 0f;
                return;
            }
            Vector3 bl = Ground(cam, StageSide, StageBottom), tl = Ground(cam, StageSide, StageTop);
            Vector3 br = Ground(cam, 1f - StageSide, StageBottom), tr = Ground(cam, 1f - StageSide, StageTop);
            stageZMin = Mathf.Min(bl.z, br.z);
            stageZMax = Mathf.Max(tl.z, tr.z);
            float h = Mathf.Max(0.01f, stageZMax - stageZMin);
            stageLeftX = bl.x;
            stageLeftK = (tl.x - bl.x) / h;
            stageRightX = br.x;
            stageRightK = (tr.x - br.x) / h;
        }

        /// <summary>
        /// A point <paramref name="outset"/> meters past the left or right edge of the picture, at viewport height
        /// <paramref name="vy"/>: the enemies walk in from there and are seen crossing toward the candidates.
        /// </summary>
        public static Vector3 SideEntry(bool right, float vy, float outset)
        {
            var cam = Cam;
            if (!cam) return Center + new Vector3(right ? 8f : -8f, 0f, 0f);
            Vector3 g = Ground(cam, right ? 1f : 0f, Mathf.Clamp01(vy));
            g.x += right ? outset : -outset;
            g.y = 0f;
            return g;
        }

        /// <summary>A point on the left or right edge of the picture (inside by <paramref name="inset"/> m): horde warnings.</summary>
        public static Vector3 EdgePoint(bool right, float vy, float inset)
        {
            var cam = Cam;
            if (!cam) return Center + new Vector3(right ? 6f : -6f, 0f, 0f);
            Vector3 g = Ground(cam, right ? 1f : 0f, Mathf.Clamp01(vy));
            g.x += right ? -inset : inset;
            g.y = 0f;
            return g;
        }

        // ---------- Spots ----------

        /// <summary>
        /// Spot number <paramref name="index"/> of <paramref name="count"/>: an even, staggered grid over the whole band
        /// (rows and columns picked so the gaps are as wide as possible), with a small fixed jitter so it never looks
        /// like a parade. The candidates spread over the band instead of clumping in the middle.
        /// </summary>
        /// <summary>
        /// Share of the band, from its bottom, that the inscriptions menus leave in view: the INSCRITS and CADEAUX cards
        /// end at y ~1000 of 1920 and the band spans 634-1286, so a candidate standing in the band's middle was hidden
        /// behind a card (owner's rule: every viewer finds their own character). The inscriptions line everyone up there;
        /// the show spreads them over the whole band again.
        /// </summary>
        public const float LineupShare = 0.3f;

        public static Vector3 HomeSpot(int index, int count) => HomeSpot(index, count, 1f);

        /// <summary>Same grid, laid over the lower <paramref name="share"/> of the band only (<see cref="LineupShare"/>).</summary>
        public static Vector3 HomeSpot(int index, int count, float share)
        {
            var b = Bounds;
            count = Mathf.Max(1, count);
            index = Mathf.Clamp(index, 0, count - 1);
            share = Mathf.Clamp(share, 0.1f, 1f);
            float w = b.width * 0.88f, h = b.height * 0.84f * share;
            float bottom = b.yMin + b.height * 0.08f; // the full grid's own bottom margin

            // Rows that give the roomiest cells.
            int rows = 1;
            float best = -1f;
            for (int r = 1; r <= count; r++)
            {
                int perRow = Mathf.CeilToInt(count / (float)r);
                float cell = Mathf.Min(w / perRow, h / r);
                if (cell > best + 0.01f)
                {
                    best = cell;
                    rows = r;
                }
            }

            // Spread the candidates over the rows (the first rows take one more when it does not divide).
            int baseCount = count / rows, extra = count % rows;
            int row = 0, start = 0;
            for (; row < rows; row++)
            {
                int n = baseCount + (row < extra ? 1 : 0);
                if (index < start + n) break;
                start += n;
            }
            row = Mathf.Min(row, rows - 1);
            int inRow = baseCount + (row < extra ? 1 : 0);
            int col = index - start;

            // Same cell width on every row; a shorter row is centered; the rows are staggered by a quarter cell.
            float cellW = 1f / Mathf.CeilToInt(count / (float)rows);
            float u = 0.5f - inRow * cellW * 0.5f + (col + 0.5f) * cellW;
            if (rows > 1) u += ((row & 1) == 1 ? 0.25f : -0.25f) * cellW;
            u = Mathf.Clamp01(u);
            float v = (row + 0.5f) / rows;

            // A small fixed jitter per spot (golden-angle hash): rows that breathe.
            float a = index * 2.39996323f;
            float jx = Mathf.Cos(a) * 0.18f * w * cellW;
            float jz = Mathf.Sin(a) * 0.18f * h / rows;
            return new Vector3(b.center.x - w * 0.5f + u * w + jx, 0f, bottom + v * h + jz);
        }

        /// <summary>A random point inside the band.</summary>
        public static Vector3 RandomPoint(float inset = 0f)
        {
            var b = Bounds;
            return new Vector3(Random.Range(b.xMin + inset, b.xMax - inset), 0f, Random.Range(b.yMin + inset, b.yMax - inset));
        }

        /// <summary>A random point in the lower <paramref name="share"/> of the band (<see cref="LineupShare"/>).</summary>
        public static Vector3 RandomPoint(float inset, float share)
        {
            var b = Bounds;
            float zMin = b.yMin + inset, zMax = b.yMin + b.height * Mathf.Clamp01(share) - inset;
            if (zMax < zMin) zMin = zMax = b.yMin + b.height * Mathf.Clamp01(share) * 0.5f;
            return new Vector3(Random.Range(b.xMin + inset, b.xMax - inset), 0f, Random.Range(zMin, zMax));
        }

        public static Vector3 Clamp(Vector3 p, float inset = 0f)
        {
            var b = Bounds;
            p.x = Mathf.Clamp(p.x, b.xMin + inset, b.xMax - inset);
            p.z = Mathf.Clamp(p.z, b.yMin + inset, b.yMax - inset);
            p.y = 0f;
            return p;
        }

        /// <summary>
        /// Meters a point sits below the band, past <paramref name="margin"/> (0 = in it or above). Below the band is
        /// TikTok's comments and input bar (Docs/ModeLive.md 14.7): nothing that matters may stay there (the Patron).
        /// </summary>
        public static float BelowBand(Vector3 p, float margin = 0f) => Mathf.Max(0f, Bounds.yMin - margin - p.z);
    }

    /// <summary>
    /// Live mode only: a red disc on the ground under every enemy, so a viewer tells at a glance on a phone which
    /// figures are enemies (the candidates keep their viewer-colored rings: hollow, bright, never red). One quad per
    /// enemy, kept on the pooled body, all sharing ONE material (no property block: it batches, 150 bodies stay cheap).
    /// </summary>
    public static class LiveEnemyMarks
    {
        const string MarkName = "Live Mark";
        static Material material;
        static Mesh quadMesh;
        static Color materialColor;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            material = null;
            quadMesh = null;
        }

        /// <summary>Puts (or refreshes) the disc under a freshly spawned enemy. The Patron and the props get none.</summary>
        public static void Mark(Enemy e, Color color, float scale)
        {
            if (!e) return;
            var t = e.transform.Find(MarkName);
            if (e.IsBoss || e.IsProp)
            {
                if (t) t.gameObject.SetActive(false);
                return;
            }
            if (!t)
            {
                t = Build(e.transform);
                if (!t) return;
            }
            if (material && materialColor != color)
            {
                materialColor = color;
                material.SetColor(BaseColor, color);
            }
            float parent = Mathf.Max(0.01f, e.transform.lossyScale.x);
            float d = (e.Radius + 0.32f) * 2f * Mathf.Max(0.2f, scale) / parent;
            t.localScale = new Vector3(d, d, 1f);
            t.localPosition = new Vector3(0f, 0.035f / parent, 0f);
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
        }

        static Transform Build(Transform parent)
        {
            var fx = GameFX.Instance;
            if (!fx || !fx.fillMaterial) return null;
            if (!material)
            {
                material = new Material(fx.fillMaterial) { name = "Live Enemy Mark (runtime)" };
                materialColor = new Color(-1f, -1f, -1f, -1f); // set on first Mark
            }
            if (!quadMesh)
            {
                // The built-in quad, taken once from a throwaway primitive: the marks never carry a collider (a mesh
                // collider under the enemy's rigidbody, even for one frame, is a physics error).
                var temp = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quadMesh = temp.GetComponent<MeshFilter>().sharedMesh;
                Object.Destroy(temp);
            }
            var go = new GameObject(MarkName, typeof(MeshFilter), typeof(MeshRenderer));
            go.layer = parent.gameObject.layer;
            go.GetComponent<MeshFilter>().sharedMesh = quadMesh;
            var t = go.transform;
            t.SetParent(parent, false);
            t.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return t;
        }
    }

    /// <summary>Where the enemies go when no candidate is standing: the arena center. It never takes damage.</summary>
    public class LiveIdleTarget : IEnemyTarget
    {
        public Vector3 Position => LiveArena.Center;
        public Vector3 Velocity => Vector3.zero;
        public Vector3 Facing => Vector3.forward;
        public float Radius => 1.5f;
        public bool Alive => true;
        public bool TakeHit(float damage) => false;
    }
}
