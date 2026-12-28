using System.Linq;
using NUnit.Framework;
using SoulsGame.Combat;
using SoulsGame.Data;

namespace SoulsGame.Tests
{
    public class WeaponEffectTests
    {
        [Test]
        public void Bleed_BurstsAtThreshold_ThenStartsOver()
        {
            var b = new EffectBuildup();
            Assert.IsFalse(b.AddBuildup(60f));
            Assert.IsTrue(b.AddBuildup(45f));
            Assert.AreEqual(0f, b.Buildup);
        }

        [Test]
        public void Buildup_DecaysWithTime()
        {
            var b = new EffectBuildup();
            b.AddBuildup(50f);
            b.Tick(5f);
            Assert.AreEqual(20f, b.Buildup, 0.01f);
        }

        [Test]
        public void Burn_DealsFixedTotal_AndReigniteDoesNotStack()
        {
            var b = new EffectBuildup();
            b.Ignite(4f);
            b.Ignite(4f);
            float total = 0f;
            for (int i = 0; i < 500; i++) total += b.Tick(0.02f);
            Assert.AreEqual(4f * EffectBuildup.BurnTicks, total, 0.01f);
            Assert.IsTrue(b.Idle);
        }

        [Test]
        public void Heal_NeverExceedsMax_NorRevives()
        {
            var h = new HealthPool(100f);
            h.TakeDamage(10f);
            h.Heal(50f);
            Assert.AreEqual(100f, h.Current);
            h.TakeDamage(200f);
            h.Heal(50f);
            Assert.IsTrue(h.IsDead);
            Assert.AreEqual(0f, h.Current);
        }

        [Test]
        public void EveryNewWeapon_HasUniqueName_AndSaneTimeline()
        {
            var all = GearLibrary.WorldFinds().Concat(GearLibrary.BossDrops())
                .Concat(new[] { GearLibrary.TitanMaul(), GearLibrary.Longsword(), GearLibrary.Greatsword(),
                    GearLibrary.TwinDaggers(), GearLibrary.Spear(), GearLibrary.Warhammer() }).ToArray();
            Assert.AreEqual(18, all.Length);
            Assert.AreEqual(all.Length, all.Select(w => w.weaponName).Distinct().Count());
            foreach (var w in all)
            {
                Assert.Less(w.light.cancelWindowStart, w.light.Total + 0.001f, w.weaponName);
                Assert.GreaterOrEqual(w.light.cancelWindowStart, w.light.windup + w.light.active, w.weaponName);
                Assert.Greater(w.heavyDamage, w.lightDamage, w.weaponName);
                Assert.LessOrEqual(w.heavyStaminaCost, 60f, w.weaponName);
            }
        }
    }
}
