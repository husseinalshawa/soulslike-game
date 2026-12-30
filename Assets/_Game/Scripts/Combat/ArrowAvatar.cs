using System.Collections.Generic;
using SoulsGame.Player;
using UnityEngine;

namespace SoulsGame.Combat
{
    // سهم عدو: خط مستقيم نحو حيث كان اللاعب لحظة الإطلاق. يوقفه أول عائق صلب.
    public class ArrowAvatar : MonoBehaviour
    {
        private const float TargetRadius = 0.6f;

        // المسافة الحرة أمام السهم — الاختبارات تبدّلها، واللعبة تفحص الفيزياء
        public static CameraCollision.Probe Obstacle;

        private readonly List<(object, Vector3, float)> candidates = new List<(object, Vector3, float)>(1);
        private ProjectileLogic logic;
        private DamagePacket packet;
        private Damageable target;
        private Vector3 direction;

        public bool Spent { get; private set; }

        public static float Free(Vector3 origin, Vector3 toward, float distance) =>
            (Obstacle ?? CameraCollision.PhysicsProbe)(origin, toward, distance);

        public void Launch(Vector3 origin, Vector3 aim, float speed, float range, DamagePacket damage, Damageable victim)
        {
            direction = (aim - origin).normalized;
            logic = new ProjectileLogic(origin, direction, speed, range);
            packet = damage;
            target = victim;
            transform.position = origin;
            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        }

        private void Update() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            if (logic == null || Spent || dt <= 0f)
                return;

            candidates.Clear();
            if (target != null && !target.Health.IsDead)
                candidates.Add((target, target.transform.position, TargetRadius));
            Vector3 before = logic.Position;
            object hit = logic.Step(dt, candidates);
            float step = Vector3.Distance(before, logic.Position);
            float free = step > 0f ? Free(before, direction, step) : 0f;
            transform.position = logic.Position;

            if (hit != null)
                target.ApplyDamage(packet);
            if (hit != null || logic.Expired || free < step)
            {
                Spent = true;
                Destroy(gameObject);
            }
        }
    }
}
