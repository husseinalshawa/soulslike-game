using UnityEngine;
using UnityEngine.UI;

namespace SoulsGame.UI
{
    // إشعار قصير (اكتشاف موقع راحة، غنيمة، لافتة نصر) يظهر ويختفي بنعومة.
    // إن ذكر قطعة عتاد لها أيقونة ظهرت الأيقونة معه.
    public class Toast : MonoBehaviour
    {
        public float holdSeconds = 2f;
        public float fadeSeconds = 0.3f;

        public Text label;
        public CanvasGroup group;
        public Image icon;
        public float growth; // لافتات كبيرة تتمدد ببطء وهي ظاهرة

        private float remaining = -1f, age;

        public void Show(string message)
        {
            if (label == null)
                return;
            label.text = message;
            label.gameObject.SetActive(true);
            remaining = holdSeconds + fadeSeconds;
            age = 0f;
            if (icon != null)
            {
                int colon = message.IndexOf(": ", System.StringComparison.Ordinal);
                var sprite = colon > 0 ? UiArt.Icon(message.Substring(colon + 2)) : null;
                icon.sprite = sprite;
                icon.enabled = sprite != null;
            }
            Apply();
        }

        private void Apply()
        {
            float a = Mathf.Clamp01(Mathf.Min(age / fadeSeconds, remaining / fadeSeconds));
            if (group != null) group.alpha = a;
            if (growth > 0f) label.rectTransform.localScale = Vector3.one * (1f + growth * age);
        }

        private void Update()
        {
            if (remaining < 0f)
                return;
            remaining -= Time.deltaTime;
            age += Time.deltaTime;
            Apply();
            if (remaining <= 0f)
            {
                remaining = -1f;
                if (group != null) group.alpha = 0f;
                if (label != null)
                    label.gameObject.SetActive(false);
            }
        }
    }
}
