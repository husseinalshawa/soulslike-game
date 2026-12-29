using System.Collections.Generic;
using NUnit.Framework;
using SoulsGame.Combat;
using SoulsGame.Core;
using SoulsGame.Data;
using SoulsGame.Enemies;
using SoulsGame.Feel;
using SoulsGame.Player;
using UnityEngine;

namespace SoulsGame.Tests
{
    // إحساس القتال: خطوة الضربة، تنوع الكومبو، استجابة الصد، ارتداد المضروب، المؤثرات.
    public class CombatFeelTests
    {
        private const float Dt = 1f / 60f;

        private static GameBootstrap Build() => new GameObject("Bootstrap").AddComponent<GameBootstrap>();

        private static float Travel(AttackStepLogic step, float gap, float seconds, bool closes = true)
        {
            float total = 0f;
            for (float t = 0f; t < seconds; t += Dt)
            {
                float moved = step.Tick(Dt, gap - (closes ? total : 0f)) * Dt;
                total += moved;
            }
            return total;
        }

        [Test]
        public void AttackStep_CoversItsDistance_OnlyAroundTheSwing()
        {
            var timeline = GearLibrary.Longsword().light;
            var step = new AttackStepLogic();
            step.Begin(0.8f, timeline);
            Assert.AreEqual(0f, step.Tick(Dt, 10f), "بداية التحضير ثابتة: الإعلان قبل الاندفاع");
            step.Begin(0.8f, timeline);
            Assert.AreEqual(0.8f, Travel(step, 10f, timeline.Total), 0.08f);
            Assert.AreEqual(0f, step.Tick(Dt, 10f), "لا بقية بعد الضربة");
        }

        [Test]
        public void AttackStep_StopsShortOfTheTarget_AndNeverPullsBack()
        {
            var timeline = GearLibrary.Longsword().light;
            var step = new AttackStepLogic();
            step.Begin(0.8f, timeline);
            Assert.AreEqual(1.5f - AttackStepLogic.StopGap, Travel(step, 1.5f, timeline.Total), 0.02f);
            step.Begin(0.8f, timeline);
            Assert.AreEqual(0f, Travel(step, 0.6f, timeline.Total), 0.0001f);
        }

        [Test]
        public void AttackStep_KeepsClearOfBigBodies()
        {
            var bootstrap = Build();
            // نصف قطر الحارس مضروب بحجمه + اللاعب: الوقوف قبل التماس لا بعده
            float touching = bootstrap.Boss.GetComponent<CharacterController>().radius
                * bootstrap.Boss.transform.localScale.x + 0.4f;
            Assert.Greater(PlayerMotor.StopGapFor(bootstrap.Boss.transform), touching);
            Assert.AreEqual(AttackStepLogic.StopGap, PlayerMotor.StopGapFor(bootstrap.Enemy.transform), 0.01f);
            Assert.AreEqual(AttackStepLogic.StopGap, PlayerMotor.StopGapFor(null));
        }

        [Test]
        public void KillingBlow_DoesNotSlideThePlayersCorpse_AndMountingDropsThePush()
        {
            var player = Build().Player;
            var motor = player.GetComponent<PlayerMotor>();
            Vector3 front = player.transform.position + Vector3.forward;
            player.Damageable.ApplyDamage(new DamagePacket(5f, 0f, front));
            Assert.IsTrue(motor.IsPushed);
            motor.Frozen = true;
            Assert.IsFalse(motor.IsPushed, "الدفعة لا تنتظر الترجّل");
            motor.Frozen = false;
            player.Damageable.ApplyDamage(new DamagePacket(99999f, 0f, front));
            Assert.IsFalse(motor.IsPushed);
        }

        [Test]
        public void SpellHit_FeelsLikeTheSpell_NotTheWeaponInHand()
        {
            var bootstrap = Build();
            bootstrap.Player.AcquireWeapon(GearLibrary.Warhammer());
            bootstrap.Enemy.Damageable.ApplyDamage(new DamagePacket(20f, 10f, Vector3.zero));
            bootstrap.HitStop.Tick(0.06f);
            Assert.IsFalse(bootstrap.HitStop.Active, "سحر خفيف بيد المطرقة ليس ضربة مطرقة");
        }

        [Test]
        public void AttackStep_CancelStopsIt()
        {
            var step = new AttackStepLogic();
            step.Begin(0.8f, GearLibrary.Longsword().light);
            Travel(step, 10f, 0.15f);
            step.Cancel();
            Assert.AreEqual(0f, step.Tick(Dt, 10f));
            Assert.IsFalse(step.CanTurn);
        }

