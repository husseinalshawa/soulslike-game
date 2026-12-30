using SoulsGame.Combat;
using SoulsGame.Data;
using SoulsGame.Enemies;
using SoulsGame.Progression;
using SoulsGame.World;
using UnityEngine;

namespace SoulsGame.Core
{
    // المرحلة 9-1: أعداء غابة الرماد وفارسها وبوابته، أحجار الترقية، وضباب الغابة.
    public partial class GameBootstrap
    {
        [Tooltip("المرحلة 9: رماة الرماد وفارسهم")]
        public CharacterStats archerStats;
        public WeaponData archerWeapon;
        public CharacterStats knightStats;

        public const int KnightStones = 2;

        public KnightAvatar Knight { get; private set; }
        public GameObject ForestGateBarrier { get; private set; }
        public UpgradeStone[] Stones { get; private set; }

        private GameObject forestFog;
        private float forestFogShown;

        private void DefaultForestStats()
        {
            if (archerStats == null)
            {
                archerStats = ScriptableObject.CreateInstance<CharacterStats>();
                archerStats.maxHealth = ArcherHealth;
                archerStats.maxPoise = ArcherPoise;
                archerStats.soulsReward = 120;
            }
            if (archerWeapon == null)
            {
                archerWeapon = ScriptableObject.CreateInstance<WeaponData>();
                archerWeapon.lightDamage = 18f;
                archerWeapon.lightPoiseDamage = 10f;
                archerWeapon.lightStaminaCost = 0f;
                archerWeapon.light = new AttackTimeline(1.1f, 0.15f, 1.6f, 1.6f);
            }
            if (knightStats == null)
            {
                knightStats = ScriptableObject.CreateInstance<CharacterStats>();
                knightStats.maxHealth = KnightHealth;
                knightStats.maxPoise = KnightPoise;
                knightStats.runSpeed = 4.5f;
                knightStats.soulsReward = 3000;
            }
        }

        // أربعة رماة عند نهايات الممرات وأربعة جنود يسدّونها
        private EnemyAvatar[] BuildForestEnemies()
        {
            var ash = new Color(0.47f, 0.45f, 0.44f);
            var enemies = new System.Collections.Generic.List<EnemyAvatar>();
            foreach (var spot in AshForest.ArcherSpots)
                enemies.Add(BuildEnemy(At(spot, 0f, 0f), At(spot, -0.8f, 0f), At(spot, 0.8f, 0f),
                    archerStats, archerWeapon, new Color(0.62f, 0.57f, 0.5f), archer: true));
            foreach (var spot in AshForest.SoldierSpots)
                enemies.Add(BuildEnemy(At(spot, 0f, 0f), At(spot, -1.4f, 0f), At(spot, 1.4f, 0f), tintOverride: ash));
            return enemies.ToArray();
        }

        private static Vector3 At(Vector3 spot, float dx, float dz) =>
            WorldBuilder.OnGround(spot.x + dx, spot.z + dz, 1.1f);

        private void BuildForestFight()
        {
            // موقع الراحة السادس (site 5) قبل البوابة
            Vector3 grace = At(AshForest.GraceSpot, 0f, 0f);
            Loop.Graces.AddSite(5, grace, discovered: false, "Ash Forest");
            var markers = new GraceSiteMarker[Loop.graceMarkers.Length + 1];
            Loop.graceMarkers.CopyTo(markers, 0);
            markers[markers.Length - 1] = BuildGraceMarker(5, grace - Vector3.up * 1.1f, lit: false);
            Loop.graceMarkers = markers;

            float level = WorldHeightmap.GetHeight(AshForest.ArenaCenter.x, AshForest.ArenaCenter.z);
            Knight = BuildKnight(AshForest.ArenaCenter + new Vector3(-7f, level + 1.02f, 0f));
            Player.mountForbiddenZones.Add(new ForbiddenZone
            {
                Center = AshForest.ArenaCenter, Radius = AshForest.ThicketRadius
            });

            Vector3 gateCenter = AshForest.GateCenter + Vector3.up * (level + 2.4f);
            forestFog = CreateBox("ForestFogVisual", gateCenter, new Vector3(4.6f, 5f, 0.3f), new Color(0.7f, 0.68f, 0.64f));
            var fogCollider = forestFog.GetComponent<Collider>();
            if (fogCollider != null) fogCollider.enabled = false;
            ForestGateBarrier = CreateBox("ForestFogBarrier", gateCenter, new Vector3(4.6f, 5f, 0.5f), new Color(0.55f, 0.5f, 0.46f));
            // المدخل شرقي: اللوحان بعرضهما على محور z
            forestFog.transform.rotation = ForestGateBarrier.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            ForestGateBarrier.SetActive(false);

            var triggerGo = new GameObject("ForestFogTrigger");
            triggerGo.transform.position = gateCenter + new Vector3(-2f, 0f, 0f); // داخل الساحة
            var trigger = triggerGo.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(0.8f, 5f, 7f);
            var gate = triggerGo.AddComponent<FogGate>();
            gate.barrier = ForestGateBarrier;
            gate.OnPlayerEntered = () => Knight.BeginFight();

            Loop.knight = Knight;
            Loop.forestGate = gate;
            Loop.towerDoorPosition = BellTower.DoorPosition;

            UI.HudBuilder.BuildBossBar(Knight);
            Knight.Defeated += () =>
            {
                Player.Wallet.Add(knightStats.soulsReward);
                Player.Upgrades.AddStones(KnightStones);
                Player.KeyItems.Add(Story.StoryLibrary.TowerKeyHalf);
                OpenForever(gate, forestFog);
                victoryBanner?.Show("THE ASH SETTLES");
                Loop.toast?.Show($"{Story.StoryLibrary.TowerKeyHalf}, and {KnightStones} Ash Stones");
                Loop.Story.Set(Story.StoryFlag.KnightDefeated);
            };
        }

