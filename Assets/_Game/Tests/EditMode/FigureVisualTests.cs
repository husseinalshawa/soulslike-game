using System;
using NUnit.Framework;
using SoulsGame.Core;
using SoulsGame.Enemies;
using SoulsGame.Feel;
using SoulsGame.Player;
using UnityEngine;

namespace SoulsGame.Tests
{
    // الهيئات المرئية: تتبع آلة الحالات ولا تمس القتال (بلا تصادم، والكبسولة مصدر اللون).
    public class FigureVisualTests
    {
        private static GameBootstrap Build() => new GameObject("Bootstrap").AddComponent<GameBootstrap>();

        [Test]
        public void EveryCombatState_HasAReadablePose()
        {
            Assert.AreEqual(FigureAction.Windup, FigurePose.From(PlayerStateId.AttackHeavy));
            Assert.AreEqual(FigureAction.Windup, FigurePose.From(EnemyStateId.AttackWindup));
            Assert.AreEqual(FigureAction.Strike, FigurePose.From(EnemyStateId.AttackActive));
            Assert.AreEqual(FigureAction.Windup, FigurePose.From(BossStateId.Windup));
            Assert.AreEqual(FigureAction.Windup, FigurePose.From(EchoStateId.Windup));
            Assert.AreEqual(FigureAction.Dead, FigurePose.From(PlayerStateId.Death));
            // الإعلان يرفع السلاح بعيداً عن وضع الراحة، والضربة تهبط أسرع بكثير منه
            var rest = FigurePose.For(FigureAction.Idle);
            var windup = FigurePose.For(FigureAction.Windup);
            var strike = FigurePose.For(FigureAction.Strike);
            Assert.Greater(Math.Abs(windup.ArmPitch - rest.ArmPitch), 90f);
            Assert.Greater(Math.Abs(windup.ArmPitch - strike.ArmPitch), 90f);
            Assert.Greater(strike.Sharpness, windup.Sharpness * 2f);
        }

        [Test]
        public void PlayerAttack_PlaysWindupThenStrikeThenRest()
        {
            var player = Build().Player;
            var figure = player.GetComponent<FigureVisual>();
            Assert.IsTrue(player.Brain.RequestLightAttack());
            Assert.AreEqual(FigureAction.Windup, figure.Action);
            bool struck = false;
            for (int i = 0; i < 120; i++)
            {
                player.Brain.Tick(1f / 60f);
                struck |= figure.Action == FigureAction.Strike;
            }
            Assert.IsTrue(struck, "نافذة الضرر لم تُرسم ضربة");
            Assert.AreEqual(FigureAction.Idle, figure.Action);
        }

        [Test]
        public void Figure_IsVisualOnly_AndHidesTheCapsule()
        {
            var bootstrap = Build();
            foreach (var go in new[] { bootstrap.Player.gameObject, bootstrap.Enemy.gameObject,
                bootstrap.Boss.gameObject, bootstrap.Echo.gameObject })
            {
                var figure = go.GetComponent<FigureVisual>();
                Assert.IsNotNull(figure, go.name);
                Assert.Greater(figure.PartCount, 9, go.name);
                Assert.IsFalse(go.GetComponent<Renderer>().enabled, "الكبسولة ما زالت مرسومة");
                AssertNoLiveCollider(figure.transform.GetChild(figure.transform.childCount - 1), go.name);
            }
        }

        private static void AssertNoLiveCollider(Transform root, string owner)
        {
            var solid = root.gameObject.GetComponent<Collider>();
            Assert.IsTrue(solid == null || !solid.enabled, $"جزء مرئي صلب على {owner}");
            for (int i = 0; i < root.childCount; i++)
                AssertNoLiveCollider(root.GetChild(i), owner);
        }

        [Test]
        public void Pose_EasesTowardsTheAction()
        {
            var figure = Build().Player.GetComponent<FigureVisual>();
            float rest = figure.Current.ArmPitch;
            figure.Play(FigureAction.Windup);
            figure.Tick(1f / 60f);
            float first = figure.Current.ArmPitch;
            for (int i = 0; i < 60; i++) figure.Tick(1f / 60f);
            Assert.Less(first, rest);
            Assert.Greater(first, FigurePose.For(FigureAction.Windup).ArmPitch, "قفزة لا انتقال");
            Assert.AreEqual(FigurePose.For(FigureAction.Windup).ArmPitch, figure.Current.ArmPitch, 3f);
        }

        // الختم يشغل x 117.9-122.1 عند z 93.5-94.5: مرتّل داخله يعلق ولا يمشي.
        [Test]
        public void ThirdChanter_IsClearOfTheCryptSealAndAltar()
        {
            var bootstrap = Build();
            var chanter = bootstrap.AllEnemies[10];
            foreach (var p in new[] { chanter.transform.position, chanter.patrolA, chanter.patrolB })
                Assert.IsTrue(p.x < 117.9f - 1f || p.x > 122.1f + 1f || p.z < 93.5f - 1f || p.z > 94.5f + 1f,
                    $"المرتّل عند {p.x},{p.z} داخل ختم السرداب");
        }
    }
}
