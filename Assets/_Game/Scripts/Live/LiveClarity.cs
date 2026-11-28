using System;
using UnityEngine;

namespace Survivor
{
    /// <summary>
    /// Readability of the fights in the live (Docs/ModeLive.md 17). Two dozen candidates fire at once: the screen must
    /// still show the set, WHO attacks WHOM, WHERE and WHEN. GameFX asks this class before drawing anything in the live
    /// (solo is never touched):
    ///
    ///  1. PRIORITY. Danger (telegraphs, the Patron's and the drones' attacks), the gift spectacles and the personal
    ///     moments (K.O., comeback, star) run inside <see cref="Major"/>: never cut, never dimmed. Everything else shares
    ///     a budget per second (<see cref="Spend"/>, <see cref="Take"/>) that shrinks as the crowd grows (<see cref="Load"/>).
    ///  2. OWNERSHIP. A candidate's attack (muzzle, bullet, blade trail, bolt, impact: <see cref="Combat.Attacker"/> is a
    ///     candidate) is drawn in its viewer's color, the color of its ground ring: follow a color, you follow a player.
    ///  3. UNDER THE BLOOM. Attacks stay under the bloom threshold (<see cref="AttackHdr"/>): they read on the floor
    ///     without glowing over the set. Only danger and spectacles glow.
    ///  4. NO STROBE. No big waves outside danger/spectacles, no full-white enemy flash more than ~3 times a second,
    ///     no bolt falling from 14 m through the whole screen, no 4 Hz blinking.
    /// </summary>
    public static class LiveClarity
    {
        /// <summary>The rules apply (the live). Solo keeps its full juice.</summary>
        public static bool On => LiveMode.Active;

        // ---------- 1. Priority ----------

        static int majorDepth;

        /// <summary>Inside a <see cref="Major"/> scope: the FX drawn now are never cut nor dimmed.</summary>
        public static bool IsMajor => majorDepth > 0;

        /// <summary>
        /// <c>using var _ = LiveClarity.Major();</c> around danger (the Patron, the drones, a candidate hit), the gift
        /// spectacles and the personal moments (K.O., comeback): what must be seen whatever the crowd.
        /// </summary>
        public static MajorScope Major() => new(true);

        public readonly struct MajorScope : IDisposable
        {
            readonly bool counted;

            public MajorScope(bool on)
            {
                counted = on;
                if (on) majorDepth++;
            }

            public void Dispose()
            {
                if (counted) majorDepth = Mathf.Max(0, majorDepth - 1);
            }
        }

        // ---------- 2. Ownership ----------

        static GameObject cachedAttacker;
        static Candidate cachedOwner;

        /// <summary>The candidate carrying <paramref name="attacker"/> (its weapon object, or the lent weapon under it), or null.</summary>
        public static Candidate Owner(GameObject attacker)
        {
            if (!attacker) return null;
            if (attacker == cachedAttacker && cachedOwner) return cachedOwner;
            cachedAttacker = attacker;
            cachedOwner = attacker.TryGetComponent(out Candidate c) ? c : attacker.GetComponentInParent<Candidate>();
            return cachedOwner;
        }

        /// <summary>True (and the viewer's color) when <paramref name="attacker"/> is a live candidate.</summary>
        public static bool TryOwnerColor(GameObject attacker, out Color color)
        {
            var c = On ? Owner(attacker) : null;
            if (c && c.Viewer != null)
            {
                color = c.Viewer.color;
                color.a = 1f;
                return true;
            }
            color = default;
            return false;
        }

        /// <summary>
        /// A candidate's attack color: the viewer's hue at <paramref name="brightness"/> (max channel), so a shot of nina31
        /// is the green of nina31's ring, whatever the weapon. Never above <see cref="AttackHdr"/>.
        /// </summary>
        public static Color Tint(Color owner, float brightness = AttackHdr)
        {
            float m = Mathf.Max(0.001f, Mathf.Max(owner.r, Mathf.Max(owner.g, owner.b)));
            float k = Mathf.Min(brightness, AttackHdr) / m;
            return new Color(owner.r * k, owner.g * k, owner.b * k, 1f);
        }

        // ---------- 3. Under the bloom ----------

        /// <summary>Brightest a candidate's attack may be (the live's bloom threshold is 1.0: they never glow over the set).</summary>
        public const float AttackHdr = 0.92f;
        /// <summary>Brightest a minor pop (likes, levels, heals) may be: a faint glow at most.</summary>
        public const float MinorHdr = 1.12f;

