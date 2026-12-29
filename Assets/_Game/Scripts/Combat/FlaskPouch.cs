using System;

namespace SoulsGame.Combat
{
    // قارورة الدم: جرعات محدودة تُملأ عند الراحة أو العودة من الموت. الشرب التزام
    // مكشوف (PlayerBrain) — القرار الأصعب في كل نزال: أشرب الآن أم أضرب؟
    public class FlaskPouch
    {
        public const int DefaultCharges = 3;
        public const float HealFraction = 0.4f; // من الصحة القصوى — تبقى نافعة مع كل مستوى

        public int Max { get; private set; } = DefaultCharges;
        public int Charges { get; private set; } = DefaultCharges;

        public event Action Changed;

        public bool TryUse()
        {
            if (Charges <= 0) return false;
            Charges--;
            Changed?.Invoke();
            return true;
        }

        public void Refill()
        {
            Charges = Max;
            Changed?.Invoke();
        }
    }
}
