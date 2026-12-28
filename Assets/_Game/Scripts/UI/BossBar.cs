using SoulsGame.Enemies;
using UnityEngine;
using UnityEngine.UI;

namespace SoulsGame.UI
{
    // بار البوس العريض أسفل وسط الشاشة — يظهر مع بدء المعركة فقط،
    // باسم الزعيم الذي تقاتله الآن (حارس الساحة أو أحد زعماء العالم).
    public class BossBar : MonoBehaviour
    {
        public BossAvatar boss;
        public BossAvatar[] others;
        public GameObject root;
        public RectTransform fill;
        public Text nameLabel;

        private static readonly Color CalmFill = new Color(0.65f, 0.55f, 0.2f);
        private static readonly Color EnragedFill = new Color(0.8f, 0.16f, 0.08f);
        private Image fillImage;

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
                return;

            float pct = Mathf.Clamp01(active.Damageable.Health.Current / active.Damageable.Health.Max);
            if (fill != null)
            {
                fill.localScale = new Vector3(pct, 1f, 1f);
                if (fillImage == null) fillImage = fill.GetComponent<Image>();
                if (fillImage != null) fillImage.color = active.Brain.Phase == 2 ? EnragedFill : CalmFill;
            }
            if (nameLabel != null) nameLabel.text = active.DisplayName;
        }
    }
}
