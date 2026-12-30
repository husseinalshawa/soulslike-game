using System;
using System.Collections.Generic;
using SoulsGame.Player;
using SoulsGame.Progression;
using UnityEngine;
using UnityEngine.UI;

namespace SoulsGame.UI
{
    // قائمة رفع المستوى عند الراحة: الأرواح، المستوى، ثلاث إحصائيات بأزرار +،
    // وتكلفة المستوى التالي. تقفل إدخال القتال وهي مفتوحة.
    public class LevelUpMenu : MonoBehaviour
    {
        public GameObject panel;
        public Text header;
        public Text vigorValue;
        public Text enduranceValue;
        public Text strengthValue;
        public Text mindValue;
        public Button vigorButton;
        public Button enduranceButton;
        public Button strengthButton;
        public Button mindButton;

        // صفحة السفر: صف لكل موقع مكتشف غير الحالي
        public GameObject statsPage;
        public GameObject travelPage;
        public Button travelButton;
        public Button[] siteButtons;
        public Text[] siteLabels;

        private PlayerAvatar player;
        private Func<List<int>> destinations;
        private Func<int, string> nameOf;
        private Action<int> travel;
        private List<int> shownSites = new List<int>();

        public bool IsOpen => panel != null && panel.activeSelf;

        public void Initialize(PlayerAvatar playerAvatar)
        {
            player = playerAvatar;
            vigorButton.onClick.AddListener(() => Buy(StatId.Vigor));
            enduranceButton.onClick.AddListener(() => Buy(StatId.Endurance));
            strengthButton.onClick.AddListener(() => Buy(StatId.Strength));
            mindButton.onClick.AddListener(() => Buy(StatId.Mind));
        }

        public void BindTravel(Func<List<int>> destinationIds, Func<int, string> siteName, Action<int> onTravel)
        {
            destinations = destinationIds;
            nameOf = siteName;
            travel = onTravel;
            travelButton.onClick.AddListener(() => ShowTravel(true));
            for (int i = 0; i < siteButtons.Length; i++)
            {
                int row = i;
                siteButtons[i].onClick.AddListener(() => ChooseSite(row));
            }
        }

        public void ShowTravel(bool on)
        {
            if (statsPage == null || travelPage == null)
                return;
            shownSites = on && destinations != null ? destinations() : new List<int>();
            for (int i = 0; i < siteButtons.Length; i++)
            {
                bool used = i < shownSites.Count;
                siteButtons[i].gameObject.SetActive(used);
                if (used) siteLabels[i].text = nameOf(shownSites[i]);
            }
            statsPage.SetActive(!on);
            travelPage.SetActive(on);
        }

        public void ChooseSite(int row)
        {
            if (row < shownSites.Count)
                travel?.Invoke(shownSites[row]);
        }

        public void Open()
        {
            panel.SetActive(true);
            ShowTravel(false);
            if (travelButton != null)
                travelButton.gameObject.SetActive(destinations != null && destinations().Count > 0);
            player.InputLocked = true;
            Enemies.EnemyAvatar.AggroSuppressed = true; // لا اعتداء والقائمة مفتوحة
            Refresh();
        }

        public void Close()
        {
            panel.SetActive(false);
            player.InputLocked = false;
            Enemies.EnemyAvatar.AggroSuppressed = false;
        }

        private void Buy(StatId stat)
        {
            if (player.Progression.TryLevelUp(stat, player.Wallet))
            {
                player.ApplyProgression();
                Refresh();
            }
        }

        private void Refresh()
        {
            if (player == null || header == null)
                return;
            var p = player.Progression;
            header.text = $"Level {p.Level}   Souls {player.Wallet.Current}   Next: {p.NextLevelCost}";
            vigorValue.text = $"Vigor {p.GetStat(StatId.Vigor)}  (+12 HP)";
            enduranceValue.text = $"Endurance {p.GetStat(StatId.Endurance)}  (+6 ST)";
            strengthValue.text = $"Strength {p.GetStat(StatId.Strength)}  (+2 DMG)";
            mindValue.text = $"Mind {p.GetStat(StatId.Mind)}  (+5 FP)";

            bool affordable = player.Wallet.Current >= p.NextLevelCost;
            vigorButton.interactable = affordable;
            enduranceButton.interactable = affordable;
            strengthButton.interactable = affordable;
            mindButton.interactable = affordable;
        }
    }
}
