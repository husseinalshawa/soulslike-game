using System;
using SoulsGame.Combat;
using SoulsGame.Data;
using SoulsGame.Player;
using UnityEngine;

namespace SoulsGame.Enemies
{
    // غلاف «حارس الساحة»: يعيد استخدام Damageable/Hitbox، ويترجم BossBrain
    // إلى حركة وضرر. الضربة الأرضية (Slam) نصف قطرية حول البوس.
    [RequireComponent(typeof(Damageable))]
    public class BossAvatar : MonoBehaviour, ITargetable
    {
        private const float TurnSpeedDegrees = 180f;
        private const float StaggerPoiseMultiplier = 1.5f;
        private const float StaggerPoiseWindowSeconds = 10f;

        public CharacterStats stats;
        public Hitbox weaponHitbox;
        public Transform player;
        public Damageable playerDamageable;

        public BossProfile profile; // null = حارس الساحة بجدوله الأصلي
        public BossBrain Brain { get; private set; }
        public string DisplayName => profile != null ? profile.DisplayName : "ARENA WARDEN";
        public Damageable Damageable { get; private set; }
        public bool DefeatedForever { get; private set; }
        public bool FightActive =>
            Brain.CurrentState != BossStateId.Dormant && Brain.CurrentState != BossStateId.Dead;

        public event Action Defeated;
        public event Action SlamLanded; // الأرضية الدائرية أصابت فعلاً — اهتزاز كبير
        public event Action<BossMove> MoveReleased; // لحظة خروج الضربة — مؤثرات العرض

        private CharacterController controller;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;
        private float poiseWindowRemaining;
        private Vector3 leapTarget;

        private void Awake()
        {
            Damageable = GetComponent<Damageable>();
            controller = GetComponent<CharacterController>();
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            Brain = new BossBrain(profile);

            Brain.HitboxOpen += OnHitboxOpen;
            Brain.StateChanged += state =>
            {
                // القفزة تلتزم بموضع اللاعب لحظة الانطلاق — التفادي بعدها ينجح
                if (state == BossStateId.Active && player != null) leapTarget = player.position;
            };
            Brain.HitboxClose += () =>
            {
                if (weaponHitbox != null) weaponHitbox.Deactivate();
            };
            Brain.StaggerEnded += () => poiseWindowRemaining = StaggerPoiseWindowSeconds;

            Damageable.PoiseBroken += () => Brain.NotifyPoiseBroken();
            Damageable.Died += OnDied;

            var flash = gameObject.AddComponent<Feel.HitFlash>();
            var bossRenderer = GetComponent<Renderer>();
            flash.target = bossRenderer;
            flash.baseColor = bossRenderer != null ? bossRenderer.material.color : Color.white;
            flash.owner = Damageable;
            Damageable.Damaged += _ =>
            {
                flash.Begin();
                Brain.NotifyHealth(Damageable.Health.Current / Damageable.Health.Max);
            };
        }

        private void OnHitboxOpen(BossAttack attack)
        {
            var move = Brain.CurrentMove;
            var packet = new DamagePacket(move.Damage * Brain.DamageMultiplier, move.Poise, transform.position);
            MoveReleased?.Invoke(move);

            if (move.Projectiles > 0)
            {
                LaunchVolley(move, packet);
                return;
            }

            if (move.Radius > 0f)
            {
                // نصف قطرية: الابتعاد هو النجاة — لكنها تمر عبر ApplyDamage
                // فتحترم i-frames والصد ككل ضربة أخرى
                if (playerDamageable != null && player != null &&
                    Vector3.Distance(transform.position, player.position) <= move.Radius)
                {
                    float before = playerDamageable.Health.Current;
                    playerDamageable.ApplyDamage(packet);
                    if (playerDamageable.Health.Current < before)
                        SlamLanded?.Invoke();
                }
                return;
            }

            if (weaponHitbox != null)
                weaponHitbox.Activate(packet);
        }

        private void LaunchVolley(BossMove move, DamagePacket packet)
        {
            Vector3 forward = transform.forward;
            Vector3 origin = transform.position + forward * (0.8f * transform.localScale.z);
            if (player != null) origin.y = player.position.y + 0.1f;
            var volley = new HitRegistry();
            for (int i = 0; i < move.Projectiles; i++)
            {
                float angle = (i - (move.Projectiles - 1) * 0.5f) * move.SpreadDegrees;
                BossProjectile.Launch(profile != null ? profile.Id : BossLibrary.Warden, origin,
                    Quaternion.Euler(0f, angle, 0f) * forward, move.ProjectileSpeed, 26f, packet, player, playerDamageable, volley);
            }
        }

