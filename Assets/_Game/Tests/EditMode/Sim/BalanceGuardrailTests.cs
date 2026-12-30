using NUnit.Framework;
using SoulsGame.Core;
using SoulsGame.Data;
using UnityEngine;

namespace SoulsGame.Tests.Sim
{
    // حواجز الموازنة (مواصفة المرحلة 6 §3) — سولز كلاسيكية.
    // تعمل على المحاكي الحتمي: كسرها يعني انحراف أرقام لا كسر كود.
    public class BalanceGuardrailTests
    {
        private static WeaponData[] AllWeapons() => new[]
        {
            GearLibrary.Longsword(), GearLibrary.Greatsword(), GearLibrary.TwinDaggers(),
            GearLibrary.Spear(), GearLibrary.Warhammer(), GearLibrary.CantorsBlade()
        };

        private static CharacterStats SoldierStats()
        {
            var s = ScriptableObject.CreateInstance<CharacterStats>();
            s.maxHealth = GameBootstrap.SoldierHealth; s.maxPoise = 30f;
            return s;
        }

        private static WeaponData SoldierWeapon()
        {
            var w = ScriptableObject.CreateInstance<WeaponData>();
            w.lightDamage = 20f; w.lightPoiseDamage = 20f; w.lightStaminaCost = 0f;
            w.light = new AttackTimeline(0.6f, 0.3f, 1.2f, 1.2f);
            return w;
        }

        private static CharacterStats BossStats()
        {
            var s = ScriptableObject.CreateInstance<CharacterStats>();
            s.maxHealth = GameBootstrap.WardenHealth; s.maxPoise = 120f;
            return s;
        }

        [Test]
        public void Guardrail1_EveryWeaponKillsSoldier_3to25s()
        {
            foreach (var weapon in AllWeapons())
            {
                var result = CombatSim.PlayerVsEnemy(weapon, GearLibrary.Cloth(),
                    SoldierStats(), SoldierWeapon());
                Assert.IsTrue(result.PlayerWon, $"{weapon.weaponName} ينتصر على الجندي");
                Assert.GreaterOrEqual(result.Seconds, 3f, $"{weapon.weaponName} ليس سحقاً فورياً");
                Assert.LessOrEqual(result.Seconds, 25f, $"{weapon.weaponName} لا يطيل بلا معنى");
            }
        }

        // حكم مسجل: الهيمنة تقاس على نزال البوس (اختبار الجدارة العام ≤2.5)؛
        // ضد الجنود التخصص مقصود (المطرقة تقفل كسرهم) فسقفه أرخى (≤6).
        [Test]
        public void Guardrail2_WeaponSpread_BossAtMost2_5x_SoldierAtMost6x()
        {
            float bossFastest = float.MaxValue, bossSlowest = 0f;
            float soldierFastest = float.MaxValue, soldierSlowest = 0f;
            foreach (var weapon in AllWeapons())
            {
                float boss = CombatSim.PlayerVsBoss(weapon, GearLibrary.Cloth(), BossStats()).Seconds;
                bossFastest = Mathf.Min(bossFastest, boss);
                bossSlowest = Mathf.Max(bossSlowest, boss);

                float soldier = CombatSim.PlayerVsEnemy(weapon, GearLibrary.Cloth(),
                    SoldierStats(), SoldierWeapon()).Seconds;
                soldierFastest = Mathf.Min(soldierFastest, soldier);
                soldierSlowest = Mathf.Max(soldierSlowest, soldier);
            }
            Assert.LessOrEqual(bossSlowest / bossFastest, 2.5f,
                "تمايز لا هيمنة في نزال الجدارة — البوس");
            Assert.LessOrEqual(soldierSlowest / soldierFastest, 6f,
                "وحتى ضد الجنود التخصص لا ينقلب سحقاً");
        }

        [Test]
        public void Guardrail3_BossTTK_Longsword_45to240s()
        {
            var result = CombatSim.PlayerVsBoss(GearLibrary.Longsword(), GearLibrary.Cloth(),
                BossStats());
            Assert.IsTrue(result.PlayerWon, "اللعب النظيف ينتصر على الحارس");
            Assert.GreaterOrEqual(result.Seconds, 45f, "البوس ليس وجبة خفيفة");
            Assert.LessOrEqual(result.Seconds, 240f, "ولا حائط مللٍ");
        }

        [Test]
        public void Guardrail4_PlayerHitsToDie_Classic()
        {
            int vsSoldier = CombatSim.HitsToDie(20f, GearLibrary.Cloth());
            Assert.IsTrue(vsSoldier == 5 || vsSoldier == 6,
                $"5-6 ضربات جندي تقتل بالقماش (الفعلي: {vsSoldier})");
            Assert.AreEqual(4, CombatSim.HitsToDie(30f, GearLibrary.Cloth()),
                "4 ضربات مرتّل");
            Assert.AreEqual(3, CombatSim.HitsToDie(40f, GearLibrary.Cloth()),
                "3 ساحقات بوس");
            Assert.AreEqual(4, CombatSim.HitsToDie(28f, GearLibrary.Cloth()),
                "4 طعنات من الصدى");
        }

