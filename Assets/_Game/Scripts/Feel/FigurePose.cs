using SoulsGame.Enemies;
using SoulsGame.Player;
using UnityEngine;

namespace SoulsGame.Feel
{
    public enum FigureAction { Idle, Windup, Strike, Recover, Block, Dodge, Cast, Stagger, Dead }

    // وضعيات الهيئة: زوايا الذراع والسلاح وميل الجسد لكل فعل، وسرعة الانتقال إليها.
    // منطق خالص يترجم حالات العقول الأربعة — الهيئة لا تقرر شيئاً في القتال.
    public struct FigurePose
    {
        public float ArmPitch;   // سالب = الذراع ترتفع للأمام ثم فوق الرأس
        public float ArmYaw;
        public float BladePitch; // موجب = النصل يرتفع عن امتداد الساعد
        public float Lean;       // موجب = الجسد يميل للأمام
        public float Sharpness;  // سرعة الالتحاق بالوضعية (1/ث)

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

        // المشي: زاوية تأرجح الساق بدلالة المسافة المقطوعة والسرعة.
        public static float LegSwing(float distanceWalked, float speed) =>
            Mathf.Sin(distanceWalked * 2.4f) * Mathf.Clamp01(speed / 4f) * 38f;
    }
}
