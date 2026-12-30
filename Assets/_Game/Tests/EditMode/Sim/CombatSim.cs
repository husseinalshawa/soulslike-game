using SoulsGame.Combat;
using SoulsGame.Core;
using SoulsGame.Data;
using SoulsGame.Enemies;
using SoulsGame.Player;
using UnityEngine;

namespace SoulsGame.Tests.Sim
{
    // محاكي نزالات حتمي (كود اختبارات فقط): يدير العقول الحقيقية تكّة-تكّة
    // بسياسة لاعب نظيفة — تفادٍ موقوت قبل الصدمة، عقاب في الاستراحة —
    // والمسافة مجردة: الضربة تلحق ما لم يكن الخصم في i-frames.
    public static class CombatSim
    {
        private const float Dt = 1f / 60f;
        private const float TimeCap = 600f;
        // التفادي قبل الصدمة بـ0.25ث: نافذة الحصانة [+0.1, +0.4] تغطيها
        private const float DodgeLead = 0.25f;
        // اللاعب النظيف لا يصرف ستامينا التفادي على الهجوم أبداً
        private const float DodgeReserve = 20f; // كلفة التفادي بالضبط

        public struct DuelResult
        {
            public float Seconds;
            public bool PlayerWon;
            public int PlayerHitsTaken;
            public int StaminaStalls;
            public int FlasksDrunk;
        }

        // لاعب غير نظيف: يفوّت كل تفادٍ رقم MissEvery (0 = لا يفوّت) ويحمل قوارير
        // يشربها في نافذة العقاب بدل الضرب حين تهبط صحته تحت النصف.
        public struct Habits
        {
            public int MissEvery;
            public int Flasks;
            public float BonusHealth;  // لاعب رفع مستواه (Vigor)
            public float BonusDamage;  // و(Strength)
        }

        // عدد ضربات موت اللاعب (صحة 100) تحت تخفيض الدرع — حساب مباشر.
        public static int HitsToDie(float enemyDamage, ArmorData armor, float maxHealth = 100f)
        {
            float perHit = enemyDamage * (1f - armor.damageReduction);
            return Mathf.CeilToInt(maxHealth / perHit);
        }

        public static DuelResult PlayerVsEnemy(WeaponData weapon, ArmorData armor,
            CharacterStats enemyStats, WeaponData enemyWeapon, Habits habits = default)
        {
            var arena = new Arena(weapon, armor, habits);
            // نظيف إن وسعت التصويبة أوسع نافذة (استراحة + إعلان − مهلة تفادٍ)
            arena.TradeMode = weapon.light.Total >
                enemyWeapon.light.recovery + enemyWeapon.light.windup - DodgeLead - 0.02f;
            var enemy = new EnemyBrain(enemyWeapon);
            var enemyHealth = new HealthPool(enemyStats.maxHealth);
            var enemyPoise = new PoiseMeter(enemyStats.maxPoise, 10f);

            arena.OnPlayerHitLands = (damage, poise) =>
            {
                if (enemyHealth.IsDead) return;
                enemyHealth.TakeDamage(damage);
                if (enemyHealth.IsDead) { enemy.NotifyDied(); return; }
                if (enemyPoise.TakePoiseDamage(poise)) enemy.NotifyPoiseBroken();
            };
            enemy.HitboxOpen += () => arena.EnemyStrikes(enemyWeapon.lightDamage);

            float impactLead = enemyWeapon.light.windup - DodgeLead;
            var window = new PunishTracker();
            while (!enemyHealth.IsDead && !arena.PlayerDead && arena.Time < TimeCap)
            {
                arena.PlanDodge(enemy.CurrentState == EnemyStateId.AttackWindup, impactLead);
                float remaining = window.Remaining(arena.Time,
                    enemy.CurrentState == EnemyStateId.AttackRecovery, enemyWeapon.light.recovery,
                    enemy.CurrentState == EnemyStateId.Stagger, 0.8f);
                arena.Step(remaining, enemyWeapon.light.windup);
                enemy.Tick(Dt, 2f, 0f);
                enemyPoise.Tick(Dt);
            }

            return arena.Result(!enemyHealth.IsDead ? false : !arena.PlayerDead);
        }

