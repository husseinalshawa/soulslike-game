using SoulsGame.Core;
using SoulsGame.Enemies;
using SoulsGame.Player;
using SoulsGame.Progression;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SoulsGame.UI
{
    // يبني الواجهة برمجياً (امتداد لنهج المشهد-ككود) على مرجع 1920×1080 وتتمدد
    // مع كل شاشة. الأشكال والخطوط من UiArt، والسلوك في مكوّنات كل عنصر.
    public static class HudBuilder
    {
        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f), BottomMid = new Vector2(0.5f, 0f);
        private static readonly Vector2 TopLeft = new Vector2(0f, 1f), BottomLeft = Vector2.zero, BottomRight = new Vector2(1f, 0f);
        private static readonly Vector2 Left = new Vector2(0f, 0.5f), Right = new Vector2(1f, 0.5f);

        // ---- شاشة اللعب ----

        public static (ResourceBar health, ResourceBar stamina, DeathScreen death) BuildPlayerHud(PlayerAvatar player)
        {
            var canvasGo = new GameObject("HUD");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            // بدون GraphicRaycaster + EventSystem لا تعمل أزرار uGUI إطلاقاً
            canvasGo.AddComponent<GraphicRaycaster>();
            BuildEventSystem();

            var root = canvasGo.AddComponent<HudRoot>();
            root.wound = Picture(Fill(canvasGo.transform, "Wound"), UiArt.Vignette, Color.clear);
            root.Watch(player.Damageable);

            var vitals = Fill(canvasGo.transform, "Vitals");
            root.vitals = Group(vitals, 0f);

            // معيّن المستوى وبجانبه الشرائط الثلاثة
            var crest = Box(vitals, "Level", TopLeft, Center, new Vector2(104f, -92f), new Vector2(104f, 104f));
            Picture(crest, UiArt.Diamond, new Color(0.03f, 0.025f, 0.03f, 0.8f));
            Picture(Fill(crest, "Frame"), UiArt.DiamondFrame, UiArt.Gold);
            root.levelLabel = Label(crest, "Value", UiArt.Body, 40, TextAnchor.MiddleCenter, UiArt.Bone);

            var health = Bar(vitals, "HealthBar", new Vector2(166f, -52f), 22f, 4f, UiArt.Blood);
            health.Bind(() => player.Damageable.Health.Current, () => player.Damageable.Health.Max);
            var focus = Bar(vitals, "FocusBar", new Vector2(172f, -86f), 13f, 4f, UiArt.Focus);
            focus.Bind(() => player.Focus.Current, () => player.Focus.Max);
            player.Brain.FocusRejected += focus.Flash;
            var stamina = Bar(vitals, "StaminaBar", new Vector2(166f, -111f), 13f, 3.4f, UiArt.Stamina);
            stamina.Bind(() => player.Stamina.Current, () => player.Stamina.Max);
            player.Brain.StaminaRejected += stamina.Flash;

            BuildEquipment(vitals, player);
            BuildSoulsCounter(vitals, player);

            root.lockMarker = Box(vitals, "LockMarker", Center, Center, Vector2.zero, new Vector2(26f, 26f));
            Picture(root.lockMarker, UiArt.Glow, new Color(1f, 0.95f, 0.85f, 0.95f));
            Picture(Box(root.lockMarker, "Ring", Center, Center, Vector2.zero, new Vector2(38f, 38f)), UiArt.DiamondFrame, new Color(1f, 0.92f, 0.75f, 0.8f));
            root.lockMarker.gameObject.SetActive(false);

            return (health, stamina, BuildDeathScreen(canvasGo.transform));
        }

        private static void BuildEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null)
                return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        }

        private static ResourceBar Bar(Transform parent, string name, Vector2 position, float height, float widthPerPoint, Color color)
        {
            var rect = Box(parent, name, TopLeft, new Vector2(0f, 0.5f), position, new Vector2(200f, height));
            Picture(rect, null, new Color(0.02f, 0.018f, 0.02f, 0.78f));
            var bar = rect.gameObject.AddComponent<ResourceBar>();
            (bar.fill, bar.trail, bar.tip) = Gauge(rect, color);
            bar.fillImage = bar.fill.GetComponent<Image>();
            bar.baseColor = color;
            bar.widthPerPoint = widthPerPoint;
            return bar;
        }

        // داخل أي شريط: أثر باهت، تعبئة لامعة، رأس مضيء، وإطار ذهبي فوقها
        private static (RectTransform fill, RectTransform trail, RectTransform tip) Gauge(RectTransform bar, Color color, float frame = 4f)
        {
            var trail = Fill(bar, "Trail");
            trail.pivot = Left;
            Picture(trail, UiArt.Bar, new Color(0.86f, 0.72f, 0.38f, 0.9f));
            var fill = Fill(bar, "Fill");
            fill.pivot = Left;
            Picture(fill, UiArt.Bar, color);
            var tip = Fill(bar, "Tip");
            tip.anchorMin = new Vector2(1f, 0f);
            tip.sizeDelta = new Vector2(12f, 4f);
            Picture(tip, UiArt.Glow, new Color(1f, 0.92f, 0.78f, 0.75f));
            var edge = Fill(bar, "Frame");
            edge.sizeDelta = Vector2.one * frame * 2f;
            Picture(edge, UiArt.Frame, UiArt.Gold * new Color(1f, 1f, 1f, 0.9f)).type = Image.Type.Sliced;
            return (fill, trail, tip);
        }

        private static void BuildEquipment(Transform parent, PlayerAvatar player)
        {
            var root = Box(parent, "Equipment", BottomLeft, BottomLeft, new Vector2(48f, 40f), new Vector2(560f, 260f));
            var panel = root.gameObject.AddComponent<EquipmentPanel>();
            panel.player = player;

            var weapon = Slot(root, "Weapon", new Vector2(104f, 118f), 196f);
            panel.weaponGlow = Picture(Box(weapon, "Glow", Center, Center, Vector2.zero, new Vector2(230f, 230f)), UiArt.Glow, new Color(0.4f, 0.65f, 1f, 0f));
            panel.weaponIcon = Picture(Box(weapon, "Icon", Center, Center, Vector2.zero, new Vector2(138f, 138f)), null, Color.white);
            KeyCap(root, "Tab", new Vector2(104f, 12f), 50f);

            var spell = Slot(root, "Spell", new Vector2(182f, 196f), 104f);
            panel.spellIcon = Picture(Box(spell, "Icon", Center, Center, Vector2.zero, new Vector2(58f, 58f)), UiArt.Bolt, Color.white);
            var armor = Slot(root, "Armor", new Vector2(182f, 40f), 104f);
            panel.armorIcon = Picture(Box(armor, "Icon", Center, Center, Vector2.zero, new Vector2(50f, 50f)), UiArt.Cuirass, Color.white);

            panel.weaponName = Text(root, "WeaponName", UiArt.Title, 27, UiArt.Bone, new Vector2(222f, 132f), new Vector2(420f, 36f));
            panel.skillName = Text(root, "SkillName", UiArt.Body, 23, UiArt.Dim, new Vector2(258f, 101f), new Vector2(380f, 30f));
            KeyCap(root, "F", new Vector2(236f, 101f), 28f);
            panel.spellName = Text(root, "SpellName", UiArt.Body, 23, UiArt.Dim, new Vector2(282f, 196f), new Vector2(340f, 30f));
            KeyCap(root, "C", new Vector2(258f, 196f), 28f);

            var flask = Slot(root, "Flask", new Vector2(288f, 40f), 104f);
            panel.flaskIcon = Picture(Box(flask, "Icon", Center, Center, Vector2.zero, new Vector2(54f, 54f)), UiArt.Flask, Color.white);
            KeyCap(root, "X", new Vector2(364f, 40f), 28f);
            panel.flaskCount = Text(root, "FlaskCount", UiArt.Title, 28, UiArt.Bone, new Vector2(386f, 40f), new Vector2(80f, 36f));
        }

        private static RectTransform Slot(Transform parent, string name, Vector2 position, float size)
        {
            var slot = Box(parent, name, BottomLeft, Center, position, Vector2.one * size);
            Picture(slot, UiArt.Diamond, new Color(0.035f, 0.03f, 0.035f, 0.78f));
            Picture(Fill(slot, "Frame"), UiArt.DiamondFrame, UiArt.Gold);
            return slot;
        }

        private static void BuildSoulsCounter(Transform parent, PlayerAvatar player)
        {
            var root = Box(parent, "SoulsCounter", BottomRight, BottomRight, new Vector2(-56f, 48f), new Vector2(270f, 56f));
            Picture(Box(root, "Band", Center, Center, Vector2.zero, new Vector2(380f, 72f)), UiArt.Ribbon, new Color(0f, 0f, 0f, 0.6f));
            Picture(Box(root, "Line", BottomMid, Center, Vector2.zero, new Vector2(290f, 4f)), UiArt.Line, UiArt.Gold);
            var counter = root.gameObject.AddComponent<SoulsCounter>();
            counter.glow = Picture(Box(root, "Glow", Left, Center, new Vector2(34f, 2f), new Vector2(96f, 96f)), UiArt.Glow, new Color(1f, 0.75f, 0.35f, 0.2f));
            Picture(Box(root, "Icon", Left, Center, new Vector2(34f, 4f), new Vector2(50f, 50f)), UiArt.Soul, new Color(1f, 0.84f, 0.55f));
            counter.label = Text(root, "Value", UiArt.Title, 34, UiArt.Bone, new Vector2(-12f, 0f), new Vector2(200f, 48f), Right, TextAnchor.MiddleRight);
            counter.gainLabel = Text(root, "Gain", UiArt.Body, 26, new Color(1f, 0.84f, 0.5f), new Vector2(-12f, 46f), new Vector2(200f, 34f), Right, TextAnchor.MiddleRight);
            counter.Bind(() => player.Wallet.Current);
        }

        // ما يعلو اللعب ولا يخص شخصية بعينها: زر التفاعل، اسم المنطقة، الإيقاف
        public static void BuildOverlays(GameLoop loop)
        {
            var canvas = Hud();
            if (canvas == null) return;
            var root = canvas.GetComponent<HudRoot>();
            root.loop = loop;

            var prompt = Box(canvas, "Prompt", BottomMid, Center, new Vector2(0f, 92f), new Vector2(620f, 76f));
            Picture(prompt, UiArt.Ribbon, new Color(0f, 0f, 0f, 0.72f));
            root.promptGroup = Group(prompt, 0f);
            root.promptKey = KeyCap(prompt, "E", new Vector2(170f, 38f), 40f);
            root.promptText = Text(prompt, "Text", UiArt.Body, 29, UiArt.Bone, new Vector2(206f, 38f), new Vector2(390f, 44f));

            loop.areaBanner = Banner(canvas, "AreaBanner", 58, UiArt.Bone, 250f, 0.45f, divider: true);
            loop.areaBanner.holdSeconds = 3.4f;
            loop.areaBanner.fadeSeconds = 0.9f;
            loop.areaBanner.transform.SetSiblingIndex(1); // تحت القوائم لا فوقها
            loop.pauseMenu = BuildPauseMenu(canvas, loop);
        }

        public static Toast BuildToast(PlayerAvatar player)
        {
            var parent = Hud() ?? player.transform;
            var band = Box(parent, "Toast", BottomMid, Center, new Vector2(0f, 214f), new Vector2(1000f, 112f));
            Picture(band, UiArt.Ribbon, new Color(0f, 0f, 0f, 0.74f));
            var toast = band.gameObject.AddComponent<Toast>();
            toast.group = Group(band, 0f);
            toast.icon = Picture(Box(band, "Icon", Center, Center, new Vector2(-272f, 0f), new Vector2(104f, 104f)), null, Color.white);
            toast.icon.enabled = false;
            toast.label = Label(band, "Label", UiArt.Body, 31, TextAnchor.MiddleCenter, UiArt.Bone);
            toast.label.rectTransform.sizeDelta = new Vector2(-160f, 0f);
            toast.label.resizeTextForBestFit = true;
            toast.label.resizeTextMinSize = 20; toast.label.resizeTextMaxSize = 31;
            toast.label.gameObject.SetActive(false);
            return toast;
        }

        // لافتة النصر الكبيرة (GREAT ENEMY FELLED)
        public static Toast BuildBanner()
        {
            var canvas = Hud();
            if (canvas == null) return null;
            var toast = Banner(canvas, "Banner", 78, new Color(0.95f, 0.78f, 0.42f), 40f, 0.8f, divider: false);
            toast.holdSeconds = 3.6f;
            toast.fadeSeconds = 0.7f;
            toast.growth = 0.018f;
            return toast;
        }

        private static Toast Banner(Transform canvas, string name, int size, Color color, float y, float shade, bool divider)
        {
            var band = Box(canvas, name, Center, Center, new Vector2(0f, y), new Vector2(1920f, size * 2.6f));
            Picture(band, UiArt.Ribbon, new Color(0f, 0f, 0f, shade));
            var toast = band.gameObject.AddComponent<Toast>();
            toast.group = Group(band, 0f);
            toast.label = Label(band, "Label", UiArt.Title, size, TextAnchor.MiddleCenter, color);
            if (divider) Picture(Box(band, "Divider", BottomMid, Center, new Vector2(0f, 26f), new Vector2(620f, 24f)), UiArt.Divider, UiArt.Gold);
            toast.label.gameObject.SetActive(false);
            return toast;
        }

        public static BossBar BuildBossBar(BossAvatar boss)
        {
            var canvas = Hud();
            if (canvas == null) return null;

            var rect = Box(canvas, "BossBar", BottomMid, BottomMid, new Vector2(0f, 116f), new Vector2(920f, 16f));
            Picture(rect, null, new Color(0.02f, 0.018f, 0.02f, 0.82f));
            var (fill, trail, tip) = Gauge(rect, UiArt.Blood, 5f);
            Object.Destroy(tip.gameObject);
            foreach (float side in new[] { 0f, 1f })
            {
                var gem = Box(rect, "Gem", new Vector2(side, 0.5f), Center, new Vector2(side * 12f - 6f, 0f), new Vector2(34f, 34f));
                Picture(gem, UiArt.Diamond, UiArt.Ink);
                Picture(Fill(gem, "Frame"), UiArt.DiamondFrame, UiArt.Gold);
            }

            var controller = new GameObject("BossBarController").AddComponent<BossBar>();
            controller.transform.SetParent(canvas, false);
            controller.boss = boss;
            controller.root = rect.gameObject;
            controller.fill = fill;
            controller.trail = trail;
            controller.nameLabel = Text(rect, "Name", UiArt.Title, 30, UiArt.Bone, new Vector2(14f, 40f), new Vector2(720f, 42f));
            controller.nameLabel.text = boss != null ? boss.DisplayName : "";
            controller.damageLabel = Text(rect, "Damage", UiArt.Title, 28, UiArt.Bone, new Vector2(-14f, 32f), new Vector2(200f, 40f), Right, TextAnchor.MiddleRight);
            controller.damageLabel.text = "";
            rect.gameObject.SetActive(false);
            return controller;
        }

        // شريط واحد حر في العالم — يتموضع فوق هدف القفل الحالي كل إطار.
        public static EnemyHealthBar BuildEnemyBar(LockOnSystem lockOn)
        {
            var canvasGo = new GameObject("LockOnHealthBar");
            canvasGo.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var canvasRect = canvasGo.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(240f, 40f);
            canvasRect.localScale = Vector3.one * 0.005f;
            canvasGo.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;

            var rect = Box(canvasGo.transform, "Background", Center, Center, Vector2.zero, new Vector2(220f, 13f));
            Picture(rect, null, new Color(0.02f, 0.018f, 0.02f, 0.82f));
            var bar = canvasGo.AddComponent<EnemyHealthBar>();
            bar.lockOn = lockOn;
            RectTransform tip;
            (bar.fill, bar.trail, tip) = Gauge(rect, UiArt.Blood, 3f);
            Object.Destroy(tip.gameObject);
            bar.levelLabel = Text(rect, "Level", UiArt.Title, 20, UiArt.Bone, new Vector2(0f, 26f), new Vector2(160f, 26f));
            bar.root = rect.gameObject;
            return bar;
        }

        // ---- الحوار ----

        public static DialoguePanel BuildDialoguePanel()
        {
            var canvas = Hud();
            if (canvas == null) return null;

            var shade = Box(canvas, "DialoguePanel", BottomMid, BottomMid, Vector2.zero, new Vector2(3000f, 460f));
            Picture(shade, UiArt.Rise, new Color(0f, 0f, 0f, 0.92f));
            var speaker = Text(shade, "Speaker", UiArt.Title, 30, UiArt.Gold, new Vector2(0f, 206f), new Vector2(900f, 40f), BottomMid, TextAnchor.MiddleCenter);
            Picture(Box(shade, "Divider", BottomMid, Center, new Vector2(0f, 178f), new Vector2(520f, 22f)), UiArt.Divider, UiArt.Gold);
            var line = Text(shade, "Line", UiArt.Body, 34, UiArt.Bone, new Vector2(0f, 112f), new Vector2(1160f, 104f), BottomMid, TextAnchor.MiddleCenter);
            line.lineSpacing = 0.95f;
            var next = Box(shade, "Next", BottomMid, Center, new Vector2(0f, 38f), new Vector2(120f, 40f));
            KeyCap(next, "E", new Vector2(60f, 20f), 34f);

            var panel = new GameObject("DialoguePanelController").AddComponent<DialoguePanel>();
            panel.transform.SetParent(canvas, false);
            panel.panel = shade.gameObject;
            panel.speakerLabel = speaker;
            panel.lineLabel = line;
            shade.gameObject.SetActive(false);
            return panel;
        }

        // ---- القوائم ----

        public static LevelUpMenu BuildLevelUpMenu(PlayerAvatar player)
        {
            var parent = Hud() ?? player.transform;
            var dim = Fill(parent, "LevelUpMenu");
            Picture(dim, null, new Color(0f, 0f, 0f, 0.55f)).raycastTarget = true;
            var panel = Panel(dim, new Vector2(860f, 730f));

            var menu = new GameObject("LevelUpMenuController").AddComponent<LevelUpMenu>();
            menu.transform.SetParent(parent, false);
            menu.panel = dim.gameObject;

            Heading(panel, "REST AT GRACE", 304f);
            menu.levelLabel = Mid(panel, "Level", UiArt.Title, 27, UiArt.Bone, new Vector2(0f, 214f), new Vector2(400f, 36f), TextAnchor.MiddleCenter);
            Mid(panel, "SoulsCaption", UiArt.Body, 25, UiArt.Dim, new Vector2(-270f, 168f), new Vector2(200f, 32f), TextAnchor.MiddleLeft).text = "Souls held";
            menu.soulsLabel = Mid(panel, "Souls", UiArt.Title, 26, UiArt.Bone, new Vector2(-110f, 168f), new Vector2(150f, 32f), TextAnchor.MiddleRight);
            Mid(panel, "CostCaption", UiArt.Body, 25, UiArt.Dim, new Vector2(140f, 168f), new Vector2(200f, 32f), TextAnchor.MiddleLeft).text = "Next level";
            menu.costLabel = Mid(panel, "Cost", UiArt.Title, 26, UiArt.Bone, new Vector2(273f, 168f), new Vector2(150f, 32f), TextAnchor.MiddleRight);

            int n = LevelUpMenu.Stats.Length;
            menu.values = new Text[n]; menu.effects = new Text[n]; menu.buttons = new Button[n];
            for (int i = 0; i < n; i++)
            {
                float y = 96f - i * 82f;
                Picture(Box(panel, "RowLine", Center, Center, new Vector2(0f, y - 41f), new Vector2(740f, 3f)), UiArt.Line, UiArt.Gold * new Color(1f, 1f, 1f, 0.35f));
                Mid(panel, "Stat", UiArt.Title, 29, UiArt.Bone, new Vector2(-250f, y), new Vector2(240f, 40f), TextAnchor.MiddleLeft).text = LevelUpMenu.Stats[i].ToString();
                menu.values[i] = Mid(panel, "Value", UiArt.Title, 31, UiArt.Gold, new Vector2(-90f, y), new Vector2(90f, 40f), TextAnchor.MiddleCenter);
                menu.effects[i] = Mid(panel, "Effect", UiArt.Body, 27, UiArt.Dim, new Vector2(110f, y), new Vector2(270f, 40f), TextAnchor.MiddleLeft);
                menu.buttons[i] = MakeButton(panel, "+", new Vector2(318f, y), new Vector2(60f, 54f), 34);
            }
            menu.closeButton = MakeButton(panel, "Rise", new Vector2(0f, -290f), new Vector2(260f, 62f), 28);
            menu.closeButton.onClick.AddListener(menu.Close);

            menu.Initialize(player);
            dim.gameObject.SetActive(false);
            return menu;
        }

        private static readonly (string action, string keys, string pad)[] ControlsList =
        {
            ("Move", "W A S D", "Left stick"), ("Sprint", "Shift", "L3"), ("Dodge / horse jump", "Space", "B"),
            ("Light attack", "Left mouse", "RB"), ("Heavy attack", "Shift + Left mouse", "RT"), ("Block", "Right mouse", "LB"),
            ("Weapon skill", "F", "LT"), ("Cast spell", "C", "X"), ("Drink flask", "X", "D-pad up"), ("Lock on", "Q", "R3"), ("Interact", "E", "A"),
            ("Summon horse", "R", "View"), ("Weapon / spell / armor", "Tab / V / G", "D-pad")
        };

        // سطر إعداد: الاسم ثم − القيمة +
        private static Text Stepper(RectTransform panel, string caption, float y, System.Action<int> change)
        {
            Mid(panel, caption + "Caption", UiArt.Body, 27, UiArt.Dim, new Vector2(-475f, y), new Vector2(150f, 36f), TextAnchor.MiddleLeft).text = caption;
            MakeButton(panel, "-", new Vector2(-358f, y), new Vector2(54f, 50f), 30).onClick.AddListener(() => change(-1));
            var value = Mid(panel, caption + "Value", UiArt.Title, 28, UiArt.Bone, new Vector2(-287f, y), new Vector2(88f, 40f), TextAnchor.MiddleCenter);
            MakeButton(panel, "+", new Vector2(-216f, y), new Vector2(54f, 50f), 30).onClick.AddListener(() => change(1));
            return value;
        }

        private static PauseMenu BuildPauseMenu(Transform canvas, GameLoop loop)
        {
            var dim = Fill(canvas, "PauseMenu");
            Picture(dim, null, new Color(0f, 0f, 0f, 0.62f)).raycastTarget = true;
            var panel = Panel(dim, new Vector2(1240f, 760f));
            var menu = new GameObject("PauseMenuController").AddComponent<PauseMenu>();
            menu.transform.SetParent(canvas, false);
            menu.loop = loop;
            menu.panel = dim.gameObject;

            Heading(panel, "PAUSED", 318f);
            menu.statusLabel = Mid(panel, "Status", UiArt.Body, 27, UiArt.Dim, new Vector2(-370f, 190f), new Vector2(400f, 36f), TextAnchor.MiddleCenter);
            menu.firstButton = MakeButton(panel, "Resume", new Vector2(-370f, 118f), new Vector2(340f, 62f), 29);
            menu.firstButton.onClick.AddListener(menu.Close);
            menu.sensitivityLabel = Stepper(panel, "Camera", 34f, menu.ChangeSensitivity);
            menu.volumeLabels = new[]
            {
                Stepper(panel, "Volume", -34f, d => menu.ChangeVolume(Audio.AudioChannel.Master, d)),
                Stepper(panel, "Music", -102f, d => menu.ChangeVolume(Audio.AudioChannel.Music, d)),
                Stepper(panel, "Effects", -170f, d => menu.ChangeVolume(Audio.AudioChannel.Effects, d))
            };
            MakeButton(panel, "Quit game", new Vector2(-370f, -258f), new Vector2(340f, 62f), 29).onClick.AddListener(menu.Quit);

            for (int i = 0; i < ControlsList.Length; i++)
            {
                float y = 190f - i * 43f;
                Mid(panel, "Action", UiArt.Body, 26, UiArt.Bone, new Vector2(40f, y), new Vector2(300f, 36f), TextAnchor.MiddleLeft).text = ControlsList[i].action;
                Mid(panel, "Keys", UiArt.Body, 26, UiArt.Gold, new Vector2(310f, y), new Vector2(250f, 36f), TextAnchor.MiddleLeft).text = ControlsList[i].keys;
                Mid(panel, "Pad", UiArt.Body, 26, UiArt.Dim, new Vector2(500f, y), new Vector2(130f, 36f), TextAnchor.MiddleLeft).text = ControlsList[i].pad;
            }
            dim.gameObject.SetActive(false);
            return menu;
        }

        // ---- العنوان والموت والتلاشي ----

        // null-safe للبيئات بلا HUD.
        public static void BuildTitleVisuals(TitleScreen title)
        {
            var canvas = Hud();
            if (canvas == null) return;

            var root = Fill(canvas, "TitlePanel");
            root.SetAsLastSibling();
            title.cover = Picture(Fill(root, "Cover"), null, Color.black);
            var content = Fill(root, "Content");
            title.content = Group(content, 0f);
            Picture(Fill(content, "Edges"), UiArt.Vignette, new Color(0f, 0f, 0f, 0.85f));
            Picture(Box(content, "Ground", BottomMid, BottomMid, Vector2.zero, new Vector2(3000f, 620f)), UiArt.Rise, new Color(0f, 0f, 0f, 0.94f));

            Mid(content, "Title", UiArt.Title, 112, new Color(0.95f, 0.84f, 0.6f), new Vector2(0f, -128f), new Vector2(1800f, 150f), TextAnchor.MiddleCenter).text = "THE WITHERED MEADOW";
            Picture(Box(content, "Divider", Center, Center, new Vector2(0f, -214f), new Vector2(980f, 34f)), UiArt.Divider, UiArt.Gold);
            var hint = Box(content, "Hint", Center, Center, new Vector2(0f, -310f), new Vector2(340f, 60f));
            Text(hint, "Press", UiArt.Body, 34, UiArt.Bone, new Vector2(0f, 30f), new Vector2(120f, 44f), BottomLeft, TextAnchor.MiddleRight).text = "Press";
            KeyCap(hint, "E", new Vector2(153f, 30f), 42f);
            Text(hint, "Begin", UiArt.Body, 34, UiArt.Bone, new Vector2(188f, 30f), new Vector2(200f, 44f)).text = "to begin";
            title.sensitivityLabel = Mid(content, "Sensitivity", UiArt.Body, 26, UiArt.Dim, new Vector2(0f, -430f), new Vector2(700f, 36f), TextAnchor.MiddleCenter);
            title.sensitivityLabel.text = TitleScreen.SensitivityText(title.Logic.Sensitivity);
            title.panel = root.gameObject;
        }

        // غطاء التلاشي الأسود — فوق كل العناصر إلا كلمة الموت التي تُقرأ عليه.
        public static FadeOverlay BuildFadeOverlay()
        {
            var canvas = Hud();
            if (canvas == null) return null;

            var cover = Fill(canvas, "FadeOverlay");
            var image = Picture(cover, null, Color.clear);
            var overlay = cover.gameObject.AddComponent<FadeOverlay>();
            overlay.image = image;
            cover.SetAsLastSibling();
            var death = canvas.Find("DeathScreen");
            if (death != null) death.SetAsLastSibling();
            return overlay;
        }

        private static DeathScreen BuildDeathScreen(Transform parent)
        {
            var root = Fill(parent, "DeathScreen");
            var screen = new GameObject("DeathScreenController").AddComponent<DeathScreen>();
            screen.transform.SetParent(parent, false);
            screen.panel = root.gameObject;
            screen.group = Group(root, 0f);
            Picture(Box(root, "Glow", Center, Center, Vector2.zero, new Vector2(1900f, 520f)), UiArt.Glow, new Color(0.35f, 0f, 0f, 0.5f));
            Picture(Box(root, "Band", Center, Center, Vector2.zero, new Vector2(1920f, 250f)), UiArt.Ribbon, new Color(0f, 0f, 0f, 0.8f));
            screen.label = Label(root, "Text", UiArt.Title, 132, TextAnchor.MiddleCenter, new Color(0.72f, 0.06f, 0.05f));
            screen.label.text = "YOU DIED";
            root.gameObject.SetActive(false);
            return screen;
        }

        // ---- لبنات ----

        // اختيار زر يفعّل التنقل باليد والأسهم داخل القوائم
        public static void Select(Selectable target)
        {
            if (EventSystem.current != null && target != null) EventSystem.current.SetSelectedGameObject(target.gameObject);
        }

        private static Transform Hud()
        {
            var go = GameObject.Find("HUD");
            return go != null ? go.transform : null;
        }

        private static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static RectTransform Fill(Transform parent, string name)
        {
            var rect = Box(parent, name, Vector2.zero, Center, Vector2.zero, Vector2.zero);
            rect.anchorMax = Vector2.one;
            return rect;
        }

        private static CanvasGroup Group(RectTransform rect, float alpha)
        {
            var g = rect.gameObject.AddComponent<CanvasGroup>();
            g.alpha = alpha;
            g.blocksRaycasts = false;
            return g;
        }

        private static Image Picture(RectTransform rect, Sprite sprite, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Text Label(RectTransform parent, string name, Font font, int size, TextAnchor align, Color color)
        {
            var text = Fill(parent, name).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = align;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            // ظل داكن: الكلمة تُقرأ فوق قمر ساطع كما فوق الليل
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = Vector2.one * Mathf.Max(1.5f, size * 0.05f) * new Vector2(1f, -1f);
            return text;
        }

        private static Text Text(Transform parent, string name, Font font, int size, Color color, Vector2 position, Vector2 box,
            Vector2? anchor = null, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var at = anchor ?? BottomLeft;
            var text = Label((RectTransform)parent, name, font, size, align, color);
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = at;
            rect.pivot = new Vector2(at.x, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = box;
            return text;
        }

        private static Text Mid(Transform parent, string name, Font font, int size, Color color, Vector2 position, Vector2 box, TextAnchor align) =>
            Text(parent, name, font, size, color, position, box, Center, align);

        private static Text KeyCap(RectTransform parent, string key, Vector2 position, float width)
        {
            float height = Mathf.Min(width, 42f) < 34f ? 28f : Mathf.Min(width, 42f);
            if (key.Length > 1) height = 28f;
            var cap = Box(parent, "Key", BottomLeft, Center, position, new Vector2(width, height));
            var image = Picture(cap, UiArt.Key, UiArt.Bone);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = height < 34f ? 1.6f : 1.15f;
            var label = Label(cap, "Label", UiArt.Body, Mathf.RoundToInt(height * 0.68f), TextAnchor.MiddleCenter, UiArt.Bone);
            label.text = key;
            return label;
        }

        private static RectTransform Panel(RectTransform parent, Vector2 size)
        {
            var panel = Box(parent, "Panel", Center, Center, Vector2.zero, size);
            Picture(panel, null, new Color(0.035f, 0.03f, 0.036f, 1f)).raycastTarget = true;
            Picture(Fill(panel, "Warmth"), UiArt.Glow, new Color(0.4f, 0.26f, 0.12f, 0.14f));
            var outer = Fill(panel, "Frame");
            outer.sizeDelta = Vector2.one * 8f;
            Picture(outer, UiArt.Frame, UiArt.Gold).type = Image.Type.Sliced;
            var inner = Fill(panel, "InnerFrame");
            inner.sizeDelta = Vector2.one * -18f;
            Picture(inner, UiArt.Frame, UiArt.Gold * new Color(1f, 1f, 1f, 0.35f)).type = Image.Type.Sliced;
            foreach (var c in new[] { Vector2.zero, Vector2.one, new Vector2(0f, 1f), new Vector2(1f, 0f) })
            {
                var gem = Box(panel, "Corner", c, Center, Vector2.zero, new Vector2(38f, 38f));
                Picture(gem, UiArt.Diamond, UiArt.Ink);
                Picture(Fill(gem, "Frame"), UiArt.DiamondFrame, UiArt.Gold);
            }
            return panel;
        }

        private static void Heading(RectTransform panel, string text, float y)
        {
            Mid(panel, "Heading", UiArt.Title, 46, UiArt.Gold, new Vector2(0f, y), new Vector2(800f, 60f), TextAnchor.MiddleCenter).text = text;
            Picture(Box(panel, "Divider", Center, Center, new Vector2(0f, y - 44f), new Vector2(620f, 24f)), UiArt.Divider, UiArt.Gold);
        }

        private static Button MakeButton(RectTransform parent, string caption, Vector2 position, Vector2 size, int fontSize)
        {
            var rect = Box(parent, "Button_" + caption, Center, Center, position, size);
            var back = Picture(rect, null, Color.white);
            back.raycastTarget = true;
            var edge = Fill(rect, "Frame");
            edge.sizeDelta = Vector2.one * 6f;
            Picture(edge, UiArt.Frame, UiArt.Gold).type = Image.Type.Sliced;
            Label(rect, "Label", UiArt.Title, fontSize, TextAnchor.MiddleCenter, UiArt.Bone).text = caption;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = back;
            rect.gameObject.AddComponent<UiSound>();
            button.colors = new ColorBlock
            {
                normalColor = new Color(0.1f, 0.085f, 0.075f, 0.95f), highlightedColor = new Color(0.3f, 0.22f, 0.11f), selectedColor = new Color(0.26f, 0.19f, 0.1f),
                pressedColor = new Color(0.5f, 0.36f, 0.16f), disabledColor = new Color(0.05f, 0.05f, 0.05f, 0.7f), colorMultiplier = 1f, fadeDuration = 0.08f
            };
            return button;
        }
    }
}
