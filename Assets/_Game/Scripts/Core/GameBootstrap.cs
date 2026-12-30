using SoulsGame.Combat;
using SoulsGame.Data;
using SoulsGame.Enemies;
using SoulsGame.Player;
using SoulsGame.Progression;
using SoulsGame.World;
using UnityEngine;

namespace SoulsGame.Core
{
    // يبني ساحة الاختبار بالكامل برمجياً عند التشغيل: الأرضية والجدران
    // والإضاءة واللاعب. لا مشاهد ولا prefabs مكتوبة يدوياً — كل شيء كود
    // قابل للمراجعة، وقابل للاستبدال بأصول حقيقية لاحقاً.
    public partial class GameBootstrap : MonoBehaviour
    {
        [Tooltip("اختياري: أصول موازنة من المشروع؛ إن تُركت فارغة تُستخدم القيم الافتراضية")]
        public CharacterStats playerStats;
        public WeaponData playerWeapon;
        public CharacterStats enemyStats;
        public WeaponData enemyWeapon;
        public ProgressionData progressionData;
        public CharacterStats bossStats;
        public WorldTheme worldTheme;

        [Tooltip("المرتّلون الغارقون (المرحلة 5): أبطأ وأقسى من الجنود")]
        public CharacterStats chanterStats;
        public WeaponData chanterWeapon;

        [Tooltip("«صدى الجوقة» (المرحلة 7) وسلاح جائزته")]
        public CharacterStats echoStats;
        public WeaponData cantorsBladeData;

        [Tooltip("عتاد المرحلة 4: أصول من المشروع تصل للعالم كما هي — الفارغ يُبنى من GearLibrary")]
        public WeaponData greatswordData;
        public WeaponData twinDaggersData;
        public WeaponData spearData;
        public WeaponData warhammerData;
        public ArmorData clothArmorData;
        public ArmorData leatherArmorData;
        public ArmorData plateArmorData;
        public SpellData boltSpellData;
        public SpellData buffSpellData;

        // صحة الخصوم الافتراضية — من تقرير الموازنة، يقرؤها المحاكي وقائمة المحرر أيضاً
        public const float SoldierHealth = 180f;
        public const float ChanterHealth = 230f;
        public const float WardenHealth = 1150f;
        public const float EchoHealth = 1400f;
        public const float KnightHealth = 1250f;
        public const float KnightPoise = 100f;
        public const float ArcherHealth = 110f;
        public const float ArcherPoise = 14f;

        public int TerrainChunkCount { get; private set; }

        // مواضع محتوى المرج (يستهلكها البناء والنثر كمناطق إقصاء)
        public static readonly Vector3 Camp1Center = new Vector3(60f, 0f, -60f);
        public static readonly Vector3 Camp2Center = new Vector3(-70f, 0f, -130f);

        public PlayerAvatar Player { get; private set; }
        public EnemyAvatar Enemy { get; private set; }
        public EnemyAvatar Enemy2 { get; private set; }
        public EnemyAvatar[] AllEnemies { get; private set; }
        public BossAvatar Boss { get; private set; }
        public HorseAvatar Horse { get; private set; }
        public SoulsCache Cache { get; private set; }
        public GearPickup[] Pickups { get; private set; }
        public FlaskShard[] Shards { get; private set; }
        public SaveSystem Saves { get; private set; }

        // أين يُحفظ: المتصفح والاختبارات تبدله؛ خارج اللعب الفعلي لا حفظ إطلاقاً
        public static System.Func<ISaveStore> CreateStore = () =>
            Application.isPlaying ? new FileSaveStore(Application.persistentDataPath) : null;
        public GameLoop Loop { get; private set; }
        public Story.KeyItemPickup BellPickup { get; private set; }
        public EchoAvatar Echo { get; private set; }
        public GameObject CryptSeal { get; private set; }
        public GameObject CryptGateBarrier { get; private set; }
        public GearPickup BladePickup { get; private set; }
        private WorldBuilder.CryptBuildResult cryptResult;
        public ThemeShift ActiveThemeShift { get; private set; }
        public Feel.HitStopLogic HitStop { get; } = new Feel.HitStopLogic();
        public Feel.CombatEffects Effects { get; private set; }
        public UI.EnemyHealthBar LockOnBar { get; private set; }
        public GameObject MarshWater { get; private set; }

        private GameObject bossFog, cryptFog;
        private UI.Toast victoryBanner;
        private WorldTheme workingTheme;
        private Light cachedSun;
        private Camera cachedCamera;

        private void Awake()
        {
            if (playerStats == null) playerStats = ScriptableObject.CreateInstance<CharacterStats>();
            if (playerWeapon == null) playerWeapon = GearLibrary.Longsword(); // بالاسم والمهارة
            if (enemyStats == null)
            {
                enemyStats = ScriptableObject.CreateInstance<CharacterStats>();
                enemyStats.maxHealth = SoldierHealth;
                enemyStats.maxPoise = 30f;
                enemyStats.soulsReward = 100;
            }
            if (enemyWeapon == null)
            {
                enemyWeapon = ScriptableObject.CreateInstance<WeaponData>();
                enemyWeapon.lightDamage = 20f;
                enemyWeapon.lightPoiseDamage = 20f;
                enemyWeapon.lightStaminaCost = 0f;
                enemyWeapon.light = new AttackTimeline(0.6f, 0.3f, 1.2f, 1.2f);
            }

            if (bossStats == null)
            {
                bossStats = ScriptableObject.CreateInstance<CharacterStats>();
                bossStats.maxHealth = WardenHealth;
                bossStats.maxPoise = 120f;
                bossStats.runSpeed = 3.5f;
                bossStats.soulsReward = 2000;
            }

            if (worldTheme == null) worldTheme = ScriptableObject.CreateInstance<WorldTheme>();

            if (chanterStats == null)
            {
                chanterStats = ScriptableObject.CreateInstance<CharacterStats>();
                chanterStats.maxHealth = ChanterHealth;
                chanterStats.maxPoise = 40f;
                chanterStats.runSpeed = 2.5f;
                chanterStats.soulsReward = 150;
            }
            if (chanterWeapon == null)
            {
                chanterWeapon = ScriptableObject.CreateInstance<WeaponData>();
                chanterWeapon.lightDamage = 30f;
                chanterWeapon.lightPoiseDamage = 30f;
                chanterWeapon.lightStaminaCost = 0f;
                chanterWeapon.light = new AttackTimeline(0.8f, 0.3f, 1.2f, 1.2f);
            }
            if (echoStats == null)
            {
                echoStats = ScriptableObject.CreateInstance<CharacterStats>();
                echoStats.maxHealth = EchoHealth;
                echoStats.maxPoise = 90f;
                echoStats.runSpeed = 6f;
                echoStats.soulsReward = 4000;
            }
            DefaultForestStats();
            if (cantorsBladeData == null) cantorsBladeData = GearLibrary.CantorsBlade();

            // عتاد المرحلة 4: الأصل المسند من المشهد أولاً، وإلا مكتبة الأرقام المختبرة
            if (greatswordData == null) greatswordData = GearLibrary.Greatsword();
            if (twinDaggersData == null) twinDaggersData = GearLibrary.TwinDaggers();
            if (spearData == null) spearData = GearLibrary.Spear();
            if (warhammerData == null) warhammerData = GearLibrary.Warhammer();
            if (clothArmorData == null) clothArmorData = GearLibrary.Cloth();
            if (leatherArmorData == null) leatherArmorData = GearLibrary.Leather();
            if (plateArmorData == null) plateArmorData = GearLibrary.Plate();
            if (boltSpellData == null) boltSpellData = GearLibrary.GlintBolt();
            if (buffSpellData == null) buffSpellData = GearLibrary.WeaponBuffSpell();

            // العالم أولاً: تضاريس + ثيم + نثر + كهف
            var exclusionCenters = new[]
            {
                Vector3.zero,                                    // الحصن وغرفة البوس
                WorldHeightmap.MidGraceCenter,                   // موقع راحة المنتصف
                WorldHeightmap.CaveMouthCenter,                  // فم الكهف
                WorldBuilder.CaveRoomCenter,                     // غرفة الكهف
                Camp1Center, Camp2Center                         // المعسكران
            };
            var exclusionRadii = new[] { 48f, 6f, 6f, 14f, 8f, 8f };
            TerrainChunkCount = WorldBuilder.Build(worldTheme, exclusionCenters, exclusionRadii);

            float fy = WorldHeightmap.FortPlateauHeight; // الحصن كله فوق الهضبة
            BuildArena(fy);
            Player = BuildPlayer(WorldBuilder.OnGround(0f, -12f, 1.1f));
            BuildCamera(Player);
            Enemy = BuildEnemy(WorldBuilder.OnGround(0f, 5f, 1.1f),
                WorldBuilder.OnGround(-5f, 5f, 1.1f), WorldBuilder.OnGround(5f, 5f, 1.1f));
            Enemy2 = BuildEnemy(WorldBuilder.OnGround(-4f, 11f, 1.1f),
                WorldBuilder.OnGround(-7f, 11f, 1.1f), WorldBuilder.OnGround(-1f, 11f, 1.1f));

            // المعسكران (جنديان لكل معسكر حول نار مخيم) وعدوا الكهف
            var camp1 = BuildCamp(Camp1Center);
            var camp2 = BuildCamp(Camp2Center);
            var caveEnemies = BuildCaveEnemies();
            var chanters = BuildChanters();

            // السرداب يُبنى هنا كي يدخل حارساه في AllEnemies قبل الحلقة
            var cryptParent = new GameObject("BellCrypt");
            cryptResult = WorldBuilder.BuildCrypt(cryptParent.transform, worldTheme);
            CryptSeal = cryptResult.Seal;
            var chanterTint = new Color(0.32f, 0.45f, 0.42f);
            var cryptGuards = new[]
            {
                BuildEnemy(cryptResult.GuardPositions[0],
                    cryptResult.GuardPositions[0] + new Vector3(-1f, 0f, -1f),
                    cryptResult.GuardPositions[0] + new Vector3(1f, 0f, 1f),
                    chanterStats, chanterWeapon, chanterTint),
                BuildEnemy(cryptResult.GuardPositions[1],
                    cryptResult.GuardPositions[1] + new Vector3(-1f, 0f, 1f),
                    cryptResult.GuardPositions[1] + new Vector3(1f, 0f, -1f),
                    chanterStats, chanterWeapon, chanterTint)
            };

            var forest = BuildForestEnemies();

            AllEnemies = new[]
            {
                Enemy, Enemy2,
                camp1[0], camp1[1], camp2[0], camp2[1],
                caveEnemies[0], caveEnemies[1],
                chanters[0], chanters[1], chanters[2],
                cryptGuards[0], cryptGuards[1],
                forest[0], forest[1], forest[2], forest[3], // رماة
                forest[4], forest[5], forest[6], forest[7]  // جنود
            };

            BuildHudAndGameLoop();
            BuildBossArea(fy);
            BuildSoulsCache();
            BuildHorse();
            BuildGearPickups();
            BuildChapelAndStory();
            BuildCryptFight();
            BuildForestFight();
            BuildFlaskShards();
            BuildUpgradeStones();
            WireFeel();
            WireSaves();
            BuildTitleScreen();
        }