        public static DuelResult PlayerVsBoss(WeaponData weapon, ArmorData armor,
            CharacterStats bossStats, Habits habits = default)
        {
            var arena = new Arena(weapon, armor, habits);
            var boss = new BossBrain();
            var bossHealth = new HealthPool(bossStats.maxHealth);
            var bossPoise = new PoiseMeter(bossStats.maxPoise, 10f);

            arena.OnPlayerHitLands = (damage, poise) =>
            {
                if (bossHealth.IsDead) return;
                bossHealth.TakeDamage(damage);
                if (bossHealth.IsDead) { boss.NotifyDied(); return; }
                if (bossPoise.TakePoiseDamage(poise)) boss.NotifyPoiseBroken();
            };
            // ضرر هجمات البوس من جدول BossAvatar المثبت
            boss.HitboxOpen += attack => arena.EnemyStrikes(
                attack == BossAttack.Smash ? 40f : attack == BossAttack.Sweep ? 25f : 35f);

            boss.Activate();
            float smashImpactLead = 0.9f - DodgeLead; // الساحقة (الوحيدة ضمن مدى 2م مع الأرضية)
            float slamImpactLead = 1.1f - DodgeLead;
            var window = new PunishTracker();
            while (!bossHealth.IsDead && !arena.PlayerDead && arena.Time < TimeCap)
            {
                bool windup = boss.CurrentState == BossStateId.Windup;
                arena.PlanDodge(windup,
                    boss.CurrentAttack == BossAttack.Slam ? slamImpactLead : smashImpactLead);
                float recoveryDuration = boss.CurrentAttack == BossAttack.Smash ? 1.6f
                    : boss.CurrentAttack == BossAttack.Sweep ? 1.2f : 1.4f;
                float remaining = window.Remaining(arena.Time,
                    boss.CurrentState == BossStateId.Recovery, recoveryDuration,
                    boss.CurrentState == BossStateId.Stagger, 0.8f);
                arena.Step(remaining, 0.9f); // أقصر إعلانات البوس (الساحقة)
                boss.Tick(Dt, 2f);
                bossPoise.Tick(Dt);
            }

            return arena.Result(!bossHealth.IsDead ? false : !arena.PlayerDead);
        }

        // تتبع نافذة العقاب: متى بدأت وكم بقي منها.
        private class PunishTracker
        {
            private float startedAt = -1f;

            public float Remaining(float now, bool inRecovery, float recoveryDuration,
                bool inStagger, float staggerDuration)
            {
                if (!inRecovery && !inStagger)
                {
                    startedAt = -1f;
                    return 0f;
                }
                if (startedAt < 0f)
                    startedAt = now;
                float duration = inStagger ? staggerDuration : recoveryDuration;
                return duration - (now - startedAt);
            }
        }

