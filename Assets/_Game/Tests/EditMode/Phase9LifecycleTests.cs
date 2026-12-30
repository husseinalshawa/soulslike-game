using NUnit.Framework;
using SoulsGame.Combat;
using SoulsGame.Core;
using SoulsGame.Enemies;
using SoulsGame.Story;
using SoulsGame.World;
using UnityEngine;

namespace SoulsGame.Tests
{
    // المرحلة 9-1 في المشهد المبني: الغابة، الفارس، الأحجار، البرج، والحفظ.
    public class Phase9LifecycleTests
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

        [Test]
        public void World_HasEightStones_EightForestEnemies_AndASixthGrace()
        {
            var b = Begin();
            Assert.AreEqual(8, b.Stones.Length);
            Assert.AreEqual(4, System.Array.FindAll(b.AllEnemies, e => e.ranged).Length);
            Assert.AreEqual("Ash Forest", b.Loop.Graces.NameOf(5));
            Assert.AreEqual(1250f, b.Knight.Damageable.Health.Max);
            Assert.IsFalse(b.Knight.FightActive);
        }

        [Test]
        public void Stone_IsTakenOnce()
        {
            var b = Begin();
            var stone = b.Stones[0];
            Assert.IsTrue(stone.TryCollect(stone.transform.position));
            Assert.IsFalse(stone.TryCollect(stone.transform.position));
            Assert.AreEqual(1, b.Player.Upgrades.Stones);
        }

        [Test]
        public void KnightVictory_PaysOnce_OpensTheGate_AndSurvivesReload()
        {
            var b = Begin();
            b.Knight.BeginFight();
            b.Loop.forestGate.Seal(true);
            Assert.IsTrue(b.Loop.InBossFight, "لا سفر وسط النزال");
            b.Knight.Damageable.ApplyDamage(new DamagePacket(99999f, 0f, Vector3.zero));
            Assert.AreEqual(3000, b.Player.Wallet.Current);
            Assert.AreEqual(2, b.Player.Upgrades.Stones);
            Assert.IsTrue(b.Player.KeyItems.Has(StoryLibrary.TowerKeyHalf));
            Assert.IsFalse(b.ForestGateBarrier.activeSelf);
            Assert.IsFalse(b.Loop.InBossFight);
            b.Stones[3].TryCollect(b.Stones[3].transform.position);
            b.Saves.Flush();

            var again = Begin();
            Assert.IsTrue(again.Knight.DefeatedForever);
            Assert.IsFalse(again.Knight.gameObject.activeSelf);
            Assert.AreEqual(3000, again.Player.Wallet.Current, "لا جائزة ثانية");
            Assert.AreEqual(3, again.Player.Upgrades.Stones);
            Assert.IsTrue(again.Stones[3].Collected);
            Assert.IsFalse(again.Stones[2].Collected);
            Assert.IsTrue(again.Player.KeyItems.Has(StoryLibrary.TowerKeyHalf));
        }

        [Test]
        public void DeathInTheArena_ResetsKnightHorseAndGate()
        {
            var b = Begin();
            b.Knight.BeginFight();
            b.Loop.forestGate.Seal(true);
            b.Knight.Damageable.ApplyDamage(new DamagePacket(700f, 0f, Vector3.zero));
            Assert.IsTrue(b.Knight.HorseFallen);
            b.Player.Damageable.Health.TakeDamage(99999f);
            b.Loop.Respawn();
            Assert.IsFalse(b.Knight.HorseFallen);
            Assert.AreEqual(1250f, b.Knight.Damageable.Health.Current);
            Assert.AreEqual(KnightStateId.Dormant, b.Knight.Brain.CurrentState);
            Assert.IsFalse(b.ForestGateBarrier.activeSelf);
        }

        [Test]
        public void HorseFlank_IsMadeOfTriggerCapsules_ThatHurtTheRider()
        {
            var b = Begin();
            // المتصفح لا يختبر السلاح إلا مع كبسولات المشغلات
            var parts = new System.Collections.Generic.List<CapsuleCollider>();
            var flank = b.Knight.horseHurtbox.transform;
            for (int i = 0; i < flank.childCount; i++)
                parts.Add(flank.GetChild(i).GetComponent<CapsuleCollider>());
            Assert.AreEqual(2, parts.Count);
            foreach (var part in parts)
            {
                Assert.IsTrue(part.isTrigger);
                Assert.AreSame(b.Knight.GetComponent<Damageable>(), part.GetComponent<Hurtbox>().owner);
            }
            Assert.Less(parts[0].transform.localPosition.z * parts[1].transform.localPosition.z, 0f, "صدر وكفل");
        }

        [Test]
        public void Rest_ClearsArrowsInFlight()
        {
            var b = Begin();
            var arrow = new GameObject("Arrow").AddComponent<ArrowAvatar>();
            arrow.Launch(Vector3.zero, Vector3.forward * 9f, 17f, 30f, new DamagePacket(18f, 10f, Vector3.zero), b.Player.Damageable);
            b.Loop.RestAtGrace(0);
            Assert.IsTrue(arrow.Spent);
        }

        [Test]
        public void TowerDoor_AnswersByWhatYouCarry()
        {
            var b = Begin();
            var toast = new GameObject("T").AddComponent<UI.Toast>();
            toast.label = new GameObject("L").AddComponent<UnityEngine.UI.Text>();
            b.Loop.toast = toast;
            b.Player.transform.position = b.Loop.towerDoorPosition.Value;
            b.Loop.HandleInteract();
            StringAssert.Contains("western wood", toast.label.text);
            b.Player.KeyItems.Add(StoryLibrary.TowerKeyHalf);
            b.Loop.HandleInteract();
            StringAssert.Contains("one lock", toast.label.text);
        }

        [Test]
        public void ForestFog_ComesAndGoes_WithTheCurrentTheme()
        {
            var b = Begin();
            b.TickForestFog();
            float open = b.worldTheme.fogDensity;
            b.Player.transform.position = new Vector3(-88f, 0f, 104f);
            b.TickForestFog();
            Assert.AreEqual(AshForest.FogDensity, RenderSettings.fogDensity, 0.0001f);
            b.Player.transform.position = Vector3.zero;
            b.TickForestFog();
            Assert.AreEqual(open, RenderSettings.fogDensity, 0.0001f);

            b.Loop.Story.Set(StoryFlag.AshPlaced);
            b.TickThemeShift(100f);
            b.Player.transform.position = new Vector3(-88f, 0f, 104f);
            b.TickForestFog();
            b.Player.transform.position = Vector3.zero;
            b.TickForestFog();
            Assert.AreEqual(0.0045f, RenderSettings.fogDensity, 0.0001f, "دفء الخاتمة يعود لا الغروب");
        }
    }
}
