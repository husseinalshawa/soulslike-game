using NUnit.Framework;
using SoulsGame.Combat;
using SoulsGame.Core;
using SoulsGame.Data;
using SoulsGame.Enemies;
using UnityEngine;

namespace SoulsGame.Tests
{
    // جسد الفارس: الانقضاض، السقوط عن الحصان، والعودة كاملاً بعد الموت.
    public class KnightAvatarTests
    {
        private const float Dt = 1f / 60f;

        private static (KnightAvatar knight, Damageable player) Arena(Vector3 playerAt)
        {
            Damageable Body(string name, Vector3 at, float health)
            {
                var go = new GameObject(name);
                go.SetActive(false);
                go.transform.position = at;
                var d = go.AddComponent<Damageable>();
                d.stats = ScriptableObject.CreateInstance<CharacterStats>();
                d.stats.maxHealth = health;
                return d;
            }
            var player = Body("Player", playerAt, 100f);
            player.gameObject.SetActive(true);
            var body = Body("Knight", Vector3.zero, GameBootstrap.KnightHealth);
            var knight = body.gameObject.AddComponent<KnightAvatar>();
            knight.stats = body.stats;
            knight.player = player.transform;
            knight.playerDamageable = player;
            knight.saddle = new GameObject("Saddle").transform;
            knight.rider = new GameObject("Rider").transform;
            knight.horse = new GameObject("Horse").transform;
            knight.arenaRadius = 20f;
            body.gameObject.SetActive(true);
            knight.BeginFight();
            return (knight, player);
        }

        private static void Run(KnightAvatar knight, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) knight.Tick(Dt);
        }

        [Test]
        public void Charge_HitsAStandingPlayerOnce()
        {
            var (knight, player) = Arena(new Vector3(0f, 0f, 12f));
            int landed = 0;
            knight.HeavyLanded += () => landed++;
            Run(knight, 2.4f);
            Assert.AreEqual(60f, player.Health.Current, 0.01f);
            Assert.AreEqual(1, landed);
            Assert.AreEqual(KnightStateId.Recovery, knight.Brain.CurrentState);
        }

        [Test]
        public void Charge_MissesWhoSidesteps_OrDodges()
        {
            var (knight, player) = Arena(new Vector3(0f, 0f, 12f));
            Run(knight, 1f);
            player.transform.position = new Vector3(3f, 0f, 12f);
            Run(knight, 1.4f);
            Assert.AreEqual(100f, player.Health.Current);

            var (second, dodger) = Arena(new Vector3(0f, 0f, 12f));
            dodger.IsInvulnerable = true;
            Run(second, 2.4f);
            dodger.IsInvulnerable = false;
            Run(second, 0.3f);
            Assert.AreEqual(100f, dodger.Health.Current, "محاولة واحدة لكل انقضاض");
        }

        [Test]
        public void HeNeverLeavesTheArena()
        {
            var (knight, player) = Arena(new Vector3(17f, 0f, 0f));
            for (int i = 0; i < 60 * 40; i++)
            {
                knight.Tick(Dt);
                player.ResetToFull();
                Assert.LessOrEqual(knight.transform.position.magnitude, 20f);
            }
        }

        [Test]
        public void HalfHealth_DropsTheHorse_AndResetBringsItBack()
        {
            var (knight, _) = Arena(new Vector3(0f, 0f, 12f));
            int fell = 0;
            knight.HorseFell += () => fell++;
            Assert.AreEqual(KnightAvatar.SeatHeight, knight.rider.localPosition.y);
            knight.Damageable.ApplyDamage(new DamagePacket(GameBootstrap.KnightHealth * 0.5f, 0f, Vector3.zero));
            Assert.AreEqual(1, fell);
            Assert.IsTrue(knight.HorseFallen);
            Assert.AreEqual(KnightAvatar.FootHeight, knight.rider.localPosition.y);
            Assert.IsNull(knight.horse.parent);

            knight.ResetFight();
            Assert.IsFalse(knight.HorseFallen);
            Assert.AreEqual(knight.saddle, knight.horse.parent);
            Assert.AreEqual(GameBootstrap.KnightHealth, knight.Damageable.Health.Current);
            Assert.AreEqual(KnightAvatar.SeatHeight, knight.rider.localPosition.y);
        }

        [Test]
        public void OneBlowKillWhileMounted_IsACleanVictory()
        {
            var (knight, _) = Arena(new Vector3(0f, 0f, 12f));
            int fell = 0, defeated = 0;
            knight.HorseFell += () => fell++;
            knight.Defeated += () => defeated++;
            knight.Damageable.ApplyDamage(new DamagePacket(99999f, 0f, Vector3.zero));
            Run(knight, 3f);
            Assert.AreEqual(1, fell);
            Assert.AreEqual(1, defeated);
            Assert.AreEqual(KnightStateId.Dead, knight.Brain.CurrentState);
            Assert.IsFalse(knight.FightActive);
        }
    }
}
