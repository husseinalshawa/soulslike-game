using UnityEngine;

namespace SoulsGame.Data
{
    // مصدر أرقام العتاد الواحد (جداول المواصفة §2/§5/§6) — يستعمله بناء
    // المشهد وقائمة المحرر معاً، ومثبت بالاختبارات.
    public static class GearLibrary
    {
        // ---- الأسلحة ----

        public static WeaponData Longsword()
        {
            var w = ScriptableObject.CreateInstance<WeaponData>(); // افتراضيات المرحلة 1
            w.weaponName = "Longsword";
            w.reach = 1.6f;
            w.skill = new SkillData
            {
                skillName = "Piercing Dash",
                fpCost = 15f,
                timeline = new AttackTimeline(0.30f, 0.25f, 0.55f, 0.80f),
                damage = 40f,
                poiseDamage = 30f,
                dashDistance = 4f,
                radius = 0f,
                hitCount = 1
            };
            return w;
        }

        public static WeaponData Greatsword()
        {
            var w = ScriptableObject.CreateInstance<WeaponData>();
            w.weaponName = "Greatsword";
            w.reach = 2.0f;
            w.hitboxWidth = 0.4f;
            w.lightDamage = 45f; w.lightPoiseDamage = 35f; w.lightStaminaCost = 22f;
            w.light = new AttackTimeline(0.45f, 0.30f, 0.70f, 0.85f);
            w.heavyDamage = 85f; w.heavyPoiseDamage = 60f; w.heavyStaminaCost = 38f;
            w.heavy = new AttackTimeline(0.80f, 0.30f, 1.00f, 1.30f);
            w.comboLength = 2;
            w.skill = new SkillData
            {
                skillName = "Quake",
                fpCost = 25f,
                timeline = new AttackTimeline(0.60f, 0.25f, 0.90f, 1.20f),
                damage = 55f,
                poiseDamage = 70f,
                dashDistance = 0f,
                radius = 3f,
                hitCount = 1
            };
            return w;
        }

        public static WeaponData TwinDaggers()
        {
            var w = ScriptableObject.CreateInstance<WeaponData>();
            w.weaponName = "Twin Daggers";
            w.reach = 1.0f;
            w.hitboxWidth = 0.18f;
            w.lightDamage = 16f; w.lightPoiseDamage = 6f; w.lightStaminaCost = 8f; // موازنة المرحلة 6: 12 كانت تتخلف في كل نزال
            w.light = new AttackTimeline(0.15f, 0.12f, 0.25f, 0.30f);
            w.heavyDamage = 30f; w.heavyPoiseDamage = 15f; w.heavyStaminaCost = 18f;
            w.heavy = new AttackTimeline(0.35f, 0.20f, 0.45f, 0.60f);
            w.comboLength = 5;
            w.skill = new SkillData
            {
                skillName = "Flurry",
                fpCost = 18f,
                timeline = new AttackTimeline(0.25f, 0.70f, 0.50f, 1.10f),
                damage = 15f,
                poiseDamage = 8f,
                dashDistance = 0f,
                radius = 0f,
                hitCount = 3
            };
            return w;
        }

        public static WeaponData Spear()
        {
            var w = ScriptableObject.CreateInstance<WeaponData>();
            w.weaponName = "Spear";
            w.reach = 2.4f; // شحنة المهارة 2.4 + المدى 2.4 = 4.8م الموعودة (موازنة المرحلة 6)
            w.hitboxWidth = 0.15f;
            w.lightDamage = 22f; w.lightPoiseDamage = 12f; w.lightStaminaCost = 14f;
            w.light = new AttackTimeline(0.30f, 0.22f, 0.45f, 0.60f);
            w.heavyDamage = 40f; w.heavyPoiseDamage = 25f; w.heavyStaminaCost = 26f;
            w.heavy = new AttackTimeline(0.55f, 0.25f, 0.70f, 0.90f);
            w.comboLength = 3;
            w.skill = new SkillData
            {
                skillName = "Piercing Charge",
                fpCost = 15f,
                timeline = new AttackTimeline(0.35f, 0.30f, 0.60f, 0.90f),
                damage = 45f,
                poiseDamage = 35f,
                dashDistance = 2.4f,
                radius = 0f,
                hitCount = 1
            };
            return w;
        }

