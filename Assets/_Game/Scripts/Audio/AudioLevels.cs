using System;
using UnityEngine;

namespace SoulsGame.Audio
{
    public enum AudioChannel { Master, Music, Effects }

    // مستويات الصوت من قائمة الإيقاف، بعشر درجات، محفوظة بين الجلسات.
    public static class AudioLevels
    {
        public const int Steps = 10;

        private static readonly int[] Defaults = { 9, 8, 9 };
        private static readonly int[] levels = { -1, -1, -1 };

        public static event Action Changed;

        private static string Key(AudioChannel c) => "souls.audio." + c;

        public static int Get(AudioChannel c)
        {
            int i = (int)c;
            if (levels[i] < 0) levels[i] = Mathf.Clamp(PlayerPrefs.GetInt(Key(c), Defaults[i]), 0, Steps);
            return levels[i];
        }

        public static void Set(AudioChannel c, int level)
        {
            level = Mathf.Clamp(level, 0, Steps);
            if (Get(c) == level) return;
            levels[(int)c] = level;
            PlayerPrefs.SetInt(Key(c), level);
            Changed?.Invoke();
        }

        public static void Step(AudioChannel c, int direction) => Set(c, Get(c) + Math.Sign(direction));

        // الأذن تسمع لوغاريتمياً: منحنى يهبط أسرع من الدرجة أقرب لتدرج متساوٍ
        public static float Gain(AudioChannel c)
        {
            float t = Get(c) / (float)Steps;
            return Mathf.Pow(t, 1.5f);
        }
    }
}
