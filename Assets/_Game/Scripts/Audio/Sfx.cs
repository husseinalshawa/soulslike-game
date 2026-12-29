using System.Collections.Generic;
using UnityEngine;

namespace SoulsGame.Audio
{
    // مشغّل المؤثرات: مجمّع مصادر ثابت (لا إنشاء أثناء القتال) يختار مقطعاً مختلفاً
    // كل مرة ويسرق الأقل أهمية عند الازدحام. بلا نسخة حية كل النداءات صامتة،
    // فمنطق اللعبة والاختبارات لا يحتاجان صوتاً.
    public class Sfx : MonoBehaviour
    {
        public const int WorldVoices = 28;
        public const int FlatVoices = 8;

        public static Sfx Instance { get; private set; }

        // آخر ما طُلب — تقرؤه الاختبارات
        public static event System.Action<string> Played;

        private class Voice
        {
            public AudioSource source;
            public int priority;
            public float endsAt;
        }

        private struct Pending { public string id; public Vector3 position; public float at, volume, pitch; }

        private SoundBank bank;
        private readonly List<Voice> world = new List<Voice>();
        private readonly List<Voice> flat = new List<Voice>();
        private readonly List<Pending> later = new List<Pending>();
        private readonly Dictionary<string, float> lastAt = new Dictionary<string, float>();
        private readonly Dictionary<string, int> lastClip = new Dictionary<string, int>();

        public SoundBank Bank => bank;

        public static Sfx Create(SoundBank bank)
        {
            if (bank == null) return null;
            if (Instance != null) Destroy(Instance.gameObject);
            var s = new GameObject("Sfx").AddComponent<Sfx>();
            s.bank = bank;
            for (int i = 0; i < WorldVoices; i++) s.world.Add(s.MakeVoice(true));
            for (int i = 0; i < FlatVoices; i++) s.flat.Add(s.MakeVoice(false));
            Instance = s;
            return s;
        }

        private Voice MakeVoice(bool spatial)
        {
            var go = new GameObject(spatial ? "Voice" : "FlatVoice");
            go.transform.SetParent(transform, false);
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = spatial ? 1f : 0f;
            a.dopplerLevel = 0f;
            a.rolloffMode = AudioRolloffMode.Custom;
            a.minDistance = 3f;
            // قريب كامل، ثم هبوط سريع وذيل طويل خافت يصل إلى الصفر عند المدى
            a.SetCustomCurve(AudioSourceCurveType.CustomRolloff, Falloff);
            a.spread = spatial ? 40f : 0f;
            a.reverbZoneMix = spatial ? 1f : 0f;
            a.ignoreListenerPause = !spatial; // أصوات القوائم تُسمع والعالم متوقف
            return new Voice { source = a };
        }

        public static readonly AnimationCurve Falloff = new AnimationCurve(
            new Keyframe(0f, 1f, 0f, 0f), new Keyframe(0.1f, 1f, 0f, -2.6f), new Keyframe(0.3f, 0.52f, -1.5f, -1.5f),
            new Keyframe(0.6f, 0.17f, -0.7f, -0.7f), new Keyframe(1f, 0f, -0.15f, 0f));

        private void OnDestroy() { if (Instance == this) Instance = null; }

        // ---- النداءات ----

        public static void At(string id, Vector3 position, float volume = 1f, float pitch = 1f) =>
            Instance?.Play(id, position, volume, pitch, true);

        // بلا مكان: واجهة، أو شيء يخص اللاعب نفسه
        public static void Flat(string id, float volume = 1f, float pitch = 1f) =>
            Instance?.Play(id, Vector3.zero, volume, pitch, false);

        public static void Later(string id, Vector3 position, float delay, float volume = 1f, float pitch = 1f) =>
            Instance?.later.Add(new Pending { id = id, position = position, at = Time.time + delay, volume = volume, pitch = pitch });

        private void Play(string id, Vector3 position, float volume, float pitch, bool spatial)
        {
            var cue = bank.Find(id);
            if (cue == null || cue.clips == null || cue.clips.Length == 0) return;
            float now = Time.unscaledTime;
            if (lastAt.TryGetValue(id, out float at) && now - at < cue.cooldown) return;
            if (spatial)
            {
                var ear = Ear;
                if (ear != null && (ear.position - position).sqrMagnitude > cue.reach * cue.reach) return;
            }
            var voice = Free(spatial ? world : flat, cue.priority, now);
            if (voice == null) return;
            lastAt[id] = now;

            var s = voice.source;
            s.Stop();
            s.clip = Pick(cue);
            s.pitch = Mathf.Clamp(pitch * (1f + Random.Range(-cue.pitchJitter, cue.pitchJitter)), 0.3f, 2.5f);
            s.volume = Mathf.Clamp01(cue.volume * volume) * AudioLevels.Gain(AudioChannel.Effects);
            s.maxDistance = cue.reach;
            s.priority = cue.priority;
            if (spatial) s.transform.position = position;
            s.Play();
            voice.priority = cue.priority;
            voice.endsAt = now + s.clip.length / s.pitch;
            Played?.Invoke(id);
        }

        // مقطع غير الذي سُمع آخر مرة — التكرار الحرفي يفضح التسجيل
        private AudioClip Pick(SoundBank.Cue cue)
        {
            int n = cue.clips.Length;
            int i = Random.Range(0, n);
            if (n > 1 && lastClip.TryGetValue(cue.id, out int last) && i == last) i = (i + 1 + Random.Range(0, n - 1)) % n;
            lastClip[cue.id] = i;
            return cue.clips[i];
        }

        private static Voice Free(List<Voice> pool, int priority, float now)
        {
            Voice victim = null;
            foreach (var v in pool)
            {
                if (now >= v.endsAt) return v;
                if (v.priority < priority) continue; // أهم من القادم
                if (victim == null || v.priority > victim.priority || (v.priority == victim.priority && v.endsAt < victim.endsAt)) victim = v;
            }
            return victim;
        }

        private Transform ear;
        private Transform Ear
        {
            get
            {
                if (ear == null && Camera.main != null) ear = Camera.main.transform;
                return ear;
            }
        }

        private void Update()
        {
            for (int i = later.Count - 1; i >= 0; i--)
            {
                if (Time.time < later[i].at) continue;
                var p = later[i];
                later.RemoveAt(i);
                Play(p.id, p.position, p.volume, p.pitch, true);
            }
        }
    }
}
