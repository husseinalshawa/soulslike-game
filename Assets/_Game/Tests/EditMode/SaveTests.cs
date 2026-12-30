using System.IO;
using System.Reflection;
using NUnit.Framework;
using SoulsGame.Core;
using SoulsGame.Enemies;
using SoulsGame.Progression;
using SoulsGame.Story;
using UnityEngine;

namespace SoulsGame.Tests
{
    // المرحلة 8: الرحلة تُحفظ كاملة وتعود كما كانت، ولا يضيع حفظ بلا قصد.
    public class SaveTests
    {
        private class MemoryStore : ISaveStore
        {
            public string Text;
            public int Writes;
            public bool Broken;
            public string Read() => Text;
            public bool Write(string text)
            {
                if (Broken) return false;
                Text = text;
                Writes++;
                return true;
            }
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

        private static GameBootstrap Build() => new GameObject("Bootstrap").AddComponent<GameBootstrap>();

        private static GameBootstrap Begin(bool fresh = false)
        {
            var b = Build();
            b.Loop.BeginGame(fresh);
            return b;
        }

        [Test]
        public void Text_RoundTrips_EveryField()
        {
            var data = new SaveData
            {
                Run = "abc", Seq = 7, SavedAt = 1798600000, LastRest = 3, Souls = 1234,
                Vigor = 12, Endurance = 11, Strength = 15, Mind = 10, Weapon = "Cantor's Blade",
                Armor = "Warden's Plate", Spell = "Glint", CacheTaken = true,
                StainSouls = 55, Stain = new Vector3(-12.345f, 0.1f, 99.9f)
            };
            data.Sites.AddRange(new[] { 0, 1, 3 });
            data.Shards.Add(1);
            data.Flags.Add("BellFound");
            data.KeyItems.Add("Rusted Bell");
            data.Weapons.AddRange(new[] { "Longsword", "Cantor's Blade" });
            data.Armors.Add("Wanderer's Cloth");

            Assert.IsTrue(SaveData.TryRead(data.Write(), out var back));
            Assert.AreEqual(data.Write(), back.Write());
        }

        [Test]
        public void Text_Unreadable_WhenCorrupt_Truncated_OrNewer()
        {
            string good = new SaveData { Run = "a" }.Write();
            Assert.IsTrue(SaveData.TryRead(good, out _));
            Assert.IsFalse(SaveData.TryRead(null, out _));
            Assert.IsFalse(SaveData.TryRead("lorem ipsum", out _));
            Assert.IsFalse(SaveData.TryRead(good.Substring(0, good.Length / 2), out _), "مبتور");
            Assert.IsFalse(SaveData.TryRead(good.Replace("v=2", "v=3"), out _), "من إصدار أحدث");
            Assert.IsTrue(SaveData.TryRead(good + "later=1\n", out _), "مفتاح مجهول لا يفسد القراءة");
        }

        [Test]
        public void NothingWritten_BeforeThePlayerChooses()
        {
            var b = Build();
            b.Saves.Tick(10f);
            b.Saves.Flush();
            Assert.AreEqual(0, store.Writes);
        }

        [Test]
        public void Journey_SurvivesReload()
        {
            var b = Begin();
            b.Player.Wallet.Add(5000);
            b.Player.Progression.TryLevelUp(StatId.Vigor, b.Player.Wallet);
            b.Player.Progression.TryLevelUp(StatId.Strength, b.Player.Wallet);
            b.Player.ApplyProgression();
            b.Pickups[0].TryCollect(b.Pickups[0].transform.position);
            b.Pickups[1].TryCollect(b.Pickups[1].transform.position);
            b.Shards[1].TryCollect(b.Shards[1].transform.position);
            b.BellPickup.TryCollect(b.BellPickup.transform.position);
            b.Player.Wallet.Add(b.Cache.TryCollect(b.Cache.transform.position));
            b.Player.transform.position = b.Loop.Graces.PositionOf(1);
            b.Loop.ProcessDiscovery();
            b.Loop.RestAtGrace(1);
            b.Saves.Flush();
            var before = b.Saves.Capture();

            var again = Begin();
            Assert.AreEqual(before.Body(), again.Saves.Capture().Body(), "الرحلة نفسها حرفياً");
            Assert.AreEqual(again.Loop.Graces.PositionOf(1), again.Player.transform.position);
            Assert.AreEqual(112f, again.Player.Damageable.Health.Max);
            Assert.AreEqual(112f, again.Player.Damageable.Health.Current);
            Assert.AreEqual(4, again.Player.Flasks.Charges);
            Assert.AreEqual(0, again.Pickups[0].TryCollect(again.Pickups[0].transform.position));
            Assert.AreEqual(0, again.BellPickup.TryCollect(again.BellPickup.transform.position));
            Assert.AreEqual(0, again.Cache.TryCollect(again.Cache.transform.position));
            Assert.AreEqual(1, again.Pickups[2].TryCollect(again.Pickups[2].transform.position), "وما لم يُؤخذ باقٍ");
        }