        private void OnDied()
        {
            Brain.NotifyDied();
            DefeatedForever = true;
            if (weaponHitbox != null) weaponHitbox.Deactivate();
            var bodyCollider = GetComponent<Collider>();
            if (bodyCollider != null) bodyCollider.enabled = false;
            var renderer = GetComponent<Renderer>();
            if (renderer != null) renderer.material.color = new Color(0.12f, 0.1f, 0.14f);
            Defeated?.Invoke();
        }

        // يبدأ المعركة (يستدعيه جدار الضباب أو الاختبارات).
        public void BeginFight() => Brain.Activate();

        public void ResetFight()
        {
            if (DefeatedForever)
                return;
            Brain.ResetFight();
            Damageable.ResetToFull();
            Damageable.Poise.SetThresholdMultiplier(1f);
            poiseWindowRemaining = 0f;
            if (weaponHitbox != null) weaponHitbox.Deactivate();

            var bodyCollider = GetComponent<Collider>();
            if (bodyCollider != null) bodyCollider.enabled = false;
            transform.position = spawnPosition;
            transform.rotation = spawnRotation;
            if (bodyCollider != null) bodyCollider.enabled = true;
        }

        // ITargetable
        public Vector3 Position => transform.position + Vector3.up * 1.5f;
        public bool IsAlive => Damageable != null && !Damageable.Health.IsDead;

        private void OnEnable() => LockOnSystem.Register(this);
        private void OnDisable() => LockOnSystem.Unregister(this);

        private void Update()
        {
            if (player == null)
                return;

            float dt = Time.deltaTime;

            if (poiseWindowRemaining > 0f)
            {
                Damageable.Poise.SetThresholdMultiplier(StaggerPoiseMultiplier);
                poiseWindowRemaining -= dt;
                if (poiseWindowRemaining <= 0f)
                    Damageable.Poise.SetThresholdMultiplier(1f);
            }

            Vector3 toPlayer = player.position - transform.position;
            toPlayer.y = 0f;
            TickOpenWorld(toPlayer.magnitude);
            Brain.Tick(dt, toPlayer.magnitude);

            switch (Brain.CurrentState)
            {
                case BossStateId.Approach:
                    if (toPlayer.sqrMagnitude > 0.01f)
                    {
                        Vector3 dir = toPlayer.normalized;
                        if (controller != null && controller.enabled)
                            controller.SimpleMove(dir * stats.runSpeed);
                        FaceTowards(dir, dt);
                    }
                    break;
                case BossStateId.Windup:
                    FaceTowards(toPlayer, dt); // الإعلان يتعقب بالدوران فقط
                    break;
                case BossStateId.Active:
                    DashDuringActive(dt);
                    break;
                // Recovery/Stagger/Dead: ملتزم
            }
        }

        // زعماء العالم المفتوح: يستيقظون بالاقتراب، ويعودون كاملين إن ابتعد اللاعب
        private void TickOpenWorld(float distance)
        {
            if (profile == null || profile.AggroRange <= 0f || DefeatedForever)
                return;
            bool playerDead = playerDamageable != null && playerDamageable.Health.IsDead;
            if (!FightActive)
            {
                if (distance <= profile.AggroRange && !EnemyAvatar.AggroSuppressed && !playerDead)
                    BeginFight();
                return;
            }
            Vector3 home = player.position - spawnPosition;
            home.y = 0f;
            if (!playerDead && home.magnitude > profile.LeashRange)
                ResetFight();
        }

        // الاندفاع والقفزة: الجسد يتحرك مع الضربة، ويتوقف عند جسد اللاعب
        private void DashDuringActive(float dt)
        {
            var move = Brain.CurrentMove;
            if (move.Dash <= 0f || controller == null || !controller.enabled)
                return;
            Vector3 to = (move.Attack == BossAttack.Leap ? leapTarget : transform.position + transform.forward * 5f) - transform.position;
            to.y = 0f;
            float speed = move.Dash / move.ActivePhase;
            if (move.Attack == BossAttack.Leap && to.magnitude < speed * dt + 0.2f)
                return;
            controller.SimpleMove(to.normalized * speed);
        }

        private void FaceTowards(Vector3 direction, float dt)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
                return;
            Quaternion target = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, TurnSpeedDegrees * dt);
        }
    }
}
