using System.Collections.Generic;
using SoulsGame.Data;
using UnityEngine;

namespace SoulsGame.Enemies
{
    // جداول الزعماء (مصدر الأرقام الواحد). القاعدة: كل زعيم أقسى من منطقته،
    // وكل هجمة معلنة ≥0.45ث حتى في الغضب، ولا ضربة واحدة تقتل لاعباً كاملاً.
    public static class BossLibrary
    {
        public const string Warden = "Warden";
        public const string GoblinKing = "GoblinKing";
        public const string Eyeless = "Eyeless";
        public const string Colossus = "Colossus";
        public const string DrownedKnight = "DrownedKnight";
        public const string BoneKing = "BoneKing";
        public const string Rotroot = "Rotroot";
        public const string Sovereign = "Sovereign";

        // حارس الساحة: ضرباته الثلاث الأصلية + اندفاع يغلق المسافة + موجة في الغضب
        public static BossProfile ArenaWarden(CharacterStats stats) => new BossProfile
        {
            Id = Warden, DisplayName = "ARENA WARDEN", Tier = 1,
            MaxHealth = stats.maxHealth, MaxPoise = stats.maxPoise, RunSpeed = stats.runSpeed,
            Souls = stats.soulsReward, Scale = 1.8f, PhaseTwoAt = 0.5f, PhaseTwoTempo = 0.85f,
            Moves = new List<BossMove>
            {
                BossBrain.Smash, BossBrain.Sweep, BossBrain.Slam,
                Charge(1.0f, 32f, 5f, 11f, 6f, phaseTwo: true)
            }
        };

        // المنطقة 2 — المعسكر الشرقي
        public static BossProfile GrakhGoblinKing() => World(GoblinKing, "GRAKH, KING OF THE CAMPS", 2,
            1350f, 110f, 4.4f, 2600, 1.75f, 0.5f, 0.78f,
            Swing(BossAttack.Smash, 0.75f, 3.2f, 40f, 30f, 1.6f),
            Double(BossAttack.Sweep, 0.6f, 3.8f, 26f, 18f, 1.8f),
            Leap(1.0f, 42f, 4.5f, 10f, 3.6f),
            Volley(0.9f, 22f, 6f, 16f, 3, 16f));

        // المنطقة 2 — خارج الكهف: سريع هش
        public static BossProfile EyelessStalker() => World(Eyeless, "THE EYELESS STALKER", 2,
            1400f, 80f, 5.4f, 2400, 1.5f, 0.55f, 0.78f,
            Triple(BossAttack.Sweep, 0.62f, 3.2f, 23f, 14f, 2.9f),
            Swing(BossAttack.Smash, 0.68f, 3f, 40f, 24f, 1.5f),
            Charge(0.7f, 36f, 4.5f, 12f, 8f),
            Radial(BossAttack.Nova, 1.1f, 38f, 25f, 5f, 3.5f, 1.3f, phaseTwo: true));

        // المنطقة 3 — أطلال الجنوب الشرقي: بطيء ساحق
        public static BossProfile CinderColossus() => World(Colossus, "CINDER COLOSSUS", 3,
            2700f, 220f, 2.8f, 4200, 2.2f, 0.5f, 0.82f,
            Swing(BossAttack.Smash, 1.0f, 4.2f, 64f, 55f, 1.8f),
            Radial(BossAttack.Slam, 1.2f, 58f, 50f, 5.5f, 4.5f, 1.6f),
            Volley(1.1f, 32f, 7f, 20f, 3, 12f),
            Radial(BossAttack.Nova, 1.6f, 72f, 60f, 8f, 7f, 2.0f, phaseTwo: true));