        [Test]
        public void Death_IsSavedAtOnce_AndTheStainWaits()
        {
            var b = Begin();
            b.Player.Wallet.Add(700);
            b.Player.transform.position = new Vector3(10f, 2f, -50f);
            b.Saves.Flush();
            b.Player.Damageable.Health.TakeDamage(999f); // ثم تُغلق الصفحة فوراً

            var again = Begin();
            Assert.AreEqual(0, again.Player.Wallet.Current);
            Assert.IsTrue(again.Loop.Ledger.HasStain);
            Assert.AreEqual(new Vector3(10f, 2f, -50f), again.Loop.Ledger.Position);
            Assert.AreEqual(700, again.Loop.Ledger.TryRecover(new Vector3(10f, 2f, -50f), 1.5f));
            Assert.IsFalse(again.Player.Damageable.Health.IsDead);
        }

        [Test]
        public void DefeatedBosses_StayGone_PayNothing_AndTheBladeWaits()
        {
            var b = Begin();
            b.Boss.Damageable.Health.TakeDamage(99999f);
            b.Loop.Story.Set(StoryFlag.AshPlaced);
            b.Echo.Damageable.Health.TakeDamage(99999f);
            int souls = b.Player.Wallet.Current;
            b.Saves.Flush();

            var again = Begin();
            Assert.AreEqual(souls, again.Player.Wallet.Current, "لا جائزة ثانية");
            Assert.IsTrue(again.Boss.DefeatedForever);
            Assert.IsFalse(again.Boss.gameObject.activeSelf);
            Assert.IsFalse(again.Echo.gameObject.activeSelf);
            Assert.IsFalse(again.CryptSeal.activeSelf, "الختم مفتوح");
            Assert.IsNull(again.ActiveThemeShift, "اللون الدافئ مكتمل من البداية");
            Assert.IsNotNull(again.BladePickup, "النصل لم يُلتقط بعد");
            Assert.AreEqual(1, again.BladePickup.TryCollect(again.BladePickup.transform.position));
            again.Saves.Flush();

            var third = Begin();
            Assert.IsNull(third.BladePickup, "ولا يولد ثانية بعد أخذه");
            Assert.AreEqual("Cantor's Blade", third.Player.Weapons.Current.weaponName);
        }

