using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Survivor
{
    /// <summary>
    /// The team spectacles (Docs/ModeLive.md 14.2): FRAPPE ORBITALE (a laser from the sky sweeping the arena),
    /// BOMBARDEMENT (three planes carpet-bombing the arena and dropping bills), LA STAR DU SOIR (LA BOMBE: one white
    /// flash, every enemy on screen dies, a rain of gold). They go through a queue, one at a time, 3 s apart, only during
    /// the fight: a big thing on screen has to be read before the next one comes.
    /// Their damage is dealt as this GameObject (<see cref="Combat.As"/>), so their kills count for nobody on the kill
    /// board; they take at most a quarter of the Patron's health in a round and never his last point: the chat always
    /// finishes the job (gifts must never decide the result on their own).
    /// </summary>
    public partial class LiveGifts
    {
        const float SpectacleGap = 3f, SpectacleWatchdog = 15f;
        /// <summary>Most of the Patron's max health the spectacles may take in one round, all together.</summary>
        const float PatronShareCap = 0.25f;
        const int MaxQueued = 16;
        /// <summary>A spectacle on an empty arena is wasted: at the show start it waits for some enemies (or a few seconds).</summary>
        const float WarmUpSeconds = 6f;
        const int WarmUpEnemies = 12;

        const float LaserCharge = 0.55f, LaserSweep = 2.5f, LaserRadius = 1.9f, LaserPush = 3.4f, LaserPatronShare = 0.08f, LaserRage = 10f;
        const int BombLanes = 3;
        const float BombTelegraph = 0.9f, LaneStagger = 0.3f, PlaneSpeed = 15f, BombStep = 1.7f, BombRadius = 1.7f, BombPush = 2.8f, BombPatronShare = 0.15f;
        const float StarCharge = 0.7f, StarWave = 0.5f, StarRain = 3f, StarPatronShare = 0.25f, StarRage = 20f;

        class Spectacle
        {
            public int tier;
            public LiveViewer viewer;
            public string name;
            public float queuedAt;
        }

        readonly List<Spectacle> queue = new();
        Spectacle current;
        float currentSince, nextSpectacleAt;
        float fightStartedAt = -999f;
        /// <summary>Share of the Patron's max health the spectacles took this round (capped at <see cref="PatronShareCap"/>).</summary>
        float patronShareUsed;

        /// <summary>The giver of the spectacle on screen now ("" = none) and its tier (-1 = none).</summary>
        public string CurrentSpectacle { get; private set; } = "";
        public int CurrentSpectacleTier { get; private set; } = -1;
        public bool SpectacleRunning => current != null;
        /// <summary>What the spectacles may still take from the Patron this round, 0-1 of the cap.</summary>
        public float PatronShareLeft01 => Mathf.Clamp01(1f - patronShareUsed / PatronShareCap);
        /// <summary>A team spectacle starts (giver, tier): the HUD can name the giver big.</summary>
        public event Action<LiveViewer, int> SpectacleStarted;

        // ---------- Queue ----------

        void Enqueue(int tier, LiveViewer viewer, string name)
        {
            if (queue.Count >= MaxQueued)
            {
                Debug.LogWarning($"[SURVIS] File des spectacles pleine : celui de {name} est sauté (ses boosts perso restent).");
                return;
            }
            queue.Add(new Spectacle { tier = tier, viewer = viewer, name = name, queuedAt = Time.time });
            RefreshQueueInfo();
        }

        void RefreshQueueInfo()
        {
            QueuedSpectacles = queue.Count;
            NextSpectacle = queue.Count > 0 ? queue[0].name : "";
        }

        void UpdateSpectacles()
        {
            // A spectacle that threw (its coroutine died) must not block the queue for the rest of the live.
            if (current != null && Time.time - currentSince > SpectacleWatchdog)
            {
                Debug.LogWarning("[SURVIS] Un spectacle ne s'est pas terminé : on passe au suivant.");
                StopAllCoroutines();
                HideVisuals();
                EndSpectacle(SpectacleGap);
            }
            if (current == null && queue.Count > 0 && ReadyForSpectacle()) StartNext();
        }

        bool ReadyForSpectacle()
        {
            var round = LiveRound.Instance;
            if (!round || !round.Fighting) return false;
            var gm = GameManager.Instance;
            if (!gm || gm.State != GameState.Playing) return false;
            if (Time.time < nextSpectacleAt) return false;
            if (round.PatronAlive || Time.time - fightStartedAt >= WarmUpSeconds) return true;
            return CountTargets() >= WarmUpEnemies;
        }

        void StartNext()
        {
            var s = queue[0];
            queue.RemoveAt(0);
            current = s;
            currentSince = Time.time;
            CurrentSpectacle = s.name;
            CurrentSpectacleTier = s.tier;
            RefreshQueueInfo();

            // It waited (queue, inscriptions): its giver is named again as it starts.
            if (Time.time - s.queuedAt > 1.5f)
            {
                var t = Tiers[s.tier];
                RaiseAlert(new GiftAlert { viewer = s.viewer, title = t.title, subtitle = $"offert par {s.name}", color = t.color, tier = s.tier, seconds = 2.5f, big = true });
            }
            try { SpectacleStarted?.Invoke(s.viewer, s.tier); }
            catch (Exception e) { Debug.LogException(e); }

            switch (s.tier)
            {
                case TierOrbital: StartCoroutine(OrbitalStrike(s)); break;
                case TierBomb: StartCoroutine(Bombardment(s)); break;
                default: StartCoroutine(StarBomb(s)); break;
            }
        }

        void EndSpectacle(float gap)
        {
            current = null;
            CurrentSpectacle = "";
            CurrentSpectacleTier = -1;
            nextSpectacleAt = Time.time + gap;
            RefreshQueueInfo();
        }

        /// <summary>The round ended under it. Not started yet (still charging): it goes back first in line for the next fight.</summary>
        void Abort(Spectacle s, bool fired)
        {
            if (!fired && s != null) queue.Insert(0, s);
            HideVisuals();
            EndSpectacle(1f);
        }

        void StopSpectacles()
        {
            StopAllCoroutines();
            HideVisuals();
            if (current != null) EndSpectacle(SpectacleGap);
        }

        static bool StillFighting()
        {
            var round = LiveRound.Instance;
            return round && round.Fighting;
        }

        // ---------- FRAPPE ORBITALE ----------

        /// <summary>
        /// A laser from the sky (a satellite "hacked" by the giver) sweeps across the arena in a snake, burning the horde
        /// along its path. In the Patron's fight it bends to cross him (8 % of his health). Every standing candidate: RAGE 10 s.
        /// </summary>
        IEnumerator OrbitalStrike(Spectacle s)
        {
            var fx = GameFX.Instance;
            var round = LiveRound.Instance;
            Color color = Tiers[TierOrbital].color;
            Rect r = ViewRect();
            Vector3 target = ClampToRect(PickTarget(r), r, 0.5f);
            Vector3 dir = new Vector3(Random.Range(-0.5f, 0.5f), 0f, 1f).normalized;
            if (Random.value < 0.5f) dir = -dir;
            if (!Clip(target, dir, r, out var a, out var b))
            {
                a = new Vector3(r.center.x, 0f, r.yMin);
                b = new Vector3(r.center.x, 0f, r.yMax);
                dir = Vector3.forward;
            }
            Vector3 side = new(dir.z, 0f, -dir.x);
            float amp = Mathf.Min(2.4f, r.width * 0.2f);
            Vector3 sky = SkyDirection();
            bool beam = EnsureBeam();

            // Charge: a thin beam and a target circle where it will land.
            if (fx) fx.Telegraph(a, LaserRadius, color * 1.4f, LaserCharge);
            SFX.Play(SfxId.Alert, 0.7f, 1.4f);
            SFX.Play(SfxId.Zap, 0.6f, 0.5f);
            ShowBeam(beam);
            for (float t = 0f; t < LaserCharge; t += Time.deltaTime)
            {
                if (!StillFighting())
                {
                    Abort(s, false);
                    yield break;
                }
                float k = t / LaserCharge;
                if (beam) SetBeam(a, sky, 0.1f + 0.3f * k, 0.35f + 0.4f * k, color);
                yield return null;
            }

            Shake(0.3f);
            SFX.Play(SfxId.Explosion, 0.8f, 0.6f);
            BuffAll(LiveBuff.Rage, GiftRage(LaserRage), true);

            Vector3 prev = a;
            bool patronHit = false;
            float nextFlash = 0f, nextRing = 0f, nextZap = 0f, nextShake = 0f, trail = 0f;
            for (float t = 0f; t < LaserSweep; t += Time.deltaTime)
            {
                if (!StillFighting()) break;
                float k = t / LaserSweep;
                Vector3 along = Vector3.Lerp(a, b, k);
                float w = Mathf.Sin(k * Mathf.PI * 3f) * amp;
                if (round && round.PatronAlive)
                {
                    // Homing near him: the snake bends so the beam goes through the Patron when it passes his level.
                    Vector3 pp = round.Patron.transform.position;
                    float near = 1f - Mathf.Clamp01(Mathf.Abs(Vector3.Dot(along - pp, dir)) / 4f);
                    w = Mathf.Lerp(w, Vector3.Dot(pp - a, side), near * near * (3f - 2f * near));
                }
                Vector3 p = ClampToRect(along + side * w, r, 0f);
                if (beam) SetBeam(p, sky, 1.35f * (1f + 0.12f * Mathf.Sin(t * 47f)), 1f, color);

                KillAlong(prev, p, LaserRadius, LaserPush);
                if (!patronHit && round && round.PatronAlive && Touches(round.Patron, prev, p, LaserRadius))
                {
                    patronHit = true;
                    Vector3 pp = round.Patron.transform.position;
                    DamagePatron(LaserPatronShare, p);
                    using (LiveClarity.Major()) // a gift's spectacle: drawn in full (never across a yield)
                    if (fx)
                    {
                        fx.Flash(pp + Vector3.up * 1.2f, 2.2f, color * 2f, 0.16f);
                        fx.Ring(pp, 3f, color * 1.5f, 0.4f);
                    }
                    Shake(0.25f);
                }

                using (LiveClarity.Major())
                if (fx)
                {
                    if (t >= nextFlash)
                    {
                        nextFlash = t + 0.05f;
                        fx.Flash(p + Vector3.up * 0.4f, 1.3f, color * 1.8f, 0.12f);
                        fx.Sparks(p + Vector3.up * 0.3f, new Color(2.4f, 1.9f, 2.2f), 6, 1.1f);
                    }
                    if (t >= nextRing)
                    {
                        nextRing = t + 0.3f;
                        fx.Ring(p, 2.2f, color * 1.4f, 0.3f);
                    }
                    trail += (p - prev).magnitude;
                    if (trail >= 0.5f)
                    {
                        trail = 0f;
                        fx.Scorch(p, 1.6f);
                        fx.Embers(p, 0.8f, 2, color * 1.5f);
                    }
                }
                if (t >= nextZap)
                {
                    nextZap = t + 0.14f;
                    SFX.Play(SfxId.Zap, 0.45f, 0.55f);
                }
                if (t >= nextShake)
                {
                    nextShake = t + 0.25f;
                    Shake(0.05f);
                }
                prev = p;
                yield return null;
            }

            for (float t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                float k = 1f - t / 0.25f;
                if (beam) SetBeam(prev, sky, 1.35f * k, k, color);
                yield return null;
            }
            HideVisuals();
            EndSpectacle(SpectacleGap);
        }

        // ---------- BOMBARDEMENT ----------

        /// <summary>
        /// Three lanes light up on the ground, then three planes (their shadows) fly up the screen and carpet-bomb them,
        /// dropping bills (the Money Gun). One lane follows the Patron (15 % of his health). At the end, the whole chat is
        /// back on its feet and healed.
        /// </summary>
        IEnumerator Bombardment(Spectacle s)
        {
            var round = LiveRound.Instance;
            Color color = Tiers[TierBomb].color;
            Rect r = ViewRect();
            bool lanes = EnsureLanes();
            for (int i = 0; i < BombLanes; i++)
            {
                laneX[i] = Mathf.Lerp(r.xMin, r.xMax, (i + 0.5f) / BombLanes);
                nextBombZ[i] = r.yMin + 0.6f;
            }
            int patronLane = -1;
            if (round && round.PatronAlive)
            {
                float px = round.Patron.transform.position.x;
                patronLane = 0;
                for (int i = 1; i < BombLanes; i++)
                    if (Mathf.Abs(laneX[i] - px) < Mathf.Abs(laneX[patronLane] - px)) patronLane = i;
                laneX[patronLane] = Mathf.Clamp(px, r.xMin + 0.5f, r.xMax - 0.5f);
            }
            float z0 = r.yMin - 3f, z1 = r.yMax + 4f;
            float laneLength = r.height + 0.6f, laneMid = r.center.y;
            float total = BombTelegraph + LaneStagger * (BombLanes - 1) + (z1 - z0) / PlaneSpeed + 0.2f;

            SFX.Play(SfxId.Alert, 0.8f, 0.8f);
            bool fired = false, patronHit = false;
            float nextShake = 0f;
            for (float t = 0f; t < total; t += Time.deltaTime)
            {
                if (!StillFighting())
                {
                    Abort(s, fired);
                    yield break;
                }
                bool boomed = false;
                for (int i = 0; i < BombLanes; i++)
                {
                    float local = t - BombTelegraph - LaneStagger * i;
                    // The lane fills during the warning, then fades as its bombs land.
                    float alpha = local < 0f ? Mathf.Clamp01(t / BombTelegraph) * 0.45f : Mathf.Max(0f, 0.45f - local * 0.3f);
                    if (lanes) SetLane(i, laneX[i], laneMid, laneLength, color, alpha);
                    if (local < 0f)
                    {
                        if (lanes) SetPlane(i, laneX[i], 0f, false);
                        continue;
                    }
                    float planeZ = z0 + local * PlaneSpeed;
                    if (lanes) SetPlane(i, laneX[i], planeZ, planeZ < z1);
                    if (local - Time.deltaTime < 0f) SFX.Play(SfxId.Whoosh, 0.8f, 0.7f + 0.1f * i);

                    float landed = Mathf.Min(planeZ - 0.8f, r.yMax - 0.3f);
                    while (nextBombZ[i] <= landed)
                    {
                        fired = boomed = true;
                        Boom(new Vector3(laneX[i] + Random.Range(-0.35f, 0.35f), 0f, nextBombZ[i]), BombRadius, color);
                        EmitBillsAt(new Vector3(laneX[i], 4f, nextBombZ[i]), 2, GreenBills);
                        nextBombZ[i] += BombStep;
                    }
                    if (i == patronLane && !patronHit && round && round.PatronAlive && planeZ - 0.8f >= round.Patron.transform.position.z)
                    {
                        patronHit = fired = true;
                        BombPatron(round.Patron, color);
                    }
                }
                if (boomed && t >= nextShake)
                {
                    nextShake = t + 0.2f;
                    Shake(0.07f);
                }
                yield return null;
            }

            // He was off his lane (or off screen): a last bomb lands right on him.
            if (!patronHit && round && round.PatronAlive) BombPatron(round.Patron, color);

            ReviveAll(true);
            SFX.Play(SfxId.Heal, 0.9f);
            HideVisuals();
            EndSpectacle(SpectacleGap);
        }

        void BombPatron(Enemy patron, Color color)
        {
            Vector3 at = patron.transform.position;
            at.y = 0f;
            Boom(at, 2.4f, color);
            DamagePatron(BombPatronShare, at + Vector3.back);
            Shake(0.2f);
        }

        /// <summary>One bomb: a tight blast and a ring at the kill radius, no smoke (the crowd must stay visible).</summary>
        void Boom(Vector3 at, float radius, Color color)
        {
            var fx = GameFX.Instance;
            using (LiveClarity.Major())
            if (fx)
            {
                fx.Flash(at + Vector3.up * 0.6f, radius * 0.6f, color * 1.8f, 0.12f);
                fx.Ring(at, radius, color * 1.5f, 0.35f);
                fx.Sparks(at + Vector3.up * 0.4f, color * 2f, 10, 0.9f);
                fx.Embers(at, radius * 0.4f, 3, color * 1.5f);
                fx.Scorch(at, radius * 1.1f);
            }
            SFX.Play(SfxId.Explosion, 0.55f, Random.Range(0.85f, 1.1f));
            KillInCircle(at, radius, BombPush);
        }

        // ---------- LA STAR DU SOIR : LA BOMBE ----------

        /// <summary>
        /// The jackpot: a gold charge in the middle, ONE short white flash (0.3 s, never a strobe), a wave that kills every
        /// enemy but the Patron, the Patron -25 %, the whole chat back up and enraged, and gold bills raining for 3 s.
        /// </summary>
        IEnumerator StarBomb(Spectacle s)
        {
            var fx = GameFX.Instance;
            var round = LiveRound.Instance;
            Color gold = Tiers[TierStar].color;
            var band = LiveArena.Bounds;
            Vector3 center = new(band.center.x, 0f, band.center.y);

            SFX.Play(SfxId.Bell, 1f, 0.7f);
            SFX.Play(SfxId.Evolution, 0.9f, 0.8f);
            if (fx) fx.Telegraph(center, 3.2f, gold * 1.4f, StarCharge);
            float nextSpark = 0f;
            for (float t = 0f; t < StarCharge; t += Time.deltaTime)
            {
                if (!StillFighting())
                {
                    Abort(s, false);
                    yield break;
                }
                if (fx && t >= nextSpark)
                {
                    nextSpark = t + 0.1f;
                    using (LiveClarity.Major())
                        fx.Sparks(center + Vector3.up, gold * 2f, 8, 1.4f);
                }
                yield return null;
            }

            StartCoroutine(WhiteFlash());
            Shake(0.5f);
            SFX.Play(SfxId.Explosion, 1f, 0.6f);
            SFX.Play(SfxId.Success, 1f);
            using (LiveClarity.Major())
            if (fx)
            {
                fx.Flash(center + Vector3.up, 2.4f, gold * 1.6f, 0.16f);
                fx.Ring(center, 9f, gold * 1.4f, 0.8f);
                fx.Ring(center, 5.5f, Color.white * 1.3f, 0.5f);
            }
            if (round && round.PatronAlive)
            {
                Vector3 at = round.Patron.transform.position;
                DamagePatron(StarPatronShare, center);
                using (LiveClarity.Major())
                if (fx)
                {
                    fx.Flash(at + Vector3.up * 1.2f, 2.4f, gold * 2f, 0.16f);
                    fx.Ring(at, 3.5f, gold * 1.5f, 0.5f);
                }
            }
            ReviveAll(true);
            BuffAll(LiveBuff.Rage, GiftRage(StarRage), false);
            EmitBillsOnScreen(60);

            // The wave: from the middle outward, so the screen empties as a ring of gold (and the deaths spread over frames).
            float reach = FarthestEnemy(center) + 1f;
            for (float t = 0f; t < StarWave; t += Time.deltaTime)
            {
                float k = t / StarWave;
                KillWithin(center, reach * (1f - (1f - k) * (1f - k)));
                yield return null;
            }
            KillWithin(center, float.MaxValue);

            float pending = 0f;
            for (float t = 0f; t < StarRain; t += Time.deltaTime)
            {
                pending += 55f * Time.deltaTime;
                int n = (int)pending;
                if (n > 0)
                {
                    pending -= n;
                    EmitBillsOnScreen(n);
                }
                yield return null;
            }
            HideVisuals();
            EndSpectacle(SpectacleGap);
        }

        /// <summary>The one white flash of LA BOMBE: real time, so a hit-stop can never freeze the screen white.</summary>
        IEnumerator WhiteFlash()
        {
            if (!EnsureFlash()) yield break;
            const float seconds = 0.3f, peak = 0.75f;
            flashCanvas.SetActive(true);
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = 1f - t / seconds;
                flashImage.color = new Color(1f, 1f, 1f, peak * k * k);
                yield return null;
            }
            flashCanvas.SetActive(false);
        }

        // ---------- Damage ----------

        /// <summary>
        /// Takes a share of the Patron's max health, within what is left of the round's 25 % and never his last point.
        /// Returns the share actually taken.
        /// </summary>
        float DamagePatron(float share, Vector3 from)
        {
            var round = LiveRound.Instance;
            if (!round || !round.PatronAlive) return 0f;
            var p = round.Patron;
            float max = p.MaxHealth;
            if (max <= 0f) return 0f;
            float health = p.HealthFraction * max;
            float allowed = Mathf.Min(Mathf.Min(share, PatronShareCap - patronShareUsed) * max, health - 1f);
            if (allowed <= 0f) return 0f;
            // TakeDamage scales the hit (run modifiers, armor, and the live's hidden armor that sizes his fight: without
            // it the 25 % cap was really 25 % x that armor, anything from almost nothing to far too much): ask for what
            // lands as "allowed".
            float mult = RunModifiers.DamageTakenMult(p) * p.DamageTakenMult;
            if ((p.Affixes & EliteAffix.Blinde) != 0) mult *= 0.6f;
            if (mult < 0.01f) mult = 1f;
            Vector3 dir = p.transform.position - from;
            using (Combat.As(gameObject)) p.TakeDamage(allowed / mult, dir, 0f);
            patronShareUsed += allowed / max;
            return allowed / max;
        }

        /// <summary>Spectacle kills: big enough for any non-boss enemy, dealt as this object so nobody gets the kill.</summary>
        void Kill(Enemy e, Vector3 direction)
        {
            using (Combat.As(gameObject)) e.TakeDamage(e.MaxHealth * 4f + 500f, direction, 9f);
        }

        static bool Spared(Enemy e) => !e || e.IsProp || e.IsBoss || e.IsDead;

        /// <summary>Kills along the beam's segment this frame (no gaps at a low frame rate); the next ring out is shoved.</summary>
        void KillAlong(Vector3 a, Vector3 b, float radius, float push)
        {
            var list = Enemy.Active;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (i >= list.Count) continue;
                var e = list[i];
                if (Spared(e)) continue;
                Vector3 p = e.transform.position;
                Vector3 d = p - ClosestOnSegment(p, a, b);
                d.y = 0f;
                float sqr = d.sqrMagnitude, kill = radius + e.Radius, shove = push + e.Radius;
                if (sqr <= kill * kill) Kill(e, d);
                else if (sqr <= shove * shove) e.Push(d.normalized * 7f);
            }
        }

        void KillInCircle(Vector3 center, float radius, float push)
        {
            var list = Enemy.Active;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (i >= list.Count) continue;
                var e = list[i];
                if (Spared(e)) continue;
                Vector3 d = e.transform.position - center;
                d.y = 0f;
                float sqr = d.sqrMagnitude, kill = radius + e.Radius, shove = push + e.Radius;
                if (sqr <= kill * kill) Kill(e, d);
                else if (sqr <= shove * shove && sqr > 0.0001f) e.Push(d.normalized * 8f);
            }
        }

        void KillWithin(Vector3 center, float radius)
        {
            var list = Enemy.Active;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (i >= list.Count) continue;
                var e = list[i];
                if (Spared(e)) continue;
                Vector3 d = e.transform.position - center;
                d.y = 0f;
                if (radius < float.MaxValue && d.sqrMagnitude > radius * radius) continue;
                Kill(e, d);
            }
        }

        static float FarthestEnemy(Vector3 center)
        {
            float best = 0f;
            var list = Enemy.Active;
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (Spared(e)) continue;
                Vector3 d = e.transform.position - center;
                d.y = 0f;
                best = Mathf.Max(best, d.sqrMagnitude);
            }
            return Mathf.Sqrt(best);
        }

        static int CountTargets()
        {
            int n = 0;
            var list = Enemy.Active;
            for (int i = 0; i < list.Count; i++)
                if (!Spared(list[i])) n++;
            return n;
        }

        static bool Touches(Enemy e, Vector3 a, Vector3 b, float radius)
        {
            Vector3 p = e.transform.position;
            Vector3 d = p - ClosestOnSegment(p, a, b);
            d.y = 0f;
            float r = radius + e.Radius;
            return d.sqrMagnitude <= r * r;
        }

        static Vector3 ClosestOnSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            ab.y = 0f;
            float len = ab.sqrMagnitude;
            if (len < 1e-6f) return a;
            Vector3 ap = p - a;
            ap.y = 0f;
            return a + ab * Mathf.Clamp01(Vector3.Dot(ap, ab) / len);
        }

        // ---------- Where things happen ----------

        /// <summary>The visible ground, off the hidden bottom corners and the very edges.</summary>
        static Rect ViewRect()
        {
            Rect r = default;
            var cf = CameraFollow.Instance;
            if (cf) r = cf.GroundRect;
            if (r.width < 4f || r.height < 4f)
            {
                var b = LiveArena.Bounds;
                r = Rect.MinMaxRect(b.xMin - 2f, b.yMin - 4f, b.xMax + 2f, b.yMax + 4f);
            }
            return Rect.MinMaxRect(r.xMin + 0.6f, r.yMin + 1.2f, r.xMax - 0.6f, r.yMax - 0.8f);
        }

        /// <summary>The laser aims at the Patron when he is on screen, else at the middle of the enemies on screen.</summary>
        static Vector3 PickTarget(Rect r)
        {
            var round = LiveRound.Instance;
            if (round && round.PatronAlive)
            {
                Vector3 pp = round.Patron.transform.position;
                if (r.Contains(new Vector2(pp.x, pp.z))) return pp;
            }
            Vector3 sum = Vector3.zero;
            int n = 0;
            var list = Enemy.Active;
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (Spared(e)) continue;
                Vector3 p = e.transform.position;
                if (!r.Contains(new Vector2(p.x, p.z))) continue;
                sum += p;
                n++;
            }
            return n > 0 ? sum / n : new Vector3(r.center.x, 0f, r.center.y);
        }

        static Vector3 ClampToRect(Vector3 p, Rect r, float inset)
        {
            p.x = Mathf.Clamp(p.x, r.xMin + inset, r.xMax - inset);
            p.z = Mathf.Clamp(p.z, r.yMin + inset, r.yMax - inset);
            p.y = 0f;
            return p;
        }

        /// <summary>The line through <paramref name="p"/> along <paramref name="dir"/>, cut to the rectangle.</summary>
        static bool Clip(Vector3 p, Vector3 dir, Rect r, out Vector3 a, out Vector3 b)
        {
            float lo = -1e5f, hi = 1e5f;
            if (Mathf.Abs(dir.x) > 1e-4f)
            {
                float s1 = (r.xMin - p.x) / dir.x, s2 = (r.xMax - p.x) / dir.x;
                lo = Mathf.Max(lo, Mathf.Min(s1, s2));
                hi = Mathf.Min(hi, Mathf.Max(s1, s2));
            }
            if (Mathf.Abs(dir.z) > 1e-4f)
            {
                float s1 = (r.yMin - p.z) / dir.z, s2 = (r.yMax - p.z) / dir.z;
                lo = Mathf.Max(lo, Mathf.Min(s1, s2));
                hi = Mathf.Min(hi, Mathf.Max(s1, s2));
            }
            a = p + dir * lo;
            b = p + dir * hi;
            a.y = b.y = 0f;
            return hi - lo > 2f && hi < 1e4f && lo > -1e4f;
        }

        static void Shake(float amount)
        {
            if (CameraFollow.Instance) CameraFollow.Instance.Shake(amount);
        }

        // ---------- Visuals (built once, on first use) ----------

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly Color ShadowColor = new(0.01f, 0.01f, 0.02f, 0.42f);

        static readonly Color32[] GoldBills =
        {
            new(255, 214, 82, 255), new(255, 236, 150, 255), new(240, 186, 56, 255),
            new(255, 120, 190, 255), new(130, 220, 255, 255), new(255, 255, 255, 255),
        };
        static readonly Color32[] GreenBills = { new(120, 210, 110, 255), new(88, 178, 92, 255), new(170, 232, 150, 255) };

        readonly float[] laneX = new float[BombLanes];
        readonly float[] nextBombZ = new float[BombLanes];

        Camera cam;
        LineRenderer beamHalo, beamGlow, beamCore;
        Renderer[] laneQuads, planeBodies, planeWings;
        Material glowMat, shadowMat;
        MaterialPropertyBlock block;
        ParticleSystem bills;
        GameObject flashCanvas;
        Image flashImage;

        Camera Cam()
        {
            if (cam) return cam;
            var cf = CameraFollow.Instance;
            if (cf) cam = cf.GetComponent<Camera>();
            if (!cam) cam = Camera.main;
            return cam;
        }

        /// <summary>
        /// Mostly the camera's up, a bit of the world's: the beam reads as "from the sky", runs straight up the screen
        /// and never passes behind the tilted camera.
        /// </summary>
        Vector3 SkyDirection()
        {
            var c = Cam();
            Vector3 up = c ? c.transform.up : Vector3.up;
            return (up * 0.7f + Vector3.up * 0.3f).normalized;
        }

        bool EnsureBeam()
        {
            if (beamCore) return true;
            var fx = GameFX.Instance;
            var mat = fx ? (fx.lineMaterial ? fx.lineMaterial : fx.glowMaterial) : null;
            if (!mat) return false;
            beamHalo = NewLine("Laser Halo", mat);
            beamGlow = NewLine("Laser Glow", mat);
            beamCore = NewLine("Laser Core", mat);
            return true;
        }

        LineRenderer NewLine(string name, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = mat;
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.numCapVertices = 4;
            line.textureMode = LineTextureMode.Stretch;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.lightProbeUsage = LightProbeUsage.Off;
            line.reflectionProbeUsage = ReflectionProbeUsage.Off;
            go.SetActive(false);
            return line;
        }

        void ShowBeam(bool on)
        {
            if (!beamCore) return;
            beamHalo.gameObject.SetActive(on);
            beamGlow.gameObject.SetActive(on);
            beamCore.gameObject.SetActive(on);
        }

        /// <summary>A wide soft halo, the colored glow and a white-hot core, from the ground up out of the screen.</summary>
        void SetBeam(Vector3 ground, Vector3 sky, float width, float alpha, Color color)
        {
            Vector3 bottom = new(ground.x, 0.05f, ground.z);
            Vector3 top = bottom + sky * 26f;
            Color c = Ldr(color);
            SetLine(beamHalo, bottom, top, width * 2.6f, c, alpha * 0.22f, 0.1f);
            SetLine(beamGlow, bottom, top, width, c, alpha * 0.85f, 0.4f);
            SetLine(beamCore, bottom, top, width * 0.28f, Color.Lerp(Color.white, c, 0.15f), alpha, 0.6f);
        }

        static void SetLine(LineRenderer line, Vector3 a, Vector3 b, float width, Color color, float alpha, float topFactor)
        {
            line.SetPosition(0, a);
            line.SetPosition(1, b);
            line.widthMultiplier = Mathf.Max(0.01f, width);
            color.a = Mathf.Clamp01(alpha);
            line.startColor = color;
            color.a *= topFactor;
            line.endColor = color;
        }

        bool EnsureLanes()
        {
            if (laneQuads != null) return true;
            glowMat ??= RuntimeMaterial(true);
            shadowMat ??= RuntimeMaterial(false);
            if (!glowMat || !shadowMat) return false;
            block ??= new MaterialPropertyBlock();
            laneQuads = new Renderer[BombLanes];
            planeBodies = new Renderer[BombLanes];
            planeWings = new Renderer[BombLanes];
            for (int i = 0; i < BombLanes; i++)
            {
                laneQuads[i] = GroundQuad("Bomb Lane", glowMat);
                planeBodies[i] = GroundQuad("Plane Shadow", shadowMat);
                planeWings[i] = GroundQuad("Plane Shadow Wings", shadowMat);
            }
            return true;
        }

        /// <summary>A soft rounded rectangle (UIKit's glow texture) on a copy of the FX material: additive glow or dark shadow.</summary>
        static Material RuntimeMaterial(bool additive)
        {
            var fx = GameFX.Instance;
            var template = fx ? (fx.glowMaterial ? fx.glowMaterial : fx.ringMaterial) : null;
            if (!template) return null;
            var m = new Material(template) { name = (additive ? "Gift Glow" : "Gift Shadow") + " (runtime)" };
            var sprite = UIKit.GlowSprite;
            if (sprite && m.HasProperty(BaseMap)) m.SetTexture(BaseMap, sprite.texture);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetColor(BaseColor, Color.white);
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        Renderer GroundQuad(string name, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            go.SetActive(false);
            return r;
        }

        void SetLane(int i, float x, float z, float length, Color color, float alpha)
        {
            var r = laneQuads[i];
            bool on = alpha > 0.01f;
            if (r.gameObject.activeSelf != on) r.gameObject.SetActive(on);
            if (!on) return;
            r.transform.position = new Vector3(x, 0.075f + i * 0.001f, z);
            r.transform.localScale = new Vector3(BombRadius * 1.9f, length, 1f);
            Tint(r, color * 1.2f, alpha);
        }

        /// <summary>A plane's shadow on the ground (body and wings), flying up the screen.</summary>
        void SetPlane(int i, float x, float z, bool on)
        {
            var body = planeBodies[i];
            var wings = planeWings[i];
            if (body.gameObject.activeSelf != on)
            {
                body.gameObject.SetActive(on);
                wings.gameObject.SetActive(on);
            }
            if (!on) return;
            body.transform.position = new Vector3(x, 0.09f + i * 0.001f, z);
            body.transform.localScale = new Vector3(1f, 4.4f, 1f);
            wings.transform.position = new Vector3(x, 0.0905f + i * 0.001f, z + 0.4f);
            wings.transform.localScale = new Vector3(5.6f, 1.2f, 1f);
            Tint(body, ShadowColor, ShadowColor.a);
            Tint(wings, ShadowColor, ShadowColor.a);
        }

        void Tint(Renderer r, Color color, float alpha)
        {
            color.a = alpha;
            block.SetColor(BaseColor, color);
            r.SetPropertyBlock(block);
        }

        void HideVisuals()
        {
            ShowBeam(false);
            if (laneQuads != null)
                for (int i = 0; i < BombLanes; i++)
                {
                    if (laneQuads[i]) laneQuads[i].gameObject.SetActive(false);
                    if (planeBodies[i]) planeBodies[i].gameObject.SetActive(false);
                    if (planeWings[i]) planeWings[i].gameObject.SetActive(false);
                }
            if (flashCanvas) flashCanvas.SetActive(false);
        }

        bool EnsureFlash()
        {
            if (flashImage) return true;
            var root = UIKit.Canvas("Gift Flash", transform, -10); // under the HUD: its text stays readable through the flash
            var r = UIKit.Rect("White", root);
            UIKit.Stretch(r);
            flashImage = UIKit.Image(r, new Color(1f, 1f, 1f, 0f));
            flashImage.raycastTarget = false;
            flashCanvas = root.gameObject;
            flashCanvas.SetActive(false);
            return true;
        }

        static Color Ldr(Color c)
        {
            float m = Mathf.Max(1f, Mathf.Max(c.r, Mathf.Max(c.g, c.b)));
            return new Color(c.r / m, c.g / m, c.b / m, c.a);
        }

        // ---------- Bills and confetti ----------

        /// <summary>
        /// Paper bills that flip as they fall (lit chunks material on a two-sided quad, like the crust gibs), for LA BOMBE's
        /// rain and the Money Gun's planes.
        /// </summary>
        bool EnsureBills()
        {
            if (bills) return true;
            var fx = GameFX.Instance;
            var mat = fx ? (fx.gibMaterial ? fx.gibMaterial : fx.glowParticleMaterial) : null;
            if (!mat) return false;

            var go = new GameObject("Gift Bills");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            main.gravityModifier = 0.12f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 3.4f);
            main.startSpeed = 0f;
            main.startSize3D = true;
            main.startRotation3D = true;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-7f, 7f);
            rot.y = new ParticleSystem.MinMaxCurve(-4f, 4f);
            rot.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
            // Paper floats: air drag keeps the fall slow so the rain hangs on screen.
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 20f;
            drag.dampen = 0f;
            drag.drag = 1.2f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.alignment = ParticleSystemRenderSpace.Local;
            r.mesh = BillMesh();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            bills = ps;
            return true;
        }

        /// <summary>A unit quad with both faces, so a flipping bill never vanishes edge-on to its back.</summary>
        static Mesh BillMesh()
        {
            var m = new Mesh { name = "Gift Bill" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f),
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f),
            };
            m.normals = new[]
            {
                Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward,
                Vector3.back, Vector3.back, Vector3.back, Vector3.back,
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6 };
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Gold bills and confetti over the whole picture: spawned along camera rays, between the lens and the ground.</summary>
        void EmitBillsOnScreen(int count)
        {
            var c = Cam();
            if (count <= 0 || !c || !EnsureBills()) return;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                var ray = c.ViewportPointToRay(new Vector3(Random.Range(0.02f, 0.98f), Random.Range(0.25f, 1.05f), 0f));
                ep.position = ray.origin + ray.direction * Random.Range(6f, 11f);
                ep.velocity = new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(-1.6f, -0.6f), Random.Range(-0.4f, 0.4f));
                EmitBill(ref ep, GoldBills);
            }
        }

        void EmitBillsAt(Vector3 position, int count, Color32[] palette)
        {
            if (count <= 0 || !EnsureBills()) return;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                ep.position = position + new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(-0.3f, 0.3f), Random.Range(-0.8f, 0.8f));
                ep.velocity = new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(0f, 1.5f), Random.Range(-1.2f, 1.2f));
                EmitBill(ref ep, palette);
            }
        }

        void EmitBill(ref ParticleSystem.EmitParams ep, Color32[] palette)
        {
            int pick = Random.Range(0, palette.Length);
            ep.startColor = palette[pick];
            // In the gold palette, the last three are confetti: small squares among the bills.
            bool confetti = palette == GoldBills && pick >= 3;
            ep.startSize3D = confetti ? new Vector3(0.12f, 0.12f, 1f) : new Vector3(0.3f, 0.15f, 1f);
            ep.rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));
            ep.startLifetime = Random.Range(2.2f, 3.4f);
            bills.Emit(ep, 1);
        }
    }
}