        // المنطقة 3 — المستنقع: مبارز بأمواج قمرية
        public static BossProfile ElegyDrownedKnight() => World(DrownedKnight, "ELEGY, THE DROWNED KNIGHT", 3,
            1850f, 140f, 4.2f, 4400, 1.6f, 0.55f, 0.78f,
            Double(BossAttack.Sweep, 0.65f, 3.8f, 36f, 24f, 1.8f),
            Swing(BossAttack.Smash, 0.85f, 3.6f, 54f, 40f, 1.7f),
            Volley(0.8f, 36f, 5.5f, 18f, 1, 0f, 16f),
            Charge(0.85f, 46f, 5f, 12f, 7f),
            Volley(0.95f, 34f, 0f, 14f, 5, 18f, 15f, phaseTwo: true));

        // المنطقة 3 — المقبرة: ساحر عظام
        public static BossProfile KingOssuary() => World(BoneKing, "OSSUARY, THE BONE KING", 3,
            3100f, 150f, 3.4f, 4600, 2.0f, 0.5f, 0.8f,
            Swing(BossAttack.Smash, 0.9f, 4f, 58f, 40f, 1.8f),
            Double(BossAttack.Sweep, 0.75f, 4.4f, 37f, 25f, 2f),
            Volley(0.9f, 30f, 6f, 20f, 5, 13f),
            Radial(BossAttack.Nova, 1.3f, 54f, 40f, 6.5f, 5f, 1.6f),
            Leap(1.1f, 58f, 6f, 13f, 4.5f, phaseTwo: true));

        // المنطقة 4 — عمق الغابة المظلمة
        public static BossProfile RotrootAncient() => World(Rotroot, "ROTROOT, THE HOLLOW ANCIENT", 4,
            3100f, 260f, 3.3f, 7000, 2.4f, 0.5f, 0.8f,
            Swing(BossAttack.Smash, 0.9f, 4.4f, 64f, 55f, 1.8f),
            Double(BossAttack.Sweep, 0.75f, 5f, 41f, 32f, 2f),
            Radial(BossAttack.Slam, 1.1f, 55f, 50f, 6f, 4.5f, 1.5f),
            Charge(1.0f, 54f, 6f, 14f, 9f),
            Radial(BossAttack.Nova, 1.5f, 68f, 60f, 9f, 8f, 1.9f, phaseTwo: true));

        // المنطقة 4 — أقصى الشمال: الزعيم الأخير
        public static BossProfile AshenSovereign() => World(Sovereign, "THE ASHEN SOVEREIGN", 4,
            3400f, 200f, 4.6f, 12000, 1.9f, 0.6f, 0.74f,
            Swing(BossAttack.Smash, 0.8f, 4f, 68f, 50f, 1.6f),
            Triple(BossAttack.Sweep, 0.65f, 4.2f, 39f, 24f, 2.9f),
            Charge(0.8f, 58f, 5f, 14f, 10f),
            Volley(0.8f, 40f, 6f, 20f, 3, 15f, 17f),
            Leap(1.0f, 66f, 6f, 14f, 5f),
            Radial(BossAttack.Nova, 1.4f, 72f, 60f, 9f, 8f, 1.7f, phaseTwo: true));

        // القتال الحي: ضربة كل ~3.5ث، فالتعافي الافتراضي (10/ث) كان يمحو كل ضغط
        // ولا يترنح أي زعيم أبداً. بهذا المعدل يترنح من يُضرب بانتظام.
        public const float PoiseRegen = 2.5f;

        public static List<BossProfile> OpenWorld() => new List<BossProfile>
        {
            GrakhGoblinKing(), EyelessStalker(), CinderColossus(), ElegyDrownedKnight(),
            KingOssuary(), RotrootAncient(), AshenSovereign()
        };

        public static CharacterStats StatsFor(BossProfile p)
        {
            var s = ScriptableObject.CreateInstance<CharacterStats>();
            s.name = p.Id;
            s.maxHealth = p.MaxHealth;
            s.maxPoise = p.MaxPoise;
            s.poiseRegenPerSecond = PoiseRegen;
            s.runSpeed = p.RunSpeed;
            s.soulsReward = p.Souls;
            return s;
        }

