using System;
using UnityEngine;
using UnityEngine.UI;

namespace SoulsGame.UI
{
    // عداد القوارير بجانب الأشرطة: أحمر ممتلئ، رمادي فارغ، ويومض عند شربة بلا قارورة.
    public class FlaskCounter : MonoBehaviour
    {
        private const float FlashDuration = 0.35f;
        public static readonly Color Full = new Color(0.8f, 0.2f, 0.13f);
        public static readonly Color Empty = new Color(0.3f, 0.27f, 0.25f);

        public Image flask;
        public Text label;

        private Func<int> charges;
        private int shown = -1;
        private float flashRemaining;

        public void Bind(Func<int> provider) => charges = provider;

        public void Flash() => flashRemaining = FlashDuration;

        private void Update() => Refresh(Time.deltaTime);

        public void Refresh(float dt)
        {
            if (charges == null)
                return;
            int now = charges();
            if (now != shown)
            {
                shown = now;
                label.text = now.ToString();
            }
            if (flashRemaining > 0f)
                flashRemaining -= dt;
            flask.color = flashRemaining > 0f ? new Color(1f, 0.45f, 0.35f) : now > 0 ? Full : Empty;
        }
    }
}