        [Test]
        public void AttackStep_TurningLocksWhenTheBladeGoesLive()
        {
            var timeline = GearLibrary.Longsword().light;
            var step = new AttackStepLogic();
            step.Begin(0.8f, timeline);
            Assert.IsTrue(step.CanTurn);
            Travel(step, 10f, timeline.windup + Dt);
            Assert.IsFalse(step.CanTurn, "الضربة الحية التزام: لا تصحيح اتجاه");
        }

        [Test]
        public void EveryWeapon_StepsForward_HeavyFurtherThanLight()
        {
            foreach (var w in new[] { GearLibrary.Longsword(), GearLibrary.Greatsword(), GearLibrary.TwinDaggers(),
                GearLibrary.Spear(), GearLibrary.Warhammer(), GearLibrary.CantorsBlade() })
            {
                Assert.Greater(w.lightStep, 0.3f, w.weaponName);
                Assert.Greater(w.heavyStep, w.lightStep, w.weaponName);
                Assert.LessOrEqual(w.heavyStep, 1.6f, w.weaponName);
            }
        }

        [Test]
        public void DodgeSpeed_StartsFast_AndKeepsTheSameTotalDistance()
        {
            float sum = 0f;
            const int n = 600;
            for (int i = 0; i < n; i++) sum += PlayerMotor.DodgeSpeedFactor((i + 0.5f) / n) / n;
            Assert.AreEqual(1f, sum, 0.005f, "المسافة الموزونة لا تتغير");
            Assert.Greater(PlayerMotor.DodgeSpeedFactor(0f), PlayerMotor.DodgeSpeedFactor(1f) * 2f);
        }

        [Test]
        public void ComboIndex_IsKnownWhenTheSwingBegins()
        {
            var player = Build().Player;
            var seen = new List<int>();
            player.Brain.StateChanged += s => { if (s == PlayerStateId.AttackLight) seen.Add(player.Brain.ComboIndex); };
            for (int hit = 0; hit < 3; hit++)
            {
                Assert.IsTrue(player.Brain.RequestLightAttack());
                for (int i = 0; i < 36; i++) player.Brain.Tick(Dt);
            }
            Assert.AreEqual(new[] { 0, 1, 2 }, seen.ToArray());
        }

        [Test]
        public void ComboSwings_LookDifferent_AndAllStrikeFromTheirWindup()
        {
            var strikes = new List<float>();
            foreach (SwingStyle style in new[] { SwingStyle.Slash, SwingStyle.Backhand, SwingStyle.Overhead, SwingStyle.Heavy })
            {
                var windup = FigurePose.For(FigureAction.Windup, style);
                var strike = FigurePose.For(FigureAction.Strike, style);
                float arc = Mathf.Abs(windup.ArmPitch - strike.ArmPitch) + Mathf.Abs(windup.ArmYaw - strike.ArmYaw);
                Assert.Greater(arc, 90f, $"{style}: قوس الضربة لا يُقرأ");
                strikes.Add(windup.ArmPitch * 1000f + windup.ArmYaw);
            }
            CollectionAssert.AllItemsAreUnique(strikes);
            Assert.AreEqual(SwingStyle.Slash, FigurePose.ComboSwing(0));
            Assert.AreEqual(SwingStyle.Backhand, FigurePose.ComboSwing(1));
            Assert.AreEqual(SwingStyle.Overhead, FigurePose.ComboSwing(2));
            Assert.AreEqual(SwingStyle.Slash, FigurePose.ComboSwing(3), "خناجر الخمس ضربات تعيد الدورة");
        }

        [Test]
        public void Flinch_JoltsTheFigure_ThenSettles_AndTheDeadStayStill()
        {
            var figure = Build().Enemy.GetComponent<FigureVisual>();
            figure.Flinch(Vector3.forward, 1f);
            Assert.Greater(figure.Jolt.magnitude, 5f);
            for (int i = 0; i < 60; i++) figure.Tick(Dt);
            Assert.Less(figure.Jolt.magnitude, 0.3f);
            figure.Play(FigureAction.Dead);
            figure.Flinch(Vector3.forward, 1f);
            Assert.Less(figure.Jolt.magnitude, 0.3f, "ضربة الجثة لا ترجّها");
        }

        [Test]
        public void Knockback_TravelsItsDistance_AndStops()
        {
            var push = new KnockbackLogic();
            push.Push(new Vector3(0f, 3f, 2f), 0.5f);
            Vector3 total = Vector3.zero;
            for (int i = 0; i < 60; i++) total += push.Tick(Dt) * Dt;
            Assert.AreEqual(0.5f, total.z, 0.03f);
            Assert.AreEqual(0f, total.y, "الدفع أفقي فقط");
            Assert.IsFalse(push.Active);
            push.Push(Vector3.forward, 0.5f);
            push.Clear();
            Assert.AreEqual(0f, push.Tick(Dt).magnitude);
        }

