using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SoulsGame.Data;
using SoulsGame.Enemies;
using SoulsGame.Tests.Sim;

namespace SoulsGame.Tests
{
    // الزعماء الجدد: عدالة الجداول، مرحلة الغضب، والموازنة بحسب المنطقة.
    public class BossLibraryTests
    {
        private static void Run(BossBrain brain, float seconds, float distance)
        {
            for (float t = 0f; t < seconds; t += 0.02f) brain.Tick(0.02f, distance);
        }

        // تقدم اللاعب المتوقع عند كل منطقة (نقاط قوة وحيوية مشتراة بالأرواح)
        private static (float damage, float health) Progress(int tier) =>
            tier <= 2 ? (6f, 20f) : tier == 3 ? (14f, 45f) : (22f, 80f);

        [Test]
        public void EveryBoss_HasUniqueIdentityAndDrop()
        {
            var all = BossLibrary.OpenWorld();
            Assert.AreEqual(7, all.Count);
            Assert.AreEqual(all.Count, all.Select(b => b.Id).Distinct().Count());
            Assert.AreEqual(all.Count, GearLibrary.BossDrops().Length, "لكل زعيم سلاحه");
        }

        [Test]
        public void Telegraphs_StayReadable_EvenEnraged()
        {
            foreach (var boss in BossLibrary.OpenWorld())
                foreach (var move in boss.Moves)
                    Assert.GreaterOrEqual(move.Windup * boss.PhaseTwoTempo, 0.45f, $"{boss.Id} {move.Attack}");
        }

        [Test]
        public void NoSingleHit_KillsAFreshPlayer()
        {
            foreach (var boss in BossLibrary.OpenWorld())
                foreach (var move in boss.Moves)
                    Assert.Less(move.Damage * boss.PhaseTwoDamage, 100f, $"{boss.Id} {move.Attack}");
        }

        [Test]
        public void MeleeRotation_UsesEveryCloseMove()
        {
            foreach (var boss in BossLibrary.OpenWorld())
            {
                var brain = new BossBrain(boss);
                var seen = new HashSet<BossMove>();
                brain.AttackChosen += _ => seen.Add(brain.CurrentMove);
                brain.Activate();
                Run(brain, 40f, 2f);
                foreach (var move in boss.Moves.Where(m => !m.PhaseTwoOnly && m.MinRange <= 2f && m.MaxRange >= 2f))
                    Assert.IsTrue(seen.Contains(move), $"{boss.Id} لا يستعمل {move.Attack}");
                Assert.IsFalse(seen.Any(m => m.PhaseTwoOnly), $"{boss.Id} استعمل هجمة الغضب مبكراً");
            }
        }

        [Test]
        public void PhaseTwo_StartsOnce_AfterCurrentAttack_AndResets()
        {
            var brain = new BossBrain(BossLibrary.AshenSovereign());
            int started = 0;
            brain.PhaseTwoStarted += () => started++;
            brain.Activate();
            brain.Tick(0.02f, 2f);
            Assert.AreEqual(BossStateId.Windup, brain.CurrentState);

            brain.NotifyHealth(0.4f);
            brain.Tick(0.02f, 2f);
            Assert.AreEqual(BossStateId.Windup, brain.CurrentState, "الغضب لا يقطع ضربة معلنة");
            Assert.AreEqual(1, brain.Phase);

            Run(brain, 6f, 2f);
            brain.NotifyHealth(0.3f);
            Run(brain, 6f, 2f);
            Assert.AreEqual(2, brain.Phase);
            Assert.AreEqual(1, started);

            brain.ResetFight();
            Assert.AreEqual(1, brain.Phase);
        }

        [Test]
        public void FarPlayer_IsPunishedByRangedMoves_ButBossStillVaries()
        {
            var brain = new BossBrain(BossLibrary.ElegyDrownedKnight());
            var chosen = new List<BossAttack>();
            brain.AttackChosen += a => chosen.Add(a);
            brain.Activate();
            Run(brain, 15f, 9f);
            Assert.Contains(BossAttack.Volley, chosen);
            Assert.Contains(BossAttack.Charge, chosen);
        }

        [Test]
        public void CleanPlay_BeatsEveryBoss_WithinSaneTime([Values(0, 1, 2)] int weaponIndex)
        {
            var weapon = new[] { GearLibrary.Longsword(), GearLibrary.Katana(), GearLibrary.BattleAxe() }[weaponIndex];
            foreach (var boss in BossLibrary.OpenWorld())
            {
                var (damage, health) = Progress(boss.Tier);
                var r = CombatSim.PlayerVsProfile(weapon, GearLibrary.Leather(), boss, damage, health);
                Assert.IsTrue(r.PlayerWon, $"{weapon.weaponName} ضد {boss.Id}: خسر بعد {r.Seconds:F0}ث");
                Assert.GreaterOrEqual(r.Seconds, 35f, $"{boss.Id} سهل جداً بـ{weapon.weaponName}");
                Assert.LessOrEqual(r.Seconds, 300f, $"{boss.Id} حائط ملل بـ{weapon.weaponName}");
            }
        }
    }
}
