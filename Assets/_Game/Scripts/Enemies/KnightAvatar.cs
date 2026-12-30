using System;
using SoulsGame.Combat;
using SoulsGame.Data;
using SoulsGame.Player;
using UnityEngine;

namespace SoulsGame.Enemies
{
    // غلاف «فارس الرماد»: جذر بمقياس 1 يحمل المتحكم والصحة، وتحته سرج (saddle) يميل
    // حين يشب الحصان، عليه الحصان وجسد الفارس. الحركة راكباً محسوبة هنا داخل دائرة
    // الساحة المستوية لا بالفيزياء: الانقضاض لا يعلق باللاعب ولا يخرج من السياج.
    [RequireComponent(typeof(Damageable))]
    public class KnightAvatar : MonoBehaviour, ITargetable, IBossFight
    {
        public const float SeatHeight = 1.35f, FootHeight = 0.2f; // الفارس أطول من بشر بخُمس
        private const float EdgeMargin = 1.8f;
        private const float RetreatSpeed = 10f;
        private const float ChargeHitRadius = 1.7f;   // عرض الحصان + اللاعب
        private const float MountedTurn = 160f, FootTurn = 260f;
        private const float RecoveryBlind = 1f;       // الحصان لا يستدير فور توقفه
        private const float ThrustLunge = 12f, StepIn = 5f, StopAt = 1.7f;
        private const float StaggerPoiseMultiplier = 1.5f;
        private const float StaggerPoiseWindowSeconds = 10f;

        public static readonly Color PhaseTwoTint = new Color(0.5f, 0.29f, 0.23f);
        private static readonly Color DeadTint = new Color(0.12f, 0.11f, 0.11f);

        public CharacterStats stats;
        public Hitbox weaponHitbox;
        public Transform player;
        public Damageable playerDamageable;
        public Transform saddle;
        public Transform rider;
        public Transform horse;
        public GameObject horseHurtbox;
        public Renderer bodyRenderer;
        public Vector3 arenaCenter;
        public float arenaRadius = 20f;

        public KnightBrain Brain { get; } = new KnightBrain();
        public Damageable Damageable { get; private set; }
        public bool DefeatedForever { get; private set; }
        public bool HorseFallen { get; private set; }
        public bool FightActive =>
            Brain.CurrentState != KnightStateId.Dormant && Brain.CurrentState != KnightStateId.Dead;

        public event Action Defeated;
        public event Action HeavyLanded; // انقضاض أو دوس أصاب فعلاً — اهتزاز كبير
        public event Action HorseFell;

        private CharacterController controller;
        private Feel.HitFlash flash;
        private Color baseTint = Color.white;
        private Vector3 spawnPosition, horseSeat;
        private Quaternion spawnRotation;
        private Vector3 chargeDirection;
        private bool chargeSpent;
        private float stateTime, rear, poiseWindowRemaining;

        private void Awake()
        {
            Damageable = GetComponent<Damageable>();
            controller = GetComponent<CharacterController>();
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            if (horse != null) horseSeat = horse.localPosition;

            Brain.HitboxOpen += OnHitboxOpen;
            Brain.HitboxClose += () =>
            {
                if (weaponHitbox != null) weaponHitbox.Deactivate();
            };
            Brain.StaggerEnded += () => poiseWindowRemaining = StaggerPoiseWindowSeconds;
            Brain.StateChanged += OnStateChanged;
            Brain.PhaseChanged += () =>
            {
                DropHorse();
                SetTint(PhaseTwoTint);
            };

            flash = gameObject.AddComponent<Feel.HitFlash>();
            if (bodyRenderer != null) baseTint = bodyRenderer.material.color;
            flash.target = bodyRenderer;
            flash.owner = Damageable;
            SetTint(baseTint);

            Damageable.PoiseBroken += () => Brain.NotifyPoiseBroken();
            Damageable.Damaged += _ =>
                Brain.NotifyHealthRatio(Damageable.Health.Current / Damageable.Health.Max);
            Damageable.Damaged += _ => flash.Begin();
            Damageable.Died += OnDied;
            SitUp();
        }

        private void SetTint(Color tint)
        {
            flash.baseColor = tint;
            if (bodyRenderer != null) bodyRenderer.material.color = tint;
        }

        private static bool Rides(KnightStateId state, KnightAttack attack) =>
            state == KnightStateId.Retreat ||
            (state == KnightStateId.Active && attack == KnightAttack.Charge);

        private void OnStateChanged(KnightStateId state)
        {
            stateTime = 0f;
            // أثناء الجري لا جسد صلب: يمر بجانب اللاعب بدل أن يعلق به
            if (controller != null && state != KnightStateId.Dead)
                controller.enabled = !Rides(state, Brain.CurrentAttack);
        }

