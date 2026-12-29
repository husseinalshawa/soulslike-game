using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulsGame.Audio
{
    // كتالوج أصوات اللعبة: لكل حدث اسم ومجموعة مقاطع بديلة وإعدادات مزج.
    // يملؤه SoundBankBuilder من مجلد Art/Audio ويُحمّل من Resources.
    public class SoundBank : ScriptableObject
    {
        public const string ResourcePath = "SoundBank";

        [Serializable]
        public class Cue
        {
            public string id;
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume = 1f;
            [Range(0f, 0.5f)] public float pitchJitter = 0.06f;
            public float reach = 40f;      // المسافة التي يتلاشى عندها الصوت (متر)
            public float cooldown = 0.03f; // أقصر فاصل بين تشغيلين لنفس الاسم
            public int priority = 128;     // 0 الأهم — لا يُسرق صوته عند الازدحام
        }

        public Cue[] cues = Array.Empty<Cue>();

        private Dictionary<string, Cue> byId;

        public Cue Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (byId == null)
            {
                byId = new Dictionary<string, Cue>();
                foreach (var c in cues) byId[c.id] = c;
            }
            return byId.TryGetValue(id, out var cue) ? cue : null;
        }

        private void OnValidate() => byId = null;

        public static SoundBank Load() => Resources.Load<SoundBank>(ResourcePath);
    }
}
