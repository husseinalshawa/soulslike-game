using SoulsGame.Data;
using UnityEngine;

namespace SoulsGame.Player
{
    // حركة اللاعب: نسبية للكاميرا، مع اندفاع التفادي والتجمد أثناء الالتزام
    // بالهجوم/الترنح/الموت. PlayerAvatar يغذيه بالإدخال والحالة كل إطار.
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        public const float DodgeDistance = 3.5f;
        private const float RotationSpeedDegrees = 720f;
        private const float AttackTurnDegrees = 480f; // تصويب التحضير: يلحق هدفاً يدور ولا يلتف فوراً
        private const float Gravity = -20f;

        public CharacterStats stats;
        public Transform cameraTransform;

        // يغذيها PlayerAvatar كل إطار
        public Vector2 MoveInput { get; set; }
        public bool SprintActive { get; set; }

        // مغادرة حالة المهارة (كسر توازن مثلاً) تصفّر بقية الاندفاعة —
        // وإلا تسربت لمهارة لاحقة بلا اندفاع (Quake/Flurry).
        public PlayerStateId State
        {
            get => state;
            set
            {
                if (value != PlayerStateId.Skill)
                    skillDashRemaining = 0f;
                if (value != PlayerStateId.AttackLight && value != PlayerStateId.AttackHeavy)
                    attackStep.Cancel();
                state = value;
            }
        }
        private PlayerStateId state = PlayerStateId.Locomotion;

        public float SkillDashRemaining => skillDashRemaining;

        // هدف القفل: عند وجوده يتحول اللاعب لوضع strafe (يواجه الهدف)
        public Transform StrafeTarget { get; set; }

        // أثناء الركوب: الحصان هو من يتحرك — المحرك متجمد تماماً
        public bool Frozen
        {
            get => frozen;
            set
            {
                frozen = value;
                if (value) knockback.Clear(); // لا دفعة مؤجلة تنتظر الترجّل
            }
        }
        private bool frozen;
        public bool IsPushed => knockback.Active;

        // ملف تفادي الدرع: المسافة والمدة تُضربان بمضاعفي الدرع المجهز
        public float DodgeDistanceMultiplier { get; set; } = 1f;
        public float DodgeDurationMultiplier { get; set; } = 1f;

        // أرضية المستنقع تبطئ المشي/الركض/العدو فقط — لا التفادي ولا اندفاعة المهارة
        public float TerrainSpeedMultiplier { get; set; } = 1f;

        private CharacterController controller;
        private Vector3 dodgeDirection;
        private float verticalVelocity;
        private float skillDashRemaining;
        private float skillDashSpeed;
        private float dodgeElapsed;
        private readonly AttackStepLogic attackStep = new AttackStepLogic();
        private readonly Combat.KnockbackLogic knockback = new Combat.KnockbackLogic();

