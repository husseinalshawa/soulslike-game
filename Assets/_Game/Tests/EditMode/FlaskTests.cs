using NUnit.Framework;
using SoulsGame.Combat;
using SoulsGame.Data;
using SoulsGame.Enemies;
using SoulsGame.Player;
using UnityEngine;

namespace SoulsGame.Tests
{
    public class FlaskTests
    {
        private static PlayerBrain Brain() => new PlayerBrain(new StaminaPool(100f, 25f, 0.5f, 0.33f),
            GearLibrary.Longsword(), ScriptableObject.CreateInstance<CharacterStats>());

        private static void Run(PlayerBrain b, float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.02f) b.Tick(0.02f);
        }

        [Test]
        public void Drink_SpendsCharge_AndHealsOnceMidway()
        {
            var b = Brain();
            int healed = 0;
            b.FlaskDrunk += () => healed++;
            Assert.IsTrue(b.RequestDrink());
            Assert.AreEqual(FlaskPouch.DefaultCharges - 1, b.Flask.Charges);
            Run(b, PlayerBrain.DrinkHealAt - 0.1f);
            Assert.AreEqual(0, healed, "لا شفاء قبل لحظته");
            Run(b, 1f);
            Assert.AreEqual(1, healed);
            Assert.AreEqual(PlayerStateId.Locomotion, b.CurrentState);
        }

        [Test]
        public void Stagger_WhileDrinking_WastesTheCharge()
        {
            var b = Brain();
            int healed = 0;
            b.FlaskDrunk += () => healed++;
            b.RequestDrink();
            Run(b, 0.3f);
            b.NotifyDamaged(poiseBroken: true);
            Run(b, 2f);
            Assert.AreEqual(0, healed);
            Assert.AreEqual(FlaskPouch.DefaultCharges - 1, b.Flask.Charges);
        }

        [Test]
        public void EmptyFlask_IsRejected_UntilRefilled()
        {
            var b = Brain();
            int rejected = 0;
            b.FlaskRejected += () => rejected++;
            for (int i = 0; i < FlaskPouch.DefaultCharges; i++) { Assert.IsTrue(b.RequestDrink()); Run(b, 1.3f); }
            Assert.IsFalse(b.RequestDrink());
            Assert.AreEqual(1, rejected);
            b.Flask.Refill();
            Assert.IsTrue(b.RequestDrink());
        }

        [Test]
        public void EveryWorldBoss_CanBeStaggered_BySteadyHits()
        {
            foreach (var p in BossLibrary.OpenWorld())
            {
                var s = BossLibrary.StatsFor(p);
                var poise = new PoiseMeter(s.maxPoise, s.poiseRegenPerSecond);
                int hits = 0;
                bool broken = false;
                while (!broken && hits < 40)
                {
                    hits++;
                    broken = poise.TakePoiseDamage(26f); // ضربة خفيفة من سلاح متوسط
                    poise.Tick(3.5f);                    // الإيقاع المقيس في النزال الحي
                }
                Assert.IsTrue(broken, $"{p.Id} يترنح");
                Assert.GreaterOrEqual(hits, 4, $"{p.Id} لا يترنح بسهولة");
            }
        }
    }
}