        // ---------- The crowd: how loaded the screen is ----------

        static int tickFrame = -1;
        static float load, rate, requests;

        /// <summary>
        /// 0 = a few candidates, every effect at full size; 1 = a full arena (18+ standing, or 150+ attack effects asked
        /// per second): effects shrink, fade and thin out. Smoothed over ~0.6 s so it never jumps.
        /// </summary>
        public static float Load
        {
            get
            {
                Tick();
                return load;
            }
        }

        /// <summary>Size factor of the minor effects (1 calm, 0.62 crowded).</summary>
        public static float Shrink => Mathf.Lerp(1f, 0.62f, Load);
        /// <summary>Opacity factor of the minor effects (1 calm, 0.55 crowded).</summary>
        public static float Dim => Mathf.Lerp(1f, 0.55f, Load);
        /// <summary>Particle count factor for gore and dust (1 calm, 0.4 crowded): the floor keeps its look.</summary>
        public static float Thin => Mathf.Lerp(1f, 0.4f, Load);

        /// <summary>GameFX counts every effect a candidate's attack asks for (drawn or not): the rate is part of the load.</summary>
        public static void Note(float weight = 1f)
        {
            Tick();
            requests += weight;
        }

        // ---------- 1. Budgets ----------

        public enum Kind
        {
            /// <summary>Camera-facing flares: muzzles, small pops.</summary>
            Flash,
            /// <summary>Ground rings (shockwaves, likes, levels).</summary>
            Ring,
            /// <summary>Spark and ember particles.</summary>
            Spark,
            /// <summary>Lightning bolts.</summary>
            Bolt,
            /// <summary>Smoke and dust puffs.</summary>
            Puff,
        }

        /// <summary>Per second at calm (x) and with a full arena (y). Danger and spectacles never spend from these.</summary>
        static readonly Vector2[] Rates =
        {
            new(40f, 9f),     // Flash: 24 muzzles a second used to strobe the whole stage
            new(16f, 5f),     // Ring
            new(420f, 100f),  // Spark (particles)
            new(46f, 24f),    // Bolt: tesla chains ARE the attack, keep most of them
            new(30f, 8f),     // Puff
        };

        static readonly float[] tokens = { 4f, 2f, 60f, 6f, 4f };

        /// <summary>Spends one <paramref name="kind"/> from the budget: false = skip this effect.</summary>
        public static bool Spend(Kind kind, float amount = 1f)
        {
            Tick();
            ref float t = ref tokens[(int)kind];
            if (t < amount) return false;
            t -= amount;
            return true;
        }

        /// <summary>How many of <paramref name="count"/> particles may be drawn now (spends them).</summary>
        public static int Take(Kind kind, int count)
        {
            if (count <= 0) return 0;
            Tick();
            ref float t = ref tokens[(int)kind];
            int n = Mathf.Min(count, Mathf.FloorToInt(t));
            if (n <= 0) return 0;
            t -= n;
            return n;
        }

        static void Tick()
        {
            int f = Time.frameCount;
            if (f == tickFrame) return;
            tickFrame = f;
            float dt = Time.deltaTime;
            if (dt <= 0f) return; // paused: nothing refills, nothing decays

            // The request rate (what the candidates' attacks asked for), smoothed over half a second.
            rate = Mathf.Lerp(rate, requests / dt, 1f - Mathf.Exp(-dt / 0.5f));
            requests = 0f;

            var round = LiveRound.Instance;
            int standing = round ? round.Standing : Candidate.All.Count;
            float target = Mathf.Max(Mathf.InverseLerp(5f, 18f, standing), Mathf.InverseLerp(30f, 150f, rate));
            load = Mathf.Lerp(load, target, 1f - Mathf.Exp(-dt / 0.6f));

            for (int i = 0; i < Rates.Length; i++)
            {
                float r = Mathf.Lerp(Rates[i].x, Rates[i].y, load);
                // A quarter of a second of headroom: a volley may spend a few at once, never a whole second's worth.
                float burst = Mathf.Max(1f, r * 0.25f);
                tokens[i] = Mathf.Min(burst, tokens[i] + r * dt);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            majorDepth = 0;
            cachedAttacker = null;
            cachedOwner = null;
            tickFrame = -1;
            load = rate = requests = 0f;
            for (int i = 0; i < tokens.Length; i++) tokens[i] = 2f;
        }
    }
}