        public Vector3 LastPlanarDirection { get; private set; } = Vector3.forward;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
        }

        // اندفاع مهارة السلاح (اندفاعة قاطعة/شحنة خارقة): للأمام خلال ربع ثانية.
        public void BeginSkillDash(float distance)
        {
            const float dashDuration = 0.25f;
            skillDashRemaining = dashDuration;
            skillDashSpeed = distance / dashDuration;
        }

        // خطوة الضربة: كاملة نحو هدف مقفول أو اتجاه مضغوط، ونصفها من الوقوف الحر.
        public void BeginAttack(float step, Data.AttackTimeline timeline)
        {
            bool aimed = StrafeTarget != null || MoveInput.sqrMagnitude > 0.01f;
            attackStep.Begin(aimed ? step : step * 0.5f, timeline, StopGapFor(StrafeTarget));
        }

        // أمام الأجساد الكبيرة يقف قبل التماس: نصفا القطرين (بحجم الهدف) وشبر.
        public static float StopGapFor(Transform target)
        {
            var body = target != null ? target.GetComponent<CharacterController>() : null;
            return body == null ? AttackStepLogic.StopGap
                : Mathf.Max(AttackStepLogic.StopGap, body.radius * target.localScale.x + 0.4f + 0.2f);
        }

        // دفعة تلقي الضربة أو صدّها
        public void Push(Vector3 direction, float metres) => knockback.Push(direction, metres);

        public const float DrinkSpeedFactor = 0.6f;

        // تفادٍ ينطلق بسرعة ويهدأ: متوسط المعامل 1 فتبقى المسافة كما هي.
        public static float DodgeSpeedFactor(float progress) => 1.6f - 1.2f * Mathf.Clamp01(progress);

        public void BeginDodge()
        {
            dodgeElapsed = 0f;
            knockback.Clear();
            // اتجاه التفادي: اتجاه الإدخال الحالي، وإلا للخلف (مثل السولز)
            Vector3 input = WorldMoveDirection();
            dodgeDirection = input.sqrMagnitude > 0.01f ? input.normalized : transform.forward * -1f;
        }

        private void Update()
        {
            if (Frozen)
                return;

            float dt = Time.deltaTime;
            Vector3 planar = Vector3.zero;

            switch (State)
            {
                case PlayerStateId.Locomotion:
                case PlayerStateId.Block:
                case PlayerStateId.Drink:
                {
                    Vector3 moveDir = WorldMoveDirection();
                    float speed = State == PlayerStateId.Block ? stats.walkSpeed
                        : State == PlayerStateId.Drink ? stats.walkSpeed * DrinkSpeedFactor
                        : SprintActive ? stats.sprintSpeed
                        : stats.runSpeed;
                    planar = moveDir * (speed * TerrainSpeedMultiplier);

                    if (StrafeTarget != null)
                        FaceTowards(StrafeTarget.position - transform.position, dt);
                    else if (moveDir.sqrMagnitude > 0.01f)
                        FaceTowards(moveDir, dt);

                    if (moveDir.sqrMagnitude > 0.01f)
                        LastPlanarDirection = moveDir.normalized;
                    break;
                }
                case PlayerStateId.Dodge:
                {
                    float duration = PlayerBrain.DodgeDuration * DodgeDurationMultiplier;
                    planar = dodgeDirection * (DodgeDistance * DodgeDistanceMultiplier / duration
                        * DodgeSpeedFactor((dodgeElapsed + dt * 0.5f) / duration));
                    dodgeElapsed += dt;
                    break;
                }
                case PlayerStateId.AttackLight:
                case PlayerStateId.AttackHeavy:
                {
                    // تصويب في التحضير فقط، ثم خطوة تقف قبل الهدف المقفول
                    Vector3 toTarget = StrafeTarget != null ? StrafeTarget.position - transform.position : Vector3.zero;
                    toTarget.y = 0f;
                    if (attackStep.CanTurn)
                        FaceTowards(StrafeTarget != null ? toTarget : WorldMoveDirection(), dt, AttackTurnDegrees);
                    float advance = attackStep.Tick(dt, StrafeTarget != null ? toTarget.magnitude : float.MaxValue);
                    // هدف خلف الظهر (بعد تفادٍ يعبره): الخطوة لا تبعدك عنه
                    if (StrafeTarget != null)
                        advance *= Mathf.Clamp01(Vector3.Dot(transform.forward, toTarget.normalized));
                    planar = transform.forward * advance;
                    break;
                }
                // Cast/Stagger/Death: لا حركة أفقية — الالتزام بالحركة
                case PlayerStateId.Skill:
                    if (skillDashRemaining > 0f)
                    {
                        skillDashRemaining -= dt;
                        planar = transform.forward * skillDashSpeed;
                    }
                    break;
            }

            planar += knockback.Tick(dt);

            verticalVelocity = controller.isGrounded ? -1f : verticalVelocity + Gravity * dt;
            Vector3 velocity = planar + Vector3.up * verticalVelocity;
            controller.Move(velocity * dt);
        }

        private Vector3 WorldMoveDirection()
        {
            if (MoveInput.sqrMagnitude < 0.01f)
                return Vector3.zero;

            Vector3 forward = cameraTransform != null ? cameraTransform.forward : Vector3.forward;
            Vector3 right = cameraTransform != null ? cameraTransform.right : Vector3.right;
            forward.y = 0f; right.y = 0f;
            Vector3 dir = forward.normalized * MoveInput.y + right.normalized * MoveInput.x;
            return dir.sqrMagnitude > 1f ? dir.normalized : dir;
        }

        private void FaceTowards(Vector3 direction, float dt, float degreesPerSecond = RotationSpeedDegrees)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
                return;
            Quaternion target = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, degreesPerSecond * dt);
        }
    }
}
