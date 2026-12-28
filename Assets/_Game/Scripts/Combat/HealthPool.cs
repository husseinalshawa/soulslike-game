using System;

namespace SoulsGame.Combat
{
    public class HealthPool
    {
        public float Max { get; private set; }
        public float Current { get; private set; }
        public bool IsDead { get; private set; }

        public event Action Died;

        public HealthPool(float max)
        {
            Max = max;
            Current = max;
        }

        // رفع المستوى: حد أقصى جديد مع ملء كامل (يحدث عند الراحة فقط).
        // لا يُحيي ميتاً — الإحياء الرسمي عبر ResetToFull وحده.
        public void SetMax(float newMax)
        {
            Max = newMax;
            Current = newMax;
        }

        public void TakeDamage(float amount)
        {
            if (IsDead)
                return;

            Current = Math.Max(0f, Current - amount);
            if (Current <= 0f)
            {
                IsDead = true;
                Died?.Invoke();
            }
        }

        // استعادة جزئية (سلاح ممتص) — لا تُحيي ميتاً ولا تتجاوز السقف
        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f)
                return;
            Current = Math.Min(Max, Current + amount);
        }

        public void ResetToFull()
        {
            Current = Max;
            IsDead = false;
        }
    }
}
