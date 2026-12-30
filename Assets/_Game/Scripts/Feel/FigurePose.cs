using SoulsGame.Enemies;
using SoulsGame.Player;
using UnityEngine;

namespace SoulsGame.Feel
{
    public enum FigureAction { Idle, Windup, Strike, Recover, Block, Dodge, Cast, Drink, Stagger, Dead }

    // شكل القوس: ضربات الكومبو الثلاث والثقيلة؛ Default للأعداء والمهارات؛
    // Thrust لرمح الفارس: النصل أفقي في الإعلان والطعنة.
    public enum SwingStyle { Default, Slash, Backhand, Overhead, Heavy, Thrust }

    // وضعيات الهيئة: زوايا الذراع والسلاح وميل الجسد لكل فعل، وسرعة الانتقال إليها.
    // منطق خالص يترجم حالات العقول الأربعة — الهيئة لا تقرر شيئاً في القتال.
    public struct FigurePose
    {
        public float ArmPitch;   // سالب = الذراع ترتفع للأمام ثم فوق الرأس
        public float ArmYaw;
        public float BladePitch; // موجب = النصل يرتفع عن امتداد الساعد
        public float Lean;       // موجب = الجسد يميل للأمام
        public float Twist;      // التفاف الجذع مع الضربة، موجب = يميناً
        public float Sharpness;  // سرعة الالتحاق بالوضعية (1/ث)

        // يمين→يسار، ثم رجوع يسار→يمين، ثم هوية من الأعلى — والخناجر تعيد الدورة.
        public static SwingStyle ComboSwing(int comboIndex) =>
            comboIndex % 3 == 0 ? SwingStyle.Slash : comboIndex % 3 == 1 ? SwingStyle.Backhand : SwingStyle.Overhead;

        public static FigurePose For(FigureAction action, SwingStyle swing)
        {
            if (swing == SwingStyle.Default)
                return For(action);
            if (action == FigureAction.Recover)
            {
                // المتابعة: نصف الطريق من آخر الضربة إلى الراحة
                FigurePose end = For(FigureAction.Strike, swing), rest = For(FigureAction.Recover);
                return new FigurePose
                {
                    ArmPitch = (end.ArmPitch + rest.ArmPitch) * 0.5f, ArmYaw = (end.ArmYaw + rest.ArmYaw) * 0.5f,
                    BladePitch = (end.BladePitch + rest.BladePitch) * 0.5f, Lean = (end.Lean + rest.Lean) * 0.5f,
                    Twist = end.Twist * 0.4f, Sharpness = 5f
                };
            }
            bool strike = action == FigureAction.Strike;
            if (!strike && action != FigureAction.Windup)
                return For(action);
            switch (swing)
            {
                case SwingStyle.Slash:
                    return strike
                        ? new FigurePose { ArmPitch = -58f, ArmYaw = -52f, BladePitch = -18f, Lean = 16f, Twist = -28f, Sharpness = 26f }
                        : new FigurePose { ArmPitch = -128f, ArmYaw = 58f, BladePitch = 30f, Lean = -6f, Twist = 26f, Sharpness = 10f };
                case SwingStyle.Backhand:
                    return strike
                        ? new FigurePose { ArmPitch = -76f, ArmYaw = 52f, BladePitch = -6f, Lean = 12f, Twist = 26f, Sharpness = 26f }
                        : new FigurePose { ArmPitch = -84f, ArmYaw = -88f, BladePitch = 12f, Lean = 4f, Twist = -34f, Sharpness = 12f };
                case SwingStyle.Overhead:
                    return strike
                        ? new FigurePose { ArmPitch = -34f, ArmYaw = -8f, BladePitch = -30f, Lean = 28f, Sharpness = 28f }
                        : new FigurePose { ArmPitch = -186f, ArmYaw = 4f, BladePitch = 40f, Lean = -14f, Sharpness = 10f };
                case SwingStyle.Thrust:
                    return strike
                        ? new FigurePose { ArmPitch = -76f, ArmYaw = -10f, BladePitch = -74f, Lean = 22f, Twist = -18f, Sharpness = 26f }
                        : new FigurePose { ArmPitch = 34f, ArmYaw = 8f, BladePitch = 36f, Lean = -4f, Twist = 24f, Sharpness = 9f };
                default:
                    return strike
                        ? new FigurePose { ArmPitch = -28f, ArmYaw = -16f, BladePitch = -34f, Lean = 34f, Twist = -14f, Sharpness = 24f }
                        : new FigurePose { ArmPitch = -200f, ArmYaw = 16f, BladePitch = 50f, Lean = -20f, Twist = 18f, Sharpness = 6f };
            }
        }