        // معركة الصدى: راحة السرداب، بوابته، البوس، الختم، والنصر بجوائزه.
        private void BuildCryptFight()
        {
            float floorY = WorldBuilder.CryptFloorY;

            // موقع الراحة الخامس (site 4) أسفل السلم + شعلته
            Loop.Graces.AddSite(4, cryptResult.GracePosition, discovered: false, "Bell Crypt");
            var markers = new GraceSiteMarker[Loop.graceMarkers.Length + 1];
            Loop.graceMarkers.CopyTo(markers, 0);
            markers[markers.Length - 1] =
                BuildGraceMarker(4, cryptResult.GracePosition - Vector3.up * 1.1f, lit: false);
            Loop.graceMarkers = markers;

            // الصدى
            Echo = BuildEcho(cryptResult.BossSpawn);

            // بوابة الضباب على مدخل القاعة (نمط بوابة الحارس)
            var triggerGo = new GameObject("CryptFogTrigger");
            // خلف الحاجز بما يكفي كي لا يُغلق فوق اللاعب لحظة اللمس
            triggerGo.transform.position = cryptResult.GateCenter + new Vector3(0f, 0f, 1.8f);
            var trigger = triggerGo.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(5f, 4f, 1f);
            var fogVisual = CreateBox("CryptFogVisual", cryptResult.GateCenter,
                new Vector3(4f, 4f, 0.3f), new Color(0.45f, 0.55f, 0.75f));
            var fogVisualCollider = fogVisual.GetComponent<Collider>();
            if (fogVisualCollider != null) fogVisualCollider.enabled = false;
            CryptGateBarrier = CreateBox("CryptFogBarrier", cryptResult.GateCenter,
                new Vector3(4f, 4f, 0.4f), new Color(0.3f, 0.4f, 0.6f));
            CryptGateBarrier.SetActive(false);
            var gate = triggerGo.AddComponent<FogGate>();
            gate.barrier = CryptGateBarrier;
            gate.OnPlayerEntered = () => Echo.BeginFight();

            Loop.echo = Echo;
            Loop.cryptGate = gate;
            cryptFog = fogVisual;
            Loop.cryptSealPosition = cryptResult.SealPosition;

            // الخاتمة توقظ ما تحت: الختم يغوص عند AshPlaced
            Loop.Story.FlagChanged += flag =>
            {
                if (flag == Story.StoryFlag.AshPlaced && CryptSeal != null)
                    CryptSeal.SetActive(false);
            };

            UI.HudBuilder.BuildBossBar(Echo);
            Echo.Defeated += () =>
            {
                Player.Wallet.Add(echoStats.soulsReward);
                OpenForever(gate, fogVisual);
                if (victoryBanner != null)
                    victoryBanner.Show("THE CHOIR RESTS");
                Loop.Story.Set(Story.StoryFlag.EchoDefeated);
                // النصل يولد مكان الجثة — مرة واحدة للأبد
                DropBlade(Echo.transform.position);
            };
        }

        private void DropBlade(Vector3 bodyCenter) =>
            BladePickup = BuildGearPickup(cantorsBladeData, null, bodyCenter + Vector3.up * 0.3f);

        // بعد هزيمة البوس: الضباب يختفي والعبور حر
        private static void OpenForever(FogGate gate, GameObject fogVisual)
        {
            gate.Disarm();
            var fogRenderer = fogVisual.GetComponent<Renderer>();
            if (fogRenderer != null) fogRenderer.enabled = false;
        }

        private EchoAvatar BuildEcho(Vector3 position)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "EchoOfTheChoir";
            go.transform.position = position;
            go.transform.localScale = new Vector3(1.1f, 1.6f, 1.1f); // نحيل طويل
            Tint(go, new Color(0.55f, 0.62f, 0.78f));

            go.SetActive(false); // اربط ثم فعّل

            RemoveBodyCollider(go);
            var controller = go.AddComponent<CharacterController>();
            controller.height = 2f;
            controller.radius = 0.4f;
            controller.center = Vector3.zero;

            var damageable = go.AddComponent<Damageable>();
            damageable.stats = echoStats;

            var hurtboxGo = new GameObject("Hurtbox");
            hurtboxGo.transform.SetParent(go.transform, false);
            var hurtCollider = hurtboxGo.AddComponent<CapsuleCollider>();
            hurtCollider.isTrigger = true;
            hurtCollider.height = 2f;
            hurtCollider.radius = 0.45f;
            var hurtbox = hurtboxGo.AddComponent<Hurtbox>();
            hurtbox.owner = damageable;

