using System.Collections.Generic;
using SoulsGame.Data;
using UnityEngine;

namespace SoulsGame.Combat
{
    // يطبّق أثر سلاح اللاعب على كل ضربة سلاح تنقص صحة عدو.
    public class WeaponEffects : MonoBehaviour
    {
        public const float BleedHealthFraction = 0.08f;
        public const float BleedMaxDamage = 160f; // سقف ضد الزعماء
        public const float FrostPoiseDamage = 45f;

        public Hitbox hitbox;
        public Damageable owner;
        public System.Func<WeaponData> currentWeapon;

        // للعرض: (الهدف، الأثر، هل هو انفجار العداد)
        public event System.Action<Damageable, WeaponEffect, bool> Applied;

        private readonly Dictionary<Damageable, EffectBuildup> active = new Dictionary<Damageable, EffectBuildup>();
        private readonly List<Damageable> scratch = new List<Damageable>();

        private void Start()
        {
            if (hitbox != null) hitbox.Landed += OnLanded;
        }

        private void OnDestroy()
        {
            if (hitbox != null) hitbox.Landed -= OnLanded;
        }

        public void OnLanded(Damageable target, DamagePacket packet)
        {
            var w = currentWeapon?.Invoke();
            if (w == null || w.effect == WeaponEffect.None) return;

            if (w.effect == WeaponEffect.Leech)
            {
                if (owner != null) owner.Health.Heal(packet.HealthDamage * w.effectPower);
                Applied?.Invoke(target, w.effect, false);
                return;
            }
            if (target.Health.IsDead) return;

            if (!active.TryGetValue(target, out var state))
                active[target] = state = new EffectBuildup();

            if (w.effect == WeaponEffect.Burn)
            {
                state.Ignite(w.effectPower);
                Applied?.Invoke(target, w.effect, false);
                return;
            }
            bool burst = state.AddBuildup(w.effectPower);
            Applied?.Invoke(target, w.effect, burst);
            if (!burst) return;
            float damage = Mathf.Min(BleedMaxDamage, target.Health.Max * BleedHealthFraction);
            target.ApplyDamage(w.effect == WeaponEffect.Bleed
                ? new DamagePacket(damage, 0f, transform.position, true)
                : new DamagePacket(damage * 0.5f, FrostPoiseDamage, transform.position));
        }

        private void Update() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            if (active.Count == 0) return;
            scratch.Clear();
            scratch.AddRange(active.Keys);
            foreach (var target in scratch)
            {
                if (target == null || target.Health.IsDead) { active.Remove(target); continue; }
                var state = active[target];
                float burn = state.Tick(dt);
                // العدو عاد كاملاً (راحة/إحياء): لا يحترق من نزال سابق
                if (burn > 0f && target.Health.Current >= target.Health.Max) { active.Remove(target); continue; }
                if (burn > 0f) target.ApplyDamage(new DamagePacket(burn, 0f, transform.position, true));
                if (state.Idle) active.Remove(target);
            }
        }
    }
}