        public static WeaponData Warhammer()
        {
            var w = ScriptableObject.CreateInstance<WeaponData>();
            w.weaponName = "Warhammer";
            w.reach = 1.5f;
            w.hitboxWidth = 0.45f;
            w.lightDamage = 50f; w.lightPoiseDamage = 45f; w.lightStaminaCost = 26f;
            w.light = new AttackTimeline(0.55f, 0.28f, 0.85f, 1.00f);
            w.heavyDamage = 95f; w.heavyPoiseDamage = 80f; w.heavyStaminaCost = 42f;
            w.heavy = new AttackTimeline(0.95f, 0.30f, 1.20f, 1.50f);
            w.comboLength = 2;
            w.skill = new SkillData
            {
                skillName = "Skyfall",
                fpCost = 25f,
                timeline = new AttackTimeline(0.70f, 0.25f, 1.00f, 1.30f),
                damage = 70f,
                poiseDamage = 100f,
                dashDistance = 0f,
                radius = 2.5f,
                hitCount = 1
            };
            return w;
        }

        // ---- أسلحة العالم الموسّع ----
        // ملتقطة: بدائل جانبية بنفس الجدارة. غنائم الزعماء: أقوى قليلاً وبأثر.

        private static WeaponData Make(string name, float reach, float width, int combo,
            (float damage, float poise, float stamina) light, AttackTimeline lightTime,
            (float damage, float poise, float stamina) heavy, AttackTimeline heavyTime,
            SkillData skill, WeaponEffect effect = WeaponEffect.None, float effectPower = 0f)
        {
            var w = ScriptableObject.CreateInstance<WeaponData>();
            w.name = name;
            w.weaponName = name;
            w.reach = reach;
            w.hitboxWidth = width;
            w.comboLength = combo;
            w.lightDamage = light.damage; w.lightPoiseDamage = light.poise; w.lightStaminaCost = light.stamina;
            w.light = lightTime;
            w.heavyDamage = heavy.damage; w.heavyPoiseDamage = heavy.poise; w.heavyStaminaCost = heavy.stamina;
            w.heavy = heavyTime;
            w.skill = skill;
            w.effect = effect;
            w.effectPower = effectPower;
            return w;
        }

        private static SkillData Skill(string name, float fp, AttackTimeline time, float damage, float poise,
            float dash = 0f, float radius = 0f, int hits = 1, float wave = 0f) => new SkillData
        {
            skillName = name, fpCost = fp, timeline = time, damage = damage, poiseDamage = poise,
            dashDistance = dash, radius = radius, hitCount = hits, waveSpeed = wave
        };

        public static WeaponData Katana() => Make("Nightfall Katana", 1.7f, 0.22f, 4,
            (22f, 11f, 13f), new AttackTimeline(0.22f, 0.16f, 0.38f, 0.46f),
            (48f, 26f, 27f), new AttackTimeline(0.50f, 0.20f, 0.65f, 0.85f),
            Skill("Moonless Draw", 18f, new AttackTimeline(0.40f, 0.18f, 0.60f, 0.90f), 62f, 35f, dash: 5f),
            WeaponEffect.Bleed, 22f);

        public static WeaponData Estoc() => Make("Mourner's Estoc", 2.0f, 0.14f, 4,
            (19f, 9f, 11f), new AttackTimeline(0.20f, 0.14f, 0.36f, 0.42f),
            (40f, 24f, 22f), new AttackTimeline(0.45f, 0.18f, 0.55f, 0.75f),
            Skill("Triple Lament", 16f, new AttackTimeline(0.25f, 0.60f, 0.50f, 1.05f), 20f, 12f, dash: 2f, hits: 3));

        public static WeaponData Saber() => Make("Raider Saber", 1.5f, 0.25f, 5,
            (18f, 9f, 11f), new AttackTimeline(0.18f, 0.15f, 0.32f, 0.38f),
            (38f, 22f, 22f), new AttackTimeline(0.42f, 0.22f, 0.52f, 0.72f),
            Skill("Dust Devil", 18f, new AttackTimeline(0.30f, 0.60f, 0.55f, 1.10f), 18f, 14f, radius: 3f, hits: 3));