            var bladeGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bladeGo.name = "CantorsBladeHeld";
            bladeGo.transform.SetParent(go.transform, false);
            bladeGo.transform.localPosition = new Vector3(0f, 0.2f, 1.2f);
            bladeGo.transform.localScale = new Vector3(0.12f, 0.12f, 2.0f);
            Tint(bladeGo, new Color(0.75f, 0.8f, 0.9f));
            var bladeCollider = bladeGo.GetComponent<Collider>();
            bladeCollider.isTrigger = true;
            var bladeBody = bladeGo.AddComponent<Rigidbody>();
            bladeBody.isKinematic = true;
            var hitbox = bladeGo.AddComponent<Hitbox>();
            hitbox.ignoreOwner = damageable;

            var echo = go.AddComponent<EchoAvatar>();
            echo.stats = echoStats;
            echo.weaponHitbox = hitbox;
            echo.player = Player.transform;
            echo.playerDamageable = Player.Damageable;

            go.SetActive(true);
            var figure = Feel.FigureVisual.Attach(go, bladeGo, Feel.FigureStyle.Echo);
            echo.Brain.StateChanged += state => figure.Play(Feel.FigurePose.From(state));
            echo.Brain.HitboxOpen += _ => figure.Play(Feel.FigureAction.Strike);
            echo.Brain.HitboxClose += () => figure.Play(Feel.FigurePose.From(echo.Brain.CurrentState));
            return echo;
        }

        // اللعبة تفتح على عنوانها: غطاء أسود + إدخال مقفول حتى أول E.
        private void BuildTitleScreen()
        {
            var titleGo = new GameObject("TitleScreen");
            var title = titleGo.AddComponent<UI.TitleScreen>();
            title.cameraRig = Player.cameraRig;
            UI.HudBuilder.BuildTitleVisuals(title);
            Loop.titleScreen = title;
            title.HasSave = () => Saves.HasText;
            title.OnNewJourney = () => Loop.BeginGame(fresh: true);
            if (title.hintLabel != null)
                title.hintLabel.text = Saves.HasJourney ? UI.TitleScreen.ContinueHint
                    : Saves.HasText ? UI.TitleScreen.UnreadableHint : UI.TitleScreen.BeginHint;
            Player.InputLocked = true;
            EnemyAvatar.AggroSuppressed = true;
        }

        // ---- الحفظ ----

        private void WireSaves()
        {
            Saves = new SaveSystem(this, CreateStore?.Invoke());
            Loop.Saves = Saves;
            Loop.Story.FlagChanged += _ => Saves.RequestCheck();
            Loop.levelUpMenu.BindTravel(Loop.TravelDestinations, Loop.Graces.NameOf, id => Loop.TravelTo(id));
        }

        private void OnApplicationQuit() => Saves?.Flush();
        private void OnApplicationPause(bool paused) { if (paused) Saves?.Flush(); }

        // يعيد عالماً مبنياً للتو إلى ما كانت عليه الرحلة — بلا جوائز ولا أصوات.
        public void RestoreJourney(SaveData data)
        {
            Player.Progression.Restore(data.Vigor, data.Endurance, data.Strength, data.Mind);
            Player.ApplyProgression();

            var weapons = new[]
            {
                playerWeapon, greatswordData, twinDaggersData, spearData, warhammerData, cantorsBladeData
            };
            foreach (string name in data.Weapons)
                Player.Weapons.Add(System.Array.Find(weapons, w => w.weaponName == name));
            Player.Weapons.Select(System.Array.Find(weapons, w => w.weaponName == data.Weapon));
            var armors = new[] { clothArmorData, leatherArmorData, plateArmorData };
            foreach (string name in data.Armors)
                Player.Armors.Add(System.Array.Find(armors, a => a.armorName == name));
            Player.Armors.Select(System.Array.Find(armors, a => a.armorName == data.Armor));
            foreach (var spell in Player.Spells.Items)
                if (spell.spellName == data.Spell)
                {
                    Player.Spells.Select(spell);
                    break;
                }
            Player.EquipCurrentWeapon();
            Player.EquipCurrentArmor();
            Player.Upgrades.Restore(data.Stones, data.Levels);
            foreach (var pickup in Pickups)
                if (Owned(pickup.weapon, Player.Weapons.Items) || Owned(pickup.armor, Player.Armors.Items))
                    pickup.MarkCollected();

            foreach (string item in data.KeyItems) Player.KeyItems.Add(item);
            foreach (string name in data.Flags)
                if (System.Enum.TryParse(name, out Story.StoryFlag flag))
                    Loop.Story.Restore(flag);
            if (Loop.Story.IsSet(Story.StoryFlag.BellFound)) BellPickup.MarkCollected();
            if (Loop.Story.IsSet(Story.StoryFlag.BossDefeated))
            {
                Boss.RestoreDefeated();
                OpenForever(Loop.fogGate, bossFog);
            }
            if (Loop.Story.IsSet(Story.StoryFlag.AshPlaced))
            {
                CryptSeal.SetActive(false);
                StartThemeShift();
                TickThemeShift(ThemeShiftSeconds); // اللون الدافئ من أول إطار
            }
            if (Loop.Story.IsSet(Story.StoryFlag.EchoDefeated))
            {
                Vector3 body = Echo.transform.position;
                Echo.RestoreDefeated();
                OpenForever(Loop.cryptGate, cryptFog);
                if (!Owned(cantorsBladeData, Player.Weapons.Items))
                    DropBlade(body);
            }

            RestoreForest(data);
            if (data.CacheTaken) Cache.MarkCollected();
            foreach (var shard in Shards)
                if (data.Shards.Contains(shard.id))
                {
                    shard.MarkCollected();
                    Player.Flasks.Grow();
                }

            Player.Wallet.Add(data.Souls);
            Loop.RestorePlace(data);
            Player.Damageable.ResetToFull();
            Player.Stamina.ResetToFull();
            Player.Focus.ResetToFull();
            Player.Flasks.Refill();
        }

        private static bool Owned<T>(T item, System.Collections.Generic.IReadOnlyList<T> items) where T : class
        {
            if (item != null)
                foreach (var owned in items)
                    if (ReferenceEquals(owned, item))
                        return true;
            return false;
        }

        // شظيتا القارورة: خلف شجرة سيلا، وركن الكنيسة الشمالي الغربي خلف المرتّل
        private void BuildFlaskShards()
        {
            Vector3 chapel = WorldHeightmap.MarshCenter;
            Shards = new[]
            {
                BuildFlaskShard(0, WorldBuilder.OnGround(-43f, -70.6f, 0.6f)),
                BuildFlaskShard(1, new Vector3(chapel.x - 7.6f, WorldHeightmap.MarshFloorY + 0.9f, chapel.z + 16.4f))
            };
        }