        private Vector3 ToPlayer()
        {
            Vector3 to = player.position - transform.position;
            to.y = 0f;
            return to;
        }

        private void OnHitboxOpen(KnightAttack attack)
        {
            var def = KnightBrain.Def(attack);
            var packet = new DamagePacket(def.Damage, def.Poise, transform.position);
            switch (attack)
            {
                case KnightAttack.Charge:
                    Vector3 to = player != null ? ToPlayer() : transform.forward;
                    chargeDirection = to.sqrMagnitude > 0.01f ? to.normalized : transform.forward;
                    chargeSpent = false;
                    transform.rotation = Quaternion.LookRotation(chargeDirection, Vector3.up);
                    break;
                case KnightAttack.Trample:
                    if (player != null && ToPlayer().magnitude <= def.MaxRange)
                        Trample(packet);
                    break;
                default:
                    if (weaponHitbox != null) weaponHitbox.Activate(packet);
                    break;
            }
        }

        private void Trample(DamagePacket packet)
        {
            if (playerDamageable == null)
                return;
            float before = playerDamageable.Health.Current;
            playerDamageable.ApplyDamage(packet);
            if (playerDamageable.Health.Current < before)
                HeavyLanded?.Invoke();
        }

        // ---- الحصان ----

        private void DropHorse()
        {
            if (HorseFallen)
                return;
            HorseFallen = true;
            if (horseHurtbox != null) horseHurtbox.SetActive(false);
            rear = 0f;
            if (saddle != null) saddle.localRotation = Quaternion.identity;
            if (rider != null) rider.localPosition = new Vector3(0f, FootHeight, 0f);
            if (horse != null)
            {
                // يبقى حيث سقط والفارس يمشي عنه
                horse.SetParent(null, true);
                horse.position = transform.position + transform.right * -1.1f + Vector3.up * -0.62f;
                horse.rotation = transform.rotation * Quaternion.Euler(0f, 0f, 84f);
            }
            HorseFell?.Invoke();
        }

        private void SitUp()
        {
            HorseFallen = false;
            if (horseHurtbox != null) horseHurtbox.SetActive(true);
            if (rider != null) rider.localPosition = new Vector3(0f, SeatHeight, 0f);
            if (horse == null)
                return;
            horse.SetParent(saddle != null ? saddle : transform, false);
            horse.localPosition = horseSeat;
            horse.localRotation = Quaternion.identity;
        }

        // ---- المعركة ----

        private void OnDied()
        {
            Brain.NotifyDied();
            DropHorse(); // ضربة واحدة قاتلة وهو راكب: لا حصان واقف بلا فارس
            DefeatedForever = true;
            if (weaponHitbox != null) weaponHitbox.Deactivate();
            if (controller != null) controller.enabled = false;
            SetTint(DeadTint);
            Defeated?.Invoke();
        }

        // من الحفظ: مهزوم من قبل — لا جثة ولا جائزة ولا حدث.
        public void RestoreDefeated()
        {
            DefeatedForever = true;
            gameObject.SetActive(false);
        }

        public void BeginFight() => Brain.Activate();

        public void ResetFight()
        {
            if (DefeatedForever)
                return;
            Brain.ResetFight();
            SetTint(baseTint);
            Damageable.ResetToFull();
            Damageable.Poise.SetThresholdMultiplier(1f);
            poiseWindowRemaining = 0f;
            if (weaponHitbox != null) weaponHitbox.Deactivate();
            if (controller != null) controller.enabled = false;
            transform.position = spawnPosition;
            transform.rotation = spawnRotation;
            if (controller != null) controller.enabled = true;
            SitUp();
        }

        // ITargetable
        public Vector3 Position => transform.position + Vector3.up * (HorseFallen ? 1.2f : 1.6f);
        public bool IsAlive => Damageable != null && !Damageable.Health.IsDead;

        private void OnEnable() => LockOnSystem.Register(this);
        private void OnDisable() => LockOnSystem.Unregister(this);

        private void Update() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            if (player == null || dt <= 0f)
                return;

            if (poiseWindowRemaining > 0f)
            {
                Damageable.Poise.SetThresholdMultiplier(StaggerPoiseMultiplier);
                poiseWindowRemaining -= dt;
                if (poiseWindowRemaining <= 0f)
                    Damageable.Poise.SetThresholdMultiplier(1f);
            }

