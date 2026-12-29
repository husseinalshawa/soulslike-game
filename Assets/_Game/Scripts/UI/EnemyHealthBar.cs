using SoulsGame.Enemies;
using SoulsGame.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SoulsGame.UI
{
    // شريط صحة واحد يتبع هدف الـ lock-on الحالي أياً كان (جندي/مرتّل) —
    // البوس مستثنى (له شريطه الكبير)، ويواجه الكاميرا دائماً (billboard).
    public class EnemyHealthBar : MonoBehaviour
    {
        public LockOnSystem lockOn;
        public RectTransform fill;
        public RectTransform trail;
        public Text levelLabel;
        public GameObject root;

        private EnemyAvatar shown;
        private float trailValue = 1f, trailWait, lastPct = 1f;

        // يطبّق الظهور والامتلاء لهدف معيّن ويعيد هل الشريط ظاهر —
        // مفصولة عن LateUpdate لتُختبر في الشيم.
        public bool Refresh(ITargetable target)
        {
            var enemy = target as EnemyAvatar; // البوس ليس EnemyAvatar — يُستبعد
            bool visible = enemy != null && enemy.IsAlive;
            if (root != null)
                root.SetActive(visible);
            if (!visible)
            {
                shown = null;
                return false;
            }

            transform.position = enemy.transform.position + Vector3.up * 1.75f;
            float pct = Mathf.Clamp01(enemy.Damageable.Health.Current / enemy.Damageable.Health.Max);
            if (enemy != shown)
            {
                shown = enemy;
                trailValue = lastPct = pct;
                if (levelLabel != null) levelLabel.text = "Lv " + enemy.tier;
            }
            if (fill != null)
                fill.localScale = new Vector3(pct, 1f, 1f);
            trailValue = ResourceBar.Follow(trailValue, pct, lastPct, ref trailWait, Time.deltaTime);
            lastPct = pct;
            if (trail != null)
                trail.localScale = new Vector3(trailValue, 1f, 1f);
            return true;
        }

        private void LateUpdate()
        {
            if (!Refresh(lockOn != null ? lockOn.CurrentTarget : null))
                return;
            if (Camera.main != null)
                transform.rotation = Quaternion.LookRotation(
                    transform.position - Camera.main.transform.position, Vector3.up);
        }
    }
}
