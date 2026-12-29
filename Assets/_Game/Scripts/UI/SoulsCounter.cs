using System;
using UnityEngine;
using UnityEngine.UI;

namespace SoulsGame.UI
{
    // عداد الأرواح: الرقم يجري نحو قيمته، والمكسب يظهر فوقه لحظة.
    public class SoulsCounter : MonoBehaviour
    {
        public Text label;
        public Text gainLabel;
        public Image glow;

        private Func<int> provider;
        private int target = -1;
        private float shown, gain, gainLeft;

        public void Bind(Func<int> soulsProvider) => provider = soulsProvider;

        private void Update()
        {
            if (provider == null || label == null)
                return;
            int value = provider();
            if (target < 0) shown = target = value;
            if (value != target)
            {
                if (value > target) { gain += value - target; gainLeft = 1.8f; }
                target = value;
            }
            gainLeft -= Time.unscaledDeltaTime;
            if (gainLeft <= 0f) gain = 0f;
            float step = Mathf.Max(60f, Mathf.Abs(target - shown) * 5f) * Time.unscaledDeltaTime;
            shown = Mathf.MoveTowards(shown, target, step);
            label.text = Mathf.RoundToInt(shown).ToString();
            if (gainLabel != null) gainLabel.text = gain > 0f ? "+" + gain.ToString("0") : "";
            if (glow != null) { var c = glow.color; c.a = 0.18f + 0.5f * Mathf.Clamp01(gainLeft); glow.color = c; }
        }
    }
}
