using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    /// <summary>Something enemies chase and hurt: the player in the normal game, a viewer's candidate in the live mode.</summary>
    public interface IEnemyTarget
    {
        Vector3 Position { get; }
        /// <summary>Ground velocity right now (m/s): enemies lead their approach / aim with it.</summary>
        Vector3 Velocity { get; }
        Vector3 Facing { get; }
        float Radius { get; }
        /// <summary>False once fallen (or destroyed): enemies pick someone else.</summary>
        bool Alive { get; }
        /// <summary>Returns false when nothing was taken (invulnerable, already down...).</summary>
        bool TakeHit(float damage);
    }

    /// <summary>
    /// Who the enemies are after. Normal game: always the player (nothing changes). Live mode (Scripts/Live):
    /// <see cref="Custom"/> is on and the enemies chase the nearest living candidate of <see cref="List"/>; with nobody
    /// standing they mill around <see cref="Idle"/>, which takes no damage.
    /// </summary>
    public static class EnemyTargets
    {
        /// <summary>Live mode: every candidate (fallen ones included: <see cref="IEnemyTarget.Alive"/> filters them).</summary>
        public static readonly List<IEnemyTarget> List = new(64);
        /// <summary>True while the live mode owns the targets: the player is never chased nor hurt.</summary>
        public static bool Custom;
        /// <summary>Live mode, nobody standing: where the crowd goes (never hurt).</summary>
        public static IEnemyTarget Idle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            List.Clear();
            Custom = false;
            Idle = null;
        }

        static IEnemyTarget Player
        {
            get
            {
                var p = PlayerController.Instance;
                return p ? p : null; // a destroyed player is a real null here
            }
        }

        /// <summary>The player (normal game) or the nearest living candidate (live mode); null when there is nothing to chase.</summary>
        public static IEnemyTarget Nearest(Vector3 from)
        {
            if (!Custom) return Player;
            IEnemyTarget best = null;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < List.Count; i++)
            {
                var t = List[i];
                if (t == null || !t.Alive) continue;
                Vector3 d = t.Position - from;
                float sqr = d.x * d.x + d.z * d.z;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = t;
                }
            }
            return best ?? Idle;
        }

        /// <summary>Fills <paramref name="results"/> with every living target whose body touches the circle.</summary>
        public static void InCircle(Vector3 center, float radius, List<IEnemyTarget> results)
        {
            results.Clear();
            if (!Custom)
            {
                var p = Player;
                if (p != null && Touches(p, center, radius)) results.Add(p);
                return;
            }
            for (int i = 0; i < List.Count; i++)
            {
                var t = List[i];
                if (t != null && t.Alive && Touches(t, center, radius)) results.Add(t);
            }
        }

        static readonly List<IEnemyTarget> scratch = new(16);

        /// <summary>Hurts every target caught in the circle (explosions, slams). Returns how many were hit.</summary>
        public static int HurtInCircle(Vector3 center, float radius, float damage)
        {
            InCircle(center, radius, scratch);
            int hits = 0;
            for (int i = 0; i < scratch.Count; i++)
                if (scratch[i].TakeHit(damage)) hits++;
            scratch.Clear();
            return hits;
        }

        /// <summary>The first living target touching the circle (enemy projectiles), or null.</summary>
        public static IEnemyTarget FirstInCircle(Vector3 center, float radius)
        {
            if (!Custom)
            {
                var p = Player;
                return p != null && Touches(p, center, radius) ? p : null;
            }
            for (int i = 0; i < List.Count; i++)
            {
                var t = List[i];
                if (t != null && t.Alive && Touches(t, center, radius)) return t;
            }
            return null;
        }

        static bool Touches(IEnemyTarget t, Vector3 center, float radius)
        {
            Vector3 d = t.Position - center;
            float r = radius + t.Radius;
            return d.x * d.x + d.z * d.z <= r * r;
        }
    }
}
