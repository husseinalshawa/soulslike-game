using NUnit.Framework;
using SoulsGame.Core;
using UnityEngine;

namespace SoulsGame.Tests
{
    // المرحلة 8: السفر بين مواقع الراحة المكتشفة.
    public class TravelTests
    {
        private static GameBootstrap Begin()
        {
            var bootstrap = new GameObject("Bootstrap").AddComponent<GameBootstrap>();
            // الشيم بلا HUD: غطاء التلاشي يُسند هنا
            bootstrap.Loop.fadeOverlay = new GameObject("Fade").AddComponent<UI.FadeOverlay>();
            bootstrap.Loop.BeginGame();
            return bootstrap;
        }

        private static void Discover(GameBootstrap b, int site)
        {
            b.Player.transform.position = b.Loop.Graces.PositionOf(site);
            b.Loop.ProcessDiscovery();
        }

        private static void FinishFade(GameBootstrap b)
        {
            b.Loop.fadeOverlay.Fade.Tick(1f);
            b.Loop.ProcessTravel();
        }

        [Test]
        public void Destinations_AreDiscoveredSites_ExceptTheCurrent()
        {
            var b = Begin();
            CollectionAssert.IsEmpty(b.Loop.TravelDestinations(), "موقع واحد فقط: لا سفر");
            Discover(b, 1);
            Discover(b, 3);
            CollectionAssert.AreEqual(new[] { 1, 3 }, b.Loop.TravelDestinations());
            b.Loop.RestAtGrace(3);
            CollectionAssert.AreEqual(new[] { 0, 1 }, b.Loop.TravelDestinations());
        }

        [Test]
        public void Travel_FadesThenArrives_Refilled_AndMovesTheRespawnPoint()
        {
            var b = Begin();
            Discover(b, 1);
            Discover(b, 3);
            b.Loop.RestAtGrace(1);
            b.Player.Flasks.TryUse();

            Assert.IsTrue(b.Loop.TravelTo(0));
            Assert.IsFalse(b.Loop.levelUpMenu.IsOpen);
            Assert.IsTrue(b.Player.InputLocked, "لا حركة أثناء التعتيم");
            Assert.IsFalse(b.Loop.TravelTo(3), "سفر واحد في الوقت");
            b.Loop.HandleInteract();
            Assert.IsTrue(b.Loop.IsTravelling, "زر التفاعل لا يقطعه");

            FinishFade(b);
            Assert.AreEqual(b.Loop.Graces.PositionOf(0), b.Player.transform.position);
            Assert.AreEqual(0, b.Loop.Graces.LastRestId);
            Assert.IsFalse(b.Player.InputLocked);
            Assert.AreEqual(3, b.Player.Flasks.Charges);
        }

        [Test]
        public void DyingMidTravel_CancelsTheTrip()
        {
            var b = Begin();
            Discover(b, 1);
            Assert.IsTrue(b.Loop.TravelTo(1));
            b.Player.Damageable.Health.TakeDamage(999f);
            Assert.IsFalse(b.Loop.IsTravelling);
        }

        [Test]
        public void Travel_Refused_WhenUnknown_Dead_OrInBossFight()
        {
            var b = Begin();
            Assert.IsFalse(b.Loop.TravelTo(2), "غير مكتشف");
            Discover(b, 1);
            b.Boss.BeginFight();
            Assert.IsFalse(b.Loop.TravelTo(1), "معركة بوس جارية");
            b.Boss.ResetFight();
            b.Player.Damageable.Health.TakeDamage(999f);
            Assert.IsFalse(b.Loop.TravelTo(1), "ميت");
        }

        [Test]
        public void Menu_ListsNames_AndHidesTheButtonWithNowhereToGo()
        {
            var b = Begin();
            var menu = b.Loop.levelUpMenu;
            b.Loop.RestAtGrace(0);
            Assert.IsFalse(menu.travelButton.gameObject.activeSelf);
            menu.Close();

            Discover(b, 2);
            b.Loop.RestAtGrace(2);
            Assert.IsTrue(menu.travelButton.gameObject.activeSelf);
            Assert.IsTrue(menu.statsPage.activeSelf);
            menu.ShowTravel(true);
            Assert.IsFalse(menu.statsPage.activeSelf);
            Assert.AreEqual("Fort Gate", menu.siteLabels[0].text);
            Assert.IsFalse(menu.siteButtons[1].gameObject.activeSelf);
            menu.ChooseSite(1); // صف فارغ
            Assert.IsFalse(b.Loop.IsTravelling);
            menu.ChooseSite(0);
            Assert.IsTrue(b.Loop.IsTravelling);
        }
    }
}
