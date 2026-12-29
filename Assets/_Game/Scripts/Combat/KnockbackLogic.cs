using UnityEngine;

namespace SoulsGame.Combat
{
    // دفعة أفقية قصيرة تتضاءل خطياً وتقطع مسافتها المطلوبة بالضبط تقريباً.
    public class KnockbackLogic
    {
        public const float Duration = 0.18f;

        private Vector3 direction;
        private float distance;
        private float elapsed = Duration;

        // من ضرر التوازن: سيف خفيفة 0.25م، ثقيلة 0.45م، والسقف يبقي الهدف في مدى الكومبو.
        public static float DistanceFor(float poiseDamage) => Mathf.Clamp(0.1f + 0.01f * poiseDamage, 0.12f, 0.9f);

        public bool Active => elapsed < Duration;

        public void Push(Vector3 towards, float metres)
        {
            towards.y = 0f;
            if (towards.sqrMagnitude < 0.0001f || metres <= 0f)
                return;
            direction = towards.normalized;
            distance = metres;
            elapsed = 0f;
        }

        public void Clear() => elapsed = Duration;

        // متوسط السرعة خلال الإطار (منتصفه) — لا تتغير المسافة بتغير معدل الإطارات.
        public Vector3 Tick(float dt)
        {
            if (!Active || dt <= 0f)
                return Vector3.zero;
            float span = Mathf.Min(dt, Duration - elapsed);
            float middle = (elapsed + span * 0.5f) / Duration;
            elapsed += dt;
            return direction * (2f * distance / Duration * (1f - middle) * span / dt);
        }
    }
}
