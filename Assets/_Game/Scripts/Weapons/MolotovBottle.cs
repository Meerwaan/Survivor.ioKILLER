using System;
using UnityEngine;

namespace Survivor
{
    /// <summary>
    /// Anything thrown in an arc (Molotov bottles, grenades, bomblets). Calls back where it lands.
    /// </summary>
    public class MolotovBottle : MonoBehaviour
    {
        public float arcHeight = 3f;
        public float spinSpeed = 540f;

        Vector3 from, to;
        float elapsed, duration;
        Action<Vector3> onLanded;
        /// <summary>
        /// Who threw it (<see cref="Combat.Attacker"/> at the throw: weapons throw inside their owner's scope). The landing
        /// (burst, fire pool, bomblets) runs as them, so whatever it kills is theirs even if they left meanwhile.
        /// </summary>
        GameObject attacker;

        public void Throw(Vector3 start, Vector3 end, float flightTime, Action<Vector3> landed)
        {
            from = start;
            to = end;
            duration = Mathf.Max(0.05f, flightTime);
            elapsed = 0f;
            onLanded = landed;
            attacker = Combat.Attacker;
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            float k = Mathf.Clamp01(elapsed / duration);
            transform.position = Vector3.Lerp(from, to, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * arcHeight);
            transform.Rotate(spinSpeed * Time.deltaTime, 0f, 0f, Space.Self);

            if (k >= 1f)
            {
                var callback = onLanded;
                var by = attacker;
                onLanded = null;
                attacker = null;
                Pool.Instance.Despawn(gameObject);
                // The callback may throw bomblets that reuse this very bottle from the pool: only locals from here.
                using (Combat.As(by)) callback?.Invoke(to);
            }
        }
    }
}