        // نزال «صدى الجوقة»: مبارز بطورين — مهلة التفادي من إعلان الهجمة
        // الحالية × مقياس الطور، والعقاب من استراحتها × المقياس.
        public static DuelResult PlayerVsEcho(WeaponData weapon, ArmorData armor,
            Habits habits = default, float echoMaxHealth = GameBootstrap.EchoHealth)
        {
            var arena = new Arena(weapon, armor, habits);
            // مقايضة إن ضاقت أوسع نافذة نظيفة (استراحة القطع + إعلانه − مهلة القطع)
            arena.TradeMode = weapon.light.Total > 0.9f + 0.45f - 0.15f - 0.02f;
            var echo = new EchoBrain();
            var echoHealth = new HealthPool(echoMaxHealth);
            var echoPoise = new PoiseMeter(90f, 10f);

            arena.OnPlayerHitLands = (damage, poise) =>
            {
                if (echoHealth.IsDead) return;
                echoHealth.TakeDamage(damage);
                if (echoHealth.IsDead) { echo.NotifyDied(); return; }
                echo.NotifyHealthRatio(echoHealth.Current / echoHealth.Max);
                if (echoPoise.TakePoiseDamage(poise)) echo.NotifyPoiseBroken();
            };
            echo.HitboxOpen += attack => arena.EnemyStrikes(
                attack == EchoAttack.Slash ? 28f : attack == EchoAttack.Thrust ? 45f : 30f);

            echo.Activate();
            var window = new PunishTracker();
            while (!echoHealth.IsDead && !arena.PlayerDead && arena.Time < TimeCap)
            {
                float scale = echo.PhaseTwo ? 0.8f : 1f;
                float windup = (echo.CurrentAttack == EchoAttack.Slash ? 0.45f
                    : echo.CurrentAttack == EchoAttack.Thrust ? 0.6f : 0.8f) * scale;
                float recovery = (echo.CurrentAttack == EchoAttack.Slash ? 0.9f
                    : echo.CurrentAttack == EchoAttack.Thrust ? 1.1f : 1.3f) * scale;
                // الطعنة المزدوجة: التفادي قبل الصدمة الأولى بـ0.15 فقط كي تمتد
                // الحصانة [t+0.1, t+0.4] فوق الصدمتين (0 و+0.22)
                float lead = echo.CurrentAttack == EchoAttack.Slash ? 0.15f : DodgeLead;

                arena.PlanDodge(echo.CurrentState == EchoStateId.Windup,
                    windup - lead);
                float remaining = window.Remaining(arena.Time,
                    echo.CurrentState == EchoStateId.Recovery, recovery,
                    echo.CurrentState == EchoStateId.Stagger, 0.8f);
                arena.Step(remaining, 0.45f * scale); // أقصر إعلاناته
                echo.Tick(Dt, 2f);
                echoPoise.Tick(Dt);
            }

            return arena.Result(!echoHealth.IsDead ? false : !arena.PlayerDead);
        }

        // نزال «فارس الرماد»: المسافة هنا جزء من القتال — الانقضاض يصل بعد زمن
        // قطعه، ثم يركض اللاعب إلى الحصان المتوقف قبل أن تبدأ نافذة عقابه.
        public static DuelResult PlayerVsKnight(WeaponData weapon, ArmorData armor,
            Habits habits = default, float knightHealth = GameBootstrap.KnightHealth)
        {
            const float reach = 2f, playerRun = 5f, retreatSpeed = 10f, passed = 4.5f;
            var arena = new Arena(weapon, armor, habits);
            arena.TradeMode = weapon.light.Total > 1.5f + 0.55f - DodgeLead - 0.02f;
            var knight = new KnightBrain();
            var health = new HealthPool(knightHealth);
            var poise = new PoiseMeter(GameBootstrap.KnightPoise, 10f);
            float distance = 14f, chargeArrives = -1f, enteredAt = 0f;

            arena.OnPlayerHitLands = (damage, poiseDamage) =>
            {
                if (health.IsDead || distance > reach + 0.6f) return;
                health.TakeDamage(damage);
                if (health.IsDead) { knight.NotifyDied(); return; }
                knight.NotifyHealthRatio(health.Current / health.Max);
                if (poise.TakePoiseDamage(poiseDamage)) knight.NotifyPoiseBroken();
            };
            knight.StateChanged += _ => enteredAt = arena.Time;
            knight.HitboxOpen += attack =>
            {
                if (attack == KnightAttack.Charge) chargeArrives = arena.Time + distance / KnightBrain.ChargeSpeed;
                else arena.EnemyStrikes(KnightBrain.Def(attack).Damage);
            };

            knight.Activate();
            while (!health.IsDead && !arena.PlayerDead && arena.Time < TimeCap)
            {
                if (chargeArrives >= 0f && arena.Time >= chargeArrives)
                {
                    chargeArrives = -1f;
                    arena.EnemyStrikes(KnightBrain.Def(KnightAttack.Charge).Damage);
                    knight.NotifyChargePassed();
                    distance = passed;
                }
                var state = knight.CurrentState;
                var def = KnightBrain.Def(knight.CurrentAttack);
                float travel = knight.CurrentAttack == KnightAttack.Charge ? distance / KnightBrain.ChargeSpeed : 0f;
                arena.PlanDodge(state == KnightStateId.Windup || chargeArrives >= 0f, def.Windup + travel - DodgeLead);

                if (state == KnightStateId.Retreat) distance += retreatSpeed * Dt;
                else if (state != KnightStateId.Windup && state != KnightStateId.Active)
                    distance = Mathf.Max(reach, distance - playerRun * Dt);

                bool open = state == KnightStateId.Recovery || state == KnightStateId.Stagger;
                float duration = state == KnightStateId.Recovery ? def.Recovery
                    : knight.Mounted || health.Current < health.Max * 0.45f ? KnightBrain.StaggerDuration : KnightBrain.FallDuration;
                float remaining = open && distance <= reach + 0.1f ? duration - (arena.Time - enteredAt) : 0f;
                arena.Step(remaining, knight.Mounted ? 0.7f : 0.55f);
                knight.Tick(Dt, distance);
                poise.Tick(Dt);
            }
            return arena.Result(health.IsDead && !arena.PlayerDead);
        }