        [Test]
        public void EnemyHit_PushesItAway_HeavierBlowsFurther_DeadNot()
        {
            Assert.Greater(KnockbackLogic.DistanceFor(35f), KnockbackLogic.DistanceFor(15f));
            Assert.LessOrEqual(KnockbackLogic.DistanceFor(500f), 0.9f, "لا يطير العدو خارج مدى الكومبو");
            var enemy = Build().Enemy;
            enemy.Damageable.ApplyDamage(new DamagePacket(5f, 15f, enemy.transform.position + Vector3.forward));
            Assert.IsTrue(enemy.Knockback.Active);
            enemy.ResetToSpawn();
            Assert.IsFalse(enemy.Knockback.Active, "العودة للمعسكر تلغي الدفع");
            enemy.Damageable.ApplyDamage(new DamagePacket(99999f, 15f, Vector3.zero));
            Assert.IsFalse(enemy.Knockback.Active, "الجثة لا تنزلق");
        }

        [Test]
        public void SuccessfulBlock_IsFelt_AndCostsNoHealth()
        {
            var bootstrap = Build();
            var player = bootstrap.Player;
            int blocked = 0;
            player.Brain.HitBlocked += _ => blocked++;
            player.Brain.SetBlockHeld(true);
            player.Damageable.ApplyDamage(new DamagePacket(20f, 20f, player.transform.position + Vector3.forward));
            Assert.AreEqual(1, blocked);
            Assert.AreEqual(player.Damageable.Health.Max, player.Damageable.Health.Current);
            Assert.IsTrue(bootstrap.HitStop.Active, "الصد يُحس");
            Assert.IsTrue(player.cameraRig.Shake.Active);
            Assert.Greater(bootstrap.Effects.LiveSparks, 0, "شرر على الدرع");
            Assert.Greater(player.GetComponent<FigureVisual>().Jolt.magnitude, 1f);
        }

        [Test]
        public void GuardBreak_IsNotReportedAsABlock()
        {
            var player = Build().Player;
            int blocked = 0;
            player.Brain.HitBlocked += _ => blocked++;
            player.Brain.SetBlockHeld(true);
            player.Stamina.TryConsume(player.Stamina.Current - 1f);
            player.Damageable.ApplyDamage(new DamagePacket(50f, 20f, Vector3.zero));
            Assert.AreEqual(0, blocked);
        }

        [Test]
        public void PlayerHurt_ShakesTheCamera_ByTheSizeOfTheBlow()
        {
            float Amplitude(float damage)
            {
                var player = Build().Player;
                player.Damageable.ApplyDamage(new DamagePacket(damage, 0f, player.transform.position + Vector3.forward));
                Assert.IsTrue(player.cameraRig.Shake.Active);
                return player.cameraRig.Shake.Amplitude;
            }
            Assert.Greater(Amplitude(45f), Amplitude(15f));
        }

        [Test]
        public void HitStop_ScalesWithTheWeapon_WithinSaneBounds()
        {
            Assert.AreEqual(0.06f, HitStopLogic.ForPoise(15f), 0.001f, "سيف خفيفة كما وُزنت");
            Assert.AreEqual(0.09f, HitStopLogic.ForPoise(35f), 0.001f, "سيف ثقيلة كما وُزنت");
            Assert.Less(HitStopLogic.ForPoise(6f), 0.06f, "الخناجر لا تتعثر في كومبو الخمس");
            Assert.LessOrEqual(HitStopLogic.ForPoise(100f), 0.13f);
        }

        [Test]
        public void Effects_ReuseTheirPool_AndBurnOut()
        {
            var effects = new GameObject("Effects").AddComponent<CombatEffects>();
            for (int i = 0; i < 50; i++) effects.Sparks(Vector3.zero, Vector3.forward, Color.white, 8);
            Assert.LessOrEqual(effects.transform.childCount, CombatEffects.PoolSize);
            Assert.Greater(effects.LiveSparks, 0);
            for (int i = 0; i < 60; i++) effects.Tick(Dt);
            Assert.AreEqual(0, effects.LiveSparks);
        }

        [Test]
        public void ReducedMotion_SilencesTheShake()
        {
            var shake = new ShakeLogic { Strength = 0f };
            shake.Shake(1f, 1f);
            Assert.AreEqual(0f, shake.Tick(0.1f).magnitude);
        }

        [Test]
        public void LockOnCamera_EasesToTheTarget_TheShortWay()
        {
            float yaw = ThirdPersonCamera.EaseYaw(170f, -170f, Dt);
            Assert.Greater(yaw, 170f, "تعبر 180 بدل اللف الكامل");
            Assert.Less(yaw, 190f, "لا قفزة");
            for (int i = 0; i < 60; i++) yaw = ThirdPersonCamera.EaseYaw(yaw, -170f, Dt);
            Assert.AreEqual(0f, Mathf.DeltaAngle(yaw, -170f), 0.5f);
        }
    }
}
