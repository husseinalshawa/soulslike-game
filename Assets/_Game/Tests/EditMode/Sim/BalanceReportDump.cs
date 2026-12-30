using NUnit.Framework;
using SoulsGame.Core;
using SoulsGame.Data;
using UnityEngine;

namespace SoulsGame.Tests.Sim
{
    // مُفرِغ تقرير الموازنة — يُشغَّل يدوياً بالفلتر (Explicit لا يدخل الحزمة):
    // dotnet test --filter BalanceReport_Dump
    public class BalanceReportDump
    {
        [Test, Explicit("تفريغ يدوي لجداول التقرير")]
        public void BalanceReport_Dump()
        {
            var weapons = new[]
            {
                GearLibrary.Longsword(), GearLibrary.Greatsword(), GearLibrary.TwinDaggers(),
                GearLibrary.Spear(), GearLibrary.Warhammer(), GearLibrary.CantorsBlade()
            };

            var soldier = ScriptableObject.CreateInstance<CharacterStats>();
            soldier.maxHealth = GameBootstrap.SoldierHealth; soldier.maxPoise = 30f;
            var soldierWeapon = ScriptableObject.CreateInstance<WeaponData>();
            soldierWeapon.lightDamage = 20f; soldierWeapon.lightPoiseDamage = 20f;
            soldierWeapon.lightStaminaCost = 0f;
            soldierWeapon.light = new AttackTimeline(0.6f, 0.3f, 1.2f, 1.2f);

            var chanter = ScriptableObject.CreateInstance<CharacterStats>();
            chanter.maxHealth = GameBootstrap.ChanterHealth; chanter.maxPoise = 40f;
            var chanterWeapon = ScriptableObject.CreateInstance<WeaponData>();
            chanterWeapon.lightDamage = 30f; chanterWeapon.lightPoiseDamage = 30f;
            chanterWeapon.lightStaminaCost = 0f;
            chanterWeapon.light = new AttackTimeline(0.8f, 0.3f, 1.2f, 1.2f);

            var boss = ScriptableObject.CreateInstance<CharacterStats>();
            boss.maxHealth = GameBootstrap.WardenHealth; boss.maxPoise = 120f;

            var cloth = GearLibrary.Cloth();
            System.Console.WriteLine("| Weapon | lightTotal | vsSoldier s (hits taken, stalls) | vsChanter s | vsBoss s |");
            foreach (var w in weapons)
            {
                var s = CombatSim.PlayerVsEnemy(w, cloth, Copy(soldier), soldierWeapon);
                var c = CombatSim.PlayerVsEnemy(w, cloth, Copy(chanter), chanterWeapon);
                var b = CombatSim.PlayerVsBoss(w, cloth, Copy(boss));
                System.Console.WriteLine(
                    $"| {w.weaponName} | {w.light.Total:0.00} | {s.Seconds:0.0} won={s.PlayerWon} (taken {s.PlayerHitsTaken}, stalls {s.StaminaStalls}) | {c.Seconds:0.0} won={c.PlayerWon} | {b.Seconds:0.0} won={b.PlayerWon} taken={b.PlayerHitsTaken} |");
            }

            System.Console.WriteLine("| Weapon | vsEcho s (taken, stalls) |");
            foreach (var w in weapons)
            {
                var e = CombatSim.PlayerVsEcho(w, cloth);
                System.Console.WriteLine(
                    $"| {w.weaponName} | {e.Seconds:0.0} won={e.PlayerWon} (taken {e.PlayerHitsTaken}, stalls {e.StaminaStalls}) |");
            }

            System.Console.WriteLine("| Weapon | vsKnight s at +0 / +3 (taken) |");
            foreach (var w in weapons)
            {
                var plain = CombatSim.PlayerVsKnight(w, cloth, new CombatSim.Habits { Flasks = 3 });
                float light = w.lightDamage;
                w.lightDamage = light * 1.3f;
                var best = CombatSim.PlayerVsKnight(w, cloth, new CombatSim.Habits { Flasks = 3 });
                w.lightDamage = light;
                System.Console.WriteLine($"| {w.weaponName} | {plain.Seconds:0.0} won={plain.PlayerWon} / {best.Seconds:0.0} won={best.PlayerWon} (taken {plain.PlayerHitsTaken}, {best.PlayerHitsTaken}) |");
            }
            foreach (int miss in new[] { 10, 8, 6, 5, 4, 3, 2 })
            {
                string row = $"| Knight miss 1/{miss} |";
                foreach (int flasks in new[] { 0, 3, 5 })
                {
                    var k = CombatSim.PlayerVsKnight(weapons[0], cloth, new CombatSim.Habits { MissEvery = miss, Flasks = flasks });
                    row += $" flasks {flasks}: won={k.PlayerWon} {k.Seconds:0.0}s |";
                }
                System.Console.WriteLine(row);
            }

            // لاعب يخطئ (المرحلة 8): يفوّت كل تفادٍ رقم N، بصفر/3/5 قوارير
            foreach (int miss in new[] { 6, 4, 3, 2 })
                foreach (int flasks in new[] { 0, 3, 5 })
                {
                    var habits = new CombatSim.Habits { MissEvery = miss, Flasks = flasks };
                    var warden = CombatSim.PlayerVsBoss(weapons[0], cloth, Copy(boss), habits);
                    habits.BonusHealth = 60f; habits.BonusDamage = 14f;
                    habits.MissEvery = miss * 2;
                    var echo = CombatSim.PlayerVsEcho(weapons[0], cloth, habits);
                    System.Console.WriteLine($"| flasks {flasks} | Warden miss 1/{miss} won={warden.PlayerWon} {warden.Seconds:0.0}s drunk={warden.FlasksDrunk} | Echo grown miss 1/{miss * 2} won={echo.PlayerWon} {echo.Seconds:0.0}s |");
                }

            System.Console.WriteLine("| Armor | hits to die vs 20 / 30 / 40 |");
            foreach (var a in new[] { GearLibrary.Cloth(), GearLibrary.Leather(), GearLibrary.Plate() })
                System.Console.WriteLine($"| {a.armorName} | {CombatSim.HitsToDie(20f, a)} / {CombatSim.HitsToDie(30f, a)} / {CombatSim.HitsToDie(40f, a)} |");
        }

        private static CharacterStats Copy(CharacterStats source)
        {
            var copy = ScriptableObject.CreateInstance<CharacterStats>();
            copy.maxHealth = source.maxHealth;
            copy.maxPoise = source.maxPoise;
            return copy;
        }
    }
}