        [Test]
        public void RestoredFogGate_DoesNotSealThePlayerIn()
        {
            var b = Begin();
            b.Boss.Damageable.Health.TakeDamage(99999f);
            b.Saves.Flush();
            var again = Begin();
            again.Loop.RestAtGrace(0);
            var body = again.Player.gameObject.GetComponent<CharacterController>();
            typeof(FogGate).GetMethod("OnTriggerEnter", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(again.Loop.fogGate, new object[] { body }); // عبور فعلي
            Assert.IsFalse(again.Loop.fogGate.barrier.activeSelf);
            Assert.AreEqual(BossStateId.Dormant, again.Boss.Brain.CurrentState);
            Assert.IsFalse(again.Boss.FightActive);
        }

        [Test]
        public void FailedRead_NeverStartsOverTheSave()
        {
            var b = Begin();
            b.Player.Wallet.Add(5000);
            b.Saves.Flush();
            string saved = store.Text;

            var again = Build();
            store.Text = "locked"; // الملف مقفل لحظة الضغط
            again.Loop.BeginGame();
            Assert.IsFalse(again.Saves.Active);
            store.Text = saved;
            again.Loop.BeginGame(); // ضغطة ثانية بعد زوال القفل
            Assert.AreEqual(5000, again.Player.Wallet.Current);
        }

        [Test]
        public void FileStore_LockedFile_IsUnreadable_NotMissing()
        {
            string folder = Path.Combine(Path.GetTempPath(), "save-" + System.Guid.NewGuid());
            Directory.CreateDirectory(folder);
            try
            {
                var files = new FileSaveStore(folder);
                files.Write(new SaveData { Run = "a", Seq = 1 }.Write());
                files.Write(new SaveData { Run = "a", Seq = 2 }.Write());
                using (new FileStream(Path.Combine(folder, "journey.save"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    string text = files.Read();
                    Assert.IsNotNull(text);
                    Assert.IsFalse(SaveData.TryRead(text, out _), "ولا يعود للنسخة الأقدم بصمت");
                }
                Assert.IsTrue(SaveData.TryRead(files.Read(), out var back) && back.Seq == 2);
            }
            finally { Directory.Delete(folder, true); }
        }

        [Test]
        public void EditedTimestamp_StaysAValidDate()
        {
            string text = new SaveData { Run = "a", SavedAt = long.MaxValue }.Write();
            Assert.IsTrue(SaveData.TryRead(text, out var back));
            Assert.LessOrEqual(back.SavedAt, 253402300799L);
        }

        [Test]
        public void WritesOnlyWhenSomethingChanged_AndRetriesAFailedWrite()
        {
            var b = Begin();
            b.Saves.Tick(0f);
            int first = store.Writes;
            b.Saves.Tick(3f);
            Assert.AreEqual(first, store.Writes, "لا كتابة بلا تغيير");

            store.Broken = true;
            b.Player.Wallet.Add(10);
            b.Saves.Tick(3f);
            store.Broken = false;
            b.Saves.Tick(3f);
            Assert.AreEqual(first + 1, store.Writes);
            SaveData.TryRead(store.Text, out var data);
            Assert.AreEqual(10, data.Souls);
            Assert.AreEqual(first + 1, data.Seq);
        }

        [Test]
        public void NewJourney_NeedsTwoPresses_OverAnExistingOne()
        {
            var b = Begin();
            b.Player.Wallet.Add(300);
            b.Saves.Flush();
            SaveData.TryRead(store.Text, out var old);

            var again = Build();
            again.Loop.titleScreen.PressNew();
            Assert.IsTrue(again.Loop.titleScreen.IsOpen, "الضغطة الأولى تحذّر فقط");
            again.Loop.titleScreen.PressNew();
            Assert.IsFalse(again.Loop.titleScreen.IsOpen);
            Assert.AreEqual(0, again.Player.Wallet.Current);
            again.Saves.Flush();
            SaveData.TryRead(store.Text, out var data);
            Assert.AreNotEqual(old.Run, data.Run);
        }

        [Test]
        public void UnreadableSave_IsNotErased_ByPressingE()
        {
            store.Text = "v=99\nrun=x\nend=1\n";
            var b = Build();
            b.Loop.HandleInteract();
            Assert.IsTrue(b.Loop.titleScreen.IsOpen);
            b.Saves.Tick(5f);
            Assert.AreEqual("v=99\nrun=x\nend=1\n", store.Text);
            b.Loop.titleScreen.PressNew();
            Assert.IsTrue(b.Loop.titleScreen.IsOpen, "يحذّر أولاً هنا أيضاً");
        }

        [Test]
        public void HandEditedStats_NeverFallBelowBase()
        {
            store.Text = new SaveData { Run = "a", Vigor = -50, Souls = 3 }.Write();
            var b = Begin();
            Assert.AreEqual(1, b.Player.Progression.Level);
            Assert.AreEqual(100f, b.Player.Damageable.Health.Max);
        }

        [Test]
        public void FileStore_KeepsThePreviousCopy_WhenTheFileIsDamaged()
        {
            string folder = Path.Combine(Path.GetTempPath(), "souls-save-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var files = new FileSaveStore(folder);
                Assert.IsNull(files.Read());
                string one = new SaveData { Run = "a", Seq = 1 }.Write(), two = new SaveData { Run = "a", Seq = 2 }.Write();
                Assert.IsTrue(files.Write(one));
                Assert.IsTrue(files.Write(two));
                Assert.AreEqual(two, files.Read());
                File.WriteAllText(Path.Combine(folder, "journey.save"), two.Substring(0, 20));
                Assert.AreEqual(one, files.Read());
                Assert.IsFalse(new FileSaveStore(Path.Combine(folder, "missing")).Write(one), "مجلد غائب: لا انهيار");
            }
            finally { Directory.Delete(folder, true); }
        }
    }
}
