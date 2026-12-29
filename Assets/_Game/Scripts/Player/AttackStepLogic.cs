using SoulsGame.Data;
using UnityEngine;

namespace SoulsGame.Player
{
    // خطوة الضربة: الجسد يتقدم مع السلاح في آخر التحضير وأول النافذة الحية،
    // ويقف قبل الهدف بمسافة ثابتة. منطق خالص — المحرك يضرب السرعة في اتجاه الوجه.
    public class AttackStepLogic
    {
        // من مركز اللاعب إلى مركز الهدف: داخل مدى أقصر سلاح (خنجران) وخارج التصاق الأجساد
        public const float StopGap = 1.1f;
        private const float StartInWindup = 0.45f; // ثبات أول التحضير يُبقي الإعلان مقروءاً

        private float elapsed;
        private float windup;
        private float start;
        private float end;
        private float speed;
        private float stopGap = StopGap;
        private bool active;

        // التوجيه مسموح في التحضير فقط؛ الضربة الحية التزام
        public bool CanTurn => active && elapsed < windup;

        public void Begin(float distance, AttackTimeline timeline, float stopAt = StopGap)
        {
            stopGap = stopAt;
            elapsed = 0f;
            windup = timeline.windup;
            start = timeline.windup * StartInWindup;
            end = timeline.windup + timeline.active * 0.5f;
            speed = end > start ? distance / (end - start) : 0f;
            active = true;
        }

        public void Cancel() => active = false;

        // متوسط السرعة (م/ث) خلال هذا الإطار؛ gap = المسافة الأفقية إلى الهدف (∞ بلا هدف).
        public float Tick(float dt, float gap)
        {
            if (!active || dt <= 0f)
                return 0f;
            float from = Mathf.Max(elapsed, start);
            elapsed += dt;
            float inside = Mathf.Min(elapsed, end) - from;
            if (elapsed >= end)
                active = false;
            if (inside <= 0f)
                return 0f;
            return Mathf.Min(speed * inside, Mathf.Max(0f, gap - stopGap)) / dt;
        }
    }
}
