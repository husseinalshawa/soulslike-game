using SoulsGame.Combat;
using SoulsGame.Player;
using SoulsGame.Progression;
using UnityEngine;
using UnityEngine.UI;

namespace SoulsGame.UI
{
    // قائمة رفع المستوى عند الراحة: لكل صفة قيمتها وأثر النقطة التالية قبل
    // شرائها. تقفل إدخال القتال وهي مفتوحة.
    public class LevelUpMenu : MonoBehaviour
    {
        public static readonly StatId[] Stats = { StatId.Vigor, StatId.Mind, StatId.Endurance, StatId.Strength };

        public GameObject panel;
        public Text levelLabel, soulsLabel, costLabel;
        public Text[] values, effects;
        public Button[] buttons;
        public Button closeButton;

        private PlayerAvatar player;

        public bool IsOpen => panel != null && panel.activeSelf;

        public void Initialize(PlayerAvatar playerAvatar)
        {
            player = playerAvatar;
            for (int i = 0; i < Stats.Length; i++)
            {
                var stat = Stats[i];
                buttons[i].onClick.AddListener(() => Buy(stat));
            }
        }

        public void Open()
        {
            panel.SetActive(true);
            player.InputLocked = true;
            Enemies.EnemyAvatar.AggroSuppressed = true; // لا اعتداء والقائمة مفتوحة
            Refresh();
            HudBuilder.Select(buttons[0].interactable ? buttons[0] : closeButton);
        }

        public void Close()
        {
            panel.SetActive(false);
            player.InputLocked = false;
            Enemies.EnemyAvatar.AggroSuppressed = false;
        }

        public void Buy(StatId stat)
        {
            if (!player.Progression.TryLevelUp(stat, player.Wallet)) return;
            player.ApplyProgression();
            Refresh();
            if (!buttons[0].interactable) HudBuilder.Select(closeButton);
        }

        private string Effect(StatId stat)
        {
            var p = player.Progression;
            var d = player.progressionData;
            switch (stat)
            {
                case StatId.Vigor: return Step("Health", p.MaxHealth, d.vigorHpPerPoint);
                case StatId.Mind: return Step("Focus", p.MaxFocus, d.mindFocusPerPoint);
                case StatId.Endurance: return Step("Stamina", p.MaxStamina, d.enduranceStaminaPerPoint);
                default: return Step("Attack", player.CurrentAttackDamage(AttackType.Light), d.strengthDamagePerPoint);
            }
        }

        private static string Step(string label, float now, float gain) =>
            $"{label}  {now:0}  <color=#8FBF7A>+{gain:0}</color>";

        private void Refresh()
        {
            if (player == null || levelLabel == null)
                return;
            var p = player.Progression;
            bool affordable = player.Wallet.Current >= p.NextLevelCost;
            levelLabel.text = $"Level {p.Level}";
            soulsLabel.text = player.Wallet.Current.ToString();
            costLabel.text = p.NextLevelCost.ToString();
            costLabel.color = affordable ? UiArt.Bone : new Color(0.85f, 0.32f, 0.26f);
            for (int i = 0; i < Stats.Length; i++)
            {
                values[i].text = p.GetStat(Stats[i]).ToString();
                effects[i].text = Effect(Stats[i]);
                buttons[i].interactable = affordable;
            }
        }
    }
}
