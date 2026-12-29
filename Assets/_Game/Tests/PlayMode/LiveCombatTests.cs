using System.Collections;
using System.Linq;
using NUnit.Framework;
using SoulsGame.Combat;
using SoulsGame.Core;
using SoulsGame.Data;
using SoulsGame.Enemies;
using SoulsGame.Tests.Sim;
using UnityEngine;
using UnityEngine.TestTools;

namespace SoulsGame.Tests
{
    public class LiveCombatTests
    {
        private GameBootstrap game;

        [SetUp]
        public void Clean() => SceneCleanupAttribute.Wipe();

        [TearDown]
        public void After()
        {
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
        }

        private IEnumerator Begin()
        {
            game = new GameObject("Bootstrap").AddComponent<GameBootstrap>();
            yield return null;
            game.Loop.BeginGame();
            yield return null;
        }

        // نزال كامل بيد تحكم افتراضية: الأزرار والحركة والضربات والتفادي في الاتجاهين
        [UnityTest, Timeout(170000)]
        public IEnumerator Boss_CanBeBeaten_WithAGamepad()
        {
            yield return Begin();
            Time.captureFramerate = 60;
            var duel = LiveDuel.Create(game);
            duel.LevelTo(17);
            var boss = game.WorldBosses.First(b => b.profile.Id == BossLibrary.Eyeless);
            yield return duel.Fight(boss, LiveDuel.Good, GearLibrary.Katana(), GearLibrary.Leather(), 7);
            var r = duel.Last;
            Object.Destroy(duel.gameObject);
            Assert.IsTrue(r.Won, r.ToString());
            Assert.Greater(r.Seconds, 40f, "ليس وجبة خفيفة");
            Assert.Greater(r.Staggers, 0);
        }

        [UnityTest]
        public IEnumerator Flask_HealsPlayer_AndRestRefillsIt()
        {
            yield return Begin();
            var p = game.Player;
            p.Damageable.Health.TakeDamage(70f);
            Assert.IsTrue(p.Brain.RequestDrink());
            for (float t = 0f; t < 1.4f; t += Time.deltaTime) yield return null;
            Assert.AreEqual(30f + p.Damageable.Health.Max * FlaskPouch.HealFraction, p.Damageable.Health.Current, 0.5f);
            Assert.AreEqual(FlaskPouch.DefaultCharges - 1, p.Brain.Flask.Charges);
            game.Loop.RestAtGrace(0);
            Assert.AreEqual(FlaskPouch.DefaultCharges, p.Brain.Flask.Charges);
        }

        private int Volley(bool dodging, float side)
        {
            var p = game.Player;
            int hits = 0;
            void Count(DamagePacket _) => hits++;
            p.Damageable.Damaged += Count;
            var registry = new HitRegistry();
            Vector3 from = p.transform.position + Vector3.forward * 1.6f;
            var blades = Enumerable.Range(-2, 5).Select(i => BossProjectile.Launch("t", from,
                Quaternion.Euler(0f, i * 18f, 0f) * Vector3.back, 15f, 26f, new DamagePacket(5f, 1f, from), p.transform, p.Damageable, registry)).ToArray();
            p.Damageable.IsInvulnerable = dodging;
            Vector3 start = p.transform.position;
            for (int i = 0; i < 40; i++)
            {
                if (i == 8) p.Damageable.IsInvulnerable = false;
                p.transform.position = start + Vector3.right * (side * i * 0.1f);
                foreach (var b in blades) if (b != null) b.Step(1f / 60f);
            }
            p.Damageable.Damaged -= Count;
            p.transform.position = start;
            foreach (var b in blades) if (b != null) Object.DestroyImmediate(b.gameObject);
            return hits;
        }

        [UnityTest]
        public IEnumerator PointBlankVolley_HitsOnce_AndARollClearsIt()
        {
            yield return Begin();
            Assert.AreEqual(1, Volley(false, 0f), "رشقة واحدة = إصابة واحدة");
            Assert.AreEqual(0, Volley(true, 1f), "التدحرج يميناً ينجو");
            Assert.AreEqual(0, Volley(true, -1f), "ويساراً");
        }
    }
}
