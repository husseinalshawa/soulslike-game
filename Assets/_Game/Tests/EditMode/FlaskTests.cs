using NUnit.Framework;
using SoulsGame.Combat;
using SoulsGame.Core;
using SoulsGame.Data;
using SoulsGame.Player;
using SoulsGame.UI;
using UnityEngine;

namespace SoulsGame.Tests
{
    // المرحلة 8: قوارير العلاج — العدد، التوقيت، الإلغاء، والشظايا.
    public class FlaskTests
    {
        private static PlayerBrain Brain(FlaskPool flasks)
        {
            var stats = ScriptableObject.CreateInstance<CharacterStats>();
            var stamina = new StaminaPool(100f, 25f, 0.5f, 0.33f);
            return new PlayerBrain(stamina, GearLibrary.Longsword(), stats, new FocusPool(60f)) { Flasks = flasks };
        }

        private static void Run(PlayerBrain brain, float seconds)
        {
            for (float t = 0f; t < seconds - 0.001f; t += 1f / 60f)
                brain.Tick(1f / 60f);
        }

        private static GameBootstrap Build() => new GameObject("Bootstrap").AddComponent<GameBootstrap>();

        [Test]
        public void RestingMidDrink_KeepsTheRefillFull()
        {
            var b = Build();
            b.Loop.BeginGame();
            b.Player.Damageable.Health.TakeDamage(50f);
            Assert.IsTrue(b.Player.Brain.RequestDrink());
            b.Loop.RestAtGrace(0);
            Run(b.Player.Brain, 1.2f);
            Assert.AreEqual(3, b.Player.Flasks.Charges);
        }

        [Test]
        public void Pool_StartsAtThree_GrowsToFive_NoFurther()
        {
            var flasks = new FlaskPool();
            Assert.AreEqual(3, flasks.Charges);
            Assert.IsTrue(flasks.TryUse());
            for (int i = 0; i < 4; i++) flasks.Grow();
            Assert.AreEqual(5, flasks.Max, "السقف خمس");
            Assert.AreEqual(5, flasks.Charges, "والشظية تملأ الكل");
            while (flasks.TryUse()) { }
            Assert.AreEqual(0, flasks.Charges, "لا رصيد سالباً");
        }

        [Test]
        public void Drink_HealsLateInTheMotion_ThenReturnsToControl()
        {
            var flasks = new FlaskPool();
            var brain = Brain(flasks);
            int drunk = 0;
            brain.FlaskDrunk += () => drunk++;

            Assert.IsTrue(brain.RequestDrink());
            Run(brain, 0.6f);
            Assert.AreEqual(PlayerStateId.Drink, brain.CurrentState);
            Assert.AreEqual(0, drunk, "قبل 0.65ث لا علاج");
            Assert.AreEqual(3, flasks.Charges, "ولا خصم");
            Run(brain, 0.1f);
            Assert.AreEqual(1, drunk);
            Assert.AreEqual(2, flasks.Charges);
            Run(brain, 0.5f);
            Assert.AreEqual(1, drunk, "مرة واحدة لكل شربة");
            Assert.AreEqual(PlayerStateId.Locomotion, brain.CurrentState);
        }

        [Test]
        public void PoiseBreak_BeforeTheSip_CancelsWithoutCost()
        {
            var flasks = new FlaskPool();
            var brain = Brain(flasks);
            brain.RequestDrink();
            Run(brain, 0.4f);
            brain.NotifyDamaged(poiseBroken: true);
            Run(brain, 1.5f);
            Assert.AreEqual(3, flasks.Charges, "شربة مقطوعة لا تُخصم");
        }

        [Test]
        public void PlainHit_DoesNotCancel_AndDodgeWaits()
        {
            var brain = Brain(new FlaskPool());
            brain.RequestDrink();
            Run(brain, 0.3f);
            brain.NotifyDamaged(poiseBroken: false);
            brain.RequestDodge();
            brain.Tick(1f / 60f);
            Assert.AreEqual(PlayerStateId.Drink, brain.CurrentState, "الشربة التزام: لا تفادٍ منها");
        }

