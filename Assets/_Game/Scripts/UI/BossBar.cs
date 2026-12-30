using SoulsGame.Enemies;
using UnityEngine;
using UnityEngine.UI;

namespace SoulsGame.UI
{
    // بار البوس العريض أسفل وسط الشاشة — يظهر مع بدء المعركة فقط.
    // عام على أي بوس عبر مزوّدين (الحارس أو الصدى).
    public class BossBar : MonoBehaviour
    {
        public GameObject root;
        public RectTransform fill;
        public Text nameLabel;

        public System.Func<bool> FightActive;
        public System.Func<float> HealthPercent;

        public void Bind(BossAvatar boss)
        {
            FightActive = () => boss.FightActive;
            HealthPercent = () =>
                boss.Damageable.Health.Current / boss.Damageable.Health.Max;
        }

        public void Bind(EchoAvatar echo)
        {
            FightActive = () => echo.FightActive;
            HealthPercent = () =>
                echo.Damageable.Health.Current / echo.Damageable.Health.Max;
        }

        public void Bind(KnightAvatar knight)
        {
            FightActive = () => knight.FightActive;
            HealthPercent = () =>
                knight.Damageable.Health.Current / knight.Damageable.Health.Max;
        }

        private void LateUpdate()
        {
            if (FightActive == null || root == null)
                return;

            bool visible = FightActive();
            root.SetActive(visible);
            if (!visible)
                return;

            if (fill != null)
                fill.localScale = new Vector3(Mathf.Clamp01(HealthPercent()), 1f, 1f);
        }
    }
}
