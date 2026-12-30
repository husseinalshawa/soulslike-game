using System.Collections.Generic;

namespace SoulsGame.Progression
{
    // ترقية الأسلحة: درجة لكل سلاح باسمه، تُشترى بأحجار وأرواح عند الراحة.
    // منطق خالص — الدرجة تضرب ضرر السلاح نفسه لا مكافأة القوة ولا التعزيز.
    public class WeaponUpgrades
    {
        public const int MaxLevel = 3;
        public const float DamagePerLevel = 0.1f;
        private static readonly int[] SoulCosts = { 400, 900, 1800 };

        private readonly Dictionary<string, int> levels = new Dictionary<string, int>();

        public int Stones { get; private set; }
        public IReadOnlyDictionary<string, int> Levels => levels;

        public int LevelOf(string weapon) =>
            weapon != null && levels.TryGetValue(weapon, out int level) ? level : 0;

        public float Multiplier(string weapon) => 1f + DamagePerLevel * LevelOf(weapon);

        // كلفة الوصول إلى الدرجة level (1..MaxLevel)
        public static int StoneCost(int level) => level;
        public static int SoulCost(int level) => SoulCosts[level - 1];

        public bool CanUpgrade(string weapon, SoulsWallet wallet)
        {
            int next = LevelOf(weapon) + 1;
            return next <= MaxLevel && Stones >= StoneCost(next) && wallet.Current >= SoulCost(next);
        }

        public bool TryUpgrade(string weapon, SoulsWallet wallet)
        {
            if (string.IsNullOrEmpty(weapon) || !CanUpgrade(weapon, wallet))
                return false;
            int next = LevelOf(weapon) + 1;
            wallet.TrySpend(SoulCost(next));
            Stones -= StoneCost(next);
            levels[weapon] = next;
            return true;
        }

        public void AddStones(int count)
        {
            if (count > 0) Stones += count;
        }

        // من الحفظ: القيم التالفة تُقصّ إلى المسموح.
        public void Restore(int stones, IEnumerable<KeyValuePair<string, int>> saved)
        {
            Stones = System.Math.Max(0, stones);
            levels.Clear();
            foreach (var pair in saved)
                if (!string.IsNullOrEmpty(pair.Key) && pair.Value > 0)
                    levels[pair.Key] = System.Math.Min(MaxLevel, pair.Value);
        }
    }
}
