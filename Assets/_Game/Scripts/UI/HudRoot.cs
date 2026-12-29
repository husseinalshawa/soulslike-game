using SoulsGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SoulsGame.UI
{
    // ينسّق الشاشة كلها: يخفي شرائط اللعب فوق القوائم والعنوان، يحمرّ أطرافها
    // عند الإصابة والخطر، يعرض زر التفاعل المتاح، ويحرر مؤشر الفأرة للقوائم فقط.
    public class HudRoot : MonoBehaviour
    {
        public const float DangerHealth = 0.3f;

        public GameLoop loop;
        public CanvasGroup vitals;
        public Image wound;
        public CanvasGroup promptGroup;
        public Text promptKey, promptText;
        public RectTransform lockMarker;
        public Text levelLabel;

        public static bool UsingGamepad { get; private set; }

        private float hurt;
        private int shownLevel = -1;

        public bool MenuOpen => loop != null && (loop.Paused || (loop.levelUpMenu != null && loop.levelUpMenu.IsOpen));
        public bool TitleOpen => loop != null && loop.titleScreen != null && loop.titleScreen.IsOpen;

        public void Watch(Combat.Damageable body) =>
            body.Damaged += p => hurt = Mathf.Max(hurt, Mathf.Clamp01(0.35f + p.HealthDamage / Mathf.Max(1f, body.Health.Max) * 1.6f));

        private void LateUpdate()
        {
            if (loop == null || loop.player == null) return;
            var player = loop.player;
            float dt = Time.unscaledDeltaTime;
            var health = player.Damageable.Health;

            bool visible = !TitleOpen && !MenuOpen && !loop.Dialogue.IsActive && !health.IsDead;
            vitals.alpha = Mathf.MoveTowards(vitals.alpha, visible ? 1f : 0f, dt * 5f);

            hurt = Mathf.MoveTowards(hurt, 0f, dt * 1.7f);
            wound.color = new Color(0.45f, 0f, 0f, WoundAlpha(health.IsDead ? 0f : health.Current / health.Max, hurt, Time.time));

            string prompt = visible ? loop.PromptText() : null;
            if (prompt != null) { promptText.text = prompt; promptKey.text = UsingGamepad ? "A" : "E"; }
            promptGroup.alpha = Mathf.MoveTowards(promptGroup.alpha, prompt != null ? 1f : 0f, dt * 6f);

            if (levelLabel != null && player.Progression.Level != shownLevel)
                levelLabel.text = (shownLevel = player.Progression.Level).ToString();
            PlaceLockMarker(visible ? player.lockOn : null);
            TrackDevice();

            // المؤشر يُحبس أثناء اللعب فقط؛ لا نلمسه بلا نافذة (الاختبارات)
            if (Application.isBatchMode || !Application.isFocused) return;
            bool free = MenuOpen;
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }

        // حمرة الأطراف: ومضة الإصابة، ونبض يشتد كلما قاربت الصحة على النفاد
        public static float WoundAlpha(float healthPct, float hurt, float time)
        {
            float danger = healthPct > 0f ? Mathf.Clamp01((DangerHealth - healthPct) / DangerHealth) : 0f;
            float pulse = danger > 0f ? (0.28f + 0.34f * danger) * (0.72f + 0.28f * Mathf.Sin(time * Mathf.Lerp(4f, 8f, danger))) : 0f;
            return Mathf.Clamp01(Mathf.Max(hurt * 0.75f, pulse));
        }

        private void PlaceLockMarker(Player.LockOnSystem lockOn)
        {
            if (lockMarker == null) return;
            var cam = Camera.main;
            bool on = lockOn != null && lockOn.CurrentTarget != null && cam != null;
            Vector3 v = on ? cam.WorldToViewportPoint(lockOn.CurrentTarget.Position) : Vector3.zero;
            on &= v.z > 0f;
            if (lockMarker.gameObject.activeSelf != on) lockMarker.gameObject.SetActive(on);
            if (on) lockMarker.anchorMin = lockMarker.anchorMax = new Vector2(v.x, v.y);
        }

        private static void TrackDevice()
        {
            var pad = Gamepad.current;
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (pad != null && (pad.leftStick.ReadValue().sqrMagnitude > 0.1f || pad.buttonSouth.isPressed || pad.startButton.isPressed)) UsingGamepad = true;
            else if ((keys != null && keys.anyKey.isPressed) || (mouse != null && mouse.leftButton.isPressed)) UsingGamepad = false;
        }
    }
}
