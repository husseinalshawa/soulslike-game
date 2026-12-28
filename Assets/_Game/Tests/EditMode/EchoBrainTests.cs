using NUnit.Framework;
using SoulsGame.Enemies;

namespace SoulsGame.Tests
{
    // «صدى الجوقة» — مبارز سريع بطورين: طعنة مزدوجة، اندفاعة خارقة،
    // وموجة جرس تُفرض كل ثالث هجمة في الطور الثاني (مواصفة المرحلة 7 §3).
    public class EchoBrainTests
    {
        private const float Dt = 1f / 60f;

        private static void TickFor(EchoBrain brain, float seconds, float distance)
        {
            int steps = (int)(seconds / Dt + 0.5f);
            for (int i = 0; i < steps; i++)
                brain.Tick(Dt, distance);
        }

        [Test]
        public void Activate_ApproachesThenSlashInRange()
        {
            var brain = new EchoBrain();
            Assert.AreEqual(EchoStateId.Dormant, brain.CurrentState);

            int opens = 0, closes = 0;
            brain.HitboxOpen += _ => opens++;
            brain.HitboxClose += () => closes++;

            brain.Activate();
            brain.Tick(Dt, 2f); // ضمن 2.5 → طعنة مزدوجة
            Assert.AreEqual(EchoStateId.Windup, brain.CurrentState);
            Assert.AreEqual(EchoAttack.Slash, brain.CurrentAttack);

            TickFor(brain, 0.46f, 2f); // الإعلان 0.45
            Assert.AreEqual(EchoStateId.Active, brain.CurrentState);

            TickFor(brain, 0.45f, 2f); // الطور الفعال 0.4: نافذتان (0,0.15) و(0.22,0.37)
            Assert.AreEqual(2, opens, "طعنتان = نافذتا ضرر");
            Assert.AreEqual(2, closes);
            Assert.AreEqual(EchoStateId.Recovery, brain.CurrentState);

            TickFor(brain, 0.92f, 2f); // الاستراحة 0.9
            Assert.AreEqual(EchoStateId.Windup, brain.CurrentState, "يعود للهجوم");
        }

        [Test]
        public void Thrust_ChosenAtRange()
        {
            var brain = new EchoBrain();
            brain.Activate();
            brain.Tick(Dt, 4f); // خارج 2.5 وضمن 6
            Assert.AreEqual(EchoAttack.Thrust, brain.CurrentAttack);
        }

        [Test]
        public void PhaseTwo_OnceWithGiftStagger()
        {
            var brain = new EchoBrain();
            int phaseChanges = 0;
            brain.PhaseChanged += () => phaseChanges++;

            brain.Activate();
            brain.Tick(Dt, 2f);

            brain.NotifyHealthRatio(0.49f);
            Assert.IsTrue(brain.PhaseTwo);
            Assert.AreEqual(1, phaseChanges);
            Assert.AreEqual(EchoStateId.Stagger, brain.CurrentState, "ترنح هدية");

            TickFor(brain, 0.9f, 2f);
            Assert.AreEqual(EchoStateId.Stagger, brain.CurrentState, "الهدية 1.0ث لا 0.8");
            TickFor(brain, 0.15f, 2f);
            Assert.AreNotEqual(EchoStateId.Stagger, brain.CurrentState);

            brain.NotifyHealthRatio(0.3f);
            Assert.AreEqual(1, phaseChanges, "التحول مرة واحدة فقط");
        }

        [Test]
        public void PhaseTwo_ScalesWindupAndForcesWaveEveryThird()
        {
            var brain = new EchoBrain();
            brain.Activate();
            brain.Tick(Dt, 2f);
            brain.NotifyHealthRatio(0.4f); // طور 2 + ترنح هدية

            var attacks = new System.Collections.Generic.List<EchoAttack>();
            brain.AttackChosen += a => attacks.Add(a); // قبل الخروج — نلتقط كل الاختيارات
            TickFor(brain, 1.05f, 2f);     // خروج من الهدية

            // ثلاث هجمات: الثالثة موجة مفروضة (مسافة 2 ≤ 5)
            for (int i = 0; i < 3; i++)
                TickFor(brain, 3.5f, 2f);

            Assert.GreaterOrEqual(attacks.Count, 3);
            Assert.AreEqual(EchoAttack.Slash, attacks[0]);
            Assert.AreEqual(EchoAttack.Slash, attacks[1]);
            Assert.AreEqual(EchoAttack.Wave, attacks[2], "كل ثالثة موجة في الطور الثاني");

            // الإعلان ×0.8: نقيس مدة الإعلان التالي فعلياً بالأحداث —
            // لا افتراض أن لحظة الرصد هي بداية الإعلان
            int windupTicks = 0;
            bool measuring = false, measured = false;
            EchoAttack measuredAttack = default;
            brain.AttackChosen += a =>
            {
                if (measured || measuring) return;
                measuring = true;
                windupTicks = 0;
                measuredAttack = a;
            };
            brain.StateChanged += s =>
            {
                if (measuring && s == EchoStateId.Active) { measuring = false; measured = true; }
            };
            for (int i = 0; i < 600 && !measured; i++)
            {
                brain.Tick(Dt, 2f);
                if (measuring) windupTicks++;
            }
            Assert.IsTrue(measured, "رُصد إعلان كامل");
            float expectedWindup = (measuredAttack == EchoAttack.Wave ? 0.8f
                : measuredAttack == EchoAttack.Thrust ? 0.6f : 0.45f) * 0.8f;
            Assert.AreEqual(expectedWindup, windupTicks * Dt, Dt * 1.5f,
                "الإعلان مقلص ×0.8 بالضبط");
        }

        [Test]
        public void ResetFight_ClearsPhaseAndCounters()
        {
            var brain = new EchoBrain();
            brain.Activate();
            brain.Tick(Dt, 2f);
            brain.NotifyHealthRatio(0.4f);
            TickFor(brain, 1.05f, 2f);
            TickFor(brain, 7f, 2f); // قدّم عداد الموجة

            brain.ResetFight();
            Assert.AreEqual(EchoStateId.Dormant, brain.CurrentState);
            Assert.IsFalse(brain.PhaseTwo, "الموت يعيد الطور الأول");

            var attacks = new System.Collections.Generic.List<EchoAttack>();
            brain.AttackChosen += a => attacks.Add(a);
            brain.Activate();
            TickFor(brain, 10f, 2f);
            Assert.GreaterOrEqual(attacks.Count, 3);
            for (int i = 0; i < 3; i++)
                Assert.AreNotEqual(EchoAttack.Wave, attacks[i], "لا موجة في الطور الأول");
        }

        [Test]
        public void PoiseBreak_ClosesWindowAndRecovers()
        {
            var brain = new EchoBrain();
            int closes = 0;
            brain.HitboxClose += () => closes++;

            brain.Activate();
            brain.Tick(Dt, 2f);
            TickFor(brain, 0.47f, 2f); // داخل النافذة الأولى
            Assert.AreEqual(EchoStateId.Active, brain.CurrentState);

            brain.NotifyPoiseBroken();
            Assert.AreEqual(EchoStateId.Stagger, brain.CurrentState);
            Assert.GreaterOrEqual(closes, 1, "النافذة المفتوحة أُغلقت");

            TickFor(brain, 0.85f, 2f); // الترنح العادي 0.8
            Assert.AreNotEqual(EchoStateId.Stagger, brain.CurrentState);
        }
    }
}
