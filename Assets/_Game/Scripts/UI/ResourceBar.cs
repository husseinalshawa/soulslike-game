using System;
using UnityEngine;
using UnityEngine.UI;

namespace SoulsGame.UI
{
    // شريط مورد: تعبئة فورية، وأثر باهت خلفها يلحق بعد لحظة فيُقرأ حجم الخسارة.
    // طول الشريط يكبر مع الحد الأقصى، ويومض عند رفض فعل لنقص المورد.
    public class ResourceBar : MonoBehaviour
    {
        private const float FlashDuration = 0.25f;
        private const float TrailDelay = 0.45f;

        public RectTransform fill;
        public RectTransform trail;
        public RectTransform tip;
        public Image fillImage;
        public Color baseColor = Color.white;
        public float widthPerPoint;
        public float maxWidth = 640f;

        private Func<float> current;
        private Func<float> max;
        private float flashRemaining, trailValue = -1f, trailWait, lastPct;

        public void Bind(Func<float> currentProvider, Func<float> maxProvider)
        {
            current = currentProvider;
            max = maxProvider;
        }

        public void Flash() => flashRemaining = FlashDuration;

        private void Update()
        {
            if (current == null || max == null || fill == null)
                return;

            float maxValue = max();
            float pct = maxValue > 0f ? Mathf.Clamp01(current() / maxValue) : 0f;
            fill.localScale = new Vector3(pct, 1f, 1f);
            if (widthPerPoint > 0f)
            {
                var rect = (RectTransform)transform;
                float width = Mathf.Min(maxWidth, maxValue * widthPerPoint);
                if (!Mathf.Approximately(rect.sizeDelta.x, width)) rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            }
            if (tip != null)
            {
                tip.anchorMin = new Vector2(pct, 0f); tip.anchorMax = new Vector2(pct, 1f);
                tip.gameObject.SetActive(pct > 0.01f && pct < 0.995f);
            }

            if (trail != null)
            {
                trailValue = Follow(trailValue, pct, lastPct, ref trailWait, Time.deltaTime);
                trail.localScale = new Vector3(trailValue, 1f, 1f);
            }
            lastPct = pct;

            if (fillImage == null) return;
            if (flashRemaining > 0f)
            {
                flashRemaining -= Time.deltaTime;
                fillImage.color = Color.white;
            }
            else fillImage.color = baseColor;
        }

        // الأثر: ينتظر بعد كل خسارة ثم ينزلق نحو القيمة؛ والزيادة تلحقه فوراً
        public static float Follow(float trail, float pct, float last, ref float wait, float dt)
        {
            if (trail < pct) return pct;
            if (pct < last - 0.0005f) wait = TrailDelay;
            if (wait > 0f) { wait -= dt; return trail; }
            return Mathf.MoveTowards(trail, pct, dt * 0.7f);
        }
    }
}
