using System;

namespace SoulsGame.Combat
{
    // قوارير العلاج: عدد محدود يمتلئ بالراحة، وسعته تكبر بشظايا العالم.
    public class FlaskPool
    {
        public const int StartingMax = 3;
        public const int Cap = 5;
        public const float HealFraction = 0.45f; // من الصحة القصوى: تكبر مع Vigor

        public int Max { get; private set; }
        public int Charges { get; private set; }

        public FlaskPool(int max = StartingMax)
        {
            Max = Math.Min(Cap, Math.Max(0, max));
            Charges = Max;
        }

        public bool TryUse()
        {
            if (Charges <= 0)
                return false;
            Charges--;
            return true;
        }

        public void Refill() => Charges = Max;

        public void Grow()
        {
            Max = Math.Min(Cap, Max + 1);
            Refill();
        }
    }
}
