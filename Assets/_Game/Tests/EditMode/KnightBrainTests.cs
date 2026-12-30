using System.Collections.Generic;
using NUnit.Framework;
using SoulsGame.Enemies;

namespace SoulsGame.Tests
{
    // المرحلة 9-1: عقل فارس الرماد — راكب ينقضّ، ثم راجل برمحه.
    public class KnightBrainTests
    {
        private const float Dt = 0.01f;

        private static void Run(KnightBrain b, float seconds, float distance)
        {
            for (float t = 0f; t < seconds - Dt * 0.5f; t += Dt) b.Tick(Dt, distance);
        }

        private static KnightBrain Fighting()
        {
            var b = new KnightBrain();
            b.Activate();
            return b;
        }

        private static KnightBrain OnFoot()
        {
            var b = Fighting();
            b.NotifyHealthRatio(0.5f);
            Run(b, 1.82f, 2f);
            return b;
        }

        [Test]
        public void Dormant_UntilActivated()
        {
            var b = new KnightBrain();
            Run(b, 5f, 10f);
            Assert.AreEqual(KnightStateId.Dormant, b.CurrentState);
            Assert.IsTrue(b.Mounted);
        }

        [Test]
        public void FarPlayer_IsCharged_AndTheChargeEndsSoonAfterPassing()
        {
            var b = Fighting();
            b.Tick(Dt, 15f);
            Assert.AreEqual(KnightAttack.Charge, b.CurrentAttack);
            Assert.AreEqual(KnightStateId.Windup, b.CurrentState);
            Run(b, 0.92f, 15f);
            Assert.AreEqual(KnightStateId.Active, b.CurrentState);
            b.NotifyChargePassed();
            Run(b, 0.2f, 4f);
            Assert.AreEqual(KnightStateId.Active, b.CurrentState, "الحصان لا يقف فجأة");
            Run(b, 0.12f, 6f);
            Assert.AreEqual(KnightStateId.Recovery, b.CurrentState);
            Run(b, 1.95f, 6f);
            Assert.AreEqual(KnightStateId.Recovery, b.CurrentState, "فرصتك ثانيتان");
        }

        [Test]
        public void Charge_StopsAtAWall_AndNeverOutlastsItsLimit()
        {
            var b = Fighting();
            Run(b, 0.95f, 15f);
            b.NotifyChargeBlocked();
            Assert.AreEqual(KnightStateId.Recovery, b.CurrentState);

            var endless = Fighting();
            Run(endless, 0.92f + 1.42f, 15f);
            Assert.AreEqual(KnightStateId.Recovery, endless.CurrentState);
        }

        [Test]
        public void Hugging_IsTrampled_ThenHeRidesAwayAndCharges()
        {
            var b = Fighting();
            b.Tick(Dt, 2f);
            Assert.AreEqual(KnightAttack.Trample, b.CurrentAttack);
            Run(b, 0.7f + 0.2f + 1.3f + 0.05f, 2f);
            Assert.AreEqual(KnightStateId.Retreat, b.CurrentState, "لا دوس متتالٍ");
            b.NotifyRetreatDone();
            b.Tick(Dt, 4f);
            Assert.AreEqual(KnightAttack.Charge, b.CurrentAttack);
        }

        [Test]
        public void Retreat_EndsOnItsOwn_WhenThePlayerKeepsUp()
        {
            var b = Fighting();
            b.Tick(Dt, 2f);
            Run(b, 2.3f, 2f);
            Assert.AreEqual(KnightStateId.Retreat, b.CurrentState);
            Run(b, 1.9f, 2f);
            Assert.AreEqual(KnightAttack.Charge, b.CurrentAttack);
        }

        [Test]
        public void HalfHealth_TheHorseFalls_Once_WithALongOpening()
        {
            var b = Fighting();
            int falls = 0;
            b.PhaseChanged += () => falls++;
            b.Tick(Dt, 15f);
            b.NotifyHealthRatio(0.51f);
            Assert.IsTrue(b.Mounted);
            b.NotifyHealthRatio(0.5f);
            b.NotifyPoiseBroken(); // من الضربة نفسها: لا يقصّر الهدية
            b.NotifyHealthRatio(0.3f);
            Assert.AreEqual(1, falls);
            Assert.IsFalse(b.Mounted);
            Run(b, 1.7f, 2f);
            Assert.AreEqual(KnightStateId.Stagger, b.CurrentState);
            Run(b, 0.15f, 2f);
            Assert.AreNotEqual(KnightStateId.Stagger, b.CurrentState);
        }

        [Test]
        public void OnFoot_EveryThirdCloseAttack_IsTheDelayedOne()
        {
            var b = OnFoot();
            var chosen = new List<KnightAttack>();
            b.AttackChosen += chosen.Add;
            Run(b, 14f, 2f);
            Assert.GreaterOrEqual(chosen.Count, 5);
            for (int i = 0; i < chosen.Count - 1; i++)
                if (chosen[i] == KnightAttack.Delayed)
                    Assert.AreEqual(KnightAttack.Sweep, chosen[i + 1]);
            CollectionAssert.Contains(chosen, KnightAttack.Delayed);
            CollectionAssert.DoesNotContain(chosen, KnightAttack.Charge);
            CollectionAssert.DoesNotContain(chosen, KnightAttack.Trample);
        }

        [Test]
        public void OnFoot_MidRange_IsThrust_AndFarIsWalked()
        {
            var b = OnFoot();
            b.ResetFight();
            b = OnFoot();
            Run(b, 3f, 12f);
            Assert.AreEqual(KnightStateId.Approach, b.CurrentState);
            b.Tick(Dt, 4.5f);
            Assert.AreEqual(KnightAttack.Thrust, b.CurrentAttack);
        }

        [Test]
        public void EveryWindow_ThatOpens_AlsoCloses()
        {
            var b = Fighting();
            int open = 0, close = 0;
            b.HitboxOpen += _ => open++;
            b.HitboxClose += () => close++;
            Run(b, 1f, 15f);
            Assert.AreEqual(1, open);
            b.NotifyPoiseBroken();
            Assert.AreEqual(1, close, "كسر التوازن وسط الانقضاض يغلق نافذته");
            Run(b, 6f, 2f);
            b.NotifyDied();
            Assert.AreEqual(open, close);
        }

        [Test]
        public void Reset_BringsBackTheHorse()
        {
            var b = OnFoot();
            b.ResetFight();
            Assert.IsTrue(b.Mounted);
            Assert.AreEqual(KnightStateId.Dormant, b.CurrentState);
            b.NotifyHealthRatio(0.1f);
            Assert.IsTrue(b.Mounted, "خامل: لا طور");
        }
    }
}
