using NUnit.Framework;
using SoulsGame.Audio;
using SoulsGame.Combat;
using SoulsGame.Data;
using SoulsGame.Player;
using UnityEngine;

namespace SoulsGame.Tests
{
    public class AudioLogicTests
    {
        private int[] saved;

        // المستويات محفوظة على جهاز المطوّر — نعيدها كما كانت
        [SetUp]
        public void Remember() => saved = new[]
        {
            AudioLevels.Get(AudioChannel.Master), AudioLevels.Get(AudioChannel.Music), AudioLevels.Get(AudioChannel.Effects)
        };

        [TearDown]
        public void Restore()
        {
            for (int i = 0; i < saved.Length; i++) AudioLevels.Set((AudioChannel)i, saved[i]);
        }

        [Test]
        public void Levels_ClampAndNotify()
        {
            int changes = 0;
            void Count() => changes++;
            AudioLevels.Set(AudioChannel.Music, 9);
            AudioLevels.Changed += Count;
            AudioLevels.Step(AudioChannel.Music, 1);
            AudioLevels.Step(AudioChannel.Music, 1); // عند السقف: لا تغيير ولا إشعار
            AudioLevels.Changed -= Count;
            Assert.AreEqual(AudioLevels.Steps, AudioLevels.Get(AudioChannel.Music));
            Assert.AreEqual(1, changes);
            Assert.AreEqual(1f, AudioLevels.Gain(AudioChannel.Music), 1e-4f);
            AudioLevels.Set(AudioChannel.Music, -3);
            Assert.AreEqual(0f, AudioLevels.Gain(AudioChannel.Music));
        }

        [Test]
        public void Channels_AreIndependent()
        {
            AudioLevels.Set(AudioChannel.Effects, 4);
            AudioLevels.Set(AudioChannel.Music, 0);
            Assert.AreEqual(4, AudioLevels.Get(AudioChannel.Effects));
        }

        [Test]
        public void Calls_WithoutPlayer_AreSilentAndSafe()
        {
            Assert.IsNull(Sfx.Instance);
            Assert.DoesNotThrow(() => { Sfx.At("hit.flesh", Vector3.zero); Sfx.Flat("ui.click"); Sfx.Later("body.fall", Vector3.zero, 1f); });
        }

        [Test]
        public void Falloff_OnlyEverGetsQuieter()
        {
            float last = 2f;
            for (int i = 0; i <= 50; i++)
            {
                float v = Sfx.Falloff.Evaluate(i / 50f);
                Assert.LessOrEqual(v, last + 1e-3f, $"عند {i / 50f:0.00}");
                Assert.GreaterOrEqual(v, -1e-3f);
                last = v;
            }
            Assert.AreEqual(0f, last, 1e-3f);
        }

        [Test]
        public void Brain_RaisesBlocked_OnlyWhenGuardHolds()
        {
            var stats = ScriptableObject.CreateInstance<CharacterStats>();
            var stamina = new StaminaPool(50f, 0f, 0f, 0f);
            var brain = new PlayerBrain(stamina, ScriptableObject.CreateInstance<WeaponData>(), stats);
            int blocked = 0, broken = 0;
            brain.Blocked += () => blocked++;
            brain.GuardBroken += () => broken++;
            brain.SetBlockHeld(true);
            brain.NotifyBlockedHit(new DamagePacket(30f, 5f, Vector3.zero));
            Assert.AreEqual((1, 0), (blocked, broken));
            brain.NotifyBlockedHit(new DamagePacket(30f, 5f, Vector3.zero));
            Assert.AreEqual((1, 1), (blocked, broken));
        }
    }
}
