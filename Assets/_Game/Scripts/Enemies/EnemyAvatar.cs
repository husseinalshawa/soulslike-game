using SoulsGame.Combat;
using SoulsGame.Data;
using SoulsGame.Player;
using UnityEngine;

namespace SoulsGame.Enemies
{
    // غلاف العدو: يملك EnemyBrain وDamageable وHitbox، يتحرك حسب الحالة،
    // ويُنفّذ ITargetable ليكون هدفاً للـ lock-on.
    [RequireComponent(typeof(Damageable))]
    public class EnemyAvatar : MonoBehaviour, ITargetable
    {
        // مكبوح أثناء قائمة رفع المستوى: لا اكتشاف للاعب الجالس العاجز عن الرد
        public static bool AggroSuppressed;

        // سرعة المطاردة من إحصاءات النوع: جنود 5، المرتّلون الغارقون 2.5 (أبطأ وأقسى)
        public float ChaseSpeed => stats != null ? stats.runSpeed : 5f;
        private const float PatrolSpeed = 1.5f;
        private const float TurnSpeedDegrees = 360f;
        private const float PatrolPointTolerance = 0.5f;

        public CharacterStats stats;
        public WeaponData weapon;
        public Hitbox weaponHitbox;
        public Transform player;
        public Vector3 patrolA;
        public Vector3 patrolB;
        public Color baseTint = new Color(0.6f, 0.2f, 0.2f); // لون النوع (جندي/مرتّل)

        // الرامي: يرصد أبعد، يطلق سهماً بدل ضربة، ويتراجع أثناء استراحته
        public bool ranged;
        public Damageable playerDamageable;
        public const float ArcherSight = 24f;
        private const float PointBlank = 2f; // ملتصقان: جذع بجانبهما لا يحجب شيئاً
        public const float ArcherRange = 18f;
        public const float ArrowSpeed = 17f;
        private const float ArrowReach = 32f;
        private const float BackpedalWithin = 7f;
        private const float BackpedalSpeed = 2f;
        private GameObject ember; // جمرة على القوس أثناء الشد: الإعلان

        public EnemyBrain Brain { get; private set; }
        public Damageable Damageable { get; private set; }
        public KnockbackLogic Knockback { get; } = new KnockbackLogic();

        private Vector3 spawnPosition;
        private Quaternion spawnRotation;
        private Vector3 currentPatrolGoal;
        private CharacterController controller;

        // ITargetable — نقطة القفل في منتصف الجسم
        public Vector3 Position => transform.position + Vector3.up * 1f;
        public bool IsAlive => Damageable != null && !Damageable.Health.IsDead;

        private void Awake()
        {
            Damageable = GetComponent<Damageable>();
            controller = GetComponent<CharacterController>();
            Brain = ranged
                ? new EnemyBrain(weapon, ArcherSight, 200f, ArcherRange)
                : new EnemyBrain(weapon);
            if (ranged) BuildEmber();

            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            currentPatrolGoal = patrolB;

            Brain.HitboxOpen += () =>
            {
                if (ranged)
                {
                    Loose();
                    return;
                }
                if (weaponHitbox != null)
                    weaponHitbox.Activate(new DamagePacket(weapon.lightDamage, weapon.lightPoiseDamage,
                        transform.position));
            };
            Brain.HitboxClose += () =>
            {
                if (weaponHitbox != null) weaponHitbox.Deactivate();
            };

            Damageable.PoiseBroken += () => Brain.NotifyPoiseBroken();
            Damageable.Died += OnDied;

            // وميض الإصابة: أبيض 0.1ث ثم عودة للون النوع
            var flash = gameObject.AddComponent<Feel.HitFlash>();
            flash.target = GetComponent<Renderer>();
            flash.baseColor = baseTint;
            flash.owner = Damageable;
            Damageable.Damaged += packet =>
            {
                flash.Begin();
                if (!Damageable.Health.IsDead) // الجثة لا تنزلق
                    Knockback.Push(transform.position - packet.SourcePosition,
                        KnockbackLogic.DistanceFor(packet.PoiseDamage));
            };
        }

        private void BuildEmber()
        {
            ember = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ember.name = "CombatSpark";
            ember.transform.SetParent(transform, false);
            ember.transform.localPosition = new Vector3(0.1f, 0.5f, 0.75f);
            ember.transform.localScale = new Vector3(0.18f, 0.18f, 0.18f);
            GlowLike(ember);
            ember.SetActive(false);
            Brain.StateChanged += state => ember.SetActive(state == EnemyStateId.AttackWindup);
        }

        private static void GlowLike(GameObject go)
        {
            var color = new Color(1f, 0.55f, 0.2f);
            var solid = go.GetComponent<Collider>();
            if (solid != null) solid.enabled = false;
            var renderer = go.GetComponent<Renderer>();
            if (renderer == null) return;
            var glow = World.WorldBuilder.Unlit(color);
            if (glow != null) renderer.material = glow;
            renderer.material.color = color;
        }

        private void Loose()
        {
            if (playerDamageable == null)
                return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "CombatSpark";
            go.transform.localScale = new Vector3(0.07f, 0.07f, 0.8f);
            GlowLike(go);
            Vector3 origin = transform.position + Vector3.up * 0.5f;
            go.AddComponent<ArrowAvatar>().Launch(origin, player.position + Vector3.up * 0.2f, ArrowSpeed, ArrowReach,
                new DamagePacket(weapon.lightDamage, weapon.lightPoiseDamage, transform.position), playerDamageable);
        }