        // الساحة المشتركة: عقل اللاعب ومجمّعاته وسياسته.
        private class Arena
        {
            private readonly WeaponData weapon;
            private readonly ArmorData armor;
            private readonly PlayerBrain brain;
            private readonly StaminaPool stamina;
            private readonly HealthPool health;

            private bool invulnerable;
            private float dodgeAt = -1f;
            private float windupStartedAt = -1f;
            private bool stalledThisWindow;
            private bool comboRequested;
            private float attackEndsAt;

            public float Time { get; private set; }
            public bool PlayerDead => health.IsDead;
            public bool TradeMode { get; set; }
            public System.Action<float, float> OnPlayerHitLands;

            private int hitsTaken;
            private int staminaStalls;
            private readonly Habits habits;
            private readonly FlaskPool flasks;
            private int windupsSeen;

            public Arena(WeaponData playerWeapon, ArmorData playerArmor, Habits playerHabits)
            {
                habits = playerHabits;
                flasks = new FlaskPool(habits.Flasks);
                weapon = playerWeapon;
                armor = playerArmor;
                var stats = ScriptableObject.CreateInstance<CharacterStats>();
                stamina = new StaminaPool(stats.maxStamina, stats.staminaRegenPerSecond,
                    stats.staminaRegenDelay, stats.blockingRegenMultiplier);
                brain = new PlayerBrain(stamina, playerWeapon, stats, new FocusPool(60f)) { Flasks = flasks };
                brain.SetDodgeProfile(playerArmor.dodgeDurationMultiplier);
                health = new HealthPool(stats.maxHealth + habits.BonusHealth);

                brain.InvulnerabilityChanged += v => invulnerable = v;
                brain.FlaskDrunk += () => health.Heal(health.Max * FlaskPool.HealFraction);
                brain.HitboxOpen += type =>
                {
                    float damage = type == AttackType.Heavy ? weapon.heavyDamage : weapon.lightDamage;
                    float poise = type == AttackType.Heavy ? weapon.heavyPoiseDamage : weapon.lightPoiseDamage;
                    OnPlayerHitLands?.Invoke(damage + habits.BonusDamage, poise);
                };
            }

            // ضربة خصم تصل الآن: i-frames تنجّي، وإلا ضرر مخفض بالدرع.
            public void EnemyStrikes(float damage)
            {
                if (invulnerable || health.IsDead)
                    return;
                health.TakeDamage(damage * (1f - armor.damageReduction));
                hitsTaken++;
                if (brain.CurrentState != PlayerStateId.Death && health.IsDead)
                    brain.NotifyDied();
            }