        [Test]
        public void EmptyPool_Rejects_AndSaysSo()
        {
            var flasks = new FlaskPool(0);
            var brain = Brain(flasks);
            int rejected = 0;
            brain.FlaskRejected += () => rejected++;
            brain.RequestDrink();
            Assert.AreEqual(1, rejected);
            Assert.AreEqual(PlayerStateId.Locomotion, brain.CurrentState);
        }

        [Test]
        public void Avatar_HealsFortyFivePercent_OfMax_AndRefusesAtFullHealth()
        {
            var player = Build().Player;
            player.InputLocked = false;
            Assert.IsFalse(player.TryDrink(), "بصحة كاملة لا تُحرق قارورة");

            player.Damageable.Health.TakeDamage(80f);
            Assert.IsTrue(player.TryDrink());
            Run(player.Brain, 1.2f);
            Assert.AreEqual(65f, player.Damageable.Health.Current, 0.01f, "20 + 45% من 100");

            player.Damageable.Health.TakeDamage(1f);
            player.InputLocked = true;
            Assert.IsFalse(player.TryDrink(), "لا شرب والإدخال مقفول");
        }

        [Test]
        public void DeadPlayer_IsNeverHealed()
        {
            var player = Build().Player;
            player.InputLocked = false;
            player.Damageable.Health.TakeDamage(50f);
            player.TryDrink();
            Run(player.Brain, 0.5f);
            player.Damageable.Health.TakeDamage(999f);
            Run(player.Brain, 1f);
            Assert.IsTrue(player.Damageable.Health.IsDead);
            Assert.AreEqual(0f, player.Damageable.Health.Current);
            Assert.AreEqual(3, player.Flasks.Charges);
        }

        [Test]
        public void RestAndRespawn_Refill()
        {
            var bootstrap = Build();
            bootstrap.Loop.BeginGame();
            var flasks = bootstrap.Player.Flasks;
            flasks.TryUse(); flasks.TryUse();
            bootstrap.Loop.RestAtGrace(0);
            Assert.AreEqual(3, flasks.Charges);
            flasks.TryUse();
            bootstrap.Player.Damageable.Health.TakeDamage(999f);
            bootstrap.Loop.Respawn();
            Assert.AreEqual(3, flasks.Charges);
        }

        [Test]
        public void Shards_AreTwo_AndEachWorksOnce()
        {
            var bootstrap = Build();
            Assert.AreEqual(2, bootstrap.Shards.Length);
            foreach (var shard in bootstrap.Shards)
            {
                Assert.IsFalse(shard.TryCollect(shard.transform.position + Vector3.right * 3f), "بعيد");
                Assert.IsTrue(shard.TryCollect(shard.transform.position));
                Assert.IsFalse(shard.TryCollect(shard.transform.position), "مرة واحدة");
            }
            Assert.AreEqual(5, bootstrap.Player.Flasks.Max);
        }

        [Test]
        public void Counter_ShowsCharges_GreysWhenEmpty_FlashesOnRefusal()
        {
            int charges = 2;
            var go = new GameObject("Counter");
            var counter = go.AddComponent<FlaskCounter>();
            counter.flask = go.AddComponent<UnityEngine.UI.Image>();
            counter.label = new GameObject("L").AddComponent<UnityEngine.UI.Text>();
            counter.Bind(() => charges);
            counter.Refresh(0f);
            Assert.AreEqual("2", counter.label.text);
            Assert.AreEqual(FlaskCounter.Full.r, counter.flask.color.r);
            charges = 0;
            counter.Refresh(0f);
            Assert.AreEqual("0", counter.label.text);
            Assert.AreEqual(FlaskCounter.Empty.r, counter.flask.color.r);
            counter.Flash();
            counter.Refresh(0.1f);
            Assert.AreEqual(1f, counter.flask.color.r, "وميض الرفض");
            counter.Refresh(0.4f);
            Assert.AreEqual(FlaskCounter.Empty.r, counter.flask.color.r);
        }
    }
}