        private KnightAvatar BuildKnight(Vector3 position)
        {
            var armor = new Color(0.36f, 0.34f, 0.35f);
            var coat = new Color(0.27f, 0.25f, 0.25f);
            var root = new GameObject("AshKnight");
            root.transform.position = position;
            root.transform.rotation = Quaternion.Euler(0f, 90f, 0f); // نحو المدخل
            root.SetActive(false);

            var controller = root.AddComponent<CharacterController>();
            controller.height = 2f;
            controller.radius = 0.55f;
            controller.center = Vector3.zero;
            var damageable = root.AddComponent<Damageable>();
            damageable.stats = knightStats;

            var saddle = new GameObject("Saddle").transform;
            saddle.SetParent(root.transform, false);

            // الفارس: كبسولة مخفية تحمل اللون، وصندوق ضرره يصعد معه وينزل
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "KnightBody";
            body.transform.SetParent(saddle, false);
            body.transform.localScale = new Vector3(1.2f, 1.2f, 1.2f);
            Tint(body, armor);
            RemoveBodyCollider(body);
            var hurt = new GameObject("Hurtbox");
            hurt.transform.SetParent(body.transform, false);
            var hurtCollider = hurt.AddComponent<CapsuleCollider>();
            hurtCollider.isTrigger = true;
            hurtCollider.height = 2f;
            hurtCollider.radius = 0.5f;
            hurt.AddComponent<Hurtbox>().owner = damageable;

            // الحصان: هدف للضرب أيضاً — ضربة على جنبه تؤلم صاحبه
            var horse = new GameObject("KnightSteed").transform;
            horse.SetParent(saddle, false);
            horse.localPosition = new Vector3(0f, -0.12f, 0f);
            var barrel = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            barrel.name = "Barrel";
            barrel.transform.SetParent(horse, false);
            barrel.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            barrel.transform.localScale = new Vector3(0.8f, 0.52f, 1.85f);
            Tint(barrel, coat);
            RemoveBodyCollider(barrel);
            foreach (var (z, length) in new[] { (0.62f, 0.62f), (-0.62f, 0.72f) })
            {
                // درع قماش على صدر الحصان وكفله
                var drape = CreateBox("Caparison", Vector3.zero, Vector3.one, new Color(0.3f, 0.17f, 0.15f));
                var drapeCollider = drape.GetComponent<Collider>();
                if (drapeCollider != null)
                {
                    drapeCollider.enabled = false;
                    Destroy(drapeCollider);
                }
                drape.transform.SetParent(horse, false);
                drape.transform.localPosition = new Vector3(0f, 0.12f, z);
                drape.transform.localScale = new Vector3(0.9f, 0.86f, length);
            }
            Feel.SteedVisual.Attach(horse.gameObject, coat);
            var flank = new GameObject("SteedHurtbox");
            flank.transform.SetParent(root.transform, false);
            foreach (float z in new[] { 0.7f, -0.7f })
            {
                // كبسولتان لا صندوق: محرك المتصفح لا يختبر السلاح إلا مع الكبسولات
                var part = new GameObject("SteedFlank");
                part.transform.SetParent(flank.transform, false);
                part.transform.localPosition = new Vector3(0f, 0f, z);
                var capsule = part.AddComponent<CapsuleCollider>();
                capsule.isTrigger = true;
                capsule.radius = 0.6f;
                capsule.height = 2f;
                part.AddComponent<Hurtbox>().owner = damageable;
            }

            var lance = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lance.name = "KnightLance";
            lance.transform.SetParent(body.transform, false);
            lance.transform.localPosition = new Vector3(0f, 0.1f, 1.5f);
            lance.transform.localScale = new Vector3(0.4f, 0.5f, 2.4f);
            Tint(lance, new Color(0.8f, 0.76f, 0.68f));
            lance.GetComponent<Collider>().isTrigger = true;
            lance.AddComponent<Rigidbody>().isKinematic = true;
            var hitbox = lance.AddComponent<Hitbox>();
            hitbox.ignoreOwner = damageable;

            var knight = root.AddComponent<KnightAvatar>();
            knight.stats = knightStats;
            knight.weaponHitbox = hitbox;
            knight.player = Player.transform;
            knight.playerDamageable = Player.Damageable;
            knight.saddle = saddle;
            knight.rider = body.transform;
            knight.horse = horse;
            knight.horseHurtbox = flank;
            knight.bodyRenderer = body.GetComponent<Renderer>();
            knight.arenaCenter = AshForest.ArenaCenter;
            knight.arenaRadius = AshForest.ArenaRadius;
            root.SetActive(true);

            var figure = Feel.FigureVisual.Attach(body, lance, Feel.FigureStyle.Knight);
            figure.IsRiding = () => !knight.HorseFallen;
            void Pose(Feel.FigureAction action) =>
                figure.Play(action, Feel.FigurePose.KnightSwing(knight.Brain.CurrentAttack));
            knight.Brain.StateChanged += state => Pose(Feel.FigurePose.From(state));
            knight.Brain.HitboxOpen += _ => Pose(Feel.FigureAction.Strike);
            knight.Brain.HitboxClose += () => Pose(Feel.FigurePose.From(knight.Brain.CurrentState));
            return knight;
        }

