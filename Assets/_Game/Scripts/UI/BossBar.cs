using SoulsGame.Enemies;
using UnityEngine;
using UnityEngine.UI;

namespace SoulsGame.UI
{
    // بار البوس العريض أسفل وسط الشاشة — يظهر مع بدء المعركة فقط،
    // باسم الزعيم الذي تقاتله الآن (حارس الساحة أو أحد زعماء العالم)،
    // ومعه مجموع الضرر المتتالي الذي ألحقته به للتو.
    public class BossBar : MonoBehaviour
    {
        public BossAvatar boss;
        public BossAvatar[] others;
        public GameObject root;
        public RectTransform fill;
        public RectTransform trail;
        public Text nameLabel;
        public Text damageLabel;

        private static readonly Color CalmFill = new Color(0.62f, 0.1f, 0.07f);
        private static readonly Color EnragedFill = new Color(0.95f, 0.3f, 0.06f);
        private Image fillImage;
        private BossAvatar shown;
        private float trailValue = 1f, trailWait, lastPct = 1f, lastHealth, tally, tallyLeft;

        private BossAvatar ActiveBoss()
        {
            if (boss != null && boss.FightActive) return boss;
            if (others != null)
                foreach (var other in others)
                    if (other != null && other.FightActive) return other;
            return null;
        }

        private void LateUpdate()
        {
            if (root == null)
                return;

            var active = ActiveBoss();
            root.SetActive(active != null);
            if (active == null)
            {
                shown = null;
                return;
            }

            float health = active.Damageable.Health.Current;
            float pct = Mathf.Clamp01(health / active.Damageable.Health.Max);
            if (active != shown)
            {
                shown = active; trailValue = lastPct = pct; lastHealth = health; tally = tallyLeft = 0f;
            }
            if (fill != null)
            {
                fill.localScale = new Vector3(pct, 1f, 1f);
                if (fillImage == null) fillImage = fill.GetComponent<Image>();
                if (fillImage != null)
                    fillImage.color = active.Brain.Phase == 2
                        ? Color.Lerp(EnragedFill, CalmFill, 0.35f + 0.35f * Mathf.Sin(Time.time * 4f)) : CalmFill;
            }
            trailValue = ResourceBar.Follow(trailValue, pct, lastPct, ref trailWait, Time.deltaTime);
            if (trail != null) trail.localScale = new Vector3(trailValue, 1f, 1f);
            lastPct = pct;

            if (health < lastHealth) { tally += lastHealth - health; tallyLeft = 1.6f; }
            lastHealth = health;
            tallyLeft -= Time.deltaTime;
            if (tallyLeft <= 0f) tally = 0f;
            if (damageLabel != null) damageLabel.text = tally >= 1f ? tally.ToString("0") : "";
            if (nameLabel != null) nameLabel.text = active.DisplayName;
        }
    }
}
