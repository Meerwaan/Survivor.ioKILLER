using UnityEngine;

namespace Survivor
{
    /// <summary>Slow projectile fired by spitters and bosses. Hurts the player (or a live-mode candidate) on contact.</summary>
    public class EnemyProjectile : MonoBehaviour
    {
        public float radius = 0.25f;

        Vector3 direction;
        float speed, damage, life;

        public void Launch(Vector3 dir, float speed, float damage, float lifetime = 5f)
        {
            direction = dir;
            this.speed = speed;
            this.damage = damage;
            life = lifetime;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            transform.position += direction * speed * dt;
            life -= dt;
            if (life <= 0f)
            {
                Pool.Instance.Despawn(gameObject);
                return;
            }

            // The player, or the first live-mode candidate it touches (EnemyTargets).
            var hit = EnemyTargets.FirstInCircle(transform.position, radius);
            if (hit != null)
            {
                hit.TakeHit(damage);
                Pool.Instance.Despawn(gameObject);
            }
        }
    }
}