        // ---- قوالب الهجمات ----
        // الفاصل 0.75ث بين ضربات السلسلة مقصود: تدحرج كامل (0.6 × مضاعف الجلد) ثم
        // حصانة التدحرج التالي — كل ضربة قابلة للتفادي بتوقيتها، بلا ضربة محتومة.

        private static BossProfile World(string id, string name, int tier, float health, float poise, float speed,
            int souls, float scale, float phaseAt, float tempo, params BossMove[] moves) => new BossProfile
        {
            Id = id, DisplayName = name, Tier = tier, MaxHealth = health, MaxPoise = poise, RunSpeed = speed,
            Souls = souls, Scale = scale, PhaseTwoAt = phaseAt, PhaseTwoTempo = tempo, AggroRange = 15f,
            Moves = new List<BossMove>(moves)
        };

        private static BossMove Swing(BossAttack a, float windup, float range, float damage, float poise, float recovery) =>
            new BossMove
            {
                Attack = a, Windup = windup, ActivePhase = 0.25f, Windows = new[] { (0f, 0.25f) }, Recovery = recovery,
                MaxRange = range, Damage = damage, Poise = poise
            };

        private static BossMove Double(BossAttack a, float windup, float range, float damage, float poise, float recovery) =>
            new BossMove
            {
                Attack = a, Windup = windup, ActivePhase = 1.0f, Windows = new[] { (0f, 0.2f), (0.75f, 0.95f) },
                Recovery = recovery, MaxRange = range, Damage = damage, Poise = poise
            };

        private static BossMove Triple(BossAttack a, float windup, float range, float damage, float poise, float recovery) =>
            new BossMove
            {
                Attack = a, Windup = windup, ActivePhase = 1.75f,
                Windows = new[] { (0f, 0.18f), (0.75f, 0.93f), (1.5f, 1.7f) },
                Recovery = recovery, MaxRange = range, Damage = damage, Poise = poise
            };

        private static BossMove Radial(BossAttack a, float windup, float damage, float poise, float radius,
            float range, float recovery, bool phaseTwo = false) => new BossMove
        {
            Attack = a, Windup = windup, ActivePhase = 0.2f, Windows = new[] { (0f, 0.2f) }, Recovery = recovery,
            MaxRange = range, Damage = damage, Poise = poise, Radius = radius, PhaseTwoOnly = phaseTwo
        };

        private static BossMove Charge(float windup, float damage, float min, float max, float dash,
            bool phaseTwo = false) => new BossMove
        {
            Attack = BossAttack.Charge, Windup = windup, ActivePhase = 0.5f, Windows = new[] { (0f, 0.5f) },
            Recovery = 1.4f, MinRange = min, MaxRange = max, Damage = damage, Poise = 35f, Dash = dash,
            PhaseTwoOnly = phaseTwo
        };

        private static BossMove Leap(float windup, float damage, float min, float max, float radius,
            bool phaseTwo = false) => new BossMove
        {
            Attack = BossAttack.Leap, Windup = windup, ActivePhase = 0.65f, Windows = new[] { (0.5f, 0.65f) },
            Recovery = 1.6f, MinRange = min, MaxRange = max, Damage = damage, Poise = 45f, Radius = radius,
            Dash = max, PhaseTwoOnly = phaseTwo
        };

        private static BossMove Volley(float windup, float damage, float min, float max, int count, float spread,
            float speed = 13f, bool phaseTwo = false) => new BossMove
        {
            Attack = BossAttack.Volley, Windup = windup, ActivePhase = 0.2f, Windows = new[] { (0f, 0.2f) },
            Recovery = 1.1f, MinRange = min, MaxRange = max, Damage = damage, Poise = 15f, Projectiles = count,
            SpreadDegrees = spread, ProjectileSpeed = speed, PhaseTwoOnly = phaseTwo
        };
    }
}
