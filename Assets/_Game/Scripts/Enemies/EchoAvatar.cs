using System;
using SoulsGame.Combat;
using SoulsGame.Data;
using SoulsGame.Player;
using UnityEngine;

namespace SoulsGame.Enemies
{
    // غلاف «صدى الجوقة»: يترجم EchoBrain إلى حركة وضرر — طعنة مزدوجة عبر
    // الـ hitbox، اندفاعة تندفع بالجسد نحو اللاعب، وموجة جرس نصف قطرية
    // (نمط أرضية الحارس: تمر عبر ApplyDamage فتحترم i-frames).
    [RequireComponent(typeof(Damageable))]
    public class EchoAvatar : MonoBehaviour, ITargetable, IBossFight
    {
        private const float TurnSpeedDegrees = 240f; // أرشق من الحارس
        private const float WaveRadius = 5f;
        private const float ThrustLungeSpeed = 18f;
        private const float StaggerPoiseMultiplier = 1.5f;
        private const float StaggerPoiseWindowSeconds = 10f;

        public static readonly Color PhaseTwoTint = new Color(0.35f, 0.65f, 1f);

        public CharacterStats stats;
        public Hitbox weaponHitbox;
        public Transform player;
        public Damageable playerDamageable;

        public EchoBrain Brain { get; } = new EchoBrain();
        public Damageable Damageable { get; private set; }
        public bool DefeatedForever { get; private set; }
        public bool FightActive =>
            Brain.CurrentState != EchoStateId.Dormant && Brain.CurrentState != EchoStateId.Dead;

        public event Action Defeated;
        public event Action WaveLanded; // الموجة أصابت فعلاً — اهتزاز كبير

        private CharacterController controller;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;
        private float poiseWindowRemaining;
        private Feel.HitFlash flash;
        private Renderer bodyRenderer;
        private Color baseTint = Color.white;

        private void Awake()
        {
            Damageable = GetComponent<Damageable>();
            controller = GetComponent<CharacterController>();
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;

            Brain.HitboxOpen += OnHitboxOpen;
            Brain.HitboxClose += () =>
            {
                if (weaponHitbox != null) weaponHitbox.Deactivate();
            };
            Brain.StaggerEnded += () => poiseWindowRemaining = StaggerPoiseWindowSeconds;

            Damageable.PoiseBroken += () => Brain.NotifyPoiseBroken();
            Damageable.Damaged += _ =>
                Brain.NotifyHealthRatio(Damageable.Health.Current / Damageable.Health.Max);
            Damageable.Died += OnDied;

            // وميض الإصابة كبقية الأعداء — بلون الصدى الشاحب
            flash = gameObject.AddComponent<Feel.HitFlash>();
            bodyRenderer = GetComponent<Renderer>();
            if (bodyRenderer != null) baseTint = bodyRenderer.material.color;
            flash.target = bodyRenderer;
            flash.owner = Damageable;
            SetTint(baseTint);
            Damageable.Damaged += _ => flash.Begin();
            Brain.PhaseChanged += () => SetTint(PhaseTwoTint);
        }

        // لون الجسد ولون عودة الوميض معاً — وإلا محا أول وميض توهج الطور.
        private void SetTint(Color tint)
        {
            flash.baseColor = tint;
            if (bodyRenderer != null) bodyRenderer.material.color = tint;
        }

        private (float damage, float poise) PacketFor(EchoAttack attack) => attack switch
        {
            EchoAttack.Slash => (28f, 20f),
            EchoAttack.Thrust => (45f, 35f),
            _ => (30f, 25f) // Wave
        };

        private void OnHitboxOpen(EchoAttack attack)
        {
            var (damage, poise) = PacketFor(attack);
            var packet = new DamagePacket(damage, poise, transform.position);

            if (attack == EchoAttack.Wave)
            {
                if (playerDamageable != null && player != null &&
                    Vector3.Distance(transform.position, player.position) <= WaveRadius)
                {
                    float before = playerDamageable.Health.Current;
                    playerDamageable.ApplyDamage(packet);
                    if (playerDamageable.Health.Current < before)
                        WaveLanded?.Invoke();
                }
                return;
            }

            if (weaponHitbox != null)
                weaponHitbox.Activate(packet);
        }

        private void OnDied()
        {
            Brain.NotifyDied();
            DefeatedForever = true;
            if (weaponHitbox != null) weaponHitbox.Deactivate();
            var bodyCollider = GetComponent<Collider>();
            if (bodyCollider != null) bodyCollider.enabled = false;
            var renderer = GetComponent<Renderer>();
            if (renderer != null) renderer.material.color = new Color(0.1f, 0.12f, 0.18f);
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
            Brain.Tick(dt, toPlayer.magnitude);

            switch (Brain.CurrentState)
            {
                case EchoStateId.Approach:
                    if (toPlayer.sqrMagnitude > 0.01f)
                    {
                        Vector3 dir = toPlayer.normalized;
                        if (controller != null && controller.enabled)
                            controller.SimpleMove(dir * stats.runSpeed);
                        FaceTowards(dir, dt);
                    }
                    break;
                case EchoStateId.Windup:
                    FaceTowards(toPlayer, dt); // الإعلان يتعقب بالدوران فقط
                    break;
                case EchoStateId.Active:
                    // الاندفاعة الخارقة تدفع الجسد نحو اللاعب خلال نافذتها
                    if (Brain.CurrentAttack == EchoAttack.Thrust &&
                        controller != null && controller.enabled &&
                        toPlayer.sqrMagnitude > 0.25f)
                        controller.SimpleMove(toPlayer.normalized * ThrustLungeSpeed);
                    break;
                // Recovery/Stagger/Dead: ملتزم
            }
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
