using NUnit.Framework;
using SoulsGame.Combat;
using SoulsGame.Core;
using SoulsGame.Enemies;
using SoulsGame.Story;
using UnityEngine;

namespace SoulsGame.Tests
{
    // المرحلة 7 في المشهد المبني: الختم، السرداب، الصدى، والنصل.
    public class Phase7LifecycleTests
    {
        private static GameBootstrap Build()
        {
            var go = new GameObject("Bootstrap");
            return go.AddComponent<GameBootstrap>();
        }

        [Test]
        public void Phase7_WorldBuilt()
        {
            var bootstrap = Build();
            Assert.AreEqual(6, bootstrap.Loop.Graces.SiteCount, "خامستها السرداب وسادستها الغابة");
            Assert.AreEqual(21, bootstrap.AllEnemies.Length, "13 + ثمانية الغابة (مرحلة 9)");
            Assert.IsNotNull(bootstrap.Echo, "الصدى مبني");
            Assert.AreEqual(1400f, bootstrap.Echo.Damageable.Health.Max);
            Assert.AreEqual(EchoStateId.Dormant, bootstrap.Echo.Brain.CurrentState);
            Assert.IsNotNull(bootstrap.CryptSeal, "الختم موجود");
            Assert.IsTrue(bootstrap.CryptSeal.activeSelf, "ومغلق قبل الخاتمة");
        }

        [Test]
        public void Crypt_SealedBeforeEnding_OpensAfter()
        {
            var bootstrap = Build();
            Assert.IsTrue(bootstrap.CryptSeal.activeSelf);

            bootstrap.Loop.Story.Set(StoryFlag.AshPlaced);
            Assert.IsFalse(bootstrap.CryptSeal.activeSelf, "الخاتمة توقظ ما تحت — الختم يغوص");
        }

        [Test]
        public void SealAndAltar_PriorityNoMixup()
        {
            var bootstrap = Build();
            var loop = bootstrap.Loop;
            loop.BeginGame();

            var toastGo = new GameObject("TestToast");
            var toast = toastGo.AddComponent<UI.Toast>();
            toast.label = new GameObject("L").AddComponent<UnityEngine.UI.Text>();
            loop.toast = toast;

            // عند المذبح بلا رماد: رسالة المذبح الصامت لا الختم
            bootstrap.Player.transform.position = loop.altarPosition.Value;
            loop.HandleInteract();
            StringAssert.Contains("altar is silent", toast.label.text);

            // عند الختم قبل الخاتمة: رسالته هو
            bootstrap.Player.transform.position = loop.cryptSealPosition.Value;
            loop.HandleInteract();
            StringAssert.Contains("seal holds fast", toast.label.text);
        }

        [Test]
        public void EchoVictory_PaysSouls_Flag_SpawnsBlade()
        {
            var bootstrap = Build();
            var loop = bootstrap.Loop;
            int before = bootstrap.Player.Wallet.Current;

            bootstrap.Echo.BeginFight();
            bootstrap.Echo.Damageable.Health.TakeDamage(10000f);

            Assert.AreEqual(before + 4000, bootstrap.Player.Wallet.Current, "+4000 روح");
            Assert.IsTrue(loop.Story.IsSet(StoryFlag.EchoDefeated));
            Assert.IsTrue(bootstrap.Echo.DefeatedForever);
            Assert.IsNotNull(bootstrap.BladePickup, "النصل يولد مكان الجثة");

            Assert.AreEqual(1, bootstrap.BladePickup.TryCollect(
                bootstrap.BladePickup.transform.position));
            Assert.AreEqual("Cantor's Blade", bootstrap.Player.Weapons.Current.weaponName,
                "التقاطه يجهزه فعلاً");
        }

        [Test]
        public void DeathDuringEchoFight_FullReset()
        {
            var bootstrap = Build();
            var loop = bootstrap.Loop;
            var echo = bootstrap.Echo;

            echo.BeginFight();
            loop.cryptGate.Seal(true);
            Assert.IsTrue(bootstrap.CryptGateBarrier.activeSelf, "البوابة مغلقة أثناء النزال");
            echo.Damageable.ApplyDamage(new DamagePacket(800f, 0f, Vector3.zero)); // طور 2
            Assert.IsTrue(echo.Brain.PhaseTwo);

            bootstrap.Player.Damageable.Health.TakeDamage(100000f);
            loop.Respawn();

            Assert.AreEqual(1400f, echo.Damageable.Health.Current, "صحة الصدى كاملة");
            Assert.IsFalse(echo.Brain.PhaseTwo, "والطور الأول من جديد");
            Assert.AreEqual(EchoStateId.Dormant, echo.Brain.CurrentState);
            Assert.IsFalse(bootstrap.CryptGateBarrier.activeSelf,
                "بوابة السرداب معاد فتحها — لا احتجاز");
        }

        [Test]
        public void Sila_FinalStage_AfterEchoDefeated()
        {
            var sila = StoryLibrary.Sila();
            Assert.AreEqual(5, sila.Stages.Count, "مرحلة خامسة بعد نوم الصدى");

            var state = new StoryState();
            var items = new KeyItemInventory();
            state.Set(StoryFlag.AshPlaced);
            state.Set(StoryFlag.EchoDefeated);

            var stage = sila.ActiveStage(state, items);
            Assert.AreSame(sila.Stages[4], stage);
            StringAssert.Contains("truly finished", stage.Lines[0]);
        }
    }
}