        // الرامي لا يرصد ولا يرمي عبر جذع أو جدار: يقترب حتى ينفتح الخط.
        public static float SeenDistance(float distance, bool archer, Vector3 eye, Vector3 target)
        {
            if (!archer || distance > ArcherSight || distance < PointBlank)
                return distance;
            Vector3 to = target - eye;
            float length = to.magnitude;
            return ArrowAvatar.Free(eye, to.normalized, length) >= length - 0.3f ? distance : float.MaxValue;
        }

        private void OnEnable() => LockOnSystem.Register(this);

        private void OnDisable() => LockOnSystem.Unregister(this);

        private void OnDied()
        {
            Brain.NotifyDied();
            // الجثة تبقى لكنها ليست هدفاً ولا عائقاً
            var bodyCollider = GetComponent<Collider>();
            if (bodyCollider != null) bodyCollider.enabled = false;
            GameBootstrapTint();
        }

        private void GameBootstrapTint()
        {
            var renderer = GetComponent<Renderer>();
            if (renderer != null)
                renderer.material.color = new Color(0.15f, 0.1f, 0.1f);
        }

        private void Update()
        {
            if (player == null)
                return;

            float dt = Time.deltaTime;
            Vector3 toPlayer = player.position - transform.position;
            toPlayer.y = 0f;
            float distance = toPlayer.magnitude;
            float angle = Vector3.Angle(PlanarForward(), toPlayer);

            if (AggroSuppressed && Brain.CurrentState == EnemyStateId.Patrol)
                distance = float.MaxValue; // لا اكتشاف أثناء القائمة

            // الرؤية تهم لحظة القرار فقط (رصد أو بدء رمية)
            if (ranged && (Brain.CurrentState == EnemyStateId.Patrol || Brain.CurrentState == EnemyStateId.Chase))
                distance = SeenDistance(distance, true, transform.position + Vector3.up * 0.5f, player.position + Vector3.up * 0.2f);

            Vector3 fromHome = spawnPosition - transform.position;
            fromHome.y = 0f;
            Brain.Tick(dt, distance, angle, fromHome.magnitude);

            // الدفعة تحل محل خطى المطاردة لحظتها، ولا توقف إعلان الهجوم ولا دورانه
            if (Knockback.Active && Brain.CurrentState != EnemyStateId.Dead)
            {
                Vector3 push = Knockback.Tick(dt);
                if (controller != null && controller.enabled)
                    controller.SimpleMove(push);
                else
                    transform.position += push * dt;
                if (Brain.CurrentState == EnemyStateId.AttackWindup)
                    FaceTowards(toPlayer, dt);
                return;
            }

            switch (Brain.CurrentState)
            {
                case EnemyStateId.Patrol:
                    PatrolMove(dt);
                    break;
                case EnemyStateId.Chase:
                    MoveTowards(player.position, ChaseSpeed, dt);
                    break;
                case EnemyStateId.Returning:
                    MoveTowards(spawnPosition, PatrolSpeed, dt);
                    break;
                case EnemyStateId.AttackWindup:
                    // الإعلان المسبق: يواصل تعقب اللاعب بالدوران فقط (مقروء وعادل)
                    FaceTowards(toPlayer, dt);
                    break;
                case EnemyStateId.AttackRecovery when ranged && toPlayer.magnitude < BackpedalWithin:
                    if (controller != null && controller.enabled)
                        controller.SimpleMove(toPlayer.normalized * -BackpedalSpeed);
                    FaceTowards(toPlayer, dt);
                    break;
                // Active/Recovery/Stagger/Dead: ملتزم — لا حركة ولا دوران
            }
        }

        private void PatrolMove(float dt)
        {
            Vector3 toGoal = currentPatrolGoal - transform.position;
            toGoal.y = 0f;
            if (toGoal.magnitude < PatrolPointTolerance)
            {
                currentPatrolGoal = currentPatrolGoal == patrolA ? patrolB : patrolA;
                return;
            }
            MoveTowards(currentPatrolGoal, PatrolSpeed, dt);
        }

        private void MoveTowards(Vector3 goal, float speed, float dt)
        {
            Vector3 direction = goal - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
                return;
            direction = direction.normalized;
            if (controller != null && controller.enabled)
                controller.SimpleMove(direction * speed); // يصطدم بالجدران والصناديق واللاعب
            else
                transform.position += direction * speed * dt;
            FaceTowards(direction, dt);
        }

        private void FaceTowards(Vector3 direction, float dt)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
                return;
            Quaternion target = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, TurnSpeedDegrees * dt);
        }

        private Vector3 PlanarForward()
        {
            Vector3 f = transform.forward;
            f.y = 0f;
            return f;
        }

        public void ResetToSpawn()
        {
            // CharacterController مفعّل قد يتجاهل تغيير الموضع المباشر — عطّله أولاً
            var bodyCollider = GetComponent<Collider>();
            if (bodyCollider != null) bodyCollider.enabled = false;
            transform.position = spawnPosition;
            transform.rotation = spawnRotation;
            if (bodyCollider != null) bodyCollider.enabled = true;

            currentPatrolGoal = patrolB;
            Knockback.Clear();
            Damageable.ResetToFull();
            Brain.ResetToPatrol();
            if (weaponHitbox != null) weaponHitbox.Deactivate();
            if (ember != null) ember.SetActive(false);
            var renderer = GetComponent<Renderer>();
            if (renderer != null)
                renderer.material.color = baseTint;
            LockOnSystem.Register(this);
        }
    }
}
