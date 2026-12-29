using UnityEngine;

namespace SoulsGame.Player
{
    // تصادم الكاميرا: يقربها فوراً أمام أي عائق ويعيدها بالتدريج.
    // الحساب خالص ومختبَر؛ الفيزياء خلف Probe.
    public class CameraCollision
    {
        public const float ProbeRadius = 0.25f;
        private const float ReturnSpeed = 6f;
        public const float Skin = 0.03f; // فسحة كي لا يبدأ الفحص الثاني ملامساً للسقف

        // كم متراً تقطع كرة الفحص من origin قبل أول عائق (distance إن كان الطريق حراً).
        public delegate float Probe(Vector3 origin, Vector3 direction, float distance);

        public readonly struct View
        {
            public readonly Vector3 Aim;
            public readonly Vector3 Position;

            public View(Vector3 aim, Vector3 position)
            {
                Aim = aim;
                Position = position;
            }
        }

        private float fraction = 1f; // نسبة المسافة المتاحة من المسافة المطلوبة

        // pivot داخل جسم اللاعب (حر دائماً): منه نصعد لنقطة النظر كي لا تبدأ
        // داخل سقف منخفض، ثم منها إلى موضع الكاميرا المطلوب.
        public View Resolve(Vector3 pivot, Vector3 aim, Vector3 desired, float dt, Probe probe)
        {
            Vector3 offset = desired - aim;
            aim = Reach(pivot, aim - pivot, probe);

            float distance = offset.magnitude;
            float free = distance > 0f ? probe(aim, offset.normalized, distance) / distance : 1f;
            fraction = free < fraction ? free
                : Mathf.Min(free, Mathf.Lerp(fraction, 1f, dt * ReturnSpeed));
            return new View(aim, aim + offset * fraction);
        }

        private static Vector3 Reach(Vector3 origin, Vector3 offset, Probe probe)
        {
            float length = offset.magnitude, free = probe(origin, offset.normalized, length);
            return origin + offset.normalized * (free < length ? Mathf.Max(0f, free - Skin) : length);
        }

        // المشاهد الصلبة فقط: لا مشغلات ولا شخصيات (اللاعب، العدو، الحصان، أهل القصة).
        public static bool Blocks(Collider collider) =>
            !collider.isTrigger && collider.GetComponentInParent<CharacterController>() == null
            && collider.GetComponentInParent<Story.NpcAvatar>() == null;

        private static readonly RaycastHit[] Hits = new RaycastHit[32];

        public static float PhysicsProbe(Vector3 origin, Vector3 direction, float distance)
        {
            int count = Physics.SphereCastNonAlloc(origin, ProbeRadius, direction, Hits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = distance;
            for (int i = 0; i < count; i++)
                if (Hits[i].distance < nearest && Blocks(Hits[i].collider))
                    nearest = Hits[i].distance;
            return nearest;
        }
    }
}