        public static WeaponData Mace() => Make("Penitent Mace", 1.3f, 0.35f, 3,
            (30f, 30f, 17f), new AttackTimeline(0.34f, 0.20f, 0.55f, 0.65f),
            (58f, 55f, 32f), new AttackTimeline(0.65f, 0.25f, 0.85f, 1.05f),
            Skill("Vow of Iron", 20f, new AttackTimeline(0.45f, 0.20f, 0.75f, 1.00f), 45f, 80f, radius: 3f));

        public static WeaponData BattleAxe() => Make("Woodcutter's Axe", 1.5f, 0.38f, 3,
            (33f, 24f, 18f), new AttackTimeline(0.38f, 0.22f, 0.58f, 0.70f),
            (68f, 48f, 34f), new AttackTimeline(0.70f, 0.25f, 0.90f, 1.10f),
            Skill("Felling Leap", 20f, new AttackTimeline(0.50f, 0.22f, 0.80f, 1.05f), 65f, 50f, dash: 3.5f));

        // ---- غنائم الزعماء ----

        public static WeaponData TitanMaul() => Make("Warden's Titan Maul", 2.0f, 0.55f, 2,
            (58f, 55f, 28f), new AttackTimeline(0.58f, 0.28f, 0.85f, 1.00f),
            (110f, 95f, 44f), new AttackTimeline(1.00f, 0.30f, 1.20f, 1.50f),
            Skill("Warden's Verdict", 28f, new AttackTimeline(0.80f, 0.25f, 1.00f, 1.35f), 85f, 110f, radius: 4f));

        public static WeaponData GrakhCleaver() => Make("Grakh's Cleaver", 1.7f, 0.42f, 3,
            (36f, 26f, 19f), new AttackTimeline(0.36f, 0.24f, 0.55f, 0.68f),
            (72f, 48f, 34f), new AttackTimeline(0.68f, 0.26f, 0.88f, 1.08f),
            Skill("Camp King's Hunger", 22f, new AttackTimeline(0.45f, 0.70f, 0.70f, 1.30f), 34f, 28f, dash: 3f, hits: 2),
            WeaponEffect.Leech, 0.08f);

        public static WeaponData GraveTwins() => Make("Grave Twins", 1.3f, 0.24f, 6,
            (17f, 7f, 8f), new AttackTimeline(0.14f, 0.12f, 0.24f, 0.29f),
            (34f, 18f, 18f), new AttackTimeline(0.34f, 0.22f, 0.44f, 0.60f),
            Skill("Eyeless Frenzy", 22f, new AttackTimeline(0.25f, 0.90f, 0.50f, 1.25f), 16f, 9f, dash: 2f, hits: 5),
            WeaponEffect.Bleed, 14f);

        public static WeaponData InfernalBlade() => Make("Infernal Blade", 1.9f, 0.36f, 3,
            (36f, 24f, 19f), new AttackTimeline(0.36f, 0.24f, 0.56f, 0.70f),
            (74f, 46f, 34f), new AttackTimeline(0.68f, 0.28f, 0.90f, 1.10f),
            Skill("Cinder Ring", 26f, new AttackTimeline(0.60f, 0.25f, 0.85f, 1.15f), 78f, 60f, radius: 4.5f),
            WeaponEffect.Burn, 4f);

        public static WeaponData MoonlightElegy() => Make("Moonlight Elegy", 2.0f, 0.34f, 3,
            (35f, 22f, 19f), new AttackTimeline(0.36f, 0.24f, 0.56f, 0.70f),
            (70f, 44f, 34f), new AttackTimeline(0.66f, 0.28f, 0.88f, 1.08f),
            Skill("Elegy Wave", 20f, new AttackTimeline(0.45f, 0.20f, 0.70f, 0.95f), 60f, 40f, wave: 22f),
            WeaponEffect.Frost, 24f);

