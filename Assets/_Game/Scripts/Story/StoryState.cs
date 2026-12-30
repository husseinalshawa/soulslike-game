using System;
using System.Collections.Generic;

namespace SoulsGame.Story
{
    // أعلام تقدم القصة — تُرفع ولا تُنزل أبداً (القصة تمشي للأمام فقط).
    public enum StoryFlag
    {
        CaveDiscovered,
        ChapelDiscovered,
        BossDefeated,
        BellFound,
        BellReturned,
        AshCarried,
        AshPlaced,
        EchoDefeated, // المرحلة 7: نوم «صدى الجوقة»
        KnightDefeated // المرحلة 9: سقوط «فارس الرماد» ونصف المفتاح
    }

    // مخزن الأعلام: الأنظمة ترفع، خطوط المهام تقرأ، والحدث يُعلم المهتمين.
    public class StoryState
    {
        private readonly HashSet<StoryFlag> flags = new HashSet<StoryFlag>();

        public event Action<StoryFlag> FlagChanged;

        public bool IsSet(StoryFlag flag) => flags.Contains(flag);

        // استعادة من الحفظ: صامتة — لا أجراس ولا لافتات لما حدث من قبل.
        public void Restore(StoryFlag flag) => flags.Add(flag);

        public void Set(StoryFlag flag)
        {
            if (!flags.Add(flag))
                return; // علم مرفوع لا يطلق الحدث ثانية
            FlagChanged?.Invoke(flag);
        }
    }
}
