using System;
using UnityEngine;
using UnityEngine.UI;

namespace SoulsGame.UI
{
    // شاشة "YOU DIED": تظهر عند موت اللاعب، وبعد مهلة قصيرة تستدعي الإعادة.
    public class DeathScreen : MonoBehaviour
    {
        private const float HoldSeconds = 2.6f;

        public GameObject panel;
        public CanvasGroup group;
        public Text label;
        public Action OnRespawnRequested;

        private float remaining = -1f;

        public void Show()
        {
            if (panel != null)
                panel.SetActive(true);
            remaining = HoldSeconds;
            Apply();
        }

        // الكلمة تطفو من العتمة وتقترب ببطء، ثم تغيب قبل العودة
        private void Apply()
        {
            float age = HoldSeconds - remaining;
            if (group != null) group.alpha = Mathf.Clamp01(Mathf.Min(age / 0.9f, remaining / 0.4f));
            if (label != null) label.rectTransform.localScale = Vector3.one * (1f + 0.035f * age);
        }

        private void Update()
        {
            if (remaining < 0f)
                return;

            remaining -= Time.deltaTime;
            Apply();
            if (remaining <= 0f)
            {
                remaining = -1f;
                if (panel != null)
                    panel.SetActive(false);
                OnRespawnRequested?.Invoke();
            }
        }
    }
}
