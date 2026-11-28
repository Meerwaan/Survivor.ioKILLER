using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    /// <summary>
    /// A car battery wired to the player: lightning jumps from enemy to enemy.
    /// Evolves into a storm that also calls bolts down from the sky.
    /// Lightning jumps 50% further from slowed or poisoned enemies and hits them 30% harder (Synergies).
    /// </summary>
    public class TeslaWeapon : Weapon
    {
        [System.Serializable]
        public class LevelStats
        {
            public string text;
            public float damage;
            [Tooltip("Enemies hit by one bolt.")]
            public int chains;
            public float cooldown;
        }

        public float range = 9f;
        public float chainRange = 4.5f;
        public float knockback = 1.5f;

        [Header("Evolution: Tempête électrique")]
        public float evoDamage = 38f;
        public int evoChains = 14;
        public int evoBolts = 3;
        public float evoCooldown = 0.75f;
        public int evoSkyStrikes = 3;
        public float evoStrikeRadius = 2.2f;

        [Header("Live mode (SURVIS)")]
        [Tooltip("Range in the live mode (it only aims at what is on screen there).")]
        public float liveRange = 5.5f;
        [Tooltip("Sky strikes per volley of the evolved storm in the live mode (each is an explosion: three per candidate covered the screen).")]
        public int liveSkyStrikes = 1;
        [Tooltip("Bolt width x this in the live mode (two dozen candidates).")]
        public float liveBoltWidth = 0.7f;
        [Tooltip("Height the evolved storm's sky strikes fall from in the live mode (14 m in solo crossed the whole screen).")]
        public float liveStrikeHeight = 3.2f;

        public List<LevelStats> levels = new()
        {
            new() { text = "Un éclair qui saute d'ennemi en ennemi (3 cibles).", damage = 14, chains = 3, cooldown = 1.35f },
            new() { text = "+1 cible", damage = 14, chains = 4, cooldown = 1.25f },
            new() { text = "Dégâts +55%, +1 cible", damage = 22, chains = 5, cooldown = 1.1f },
            new() { text = "+2 cibles, recharge rapide", damage = 25, chains = 7, cooldown = 0.95f },
            new() { text = "+3 cibles, dégâts +35%", damage = 34, chains = 10, cooldown = 0.8f },
        };

        public override int MaxLevel => levels.Count;
        public override string DescribeLevel(int level) => levels[level - 1].text;
        public override string Summary => "Prototype d'arc REGEN pour immobiliser les sujets IR. Éclairs en chaîne : idéal contre les Crues.";
        public override string EvolutionName => "Tempête électrique";
        public override string EvolutionPassive => "projectiles";
        public override string EvolutionText => "3 éclairs géants en chaîne et la foudre qui tombe du ciel.";
        public override ItemTag Tags => ItemTag.Electrique;

        // Electric #9ADCFF (the storm a little whiter): never violet, never REGEN cyan.
        static readonly Color BoltColor = new(1.2f, 1.72f, 2.4f);
        static readonly Color StormColor = new(1.7f, 2.1f, 2.5f);

        float timer;
        readonly List<Enemy> hit = new(32);

        void Update()
        {
            if (Level == 0) return;
            // Everything this weapon hits or launches this frame is credited to its carrier (live kill board).
            using var attack = Combat.As(Owner);

            timer -= Time.deltaTime;
            if (timer > 0f) return;

            Vector3 origin = Origin;
            if (!FindNearest(origin, LiveOr(range, liveRange)))
            {
                timer = 0.1f;
                return;
            }

            var s = levels[Level - 1];
            timer = (Evolved ? evoCooldown : s.cooldown) * Stats.cooldownMult;
            float damage = (Evolved ? evoDamage : s.damage) * Stats.damageMult;
            int chains = (Evolved ? evoChains : s.chains) + Stats.ricochets + Synergies.ExtraChains;
            int bolts = (Evolved ? evoBolts : 1) + Stats.extraProjectiles;

            hit.Clear();
            for (int b = 0; b < bolts; b++) Chain(origin, damage, chains);

            if (Evolved) SkyStrikes(damage);
            SFX.Play(SfxId.Zap, 1f, Evolved ? 0.8f : 1f);
            if (GameFX.Instance) GameFX.Instance.Flash(origin, 0.4f, BoltColor, 0.08f);
        }

        void Chain(Vector3 origin, float damage, int chains)
        {
            Vector3 from = origin;
            float jump = LiveOr(range, liveRange);
            Color color = Evolved ? StormColor : BoltColor;
            float width = (Evolved ? 0.28f : 0.18f) * (LiveMode.Active ? liveBoltWidth : 1f);
            int sparks = LiveMode.Active ? 2 : 4;
            for (int c = 0; c < chains; c++)
            {
                var target = FindNearest(from, jump, hit);
                if (!target) break;
                hit.Add(target);

                Vector3 to = target.transform.position + Vector3.up;
                if (GameFX.Instance)
                {
                    GameFX.Instance.Lightning(from, to, color, width);
                    GameFX.Instance.Sparks(to, color, sparks);
                }
                // Read before the hit: a kill recycles the enemy.
                float conduct = Synergies.ChainRange(target);
                Synergies.Hit(target, damage, to - from, knockback, ItemTag.Electrique);
                from = to;
                jump = chainRange * Stats.areaMult * conduct;
            }
        }

        void SkyStrikes(float damage)
        {
            Vector3 me = transform.position;
            int strikes = (LiveMode.Active ? liveSkyStrikes : evoSkyStrikes) + Stats.extraProjectiles;
            for (int i = 0; i < strikes; i++)
            {
                var e = FindRandom(me, LiveOr(range, liveRange) + 4f);
                if (!e) break;
                Vector3 p = e.transform.position;
                // Live: a short bolt from just above (Docs/ModeLive.md 17). Seen by the top-down camera, one from 14 m
                // crossed the whole phone screen, the title and the HUD: a white slash nobody could place.
                if (GameFX.Instance && LiveMode.Active)
                    GameFX.Instance.Lightning(p + new Vector3(Random.Range(-0.6f, 0.6f), liveStrikeHeight, Random.Range(-0.4f, 0.4f)), p, StormColor, 0.3f, 0.2f);
                else if (GameFX.Instance)
                    GameFX.Instance.Lightning(p + new Vector3(Random.Range(-2f, 2f), 14f, Random.Range(-1f, 1f)), p, StormColor, 0.45f, 0.25f);
                Synergies.Explosion(p, evoStrikeRadius * Stats.areaMult, damage, 6f, new Color(0.6f, 0.7f, 1.6f), ItemTag.Electrique);
            }
        }
    }
}
