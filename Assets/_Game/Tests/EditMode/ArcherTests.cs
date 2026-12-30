using NUnit.Framework;
using SoulsGame.Combat;
using SoulsGame.Data;
using SoulsGame.Enemies;
using UnityEngine;

namespace SoulsGame.Tests
{
    // المرحلة 9-1: رامي الرماد — سهم واحد معلن، والعوائق تحمي منه.
    public class ArcherTests
    {
        [TearDown]
        public void Clear() => ArrowAvatar.Obstacle = null;

        private static Damageable Target(Vector3 at)
        {
            var go = new GameObject("Target");
            go.SetActive(false);
            go.transform.position = at;
            var d = go.AddComponent<Damageable>();
            d.stats = ScriptableObject.CreateInstance<CharacterStats>();
            go.SetActive(true);
            return d;
        }

        private static ArrowAvatar Shoot(Damageable target)
        {
            var arrow = new GameObject("Arrow").AddComponent<ArrowAvatar>();
            arrow.Launch(Vector3.zero, target.transform.position, 17f, 30f, new DamagePacket(18f, 10f, Vector3.zero), target);
            return arrow;
        }

        [Test]
        public void Arrow_HitsOnce_ThenIsGone()
        {
            ArrowAvatar.Obstacle = (o, d, max) => max;
            var target = Target(new Vector3(0f, 0f, 12f));
            var arrow = Shoot(target);
            int frames = 0;
            while (!arrow.Spent && frames++ < 200) arrow.Tick(1f / 60f);
            Assert.AreEqual(82f, target.Health.Current, 0.01f);
            for (int i = 0; i < 30; i++) arrow.Tick(1f / 60f);
            Assert.AreEqual(82f, target.Health.Current, 0.01f);
        }

        [Test]
        public void Arrow_IsStoppedByATree()
        {
            ArrowAvatar.Obstacle = (o, d, max) => Mathf.Min(max, Mathf.Max(0f, 5f - o.z)); // جذع عند z=5
            var target = Target(new Vector3(0f, 0f, 12f));
            var arrow = Shoot(target);
            for (int i = 0; i < 200 && !arrow.Spent; i++) arrow.Tick(1f / 60f);
            Assert.IsTrue(arrow.Spent);
            Assert.AreEqual(100f, target.Health.Current);
        }

        [Test]
        public void Arrow_OnASlowFrame_StillStopsAtTheTrunkInFrontOfThePlayer()
        {
            for (float gap = 0.7f; gap < 1.4f; gap += 0.05f)
            {
                ArrowAvatar.Obstacle = (o, d, max) => Mathf.Min(max, Mathf.Max(0f, 5f - o.z));
                var target = Target(new Vector3(0f, 0f, 5f + gap)); // ملتصق بالجذع من خلفه
                var arrow = Shoot(target);
                for (int i = 0; i < 60 && !arrow.Spent; i++) arrow.Tick(0.05f);
                Assert.IsTrue(arrow.Spent);
                Assert.AreEqual(100f, target.Health.Current, $"gap {gap}");
            }
        }

        [Test]
        public void Archer_AtArmsLength_IsNotBlindedByTheTrunkBesideHim()
        {
            ArrowAvatar.Obstacle = (o, d, max) => 0.4f;
            Assert.AreEqual(1f, EnemyAvatar.SeenDistance(1f, true, Vector3.zero, new Vector3(0f, 0f, 1f)));
        }

        [Test]
        public void Arrow_PassesADodgingPlayer_AndADeadOneIsLeftAlone()
        {
            ArrowAvatar.Obstacle = (o, d, max) => max;
            var target = Target(new Vector3(0f, 0f, 6f));
            target.IsInvulnerable = true;
            var arrow = Shoot(target);
            for (int i = 0; i < 200 && !arrow.Spent; i++) arrow.Tick(1f / 60f);
            Assert.AreEqual(100f, target.Health.Current);

            target.IsInvulnerable = false;
            target.Health.TakeDamage(1000f);
            var late = Shoot(target);
            Assert.DoesNotThrow(() => { for (int i = 0; i < 200 && !late.Spent; i++) late.Tick(1f / 60f); });
        }

        [Test]
        public void Archer_CannotSeeThroughTheTrees()
        {
            ArrowAvatar.Obstacle = (o, d, max) => 3f;
            Assert.Greater(EnemyAvatar.SeenDistance(12f, true, Vector3.zero, new Vector3(0f, 0f, 12f)), 1000f);
            ArrowAvatar.Obstacle = (o, d, max) => max;
            Assert.AreEqual(12f, EnemyAvatar.SeenDistance(12f, true, Vector3.zero, new Vector3(0f, 0f, 12f)));
            ArrowAvatar.Obstacle = (o, d, max) => 3f;
            Assert.AreEqual(12f, EnemyAvatar.SeenDistance(12f, false, Vector3.zero, new Vector3(0f, 0f, 12f)), "المقاتل القريب كما كان");
        }
    }
}
