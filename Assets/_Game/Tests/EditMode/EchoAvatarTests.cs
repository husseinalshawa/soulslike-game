using NUnit.Framework;
using SoulsGame.Combat;
using SoulsGame.Data;
using SoulsGame.Enemies;
using SoulsGame.Player;
using UnityEngine;

namespace SoulsGame.Tests
{
    public class EchoAvatarTests
    {
        private static EchoAvatar BuildEcho(out GameObject playerGo)
        {
            playerGo = new GameObject("FakePlayer");
            playerGo.SetActive(false); // اربط ثم فعّل — Awake يحتاج stats
            var playerDamageable = playerGo.AddComponent<Damageable>();
            playerDamageable.stats = ScriptableObject.CreateInstance<CharacterStats>();
            playerGo.SetActive(true);

            var stats = ScriptableObject.CreateInstance<CharacterStats>();
            stats.maxHealth = 1400f;
            stats.maxPoise = 90f;
            stats.runSpeed = 6f;
            stats.soulsReward = 4000;

            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "Echo";
            go.SetActive(false);
            var damageable = go.AddComponent<Damageable>();
            damageable.stats = stats;
            var echo = go.AddComponent<EchoAvatar>();
            echo.stats = stats;
            echo.player = playerGo.transform;
            echo.playerDamageable = playerDamageable;
            go.SetActive(true);
            return echo;
        }

        [Test]
        public void EchoAvatar_WiresBrain_DefeatFiresOnce()
        {
            var echo = BuildEcho(out _);
            Assert.AreEqual(1400f, echo.Damageable.Health.Max);
            Assert.AreEqual(EchoStateId.Dormant, echo.Brain.CurrentState);
            Assert.IsFalse(echo.FightActive);

            echo.BeginFight();
            Assert.AreEqual(EchoStateId.Approach, echo.Brain.CurrentState);
            Assert.IsTrue(echo.FightActive);

            int defeated = 0;
            echo.Defeated += () => defeated++;
            echo.Damageable.Health.TakeDamage(5000f);
            Assert.AreEqual(1, defeated);
            Assert.IsTrue(echo.DefeatedForever);
            Assert.AreEqual(EchoStateId.Dead, echo.Brain.CurrentState);
        }

        [Test]
        public void Echo_PhaseTwo_FromRealDamage()
        {
            var echo = BuildEcho(out _);
            echo.BeginFight();

            echo.Damageable.ApplyDamage(new DamagePacket(400f, 0f, Vector3.zero));
            Assert.IsFalse(echo.Brain.PhaseTwo, "فوق النصف بعد");

            echo.Damageable.ApplyDamage(new DamagePacket(350f, 0f, Vector3.zero)); // 650 ≤ 700
            Assert.IsTrue(echo.Brain.PhaseTwo, "الضرر الحقيقي يشعل الطور الثاني");
        }

        [Test]
        public void Echo_ResetFight_RestoresEverything()
        {
            var echo = BuildEcho(out _);
            echo.BeginFight();
            echo.Damageable.ApplyDamage(new DamagePacket(800f, 0f, Vector3.zero));
            Assert.IsTrue(echo.Brain.PhaseTwo);

            echo.ResetFight();
            Assert.AreEqual(1400f, echo.Damageable.Health.Current, "الصحة كاملة");
            Assert.IsFalse(echo.Brain.PhaseTwo, "والطور الأول");
            Assert.AreEqual(EchoStateId.Dormant, echo.Brain.CurrentState);
        }

        [Test]
        public void Projectile_IgnoresDormantEcho()
        {
            var echo = BuildEcho(out _);
            LockOnSystem.Register(echo);
            try
            {
                foreach (var (target, _, _) in ProjectileAvatar.CollectCandidates())
                    Assert.AreNotSame(echo.Damageable, target, "الصدى الخامل خارج أهداف القذائف");

                echo.BeginFight();
                bool found = false;
                foreach (var (target, _, _) in ProjectileAvatar.CollectCandidates())
                    if (ReferenceEquals(echo.Damageable, target))
                        found = true;
                Assert.IsTrue(found, "بعد بدء معركته يصبح هدفاً");
            }
            finally
            {
                LockOnSystem.Unregister(echo);
            }
        }
    }
}