        public static WeaponData OssuaryAxe() => Make("Ossuary Greataxe", 2.1f, 0.5f, 2,
            (52f, 42f, 25f), new AttackTimeline(0.50f, 0.28f, 0.75f, 0.90f),
            (100f, 74f, 40f), new AttackTimeline(0.88f, 0.30f, 1.05f, 1.35f),
            Skill("Bone Harvest", 26f, new AttackTimeline(0.55f, 0.70f, 0.80f, 1.40f), 45f, 40f, radius: 3.6f, hits: 2),
            WeaponEffect.Leech, 0.06f);

        public static WeaponData ThornMaul() => Make("Rotroot Thornmaul", 1.8f, 0.5f, 2,
            (56f, 50f, 27f), new AttackTimeline(0.52f, 0.28f, 0.80f, 0.95f),
            (105f, 86f, 42f), new AttackTimeline(0.92f, 0.30f, 1.10f, 1.42f),
            Skill("Rootquake", 28f, new AttackTimeline(0.70f, 0.25f, 0.95f, 1.25f), 90f, 100f, radius: 5f),
            WeaponEffect.Bleed, 34f);

        public static WeaponData DragonFang() => Make("Sovereign's Dragonfang", 2.4f, 0.5f, 3,
            (50f, 38f, 23f), new AttackTimeline(0.44f, 0.28f, 0.66f, 0.80f),
            (98f, 66f, 38f), new AttackTimeline(0.78f, 0.30f, 0.98f, 1.25f),
            Skill("Ashen Dominion", 30f, new AttackTimeline(0.60f, 0.25f, 0.90f, 1.20f), 95f, 80f, wave: 20f),
            WeaponEffect.Burn, 6f);

        // بترتيب زعماء العالم المفتوح في BossLibrary.OpenWorld
        public static WeaponData[] BossDrops() => new[]
        {
            GrakhCleaver(), GraveTwins(), InfernalBlade(), MoonlightElegy(), OssuaryAxe(), ThornMaul(), DragonFang()
        };

        public static WeaponData[] WorldFinds() => new[] { Katana(), Estoc(), Saber(), Mace(), BattleAxe() };

        // ---- الدروع ----

        public static ArmorData Cloth()
        {
            var a = ScriptableObject.CreateInstance<ArmorData>();
            a.armorName = "Wanderer Cloth";
            a.damageReduction = 0f;
            a.dodgeDurationMultiplier = 1.00f;
            a.dodgeDistanceMultiplier = 1.00f;
            a.tint = new Color(0.75f, 0.75f, 0.85f);
            return a;
        }

        public static ArmorData Leather()
        {
            var a = ScriptableObject.CreateInstance<ArmorData>();
            a.armorName = "Stalker Leather";
            a.damageReduction = 0.15f;
            a.dodgeDurationMultiplier = 1.10f;
            a.dodgeDistanceMultiplier = 0.95f;
            a.tint = new Color(0.5f, 0.4f, 0.3f);
            return a;
        }

        public static ArmorData Plate()
        {
            var a = ScriptableObject.CreateInstance<ArmorData>();
            a.armorName = "Warden Plate";
            a.damageReduction = 0.30f;
            a.dodgeDurationMultiplier = 1.30f;
            a.dodgeDistanceMultiplier = 0.85f;
            a.tint = new Color(0.55f, 0.55f, 0.62f);
            return a;
        }

        // ---- التعاويذ ----

        public static SpellData GlintBolt()
        {
            var s = ScriptableObject.CreateInstance<SpellData>();
            s.spellName = "Glint Bolt";
            s.isBuff = false;
            s.fpCost = 12f;
            s.damage = 35f;
            s.poiseDamage = 10f;
            s.projectileSpeed = 20f;
            s.maxRange = 30f;
            return s;
        }

        public static SpellData WeaponBuffSpell()
        {
            var s = ScriptableObject.CreateInstance<SpellData>();
            s.spellName = "Glintblade Edge";
            s.isBuff = true;
            s.fpCost = 20f;
            s.buffBonusDamage = 10f;
            s.buffDuration = 30f;
            return s;
        }
    }
}
