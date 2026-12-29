using SoulsGame.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SoulsGame.UI
{
    // قائمة الإيقاف (Esc / Start): يتجمد العالم، وفيها حساسية الكاميرا
    // وقائمة الأزرار والخروج. لا تُفتح فوق العنوان أو الحوار أو الموت.
    public class PauseMenu : MonoBehaviour
    {
        public GameLoop loop;
        public GameObject panel;
        public Button firstButton;
        public Text sensitivityLabel;
        public Text[] volumeLabels; // بترتيب AudioChannel
        public Text statusLabel;

        public bool IsOpen => panel != null && panel.activeSelf;

        private bool CanOpen =>
            loop != null && loop.player != null && !loop.player.Damageable.Health.IsDead && !loop.Dialogue.IsActive &&
            (loop.titleScreen == null || !loop.titleScreen.IsOpen) && (loop.levelUpMenu == null || !loop.levelUpMenu.IsOpen);

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (IsOpen || !CanOpen) return;
            panel.SetActive(true);
            loop.player.InputLocked = true;
            Time.timeScale = 0f;
            Refresh();
            HudBuilder.Select(firstButton);
        }

        public void Close()
        {
            if (!IsOpen) return;
            panel.SetActive(false);
            loop.player.InputLocked = false;
            Time.timeScale = 1f;
        }

        public void ChangeSensitivity(int direction)
        {
            loop.titleScreen?.AdjustSensitivity(direction);
            Refresh();
        }

        public void ChangeVolume(Audio.AudioChannel channel, int direction)
        {
            Audio.AudioLevels.Step(channel, direction);
            Refresh();
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void Refresh()
        {
            if (sensitivityLabel != null && loop.titleScreen != null)
                sensitivityLabel.text = loop.titleScreen.Logic.Sensitivity.ToString("0.00");
            for (int i = 0; volumeLabels != null && i < volumeLabels.Length; i++)
                volumeLabels[i].text = Audio.AudioLevels.Get((Audio.AudioChannel)i).ToString();
            if (statusLabel != null)
                statusLabel.text = $"Level {loop.player.Progression.Level}     Souls {loop.player.Wallet.Current}";
        }

        private void Update()
        {
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            bool toggle = (keys != null && keys.escapeKey.wasPressedThisFrame) || (pad != null && pad.startButton.wasPressedThisFrame);
            bool back = pad != null && pad.buttonEast.wasPressedThisFrame;
            if (!toggle && !back) return;
            if (loop != null && loop.levelUpMenu != null && loop.levelUpMenu.IsOpen) loop.levelUpMenu.Close();
            else if (IsOpen) Close();
            else if (toggle) Open();
        }

        private void OnDestroy()
        {
            if (IsOpen) Time.timeScale = 1f;
        }
    }
}
