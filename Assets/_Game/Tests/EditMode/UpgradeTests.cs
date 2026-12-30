using NUnit.Framework;
using SoulsGame.Core;
using SoulsGame.Combat;
using SoulsGame.Data;
using SoulsGame.Progression;
using UnityEngine;

namespace SoulsGame.Tests
{
    // المرحلة 9-1: أحجار وأرواح تقوّي السلاح نفسه، والدرجة تُحفظ معه.
    public class UpgradeTests
    {
        private class MemoryStore : ISaveStore
        {
            public string Text;
            public string Read() => Text;
            public bool Write(string text) { Text = text; return true; }
        }

        private MemoryStore store;
        private System.Func<ISaveStore> original;

        [SetUp]
        public void UseMemory()
        {
            original = GameBootstrap.CreateStore;
            store = new MemoryStore();
            GameBootstrap.CreateStore = () => store;
        }

        [TearDown]
        public void Restore() => GameBootstrap.CreateStore = original;

        private static GameBootstrap Begin()
        {
            var b = new GameObject("Bootstrap").AddComponent<GameBootstrap>();
            b.Loop.BeginGame();
            return b;
        }

        private static (WeaponUpgrades upgrades, SoulsWallet wallet) Rich(int stones, int souls)
        {
            var upgrades = new WeaponUpgrades();
            upgrades.AddStones(stones);
            var wallet = new SoulsWallet();
            wallet.Add(souls);
            return (upgrades, wallet);
        }

        [Test]
        public void ThreeSteps_CostSixStones_AndRisingSouls_ThenStop()
        {
            var (upgrades, wallet) = Rich(10, 10000);
            for (int i = 0; i < 3; i++)
                Assert.IsTrue(upgrades.TryUpgrade("Longsword", wallet));
            Assert.AreEqual(3, upgrades.LevelOf("Longsword"));
            Assert.AreEqual(4, upgrades.Stones);
            Assert.AreEqual(10000 - 400 - 900 - 1800, wallet.Current);
            Assert.IsFalse(upgrades.TryUpgrade("Longsword", wallet), "السقف +3");
            Assert.AreEqual(4, upgrades.Stones, "والرفض بلا كلفة");
            Assert.AreEqual(0, upgrades.LevelOf("Spear"), "كل سلاح بدرجته");
        }

        [Test]
        public void MissingStonesOrSouls_RefusesWithoutSpending()
        {
            var (noStones, souls) = Rich(0, 5000);
            Assert.IsFalse(noStones.TryUpgrade("Longsword", souls));
            Assert.AreEqual(5000, souls.Current);
            var (stones, poor) = Rich(5, 399);
            Assert.IsFalse(stones.TryUpgrade("Longsword", poor));
            Assert.AreEqual(5, stones.Stones);
        }

        [Test]
        public void Damage_ScalesTheWeapon_NotStrengthNorBuff()
        {
            var b = Begin();
            var p = b.Player;
            p.Wallet.Add(100000);
            p.Progression.TryLevelUp(StatId.Strength, p.Wallet);
            float bonus = p.Progression.BonusDamage;
            float skill = p.CurrentSkillDamage();
            p.Upgrades.AddStones(10);
            p.Upgrades.TryUpgrade("Longsword", p.Wallet);
            p.Upgrades.TryUpgrade("Longsword", p.Wallet);
            Assert.AreEqual(25f * 1.2f + bonus, p.CurrentAttackDamage(AttackType.Light), 0.001f);
            Assert.AreEqual(50f * 1.2f + bonus, p.CurrentAttackDamage(AttackType.Heavy), 0.001f);
            Assert.AreEqual(skill * 1.2f, p.CurrentSkillDamage(), 0.001f);
            p.AcquireWeapon(b.spearData);
            Assert.AreEqual(b.spearData.lightDamage + bonus, p.CurrentAttackDamage(AttackType.Light), 0.001f);
        }

        [Test]
        public void Menu_ReinforcesTheHeldWeapon_AndShowsBeforeAndAfter()
        {
            var b = Begin();
            var menu = b.Loop.levelUpMenu;
            b.Player.Upgrades.AddStones(1);
            b.Player.Wallet.Add(500);
            b.Loop.RestAtGrace(0);
            menu.ShowReinforce(true);
            Assert.IsTrue(menu.reinforcePage.activeSelf);
            Assert.IsFalse(menu.statsPage.activeSelf);
            StringAssert.Contains("Longsword", menu.weaponLabel.text);
            StringAssert.Contains("25", menu.weaponDamageLabel.text);
            StringAssert.Contains("27.5", menu.weaponDamageLabel.text);
            Assert.IsTrue(menu.reinforceButton.interactable);

            menu.Reinforce();
            Assert.AreEqual(1, b.Player.Upgrades.LevelOf("Longsword"));
            StringAssert.Contains("+1", menu.weaponLabel.text);
            Assert.IsFalse(menu.reinforceButton.interactable, "نفدت الأحجار");
            menu.Reinforce();
            Assert.AreEqual(1, b.Player.Upgrades.LevelOf("Longsword"));

            b.Loop.RestAtGrace(0);
            Assert.IsTrue(menu.statsPage.activeSelf, "الفتح التالي يبدأ من الإحصائيات");
            Assert.IsFalse(menu.reinforcePage.activeSelf);
        }

        [Test]
        public void Save_KeepsLevelsAndStones()
        {
            var b = Begin();
            b.Player.Wallet.Add(1000);
            b.Player.Upgrades.AddStones(4);
            b.Player.Upgrades.TryUpgrade("Longsword", b.Player.Wallet);
            b.Saves.Flush();

            var again = Begin();
            Assert.AreEqual(1, again.Player.Upgrades.LevelOf("Longsword"));
            Assert.AreEqual(3, again.Player.Upgrades.Stones);
            Assert.AreEqual(600, again.Player.Wallet.Current);
        }

        [Test]
        public void VersionOneSave_StillContinues_AndIsWrittenAsTwo()
        {
            store.Text = "v=1\nseq=9\nat=1798600000\nrun=old\nrest=1\nsites=0|1\nsouls=777\nstats=12|10|11|10\n" +
                "flags=BossDefeated|AshCarried\nitems=Warden's Ashes\nweapons=Longsword|Spear\n" +
                "armors=Wanderer's Cloth\nweapon=Spear\narmor=Wanderer's Cloth\nspell=Glint Bolt\ncache=1\nshards=0\nend=1\n";
            var b = Begin();
            Assert.AreEqual(777, b.Player.Wallet.Current);
            Assert.AreEqual("Spear", b.Player.Weapons.Current.weaponName);
            Assert.AreEqual(0, b.Player.Upgrades.Stones);
            b.Saves.Flush();
            StringAssert.StartsWith("v=2\nseq=10\n", store.Text);
            Assert.IsTrue(SaveData.TryRead(store.Text, out var data));
            Assert.AreEqual("old", data.Run);
        }

        [Test]
        public void DamagedNumbers_AreClamped()
        {
            string text = new SaveData { Run = "a" }.Write()
                .Replace("stones=0", "stones=-4").Replace("levels=\n", "levels=Longsword:99|Spear:-2|junk|:1\n");
            Assert.IsTrue(SaveData.TryRead(text, out var data));
            var upgrades = new WeaponUpgrades();
            upgrades.Restore(data.Stones, data.Levels);
            Assert.AreEqual(0, upgrades.Stones);
            Assert.AreEqual(3, upgrades.LevelOf("Longsword"));
            Assert.AreEqual(0, upgrades.LevelOf("Spear"));
        }
    }
}
