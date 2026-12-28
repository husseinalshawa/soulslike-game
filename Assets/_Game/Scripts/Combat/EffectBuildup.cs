using UnityEngine;

namespace SoulsGame.Combat
{
    // حساب تراكم أثر السلاح على هدف واحد — منطق خالص قابل للاختبار.
    // الحرق: ضرر على نبضات. النزيف والصقيع: عداد يمتلئ بالضربات ثم ينفجر.
    public class EffectBuildup
    {
        public const float Threshold = 100f;
        public const float DecayPerSecond = 6f;
        public const float BurnInterval = 0.5f;
        public const int BurnTicks = 6;

        private float buildup;
        private int burnTicksLeft;
        private float burnTimer;
        private float burnDamage;

        public float Buildup => buildup;
        public bool Burning => burnTicksLeft > 0;
        public bool Idle => !Burning && buildup <= 0f;

        // يعيد true عند امتلاء العداد (ينفجر الأثر الآن ويُصفَّر)
        public bool AddBuildup(float amount)
        {
            buildup += amount;
            if (buildup < Threshold) return false;
            buildup = 0f;
            return true;
        }

        // ضربة جديدة تجدد الحرق ولا تراكمه — لا مضاعفة بالسلاح السريع
        public void Ignite(float damagePerTick)
        {
            burnTicksLeft = BurnTicks;
            burnDamage = damagePerTick;
        }

        // يعيد ضرر الحرق المستحق في هذه التكّة (0 غالباً)
        public float Tick(float dt)
        {
            buildup = Mathf.Max(0f, buildup - DecayPerSecond * dt);
            if (burnTicksLeft <= 0) { burnTimer = 0f; return 0f; }
            burnTimer += dt;
            if (burnTimer < BurnInterval) return 0f;
            burnTimer -= BurnInterval;
            burnTicksLeft--;
            return burnDamage;
        }

        public void Clear()
        {
            buildup = 0f;
            burnTicksLeft = 0;
            burnTimer = 0f;
        }
    }
}
