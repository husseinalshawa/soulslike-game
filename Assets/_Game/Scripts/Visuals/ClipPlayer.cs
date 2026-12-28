using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace SoulsGame.Visuals
{
    // مشغّل حركات بلا Animator Controller: تلاشٍ بين حركتين، وزمن الحركة نحكمه
    // نحن. بهذا تُمطّ كل ضربة لتقع لحظتها الحقيقية داخل نافذة الضرر في المنطق.
    public sealed class ClipPlayer
    {
        private struct Slot
        {
            public AnimationClipPlayable playable;
            public CharacterCatalog.Move move;
            public float time;      // ثواني منذ البدء (بزمن اللعبة)
            public float speed;     // للحركات الحرة
            public bool timed;      // ضربة مقسمة: إعلان/فعل/استراحة
            public float windup, active, recovery;
        }

        private readonly PlayableGraph graph;
        private readonly AnimationMixerPlayable mixer;
        private Slot current, previous;
        private float fade = 1f, fadeDuration = 0.15f;
        private int currentInput;

        public string CurrentId => current.move?.id;

        public ClipPlayer(Animator animator, string name)
        {
            graph = PlayableGraph.Create(name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            mixer = AnimationMixerPlayable.Create(graph, 2);
            AnimationPlayableOutput.Create(graph, "Pose", animator).SetSourcePlayable(mixer);
            graph.Play();
        }

        public void Destroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }

        // حركة حرة (سكون/مشي). إعادة طلب نفس الحركة تغيّر السرعة فقط.
        public void Loop(CharacterCatalog.Move move, float speed, float fadeSeconds = 0.2f)
        {
            if (move == null) return;
            if (current.move == move && !current.timed) { current.speed = speed; return; }
            Begin(move, fadeSeconds);
            current.speed = speed;
            // المشية تبدأ من طور الخطوة السابقة — لا قفزة قدم بين المشي والركض
            if (previous.move != null && !previous.timed && previous.move.clip.isLooping && move.clip.isLooping)
                current.time = Mathf.Repeat(previous.time / previous.move.clip.length, 1f) * move.clip.length;
        }

        public void Once(CharacterCatalog.Move move, float seconds, float fadeSeconds = 0.08f)
        {
            if (move == null) return;
            Begin(move, fadeSeconds);
            current.speed = move.clip.length / Mathf.Max(0.05f, seconds);
        }

        // ضربة: [0..strikeStart] تملأ الإعلان، ونافذة الضربة تملأ الفعل، والباقي الاستراحة
        public void Strike(CharacterCatalog.Move move, float windup, float active, float recovery, float fadeSeconds = 0.1f)
        {
            if (move == null) return;
            Begin(move, fadeSeconds);
            current.timed = true;
            current.windup = Mathf.Max(0.02f, windup);
            current.active = Mathf.Max(0.05f, active);
            current.recovery = Mathf.Max(0.05f, recovery);
        }

        private void Begin(CharacterCatalog.Move move, float fadeSeconds)
        {
            int next = 1 - currentInput;
            if (previous.playable.IsValid())
            {
                graph.Disconnect(mixer, next);
                previous.playable.Destroy();
            }
            previous = current;
            current = new Slot { move = move, playable = AnimationClipPlayable.Create(graph, move.clip), speed = 1f };
            current.playable.SetApplyFootIK(false);
            current.playable.SetSpeed(0f); // الزمن يُكتب يدوياً في Tick
            graph.Connect(current.playable, 0, mixer, next);
            currentInput = next;
            fadeDuration = Mathf.Max(0.01f, fadeSeconds);
            fade = previous.move == null ? 1f : 0f;
            Apply();
        }

        public void Tick(float dt)
        {
            if (current.move == null) return;
            current.time += dt * (current.timed ? 1f : current.speed);
            if (previous.move != null && fade < 1f)
                previous.time += dt * (previous.timed ? 1f : previous.speed);
            fade = Mathf.Min(1f, fade + dt / fadeDuration);
            Apply();
        }

        private void Apply()
        {
            current.playable.SetTime(ClipTime(current));
            if (previous.playable.IsValid()) previous.playable.SetTime(ClipTime(previous));
            float w = Mathf.SmoothStep(0f, 1f, fade);
            mixer.SetInputWeight(currentInput, previous.move == null ? 1f : w);
            mixer.SetInputWeight(1 - currentInput, previous.move == null ? 0f : 1f - w);
        }

        private static double ClipTime(Slot s)
        {
            float length = s.move.clip.length;
            if (!s.timed)
                return s.move.clip.isLooping ? Mathf.Repeat(s.time, length) : Mathf.Clamp(s.time, 0f, length - 0.001f);
            return Mathf.Clamp(MapStrike(s.time, s.windup, s.active, s.recovery,
                s.move.strikeStart, s.move.strikeEnd, length), 0f, length - 0.001f);
        }

        // منفصلة لتُختبر: زمن المنطق ← زمن الحركة
        public static float MapStrike(float t, float windup, float active, float recovery,
            float strikeStart, float strikeEnd, float length)
        {
            if (t < windup)
            {
                // تباطؤ عند قمة السحب ثم انطلاق: الإعلان يُقرأ
                float k = t / windup;
                return strikeStart * (1f - (1f - k) * (1f - k));
            }
            t -= windup;
            if (t < active) return Mathf.Lerp(strikeStart, strikeEnd, t / active);
            t -= active;
            return Mathf.Lerp(strikeEnd, length, Mathf.Clamp01(t / recovery));
        }
    }
}
