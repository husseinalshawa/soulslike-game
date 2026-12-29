using System;
using UnityEngine;

namespace SoulsGame.Combat
{
    // قذيفة زعيم: مستقيمة مرئية، تصيب اللاعب عبر ApplyDamage فتحترم
    // الصد وi-frames ككل ضربة أخرى.
    public class BossProjectile : MonoBehaviour
    {
        public const float HitRadius = 0.9f;
        private const float DodgeReach = 3f;

        // طبقة العرض تلبس القذيفة شكلها
        public static event Action<BossProjectile> Spawned;

        public string OwnerId { get; private set; }

        private Vector3 velocity;
        private float remaining;
        private DamagePacket packet;
        private Transform player;
        private Damageable target;
        private HitRegistry volley; // رشقة واحدة = إصابة واحدة: المروحة عن قرب لا تتضاعف

        public static BossProjectile Launch(string ownerId, Vector3 origin, Vector3 direction, float speed, float range,
            DamagePacket packet, Transform player, Damageable target, HitRegistry volley = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "BossProjectile";
            var collider = go.GetComponent<Collider>();
            if (collider != null) collider.enabled = false;
            go.transform.position = origin;
            go.transform.localScale = Vector3.one * 0.5f;
            var p = go.AddComponent<BossProjectile>();
            p.OwnerId = ownerId;
            direction.y = 0f;
            p.velocity = direction.normalized * speed;
            if (p.velocity.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.LookRotation(p.velocity);
            p.remaining = range;
            p.packet = packet;
            p.player = player;
            p.target = target;
            p.volley = volley;
            Spawned?.Invoke(p);
            return p;
        }

        private void Update() => Step(Time.deltaTime);

        public void Step(float dt)
        {
            Vector3 before = transform.position;
            Vector3 step = velocity * dt;
            transform.position = before + step;
            remaining -= step.magnitude;

            // التدحرج وسط المروحة ينجو منها كلها — وإلا دخل المتفادي جانباً في النصل المجاور
            if (volley != null && player != null && target != null && target.IsInvulnerable &&
                Vector3.Distance(player.position, transform.position) < DodgeReach)
                volley.TryRegister(target);

            if (player != null && target != null && !target.Health.IsDead && TouchesPlayer(before, step))
            {
                if (volley == null || volley.TryRegister(target)) target.ApplyDamage(packet);
                Destroy(gameObject);
                return;
            }
            if (remaining <= 0f)
                Destroy(gameObject);
        }

        // المقطع كاملاً لا نقطة النهاية — لا نفاذ عند هبوط الإطارات
        private bool TouchesPlayer(Vector3 from, Vector3 step)
        {
            Vector3 to = player.position - from;
            to.y = 0f;
            step.y = 0f;
            float length = step.sqrMagnitude;
            float t = length < 0.0001f ? 0f : Mathf.Clamp01(Vector3.Dot(to, step) / length);
            return (to - step * t).magnitude <= HitRadius;
        }
    }
}