            // جدولة تفادٍ واحد لكل إعلان: قبل الصدمة بـDodgeLead.
            // خروج الخصم من الإعلان (ضُرب توازنه مثلاً) يلغي الجدولة كلياً —
            // وإلا بقي تفادٍ يتيم يمنع جدولة الإعلان التالي.
            public void PlanDodge(bool enemyInWindup, float impactLeadFromWindupStart)
            {
                if (enemyInWindup)
                {
                    if (windupStartedAt < 0f)
                    {
                        windupStartedAt = Time;
                        windupsSeen++;
                        bool slips = habits.MissEvery > 0 && windupsSeen % habits.MissEvery == 0;
                        dodgeAt = slips ? -1f : Time + Mathf.Max(0.02f, impactLeadFromWindupStart);
                    }
                    return;
                }
                windupStartedAt = -1f;
                dodgeAt = -1f;
            }

            // punishRemaining: الزمن المتبقي من نافذة العقاب (≤0 = لا نافذة) —
            // اللاعب النظيف لا يبدأ ضربة لا تكتمل قبل إعلان الخصم التالي.
            public void Step(float punishRemaining, float nextWindup)
            {
                if (dodgeAt >= 0f && Time >= dodgeAt)
                {
                    brain.RequestDodge();
                    dodgeAt = -1f;
                }

                bool punishWindow = punishRemaining > 0f;
                // ميزانية الضربة: بقية النافذة + إعلان الخصم التالي − مهلة التفادي —
                // هكذا تدخل الأسلحة الثقيلة نوافذ أقصر من تصويبتها (كما يفعل اللاعبون)
                float budget = punishRemaining + nextWindup - DodgeLead - 0.02f;
                bool idle = brain.CurrentState == PlayerStateId.Locomotion;
                bool inLightAttack = brain.CurrentState == PlayerStateId.AttackLight;
                if (!inLightAttack)
                    comboRequested = false;
                if (idle && punishWindow && flasks.Charges > 0 && health.Current < health.Max * 0.5f &&
                    PlayerBrain.DrinkDuration <= budget)
                {
                    brain.RequestDrink();
                    idle = false;
                }
                // تسلسل الكومبو: أثناء الضربة يُطلب التالي (مرة) إن انتهى
                // التسلسل الممدد قبل موعد التفادي — الخناجر تعيش على هذا
                bool comboing = inLightAttack && punishWindow && !comboRequested &&
                                (attackEndsAt - Time) + weapon.light.Total <= budget;
                // وضع المقايضة: سلاح لا يسع أي نافذة نظيفة يُلوَّح به متى أمكن
                // ويقبل التبادل — أسلوب المطرقة الحقيقي (الكسر يعوض الضربات المقبوضة)
                bool wantsAttack = TradeMode
                    ? idle
                    : (idle && punishWindow && weapon.light.Total <= budget) || comboing;
                if (wantsAttack)
                {
                    if (stamina.Current >= weapon.lightStaminaCost + DodgeReserve)
                    {
                        brain.RequestLightAttack();
                        if (comboing)
                        {
                            comboRequested = true;
                            attackEndsAt += weapon.light.Total;
                        }
                        else
                        {
                            attackEndsAt = Time + weapon.light.Total;
                        }
                        stalledThisWindow = false;
                    }
                    else if (!stalledThisWindow)
                    {
                        staminaStalls++;
                        stalledThisWindow = true;
                    }
                }
                if (!punishWindow)
                    stalledThisWindow = false;

                brain.Tick(Dt);
                stamina.Tick(Dt, brain.IsBlocking, false);
                Time += Dt;
            }

            public DuelResult Result(bool won) => new DuelResult
            {
                Seconds = Time,
                PlayerWon = won,
                PlayerHitsTaken = hitsTaken,
                StaminaStalls = staminaStalls,
                FlasksDrunk = habits.Flasks - flasks.Charges
            };
        }
    }
}