        [Test]
        public void Guardrail6_EchoTTK_Longsword_60to300s()
        {
            var result = CombatSim.PlayerVsEcho(GearLibrary.Longsword(), GearLibrary.Cloth());
            Assert.IsTrue(result.PlayerWon, "اللعب النظيف يقهر الصدى");
            Assert.GreaterOrEqual(result.Seconds, 60f, "بوس ثانٍ — أصعب من الحارس");
            Assert.LessOrEqual(result.Seconds, 300f, "ولا حائط مللٍ");
        }

        // المرحلة 8: القوارير هي الفارق بين لاعب يخطئ أحياناً ولاعب يخطئ كثيراً.
        [Test]
        public void Guardrail7_Warden_ThreeFlasks_ForgiveSomeMistakes_NotMost()
        {
            CombatSim.DuelResult Fight(int missEvery, int flasks) =>
                CombatSim.PlayerVsBoss(GearLibrary.Longsword(), GearLibrary.Cloth(), BossStats(),
                    new CombatSim.Habits { MissEvery = missEvery, Flasks = flasks });

            Assert.IsFalse(Fight(4, 0).PlayerWon, "بلا قوارير: ربع التفاديات الفائتة يقتل");
            var saved = Fight(4, 3);
            Assert.IsTrue(saved.PlayerWon, "وثلاث قوارير تنقذه");
            Assert.AreEqual(3, saved.FlasksDrunk, "كلها — لا نصر مجانياً");
            Assert.IsFalse(Fight(2, 3).PlayerWon, "ونصفها فائت يخسر رغم القوارير");
        }

        [Test]
        public void Guardrail8_Soldier_TakesEightLongswordHits()
        {
            int hits = Mathf.CeilToInt(GameBootstrap.SoldierHealth / GearLibrary.Longsword().lightDamage);
            Assert.That(hits, Is.InRange(7, 8), "كانت 6 — الكومبو صار أسرع فصار الجندي أصلب");
        }

        // من المحاكي نفسه: لاعب نما ويخطئ مرة كل 8 يجد أمام الصدى وقتاً ليشرب
        [Test]
        public void Guardrail9_TheEchoLeavesRoomToDrink()
        {
            var duel = CombatSim.PlayerVsEcho(GearLibrary.Longsword(), GearLibrary.Cloth(),
                new CombatSim.Habits { MissEvery = 8, Flasks = 3, BonusHealth = 60f, BonusDamage = 14f });
            Assert.GreaterOrEqual(duel.FlasksDrunk, 2);
        }

        // المرحلة 9: كل سلاح غير مرقّى يهزم الفارس بلعب نظيف — الترقية تسهّل ولا تلزم
        [Test]
        public void Guardrail10_Knight_FallsToAnUnreinforcedWeapon()
        {
            foreach (var weapon in new[] { GearLibrary.Longsword(), GearLibrary.Greatsword(),
                GearLibrary.TwinDaggers(), GearLibrary.Spear(), GearLibrary.Warhammer() })
            {
                var duel = CombatSim.PlayerVsKnight(weapon, GearLibrary.Cloth(),
                    new CombatSim.Habits { Flasks = 3 });
                Assert.IsTrue(duel.PlayerWon, weapon.weaponName);
                Assert.That(duel.Seconds, Is.InRange(60f, 300f), weapon.weaponName);
            }
        }

        [Test]
        public void Guardrail11_Reinforcement_ShortensTheKnight_ButDoesNotTrivialiseHim()
        {
            var plain = GearLibrary.Longsword();
            var best = GearLibrary.Longsword();
            best.lightDamage *= 1.3f;
            best.heavyDamage *= 1.3f;
            float before = CombatSim.PlayerVsKnight(plain, GearLibrary.Cloth()).Seconds;
            float after = CombatSim.PlayerVsKnight(best, GearLibrary.Cloth()).Seconds;
            Assert.That(after / before, Is.InRange(0.6f, 0.92f));
        }

        [Test]
        public void Guardrail12_Knight_FlasksForgiveSomeMistakes()
        {
            CombatSim.DuelResult Fight(int missEvery, int flasks) =>
                CombatSim.PlayerVsKnight(GearLibrary.Longsword(), GearLibrary.Cloth(),
                    new CombatSim.Habits { MissEvery = missEvery, Flasks = flasks });
            Assert.IsFalse(Fight(5, 0).PlayerWon, "بلا قوارير: خُمس التفاديات الفائتة يقتل");
            Assert.IsTrue(Fight(8, 3).PlayerWon, "وثلاث قوارير تنقذ من يخطئ مرة كل ثمانٍ");
            Assert.IsFalse(Fight(2, 3).PlayerWon);
        }

        [Test]
        public void Guardrail5_PlateAddsAtLeast2Hits()
        {
            int cloth = CombatSim.HitsToDie(20f, GearLibrary.Cloth());
            int plate = CombatSim.HitsToDie(20f, GearLibrary.Plate());
            Assert.GreaterOrEqual(plate - cloth, 2,
                "الصفائح تشترى بثمنها — ضربتان إضافيتان على الأقل");
        }
    }
}