        // ---- أحجار الترقية ----

        private void BuildUpgradeStones()
        {
            Vector3 room = WorldBuilder.CaveRoomCenter, chapel = WorldHeightmap.MarshCenter;
            float caveFloorY = WorldHeightmap.GetHeight(
                WorldHeightmap.CaveMouthCenter.x, WorldHeightmap.CaveMouthCenter.z);
            var places = new System.Collections.Generic.List<Vector3>();
            foreach (var spot in AshForest.StoneSpots)
                places.Add(WorldBuilder.OnGround(spot.x, spot.z, 0.7f));
            places.Add(WorldBuilder.OnGround(BellTower.StoneSpot.x, BellTower.StoneSpot.z, 0.7f));
            places.Add(new Vector3(room.x + 5f, caveFloorY + 0.7f, room.z - 5f));
            places.Add(new Vector3(chapel.x + 7.6f, WorldHeightmap.MarshFloorY + 1f, chapel.z + 16.4f));
            places.Add(WorldBuilder.OnGround(Camp2Center.x - 6f, Camp2Center.z - 4f, 0.7f));

            Stones = new UpgradeStone[places.Count];
            for (int i = 0; i < Stones.Length; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = $"AshStone_{i}";
                go.transform.position = places[i];
                go.transform.localScale = new Vector3(0.3f, 0.42f, 0.3f);
                go.transform.rotation = Quaternion.Euler(35f, 20f + i * 40f, 40f);
                var color = new Color(0.72f, 0.86f, 0.95f);
                var glow = WorldBuilder.Unlit(color); // باهت لكنه يُرى في الضباب
                if (glow != null) go.GetComponent<Renderer>().material = glow;
                Tint(go, color);
                var solid = go.GetComponent<Collider>();
                if (solid != null) solid.enabled = false;
                var stone = go.AddComponent<UpgradeStone>();
                stone.id = i;
                stone.player = Player;
                stone.toast = Loop.toast;
                Stones[i] = stone;
            }
        }

        private void RestoreForest(SaveData data)
        {
            foreach (var stone in Stones)
                if (data.StoneIds.Contains(stone.id))
                    stone.MarkCollected();
            if (Loop.Story.IsSet(Story.StoryFlag.KnightDefeated))
            {
                Knight.RestoreDefeated();
                OpenForever(Loop.forestGate, forestFog);
            }
        }

        // ---- ضباب الغابة ----

        // فوق سمة العالم الحالية (الغروب أو دفء الخاتمة): يعود كل شيء عند الخروج.
        public void TickForestFog()
        {
            float amount = AshForest.FogAt(Player.transform.position);
            if (amount <= 0f && forestFogShown <= 0f)
                return;
            forestFogShown = amount;
            var theme = workingTheme != null ? workingTheme : worldTheme;
            RenderSettings.fogColor = WorldBuilder.LerpColor(theme.fogColor, AshForest.FogColor, amount);
            RenderSettings.fogDensity = Mathf.Lerp(theme.fogDensity, AshForest.FogDensity, amount);
            if (cachedCamera == null)
                cachedCamera = Camera.main;
            if (cachedCamera != null)
                cachedCamera.backgroundColor = WorldBuilder.LerpColor(theme.skyColor, AshForest.FogColor, amount);
        }
    }
}