        public static FigurePose For(FigureAction action)
        {
            switch (action)
            {
                case FigureAction.Windup: return new FigurePose { ArmPitch = -165f, ArmYaw = 12f, BladePitch = 35f, Lean = -10f, Sharpness = 7f };
                case FigureAction.Strike: return new FigurePose { ArmPitch = -48f, ArmYaw = -28f, BladePitch = -32f, Lean = 20f, Sharpness = 26f };
                case FigureAction.Recover: return new FigurePose { ArmPitch = -22f, ArmYaw = -24f, BladePitch = -20f, Lean = 12f, Sharpness = 6f };
                case FigureAction.Block: return new FigurePose { ArmPitch = -78f, ArmYaw = -48f, BladePitch = 70f, Lean = 4f, Sharpness = 16f };
                case FigureAction.Dodge: return new FigurePose { ArmPitch = -35f, ArmYaw = -20f, BladePitch = 0f, Lean = 30f, Sharpness = 18f };
                case FigureAction.Cast: return new FigurePose { ArmPitch = -112f, ArmYaw = 0f, BladePitch = 55f, Lean = 6f, Sharpness = 9f };
                case FigureAction.Drink: return new FigurePose { ArmPitch = -18f, ArmYaw = 6f, BladePitch = -20f, Lean = -9f, Sharpness = 9f };
                case FigureAction.Stagger: return new FigurePose { ArmPitch = 28f, ArmYaw = 26f, BladePitch = -25f, Lean = -24f, Sharpness = 14f };
                case FigureAction.Dead: return new FigurePose { ArmPitch = 18f, ArmYaw = 40f, BladePitch = -30f, Lean = -88f, Sharpness = 5f };
                default: return new FigurePose { ArmPitch = -24f, ArmYaw = 0f, BladePitch = 8f, Lean = 0f, Sharpness = 8f };
            }
        }

        public static FigureAction From(PlayerStateId state)
        {
            switch (state)
            {
                case PlayerStateId.AttackLight:
                case PlayerStateId.AttackHeavy:
                case PlayerStateId.Skill: return FigureAction.Windup; // نافذة الضرر تنقلها إلى Strike
                case PlayerStateId.Block: return FigureAction.Block;
                case PlayerStateId.Dodge: return FigureAction.Dodge;
                case PlayerStateId.Cast: return FigureAction.Cast;
                case PlayerStateId.Drink: return FigureAction.Drink;
                case PlayerStateId.Stagger: return FigureAction.Stagger;
                case PlayerStateId.Death: return FigureAction.Dead;
                default: return FigureAction.Idle;
            }
        }

        public static FigureAction From(EnemyStateId state)
        {
            switch (state)
            {
                case EnemyStateId.AttackWindup: return FigureAction.Windup;
                case EnemyStateId.AttackActive: return FigureAction.Strike;
                case EnemyStateId.AttackRecovery: return FigureAction.Recover;
                case EnemyStateId.Stagger: return FigureAction.Stagger;
                case EnemyStateId.Dead: return FigureAction.Dead;
                default: return FigureAction.Idle;
            }
        }

        public static FigureAction From(BossStateId state)
        {
            switch (state)
            {
                case BossStateId.Windup:
                case BossStateId.Active: return FigureAction.Windup;
                case BossStateId.Recovery: return FigureAction.Recover;
                case BossStateId.Stagger: return FigureAction.Stagger;
                case BossStateId.Dead: return FigureAction.Dead;
                default: return FigureAction.Idle;
            }
        }

        public static FigureAction From(EchoStateId state)
        {
            switch (state)
            {
                case EchoStateId.Windup:
                case EchoStateId.Active: return FigureAction.Windup;
                case EchoStateId.Recovery: return FigureAction.Recover;
                case EchoStateId.Stagger: return FigureAction.Stagger;
                case EchoStateId.Dead: return FigureAction.Dead;
                default: return FigureAction.Idle;
            }
        }

        public static FigureAction From(KnightStateId state)
        {
            switch (state)
            {
                case KnightStateId.Windup:
                case KnightStateId.Active: return FigureAction.Windup;
                case KnightStateId.Recovery: return FigureAction.Recover;
                case KnightStateId.Stagger: return FigureAction.Stagger;
                case KnightStateId.Dead: return FigureAction.Dead;
                default: return FigureAction.Idle;
            }
        }

        public static SwingStyle KnightSwing(KnightAttack attack)
        {
            switch (attack)
            {
                case KnightAttack.Charge:
                case KnightAttack.Thrust: return SwingStyle.Thrust;
                case KnightAttack.Sweep: return SwingStyle.Slash;
                default: return SwingStyle.Heavy; // الدوس والضربة المتأخرة: رمح مرفوع
            }
        }

        // المشي: زاوية تأرجح الساق بدلالة المسافة المقطوعة والسرعة.
        public static float LegSwing(float distanceWalked, float speed) =>
            Mathf.Sin(distanceWalked * 2.4f) * Mathf.Clamp01(speed / 4f) * 38f;
    }
}