            stateTime += dt;
            Vector3 toPlayer = ToPlayer();
            Brain.Tick(dt, toPlayer.magnitude);
            if (Brain.Mounted) RideOn(toPlayer, dt);
            else WalkOn(toPlayer, dt);
        }

        private void RideOn(Vector3 toPlayer, float dt)
        {
            float lift = 0f;
            switch (Brain.CurrentState)
            {
                case KnightStateId.Windup:
                    FaceTowards(toPlayer, MountedTurn, dt);
                    lift = Brain.CurrentAttack == KnightAttack.Trample ? -34f : -7f; // يشب، أو يتحفز
                    break;
                case KnightStateId.Active:
                    if (Brain.CurrentAttack == KnightAttack.Charge) Charge(dt);
                    else lift = 8f;
                    break;
                case KnightStateId.Retreat:
                    Retreat(toPlayer, dt);
                    break;
                case KnightStateId.Recovery:
                    if (stateTime > RecoveryBlind) FaceTowards(toPlayer, MountedTurn, dt);
                    break;
            }
            rear = Mathf.Lerp(rear, lift, 1f - 1f / (1f + (lift > 0f ? 26f : 9f) * dt));
            if (saddle != null) saddle.localRotation = Quaternion.Euler(rear, 0f, 0f);
        }

        private void Charge(float dt)
        {
            Vector3 from = transform.position;
            bool inside = Ride(chargeDirection, KnightBrain.ChargeSpeed, dt);
            Vector3 travelled = transform.position - from;

            // أقرب نقطة على مسار هذا الإطار: السرعة العالية لا تقفز فوق اللاعب
            Vector3 toPlayer = player.position - from;
            toPlayer.y = 0f;
            float along = Mathf.Clamp(Vector3.Dot(toPlayer, chargeDirection), 0f, travelled.magnitude);
            Vector3 gap = toPlayer - chargeDirection * along;
            if (!chargeSpent && gap.magnitude <= ChargeHitRadius)
            {
                chargeSpent = true; // محاولة واحدة: من تفادى نجا
                var def = KnightBrain.Def(KnightAttack.Charge);
                Trample(new DamagePacket(def.Damage, def.Poise, from));
            }
            if (Vector3.Dot(ToPlayer(), chargeDirection) < 0f)
                Brain.NotifyChargePassed();
            if (!inside)
                Brain.NotifyChargeBlocked();
        }

        // إلى الجهة المقابلة من الساحة: مسافة تكفي لانقضاض مقروء
        private void Retreat(Vector3 toPlayer, float dt)
        {
            Vector3 out_ = arenaCenter - player.position;
            out_.y = 0f;
            if (out_.sqrMagnitude < 4f) out_ = toPlayer * -1f;
            Vector3 goal = arenaCenter + out_.normalized * (arenaRadius - EdgeMargin - 1.5f);
            Vector3 to = goal - transform.position;
            to.y = 0f;
            if (to.magnitude < 0.6f)
            {
                Brain.NotifyRetreatDone();
                return;
            }
            Vector3 direction = to.normalized;
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(direction, Vector3.up), 420f * dt);
            Ride(direction, RetreatSpeed, dt);
        }

        // false = بلغ حد الساحة
        private bool Ride(Vector3 direction, float speed, float dt)
        {
            Vector3 next = transform.position + direction * (speed * dt);
            Vector3 fromCenter = next - arenaCenter;
            fromCenter.y = 0f;
            float limit = arenaRadius - EdgeMargin;
            bool inside = fromCenter.magnitude <= limit;
            if (!inside)
            {
                Vector3 edge = arenaCenter + fromCenter.normalized * limit;
                next = new Vector3(edge.x, next.y, edge.z);
            }
            transform.position = next;
            return inside;
        }

        private void WalkOn(Vector3 toPlayer, float dt)
        {
            switch (Brain.CurrentState)
            {
                case KnightStateId.Approach:
                    Walk(toPlayer, stats.runSpeed);
                    FaceTowards(toPlayer, FootTurn, dt);
                    break;
                case KnightStateId.Windup:
                    FaceTowards(toPlayer, FootTurn, dt);
                    break;
                case KnightStateId.Active:
                    Walk(toPlayer, Brain.CurrentAttack == KnightAttack.Thrust ? ThrustLunge : StepIn);
                    break;
            }
        }

        private void Walk(Vector3 toPlayer, float speed)
        {
            if (controller != null && controller.enabled && toPlayer.magnitude > StopAt)
                controller.SimpleMove(toPlayer.normalized * speed);
        }

        private void FaceTowards(Vector3 direction, float degreesPerSecond, float dt)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
                return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(direction.normalized, Vector3.up), degreesPerSecond * dt);
        }
    }
}
