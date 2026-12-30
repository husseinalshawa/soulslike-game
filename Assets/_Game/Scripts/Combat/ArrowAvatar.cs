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

        private static readonly List<ArrowAvatar> InFlight = new List<ArrowAvatar>();

        private readonly List<(object, Vector3, float)> candidates = new List<(object, Vector3, float)>(1);
        private ProjectileLogic logic;
        private DamagePacket packet;
        private Damageable target;
        private Vector3 direction;
        private float speed;

        public bool Spent { get; private set; }

        public static float Free(Vector3 origin, Vector3 toward, float distance) =>
            (Obstacle ?? CameraCollision.PhysicsProbe)(origin, toward, distance);

        public void Launch(Vector3 origin, Vector3 aim, float speed, float range, DamagePacket damage, Damageable victim)
        {
            this.speed = speed;
            InFlight.Add(this);
            direction = (aim - origin).normalized;
            logic = new ProjectileLogic(origin, direction, speed, range);
            packet = damage;
            target = victim;
            transform.position = origin;
            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        }

        // الراحة والموت والسفر: لا سهم قديم يصيب لاعباً عاد لتوّه
        public static void ClearAll()
        {
            for (int i = InFlight.Count - 1; i >= 0; i--)
                InFlight[i].Vanish();
        }

        private void Vanish()
        {
            Spent = true;
            InFlight.Remove(this);
            Destroy(gameObject);
        }

        private void OnDestroy() => InFlight.Remove(this);

        private void Update() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            if (logic == null || Spent || dt <= 0f)
                return;

            candidates.Clear();
            if (target != null && !target.Health.IsDead)
                candidates.Add((target, target.transform.position, TargetRadius));
            // العائق أولاً: السهم لا يقطع في الإطار الواحد أبعد مما هو مفتوح أمامه
            float step = speed * dt;
            float free = Free(logic.Position, direction, step);
            object hit = logic.Step(free < step ? dt * free / step : dt, candidates);
            transform.position = logic.Position;

            if (hit != null)
                target.ApplyDamage(packet);
            if (hit != null || logic.Expired || free < step)
                Vanish();
        }
    }
}