        private FlaskShard BuildFlaskShard(int id, Vector3 position)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = $"FlaskShard_{id}";
            go.transform.position = position;
            go.transform.localScale = new Vector3(0.28f, 0.26f, 0.28f);
            Tint(go, new Color(0.95f, 0.3f, 0.16f));
            var shardCollider = go.GetComponent<Collider>();
            if (shardCollider != null) shardCollider.enabled = false;
            var shard = go.AddComponent<FlaskShard>();
            shard.id = id;
            shard.player = Player;
            shard.toast = Loop.toast;
            return shard;
        }

        // ربط الإحساس: hit-stop حسب حالة عقل اللاعب، واهتزازات الكاميرا.
        private void WireFeel()
        {
            var rig = Player.cameraRig;
            Effects = new GameObject("CombatEffects").AddComponent<Feel.CombatEffects>();
            var playerFigure = Player.GetComponent<Feel.FigureVisual>();
            playerFigure.Effects = Effects;

            // numberHeight: فوق رأس الهدف — الجندي +1.6، البوس (ضعف الطول) +3.8
            foreach (var enemy in AllEnemies)
                if (enemy != null)
                    WireEnemyFeel(enemy.Damageable, rig, numberHeight: 1.6f, chestHeight: 0.4f, flinch: 1f);
            if (Boss != null)
            {
                WireEnemyFeel(Boss.Damageable, rig, numberHeight: 3.8f, chestHeight: 0.6f, flinch: 0.35f);
                Boss.SlamLanded += () => rig?.Shake.Shake(0.35f, 0.4f);
            }
            if (Echo != null)
            {
                WireEnemyFeel(Echo.Damageable, rig, numberHeight: 2.4f, chestHeight: 0.5f, flinch: 0.5f);
                Echo.WaveLanded += () => rig?.Shake.Shake(0.3f, 0.35f);
            }
            if (Knight != null)
            {
                WireEnemyFeel(Knight.Damageable, rig, numberHeight: 2.6f, chestHeight: 0.7f, flinch: 0.4f,
                    Knight.rider.GetComponent<Feel.FigureVisual>());
                Knight.HeavyLanded += () => rig?.Shake.Shake(0.35f, 0.4f);
                Knight.HorseFell += () => rig?.Shake.Shake(0.3f, 0.5f);
            }
            Loop.fadeOverlay = UI.HudBuilder.BuildFadeOverlay();
            Player.Damageable.Damaged += packet =>
            {
                HitStop.Request(0.05f);
                float share = packet.HealthDamage / Player.Damageable.Health.Max;
                rig?.Shake.Shake(Mathf.Min(0.08f + 0.35f * share, 0.4f), 0.28f);
                Vector3 away = Player.transform.position - packet.SourcePosition;
                playerFigure.Flinch(away, 1f);
                Effects.Sparks(Player.transform.position + Vector3.up * 0.4f, away, HurtSparks, 7);
            };
            // الصد الناجح: ضربة على الحديد لا على الجسد — شرر للخارج ورجّة قصيرة
            Player.Brain.HitBlocked += packet =>
            {
                HitStop.Request(0.045f);
                rig?.Shake.Shake(0.07f, 0.16f);
                Vector3 toAttacker = packet.SourcePosition - Player.transform.position;
                toAttacker.y = 0f;
                playerFigure.Flinch(toAttacker * -1f, 0.45f);
                Effects.Sparks(Player.transform.position + Vector3.up * 0.5f + toAttacker.normalized * 0.6f,
                    toAttacker, SteelSparks, 10, 5.5f);
            };
            Player.Brain.GuardBroken += () => rig?.Shake.Shake(0.25f, 0.3f);
            // الشربة: دفء يصعد من الجسد لحظة العلاج
            Player.Brain.FlaskDrunk += () =>
                Effects.Sparks(Player.transform.position + Vector3.up * 0.2f, Vector3.up, FlaskSparks, 12, 3f);
            // إشعار تبديل العتاد (Tab/G/V) باسم القطعة
            Player.GearChanged += message => Loop.toast?.Show(message);
        }

        public const float HeavyPoise = 30f;
        private static readonly Color SteelSparks = new Color(1f, 0.86f, 0.5f);
        private static readonly Color FlaskSparks = new Color(1f, 0.55f, 0.25f);
        private static readonly Color HurtSparks = new Color(0.62f, 0.12f, 0.1f);

        // ضربة على عدو: التجميد من وزن السلاح، والاهتزاز درجات (خفيفة/ثقيلة/كسر توازن/قتل).
        private void WireEnemyFeel(Damageable target, ThirdPersonCamera rig,
            float numberHeight, float chestHeight, float flinch, Feel.FigureVisual figure = null)
        {
            if (figure == null) figure = target.GetComponent<Feel.FigureVisual>();
            if (figure != null) figure.Effects = Effects;

            target.Damaged += packet =>
            {
                bool heavy = packet.PoiseDamage >= HeavyPoise; // وزن الضربة نفسها: السحر لا يرث وزن السلاح
                bool killed = target.Health.IsDead;

                HitStop.Request(killed ? 0.13f : Feel.HitStopLogic.ForPoise(packet.PoiseDamage));
                if (heavy || killed) rig?.Shake.Shake(0.15f, 0.25f);
                else rig?.Shake.Shake(0.045f, 0.12f);

                Vector3 position = target.transform.position;
                Vector3 away = position - Player.transform.position;
                away.y = 0f;
                if (figure != null) figure.Flinch(away, heavy ? flinch * 1.4f : flinch);
                // من سطح الجسد باتجاه اللاعب: لا تولد داخل الحارس ولا يخفيها خلفه
                float surface = 0.45f * target.transform.localScale.x + 0.05f;
                Effects.Sparks(position + Vector3.up * chestHeight - away.normalized * surface,
                    away * -1f, SteelSparks, heavy || killed ? 14 : 7, heavy ? 6f : 4.5f);
                Feel.DamageNumber.Spawn(position + Vector3.up * numberHeight, packet.HealthDamage);
            };
            // كسر التوازن = فرصة العقاب: أوضح لحظة في القتال
            target.PoiseBroken += () =>
            {
                HitStop.Request(0.12f);
                rig?.Shake.Shake(0.18f, 0.28f);
                Effects.Sparks(target.transform.position + Vector3.up * chestHeight,
                    target.transform.position - Player.transform.position, Color.white, 16, 6.5f);
            };
        }

        // الكنيسة الغارقة والقصة: البناء، موقع الراحة الرابع، الماء الضحل،
        // الشخصيات الثلاث، الجرس، المذبح، وربط الأعلام وتحول اللون.
        private void BuildChapelAndStory()
        {
            var parent = new GameObject("SunkenChapel");
            var chapel = WorldBuilder.BuildChapel(parent.transform, worldTheme);
            MarshWater = chapel.WaterPlane;

            // موقع الراحة الرابع (site 3) على أرض جافة قبالة المستنقع من الجنوب-الغرب
            // (خارج الحوض ومنطقة دمجه ومربع سطح الماء — لا راحة غارقة)
            var chapelGrace = WorldBuilder.OnGround(80f, 40f, 1.1f);
            Loop.Graces.AddSite(3, chapelGrace, discovered: false, "Sunken Chapel");
            Loop.graceMarkers = new[]
            {
                Loop.graceMarkers[0], Loop.graceMarkers[1], Loop.graceMarkers[2],
                BuildGraceMarker(3, chapelGrace - Vector3.up * 1.1f, lit: false)
            };

            // الماء الضحل يبطئ اللاعب، والحصان ممنوع في المستنقع
            // الحد عند مركز لاعب واقف على القاع ناقص هامش: أول نزلة في درج السرداب جافة
            Vector3 marshCenter = WorldHeightmap.MarshCenter;
            marshCenter.y = WorldHeightmap.MarshFloorY + 0.8f;
            Player.marsh = new MarshZone(marshCenter, WorldHeightmap.MarshRadius);
            Player.mountForbiddenZones.Add(new ForbiddenZone
            {
                Center = WorldHeightmap.MarshCenter,
                Radius = WorldHeightmap.MarshRadius
            });

            // الشخصيات الثلاث — ألوان مميزة، لا Damageable ولا lock-on
            float fy = WorldHeightmap.FortPlateauHeight;
            var mara = BuildNpc(Story.StoryLibrary.Mara(),
                WorldBuilder.OnGround(4f, -96f, 1.1f), new Color(0.75f, 0.55f, 0.3f));
            var valion = BuildNpc(Story.StoryLibrary.Valion(),
                new Vector3(8.5f, fy + 1.1f, 17f), new Color(0.5f, 0.55f, 0.65f));
            var sila = BuildNpc(Story.StoryLibrary.Sila(),
                WorldBuilder.OnGround(-40f, -70f, 1.1f), new Color(0.8f, 0.78f, 0.7f));
            // شجرة سيلا الميتة — معلم بصري يلتقطه البصر من بعيد
            CreateBox("SilaTree", WorldBuilder.OnGround(-41.5f, -70f, 2.5f),
                new Vector3(0.5f, 5f, 0.5f), worldTheme.deadTreeColor);
            Loop.npcs = new[] { mara, valion, sila };

            // الجرس الصدئ في غرفة كنز الكهف
            float caveFloorY = WorldHeightmap.GetHeight(
                WorldHeightmap.CaveMouthCenter.x, WorldHeightmap.CaveMouthCenter.z);
            var bellGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bellGo.name = "Pickup_RustedBell";
            bellGo.transform.position = new Vector3(
                WorldBuilder.CaveRoomCenter.x - 2f, caveFloorY + 0.6f, WorldBuilder.CaveRoomCenter.z - 2f);
            bellGo.transform.localScale = new Vector3(0.4f, 0.4f, 0.4f);
            Tint(bellGo, new Color(0.65f, 0.6f, 0.45f));
            var bellCollider = bellGo.GetComponent<Collider>();
            if (bellCollider != null) bellCollider.enabled = false;
            BellPickup = bellGo.AddComponent<Story.KeyItemPickup>();
            BellPickup.itemName = Story.StoryLibrary.RustedBell;
            BellPickup.description = Story.StoryLibrary.RustedBellDescription;
            BellPickup.flagOnCollect = Story.StoryFlag.BellFound;
            BellPickup.player = Player;
            BellPickup.story = Loop.Story;
            BellPickup.toast = Loop.toast;

            // المذبح والواجهة والأعلام
            Loop.altarPosition = chapel.AltarPosition;
            Loop.dialoguePanel = UI.HudBuilder.BuildDialoguePanel();
            Loop.banner = victoryBanner;
            Boss.Defeated += () => Loop.Story.Set(Story.StoryFlag.BossDefeated);
            Loop.Story.FlagChanged += flag =>
            {
                if (flag == Story.StoryFlag.AshPlaced)
                    StartThemeShift();
            };
        }

        private Story.NpcAvatar BuildNpc(Story.NpcQuestline questline, Vector3 position, Color tint)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = $"Npc_{questline.NpcName}";
            go.transform.position = position;
            Tint(go, tint);
            // جسد صلب يقف في مكانه — لا Damageable ولا Hurtbox: لا يُقتل ولا يُستهدف
            var npc = go.AddComponent<Story.NpcAvatar>();
            npc.Questline = questline;
            Feel.FigureVisual.Attach(go, null, Feel.FigureStyle.Villager);
            return npc;
        }

        private const float ThemeShiftSeconds = 8f;

        // الخاتمة: المرج يستعيد مسحة لون — تحول 8 ثوانٍ نحو سماء أدفأ وضباب أخف
        private void StartThemeShift()
        {
            var warm = ScriptableObject.CreateInstance<WorldTheme>();
            warm.sunColor = new Color(1f, 0.93f, 0.78f);
            warm.sunIntensity = 1.15f;
            warm.sunPitchDegrees = worldTheme.sunPitchDegrees;
            warm.sunYawDegrees = worldTheme.sunYawDegrees;
            warm.fogColor = new Color(0.8f, 0.8f, 0.7f);
            warm.fogDensity = 0.0045f;
            warm.ambient = new Color(0.52f, 0.52f, 0.46f);
            warm.skyColor = new Color(0.72f, 0.78f, 0.66f);
            warm.grassColor = new Color(0.38f, 0.48f, 0.28f);
            warm.highGroundColor = worldTheme.highGroundColor;
            warm.rockColor = worldTheme.rockColor;
            warm.deadTreeColor = worldTheme.deadTreeColor;
            warm.ruinColor = worldTheme.ruinColor;
            warm.caveColor = worldTheme.caveColor;

            workingTheme = ScriptableObject.CreateInstance<WorldTheme>();
            ActiveThemeShift = new ThemeShift(worldTheme, warm, ThemeShiftSeconds);
        }

        private void Update()
        {
            // hit-stop يُدار بزمن غير مقيس كي لا يجمد نفسه
            HitStop.Tick(Time.unscaledDeltaTime);
            Time.timeScale = HitStop.CurrentScale;
            Saves.Tick(Time.unscaledDeltaTime);

            TickThemeShift(Time.deltaTime);
            TickForestFog();
        }

        // تكّة تحول اللون — مفصولة عن Update لتُختبر في الشيم، وبكاش
        // للشمس والكاميرا (لا GameObject.Find كل إطار).
        public void TickThemeShift(float dt)
        {
            if (ActiveThemeShift == null)
                return;
            ActiveThemeShift.Tick(dt);
            var blended = ActiveThemeShift.Blend(workingTheme);
            if (cachedSun == null)
            {
                var sunGo = GameObject.Find("Sun");
                cachedSun = sunGo != null ? sunGo.GetComponent<Light>() : null;
            }
            if (cachedCamera == null)
                cachedCamera = Camera.main;
            WorldBuilder.ApplyThemeTo(blended, cachedSun);
            if (cachedCamera != null)
                cachedCamera.backgroundColor = blended.skyColor;
            if (ActiveThemeShift.Done)
                ActiveThemeShift = null; // اكتمل — السمة الدافئة مطبقة
        }

        // المرتّلون الغارقون الثلاثة: داخل المستنقع حول الكنيسة، بلون غارق
        private EnemyAvatar[] BuildChanters()
        {
            var tint = new Color(0.32f, 0.45f, 0.42f);
            // مواقعهم داخل مستطيل أرضية الكنيسة الحجرية (سمكها 0.3) —
            // الإزاحة 1.4 = 0.3 بلاطة + 1.1 نصف الجسم، كي لا يولدوا داخلها
            return new[]
            {
                BuildEnemy(WorldBuilder.OnGround(112f, 70f, 1.4f),
                    WorldBuilder.OnGround(110f, 68f, 1.4f), WorldBuilder.OnGround(114f, 72f, 1.4f),
                    chanterStats, chanterWeapon, tint),
                BuildEnemy(WorldBuilder.OnGround(128f, 72f, 1.4f),
                    WorldBuilder.OnGround(126f, 70f, 1.4f), WorldBuilder.OnGround(130f, 74f, 1.4f),
                    chanterStats, chanterWeapon, tint),
                // غرب المذبح: ختم السرداب يشغل وسط الصدر (z 93.5-94.5)
                BuildEnemy(WorldBuilder.OnGround(114f, 92f, 1.4f),
                    WorldBuilder.OnGround(113f, 90f, 1.4f), WorldBuilder.OnGround(115f, 94f, 1.4f),
                    chanterStats, chanterWeapon, tint)
            };
        }

        private void BuildGearPickups()
        {
            float fy = WorldHeightmap.FortPlateauHeight;
            Vector3 caveRoom = WorldBuilder.CaveRoomCenter;
            float caveFloorY = WorldHeightmap.GetHeight(
                WorldHeightmap.CaveMouthCenter.x, WorldHeightmap.CaveMouthCenter.z);

            // الترتيب مثبت: [0] السيف العظيم (يعتمده اختبار دورة الحياة)
            Pickups = new[]
            {
                BuildGearPickup(greatswordData, null, new Vector3(2f, fy + 0.6f, 35f)),
                BuildGearPickup(null, plateArmorData, new Vector3(-2f, fy + 0.6f, 35f)),
                BuildGearPickup(twinDaggersData, null,
                    new Vector3(caveRoom.x + 3f, caveFloorY + 0.6f, caveRoom.z + 3f)),
                BuildGearPickup(spearData, null,
                    WorldBuilder.OnGround(Camp1Center.x, Camp1Center.z + 3f, 0.6f)),
                BuildGearPickup(warhammerData, null,
                    WorldBuilder.OnGround(Camp2Center.x, Camp2Center.z + 3f, 0.6f)),
                BuildGearPickup(null, leatherArmorData,
                    WorldBuilder.OnGround(6f, -95f, 0.6f))
            };
        }

        private GearPickup BuildGearPickup(WeaponData weaponData, ArmorData armorData, Vector3 position)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = weaponData != null ? $"Pickup_{weaponData.weaponName}" : $"Pickup_{armorData.armorName}";
            go.transform.position = position;
            go.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);
            Tint(go, weaponData != null ? new Color(0.85f, 0.75f, 0.4f) : new Color(0.6f, 0.65f, 0.8f));
            var pickupCollider = go.GetComponent<Collider>();
            if (pickupCollider != null) pickupCollider.enabled = false;

            var pickup = go.AddComponent<GearPickup>();
            pickup.weapon = weaponData;
            pickup.armor = armorData;
            pickup.player = Player;
            pickup.toast = Loop != null ? Loop.toast : null;
            return pickup;
        }

        private void BuildHorse()
        {
            // الجذر بمقياس 1 دائماً: الراكب يُربط به، فلا يتشوه مقياسه أبداً —
            // استطالة الحصان على ابن مرئي منفصل فقط
            var go = new GameObject("Steed");
            go.transform.position = WorldBuilder.OnGround(5f, -30f, 0.9f);
            go.SetActive(false);

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(go.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.25f, 0f); // مرفوع عن القوائم
            body.transform.localScale = new Vector3(0.75f, 0.5f, 1.8f);
            Tint(body, new Color(0.45f, 0.32f, 0.22f));
            RemoveBodyCollider(body);

            var controller = go.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.5f;
            controller.center = Vector3.zero;

            Feel.SteedVisual.Attach(go, new Color(0.45f, 0.32f, 0.22f));
            Horse = go.AddComponent<HorseAvatar>();
            Horse.cameraTransform = Camera.main != null ? Camera.main.transform
                : Player.cameraRig != null ? Player.cameraRig.transform : null;

            Player.horse = Horse;
            // 48 لا 38: هندسة الحصن تمتد حتى ~46.5م (غرفة البوس) بعد قرار الهضبة
            Player.mountForbiddenZones.Add(new ForbiddenZone { Center = Vector3.zero, Radius = 48f });
            Player.mountForbiddenZones.Add(new ForbiddenZone
            {
                Center = new Vector3((WorldHeightmap.CaveMouthCenter.x + WorldBuilder.CaveRoomCenter.x) * 0.5f,
                    0f, WorldHeightmap.CaveMouthCenter.z),
                Radius = 20f // النفق والغرفة
            });

            go.SetActive(true); // يجري Awake (الذي يخفيه فوراً حتى الاستدعاء)
        }

        private EnemyAvatar[] BuildCamp(Vector3 center)
        {
            // نار المخيم: صندوق متوهج يحدد الموقع من بعيد
            var fire = CreateBox("Campfire", WorldBuilder.OnGround(center.x, center.z, 0.3f),
                new Vector3(0.8f, 0.6f, 0.8f), new Color(0.9f, 0.45f, 0.15f));
            var fireCollider = fire.GetComponent<Collider>();
            if (fireCollider != null) fireCollider.enabled = false;

            return new[]
            {
                BuildEnemy(WorldBuilder.OnGround(center.x - 3f, center.z, 1.1f),
                    WorldBuilder.OnGround(center.x - 5f, center.z - 2f, 1.1f),
                    WorldBuilder.OnGround(center.x - 1f, center.z + 2f, 1.1f)),
                BuildEnemy(WorldBuilder.OnGround(center.x + 3f, center.z, 1.1f),
                    WorldBuilder.OnGround(center.x + 5f, center.z + 2f, 1.1f),
                    WorldBuilder.OnGround(center.x + 1f, center.z - 2f, 1.1f))
            };
        }

        private EnemyAvatar[] BuildCaveEnemies()
        {
            Vector3 room = WorldBuilder.CaveRoomCenter;
            float floorY = WorldHeightmap.GetHeight(
                WorldHeightmap.CaveMouthCenter.x, WorldHeightmap.CaveMouthCenter.z);
            return new[]
            {
                BuildEnemy(new Vector3(room.x - 2f, floorY + 1.1f, room.z + 2f),
                    new Vector3(room.x - 4f, floorY + 1.1f, room.z), new Vector3(room.x, floorY + 1.1f, room.z + 4f)),
                BuildEnemy(new Vector3(room.x + 2f, floorY + 1.1f, room.z - 2f),
                    new Vector3(room.x + 4f, floorY + 1.1f, room.z), new Vector3(room.x, floorY + 1.1f, room.z - 4f))
            };
        }

        private void BuildSoulsCache()
        {
            Vector3 room = WorldBuilder.CaveRoomCenter;
            float floorY = WorldHeightmap.GetHeight(
                WorldHeightmap.CaveMouthCenter.x, WorldHeightmap.CaveMouthCenter.z);
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "SoulsCache";
            go.transform.position = new Vector3(room.x - 5f, floorY + 0.8f, room.z);
            go.transform.localScale = new Vector3(0.5f, 0.8f, 0.5f);
            Tint(go, new Color(0.6f, 0.95f, 0.75f));
            var cacheCollider = go.GetComponent<Collider>();
            if (cacheCollider != null) cacheCollider.enabled = false;

            Cache = go.AddComponent<SoulsCache>();
            Loop.cache = Cache;
        }

        private void BuildHudAndGameLoop()
        {
            var (_, _, deathScreen) = UI.HudBuilder.BuildPlayerHud(Player);
            LockOnBar = UI.HudBuilder.BuildEnemyBar(Player.lockOn);

            Loop = gameObject.AddComponent<GameLoop>();
            Loop.Initialize(Player, AllEnemies, deathScreen);
            Loop.toast = UI.HudBuilder.BuildToast(Player);
            Loop.levelUpMenu = UI.HudBuilder.BuildLevelUpMenu(Player);

            BuildGraceSites();
        }

        private void BuildGraceSites()
        {
            // الموقع 0 (مكتشف) أضافته Initialize عند نقطة البداية (بوابة الحصن)؛
            // 1 منتصف المرج؛ 2 فم الكهف
            // مواضع الإحياء بمركز اللاعب (+1.1) — موضع على سطح الأرض تماماً
            // يدفن الكبسولة نصفها في الـ MeshCollider عند الإحياء
            var midGrace = WorldBuilder.OnGround(WorldHeightmap.MidGraceCenter.x,
                WorldHeightmap.MidGraceCenter.z, 1.1f);
            var caveGrace = WorldBuilder.OnGround(WorldHeightmap.CaveMouthCenter.x,
                WorldHeightmap.CaveMouthCenter.z, 1.1f);
            Loop.Graces.AddSite(1, midGrace, discovered: false, "Meadow Crossing");
            Loop.Graces.AddSite(2, caveGrace, discovered: false, "Cave Mouth");

            Loop.graceMarkers = new[]
            {
                BuildGraceMarker(0, Player.transform.position - Vector3.up * 1.1f, lit: true),
                BuildGraceMarker(1, midGrace - Vector3.up * 1.1f, lit: false),
                BuildGraceMarker(2, caveGrace - Vector3.up * 1.1f, lit: false)
            };
        }

        private void BuildBossArea(float fy)
        {
            // غرفة البوس 22×22 شمال الساحة خلف الفتحة — كلها فوق هضبة الحصن
            // 4سم فوق سطح الهضبة: سطحان متطابقان يتنازعان الرسم فتومض الأرض
            CreateBox("BossFloor", new Vector3(0f, fy - 0.46f, 31f), new Vector3(22f, 1f, 22f), new Color(0.22f, 0.2f, 0.26f));
            CreateBox("BossWall_N", new Vector3(0f, fy + 2f, 41.5f), new Vector3(24f, 4f, 1f), new Color(0.18f, 0.18f, 0.2f));
            CreateBox("BossWall_W", new Vector3(-10.5f, fy + 2f, 31f), new Vector3(1f, 4f, 22f), new Color(0.18f, 0.18f, 0.2f));
            CreateBox("BossWall_E", new Vector3(10.5f, fy + 2f, 31f), new Vector3(1f, 4f, 22f), new Color(0.18f, 0.18f, 0.2f));
            // سد جانبي الممر بين الساحة والغرفة
            CreateBox("Corridor_W", new Vector3(1.5f, fy + 2f, 20.9f), new Vector3(1f, 4f, 1.8f), new Color(0.18f, 0.18f, 0.2f));
            CreateBox("Corridor_E", new Vector3(6.5f, fy + 2f, 20.9f), new Vector3(1f, 4f, 1.8f), new Color(0.18f, 0.18f, 0.2f));

            Boss = BuildBoss(new Vector3(0f, fy + 1.8f, 33f));

            // جدار الضباب المرئي في الفتحة (x 2..6 عند z=20.5) — عبوره حر، بلا تصادم
            var fogVisual = CreateBox("FogVisual", new Vector3(4f, fy + 2f, 20.5f), new Vector3(4f, 4f, 0.3f), new Color(0.55f, 0.45f, 0.7f));
            var fogVisualCollider = fogVisual.GetComponent<Collider>();
            if (fogVisualCollider != null) fogVisualCollider.enabled = false;

            // المشغّل داخل الغرفة (z=22.5): لا يُقفل الحاجز إلا واللاعب داخلها فعلاً
            var triggerGo = new GameObject("FogGateTrigger");
            triggerGo.transform.position = new Vector3(4f, fy + 2f, 22.5f);
            var triggerCollider = triggerGo.AddComponent<BoxCollider>();
            triggerCollider.isTrigger = true;
            triggerCollider.size = new Vector3(4f, 4f, 0.6f);

            var barrier = CreateBox("FogBarrier", new Vector3(4f, fy + 2f, 20.5f), new Vector3(4f, 4f, 0.4f), new Color(0.35f, 0.25f, 0.5f));
            barrier.SetActive(false);
            var gate = triggerGo.AddComponent<FogGate>();
            gate.barrier = barrier;
            gate.OnPlayerEntered = () => Boss.BeginFight();

            Loop.boss = Boss;
            Loop.fogGate = gate;
            bossFog = fogVisual;

            victoryBanner = UI.HudBuilder.BuildBanner();
            UI.HudBuilder.BuildBossBar(Boss);
            Boss.Defeated += () =>
            {
                Player.Wallet.Add(bossStats.soulsReward);
                OpenForever(gate, fogVisual); // المواصفة §5
                if (victoryBanner != null)
                    victoryBanner.Show("GREAT ENEMY FELLED");
            };
        }

        private BossAvatar BuildBoss(Vector3 position)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "ArenaWarden";
            go.transform.position = position;
            go.transform.localScale = new Vector3(1.8f, 1.8f, 1.8f);
            Tint(go, new Color(0.4f, 0.15f, 0.3f));

            go.SetActive(false); // نمط «اربط ثم فعّل»

            RemoveBodyCollider(go);
            var controller = go.AddComponent<CharacterController>();
            controller.height = 2f;
            controller.radius = 0.45f;
            controller.center = Vector3.zero;

            var damageable = go.AddComponent<Damageable>();
            damageable.stats = bossStats;

            var hurtboxGo = new GameObject("Hurtbox");
            hurtboxGo.transform.SetParent(go.transform, false);
            var hurtCollider = hurtboxGo.AddComponent<CapsuleCollider>();
            hurtCollider.isTrigger = true;
            hurtCollider.height = 2f;
            hurtCollider.radius = 0.5f;
            var hurtbox = hurtboxGo.AddComponent<Hurtbox>();
            hurtbox.owner = damageable;

            var weaponGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            weaponGo.name = "GreatClub";
            weaponGo.transform.SetParent(go.transform, false);
            weaponGo.transform.localPosition = new Vector3(0f, 0.2f, 1.1f);
            weaponGo.transform.localScale = new Vector3(0.35f, 0.35f, 1.4f);
            Tint(weaponGo, new Color(0.72f, 0.57f, 0.37f)); // السلاح هو الإعلان: أفتح ما في العدو
            var weaponCollider = weaponGo.GetComponent<Collider>();
            weaponCollider.isTrigger = true;
            var weaponBody = weaponGo.AddComponent<Rigidbody>();
            weaponBody.isKinematic = true;
            var hitbox = weaponGo.AddComponent<Hitbox>();
            hitbox.ignoreOwner = damageable;

            var boss = go.AddComponent<BossAvatar>();
            boss.stats = bossStats;
            boss.weaponHitbox = hitbox;
            boss.player = Player.transform;
            boss.playerDamageable = Player.Damageable;

            go.SetActive(true);
            var figure = Feel.FigureVisual.Attach(go, weaponGo, Feel.FigureStyle.Warden);
            boss.Brain.StateChanged += state => figure.Play(Feel.FigurePose.From(state));
            boss.Brain.HitboxOpen += _ => figure.Play(Feel.FigureAction.Strike);
            boss.Brain.HitboxClose += () => figure.Play(Feel.FigurePose.From(boss.Brain.CurrentState));
            return boss;
        }

        private GraceSiteMarker BuildGraceMarker(int siteId, Vector3 position, bool lit)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = $"Grace_{siteId}";
            // بجانب نقطة الراحة لا فوقها: الإحياء يقع على النقطة نفسها
            go.transform.position = position + new Vector3(1.2f, 0.45f, 0f);
            go.transform.localScale = new Vector3(0.6f, 0.45f, 0.6f);
            var collider = go.GetComponent<Collider>();
            if (collider != null) collider.enabled = false;

            var marker = go.AddComponent<GraceSiteMarker>();
            marker.siteId = siteId;
            marker.SetLit(lit);
            return marker;
        }

        private EnemyAvatar BuildEnemy(Vector3 position, Vector3 patrolA, Vector3 patrolB,
            CharacterStats statsOverride = null, WeaponData weaponOverride = null,
            Color? tintOverride = null, bool archer = false)
        {
            var stats = statsOverride != null ? statsOverride : enemyStats;
            var weaponData = weaponOverride != null ? weaponOverride : enemyWeapon;
            Color tint = tintOverride ?? new Color(0.6f, 0.2f, 0.2f);

            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = archer ? "AshArcher" : statsOverride != null ? "DrownedChanter" : "EnemyMelee";
            go.transform.position = position;
            Tint(go, tint);

            go.SetActive(false); // نفس نمط اللاعب: اربط ثم فعّل

            // جسم العدو: CharacterController بدل الـ collider الصلب حتى لا يخترق
            // الجدران والصناديق واللاعب أثناء المطاردة
            RemoveBodyCollider(go);
            var controller = go.AddComponent<CharacterController>();
            controller.height = 2f;
            controller.radius = 0.4f;
            controller.center = Vector3.zero;

            var damageable = go.AddComponent<Damageable>();
            damageable.stats = stats;

            var hurtboxGo = new GameObject("Hurtbox");
            hurtboxGo.transform.SetParent(go.transform, false);
            var hurtCollider = hurtboxGo.AddComponent<CapsuleCollider>();
            hurtCollider.isTrigger = true;
            hurtCollider.height = 2f;
            hurtCollider.radius = 0.45f;
            var hurtbox = hurtboxGo.AddComponent<Hurtbox>();
            hurtbox.owner = damageable;

            var weaponGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            weaponGo.name = "Weapon";
            weaponGo.transform.SetParent(go.transform, false);
            weaponGo.transform.localPosition = new Vector3(0f, 0.2f, 1.0f);
            weaponGo.transform.localScale = new Vector3(0.25f, 0.25f, 1.6f);
            Tint(weaponGo, new Color(0.78f, 0.75f, 0.7f));
            var weaponCollider = weaponGo.GetComponent<Collider>();
            weaponCollider.isTrigger = true;
            var weaponBody = weaponGo.AddComponent<Rigidbody>();
            weaponBody.isKinematic = true;
            var hitbox = weaponGo.AddComponent<Hitbox>();
            hitbox.ignoreOwner = damageable;

            var enemy = go.AddComponent<EnemyAvatar>();
            enemy.stats = stats;
            enemy.weapon = weaponData;
            enemy.weaponHitbox = hitbox;
            enemy.player = Player.transform;
            enemy.patrolA = patrolA;
            enemy.patrolB = patrolB;
            enemy.baseTint = tint;
            enemy.ranged = archer;
            enemy.playerDamageable = Player.Damageable;

            go.SetActive(true);
            var figure = Feel.FigureVisual.Attach(go, weaponGo,
                archer ? Feel.FigureStyle.Archer : statsOverride != null ? Feel.FigureStyle.Chanter : Feel.FigureStyle.Soldier);
            enemy.Brain.StateChanged += state => figure.Play(
                archer && state == EnemyStateId.AttackWindup ? Feel.FigureAction.Cast : Feel.FigurePose.From(state));
            enemy.Damageable.Died += () => Player.Wallet.Add(stats.soulsReward);
            return enemy;
        }

        private void BuildCamera(PlayerAvatar player)
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                var cameraGo = new GameObject("Main Camera");
                cameraGo.tag = "MainCamera";
                camera = cameraGo.AddComponent<Camera>();
                cameraGo.AddComponent<AudioListener>();
            }

            camera.nearClipPlane = ThirdPersonCamera.NearClip;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = worldTheme.skyColor; // سماء الغروب الشاحبة

            var rig = camera.gameObject.AddComponent<ThirdPersonCamera>();
            rig.followTarget = player.transform;

            var lockOn = player.gameObject.AddComponent<LockOnSystem>();
            lockOn.motor = player.GetComponent<PlayerMotor>();
            lockOn.cameraTransform = camera.transform;
            rig.lockOn = lockOn;

            player.lockOn = lockOn;
            player.cameraRig = rig;
            player.GetComponent<PlayerMotor>().cameraTransform = camera.transform;
        }

        // الحصن المهجور فوق الهضبة — أرضيته هي سطح الهضبة نفسه (الإضاءة
        // والضباب صارا مسؤولية WorldBuilder.ApplyTheme).
        private void BuildArena(float fy)
        {
            // الجدار الشمالي بفتحة (x من 2 إلى 6) تقود لغرفة البوس
            CreateBox("Wall_N_Left", new Vector3(-9.5f, fy + 2f, 20.5f), new Vector3(23f, 4f, 1f), new Color(0.2f, 0.2f, 0.22f));
            CreateBox("Wall_N_Right", new Vector3(13.5f, fy + 2f, 20.5f), new Vector3(15f, 4f, 1f), new Color(0.2f, 0.2f, 0.22f));
            // الجدار الجنوبي ببوابة مفتوحة (x من -3 إلى 3) يدخل منها اللاعب من المرج
            CreateBox("Wall_S_Left", new Vector3(-12f, fy + 2f, -20.5f), new Vector3(18f, 4f, 1f), new Color(0.2f, 0.2f, 0.22f));
            CreateBox("Wall_S_Right", new Vector3(12f, fy + 2f, -20.5f), new Vector3(18f, 4f, 1f), new Color(0.2f, 0.2f, 0.22f));
            CreateBox("Wall_E", new Vector3(20.5f, fy + 2f, 0f), new Vector3(1f, 4f, 42f), new Color(0.2f, 0.2f, 0.22f));
            CreateBox("Wall_W", new Vector3(-20.5f, fy + 2f, 0f), new Vector3(1f, 4f, 42f), new Color(0.2f, 0.2f, 0.22f));

            CreateBox("Crate_A", new Vector3(5f, fy + 1f, 3f), new Vector3(2f, 2f, 2f), new Color(0.35f, 0.3f, 0.25f));
            CreateBox("Crate_B", new Vector3(-6f, fy + 1f, -2f), new Vector3(2f, 2f, 2f), new Color(0.35f, 0.3f, 0.25f));
            CreateBox("Crate_C", new Vector3(2f, fy + 1f, 9f), new Vector3(2f, 2f, 2f), new Color(0.35f, 0.3f, 0.25f));
        }

        private PlayerAvatar BuildPlayer(Vector3 position)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "Player";
            go.transform.position = position;
            Tint(go, new Color(0.75f, 0.75f, 0.85f));

            // مهم: AddComponent على كائن نشط يستدعي Awake قبل ضبط الحقول —
            // نبني معطّلاً، نربط كل الحقول، ثم نفعّل فيجري Awake بترتيب سليم.
            go.SetActive(false);

            // الكبسولة البدائية تأتي بـ CapsuleCollider صلب — نستبدله بـ CharacterController
            RemoveBodyCollider(go);
            var controller = go.AddComponent<CharacterController>();
            controller.height = 2f;
            controller.radius = 0.4f;
            controller.center = Vector3.zero;
            // حافة أرضية الكنيسة 0.3م تساوي stepOffset الافتراضي بالضبط —
            // قيمة صريحة أعلى تضمن الصعود (وإلا صار المذبح/الخاتمة بلا طريق)
            controller.stepOffset = 0.5f;

            var damageable = go.AddComponent<Damageable>();
            damageable.stats = playerStats;

            // Hurtbox: trigger منفصل يستقبل ضربات العدو
            var hurtboxGo = new GameObject("Hurtbox");
            hurtboxGo.transform.SetParent(go.transform, false);
            var hurtCollider = hurtboxGo.AddComponent<CapsuleCollider>();
            hurtCollider.isTrigger = true;
            hurtCollider.height = 2f;
            hurtCollider.radius = 0.45f;
            var hurtbox = hurtboxGo.AddComponent<Hurtbox>();
            hurtbox.owner = damageable;

            // السلاح: صندوق أمام اللاعب، الـ Hitbox عليه
            var weaponGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            weaponGo.name = "Weapon";
            weaponGo.transform.SetParent(go.transform, false);
            weaponGo.transform.localPosition = new Vector3(0f, 0.2f, 1.0f);
            weaponGo.transform.localScale = new Vector3(0.25f, 0.25f, 1.6f);
            Tint(weaponGo, new Color(0.6f, 0.6f, 0.65f));
            var weaponCollider = weaponGo.GetComponent<Collider>();
            weaponCollider.isTrigger = true;
            var weaponBody = weaponGo.AddComponent<Rigidbody>();
            weaponBody.isKinematic = true;
            var hitbox = weaponGo.AddComponent<Hitbox>();
            hitbox.ignoreOwner = damageable;

            var motor = go.AddComponent<PlayerMotor>();
            motor.stats = playerStats;
            motor.cameraTransform = Camera.main != null ? Camera.main.transform : null;

            var avatar = go.AddComponent<PlayerAvatar>();
            avatar.stats = playerStats;
            avatar.weapon = playerWeapon;
            avatar.progressionData = progressionData;
            avatar.weaponHitbox = hitbox;
            avatar.defaultArmor = clothArmorData;
            avatar.spellBolt = boltSpellData;
            avatar.spellBuff = buffSpellData;

            go.SetActive(true); // الآن تجري Awake وكل الحقول مضبوطة
            var figure = Feel.FigureVisual.Attach(go, weaponGo, Feel.FigureStyle.Wanderer);
            figure.IsRiding = () => avatar.IsRiding;
            avatar.Brain.StateChanged += state => figure.Play(Feel.FigurePose.From(state),
                state == PlayerStateId.AttackLight ? Feel.FigurePose.ComboSwing(avatar.Brain.ComboIndex)
                : state == PlayerStateId.AttackHeavy ? Feel.SwingStyle.Heavy : Feel.SwingStyle.Default);
            avatar.Brain.HitboxOpen += _ => figure.Play(Feel.FigureAction.Strike);
            avatar.Brain.HitboxClose += () => figure.Play(Feel.FigureAction.Recover);
            avatar.Brain.SkillWindowOpen += () => figure.Play(Feel.FigureAction.Strike);
            avatar.Brain.SkillWindowClose += () => figure.Play(Feel.FigureAction.Recover);
            return avatar;
        }

        // Destroy مؤجل لآخر الإطار: بلا تعطيل فوري تصطدم الشخصية بكبسولتها في إطارها الأول
        private static void RemoveBodyCollider(GameObject go)
        {
            var body = go.GetComponent<CapsuleCollider>();
            if (body == null) return;
            body.enabled = false;
            Destroy(body);
        }

        public static void Tint(GameObject go, Color color)
        {
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null)
                renderer.material.color = color;
        }

        public static GameObject CreateBox(string name, Vector3 position, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = position;
            go.transform.localScale = scale;
            Tint(go, color);
            return go;
        }
    }
}
