using System.Collections;
using System.Linq;
using NUnit.Framework;
using SoulsGame.Core;
using SoulsGame.Data;
using SoulsGame.UI;
using SoulsGame.Visuals;
using UnityEngine;
using UnityEngine.TestTools;

namespace SoulsGame.Tests
{
    // الواجهة كما يعيشها اللاعب: إطارات حقيقية لا استدعاءات يدوية
    public class InterfaceTests
    {
        private GameBootstrap game;

        [SetUp] public void Clean() => SceneCleanupAttribute.Wipe();
        [TearDown] public void After() => Time.timeScale = 1f;

        private IEnumerator Begin()
        {
            game = new GameObject("Bootstrap").AddComponent<GameBootstrap>();
            yield return null;
            game.Loop.BeginGame();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Death_ShowsScreen_ThenRespawns()
        {
            yield return Begin();
            game.Player.Damageable.Health.TakeDamage(100000f);
            bool shown = false;
            for (float t = 0f; t < 6f && game.Player.Damageable.Health.IsDead; t += Time.unscaledDeltaTime)
            {
                shown |= game.Loop.deathScreen.panel.activeSelf;
                yield return null;
            }
            Assert.IsTrue(shown, "شاشة الموت ظهرت");
            Assert.IsFalse(game.Player.Damageable.Health.IsDead, "عاد اللاعب للحياة");
        }

        [UnityTest]
        public IEnumerator Pause_FreezesWorld_AndRestoresIt()
        {
            yield return Begin();
            var menu = game.Loop.pauseMenu;
            menu.Open();
            yield return null;
            Assert.IsTrue(menu.IsOpen);
            Assert.AreEqual(0f, Time.timeScale, "العالم متجمد");
            Assert.IsTrue(game.Player.InputLocked);
            game.Loop.HandleInteract();
            Assert.IsFalse(game.Loop.levelUpMenu.IsOpen, "لا تفاعل أثناء الإيقاف");
            menu.Close();
            yield return null;
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(game.Player.InputLocked);
        }

        [UnityTest]
        public IEnumerator Pause_DoesNotOpen_OverTitleOrLevelUp()
        {
            game = new GameObject("Bootstrap").AddComponent<GameBootstrap>();
            yield return null;
            game.Loop.pauseMenu.Open();
            Assert.IsFalse(game.Loop.pauseMenu.IsOpen, "فوق العنوان");
            game.Loop.BeginGame();
            game.Loop.levelUpMenu.Open();
            game.Loop.pauseMenu.Open();
            Assert.IsFalse(game.Loop.pauseMenu.IsOpen, "فوق رفع المستوى");
            game.Loop.levelUpMenu.Close();
        }

        [UnityTest]
        public IEnumerator Hud_HiddenOnTitle_ShownInPlay_WithGracePrompt()
        {
            game = new GameObject("Bootstrap").AddComponent<GameBootstrap>();
            yield return null;
            yield return null;
            var hud = Object.FindAnyObjectByType<HudRoot>();
            Assert.AreEqual(0f, hud.vitals.alpha, "مخفية تحت العنوان");
            game.Loop.BeginGame();
            // بالإطارات لا بالزمن: إطار بناء العالم وحده يتجاوز الثانية
            for (int i = 0; i < 600 && hud.vitals.alpha < 1f; i++) yield return null;
            Assert.AreEqual(1f, hud.vitals.alpha, 0.01f);
            Assert.AreEqual("Rest at grace", game.Loop.PromptText(), "البداية عند موقع راحة");
        }

        [Test]
        public void EveryWeapon_HasIcon()
        {
            var names = typeof(GearLibrary).GetMethods()
                .Where(m => m.IsStatic && m.ReturnType == typeof(WeaponData) && m.GetParameters().Length == 0)
                .Select(m => ((WeaponData)m.Invoke(null, null)).weaponName).ToArray();
            Assert.GreaterOrEqual(names.Length, 18);
            foreach (var n in names) Assert.IsNotNull(UiArt.Icon(n), n + ": شغّل Tools/SoulsGame/6");
        }

        [Test]
        public void EveryRegion_HasName()
        {
            var names = Enumerable.Range(-1, SkyMoods.Regions.Length + 1).Select(TitleStage.RegionName).ToArray();
            CollectionAssert.AllItemsAreUnique(names, "اسم لكل منطقة");
        }

        [Test]
        public void Trail_WaitsThenFollowsLoss_AndSnapsUpOnHeal()
        {
            float wait = 0f;
            Assert.AreEqual(1f, ResourceBar.Follow(1f, 0.5f, 1f, ref wait, 0.1f), "ينتظر بعد الضربة");
            wait = 0f;
            Assert.Less(ResourceBar.Follow(1f, 0.5f, 0.5f, ref wait, 0.1f), 1f, "ثم يلحق");
            Assert.AreEqual(0.8f, ResourceBar.Follow(0.5f, 0.8f, 0.5f, ref wait, 0.1f), "الشفاء فوري");
        }

        [Test]
        public void Wound_OnlyWarnsWhenHealthIsLow()
        {
            Assert.AreEqual(0f, HudRoot.WoundAlpha(0.8f, 0f, 1f));
            Assert.Greater(HudRoot.WoundAlpha(0.1f, 0f, 1f), 0.2f);
        }
    }
}
