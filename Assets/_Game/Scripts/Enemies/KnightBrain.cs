using System;

namespace SoulsGame.Enemies
{
    public enum KnightAttack { Charge, Trample, Sweep, Thrust, Delayed }

    public enum KnightStateId { Dormant, Approach, Retreat, Windup, Active, Recovery, Stagger, Dead }

    // عقل «فارس الرماد»: راكباً ينقضّ من بعيد ويدوس من يلتصق به ثم يبتعد ليعود؛
    // وعند نصف الصحة يسقط حصانه (ترنح هدية) فيقاتل راجلاً بثلاث ضربات، ثالثتها
    // متأخرة تعاقب من يتفادى مبكراً. منطق خالص — الغلاف يبلغه بما جرى في الحركة.
    public class KnightBrain
    {
        public readonly struct AttackDef
        {
            public readonly float Windup, Active, Recovery, MaxRange, Damage, Poise;

            public AttackDef(float windup, float active, float recovery, float maxRange, float damage, float poise)
            {
                Windup = windup; Active = active; Recovery = recovery;
                MaxRange = maxRange; Damage = damage; Poise = poise;
            }
        }

        // جدول المواصفة §فارس الرماد
        public static AttackDef Def(KnightAttack attack) => attack switch
        {
            KnightAttack.Charge => new AttackDef(0.9f, 1.4f, 2.0f, float.MaxValue, 40f, 40f),
            KnightAttack.Trample => new AttackDef(0.7f, 0.2f, 1.3f, 3.8f, 30f, 30f),
            KnightAttack.Sweep => new AttackDef(0.55f, 0.25f, 1.0f, 2.8f, 28f, 20f),
            KnightAttack.Thrust => new AttackDef(0.65f, 0.25f, 1.1f, 5f, 35f, 30f),
            _ => new AttackDef(1.35f, 0.25f, 1.5f, 3.2f, 45f, 40f)
        };

        public const float ChargeSpeed = 15f;
        public const float FallDuration = 1.8f;
        public const float StaggerDuration = 0.8f;
        private const float ChargeFollowThrough = 0.3f;
        private const float ChargeFrom = 8f;
        private const float RetreatFarEnough = 12f;
        private const float RetreatLimit = 1.8f;
        private const float PhaseTwoHealthRatio = 0.5f;
        private const int DelayedEvery = 3;

        private float stateTime;
        private float activeEnds;
        private float staggerFor = StaggerDuration;
        private bool windowOpen;
        private bool ridingBack; // بعد الدوس: انقضاض لا دوس ثانٍ
        private int sinceDelayed;

        public KnightStateId CurrentState { get; private set; } = KnightStateId.Dormant;
        public KnightAttack CurrentAttack { get; private set; }
        public bool Mounted { get; private set; } = true;

        public event Action<KnightStateId> StateChanged;
        public event Action<KnightAttack> AttackChosen;
        public event Action<KnightAttack> HitboxOpen;
        public event Action HitboxClose;
        public event Action StaggerEnded;
        public event Action PhaseChanged;

        public void Activate()
        {
            if (CurrentState == KnightStateId.Dormant)
                Enter(KnightStateId.Approach);
        }

        public void ResetFight()
        {
            CloseWindow();
            Mounted = true;
            ridingBack = false;
            sinceDelayed = 0;
            staggerFor = StaggerDuration;
            Enter(KnightStateId.Dormant);
        }

        private bool Idle => CurrentState == KnightStateId.Dormant || CurrentState == KnightStateId.Dead;

        public void NotifyPoiseBroken()
        {
            if (Idle || (CurrentState == KnightStateId.Stagger && staggerFor - stateTime > StaggerDuration))
                return; // سقوط الحصان أطول: لا يقصّره كسر توازن
            CloseWindow();
            staggerFor = StaggerDuration;
            Enter(KnightStateId.Stagger);
        }

        public void NotifyDied()
        {
            CloseWindow();
            Enter(KnightStateId.Dead);
        }

        public void NotifyHealthRatio(float ratio)
        {
            if (!Mounted || Idle || ratio > PhaseTwoHealthRatio)
                return;
            Mounted = false;
            sinceDelayed = 0;
            CloseWindow();
            PhaseChanged?.Invoke();
            staggerFor = FallDuration;
            Enter(KnightStateId.Stagger);
        }

        private bool Charging => CurrentState == KnightStateId.Active && CurrentAttack == KnightAttack.Charge;

        // تجاوز اللاعب: يكمل اندفاعه لحظة ثم يستدير
        public void NotifyChargePassed()
        {
            if (Charging)
                activeEnds = Math.Min(activeEnds, stateTime + ChargeFollowThrough);
        }

        public void NotifyChargeBlocked()
        {
            if (!Charging) return;
            CloseWindow();
            Enter(KnightStateId.Recovery);
        }

        public void NotifyRetreatDone()
        {
            if (CurrentState == KnightStateId.Retreat)
                Begin(KnightAttack.Charge);
        }

        public void Tick(float deltaTime, float distanceToPlayer)
        {
            stateTime += deltaTime;
            switch (CurrentState)
            {
                case KnightStateId.Approach:
                    if (Mounted) ChooseMounted(distanceToPlayer);
                    else ChooseOnFoot(distanceToPlayer);
                    break;

                case KnightStateId.Retreat:
                    if (distanceToPlayer >= RetreatFarEnough || stateTime >= RetreatLimit)
                        NotifyRetreatDone();
                    break;

                case KnightStateId.Windup:
                    if (stateTime < Def(CurrentAttack).Windup) break;
                    Enter(KnightStateId.Active);
                    activeEnds = Def(CurrentAttack).Active;
                    windowOpen = true;
                    HitboxOpen?.Invoke(CurrentAttack);
                    break;

                case KnightStateId.Active:
                    if (stateTime < activeEnds) break;
                    CloseWindow();
                    Enter(KnightStateId.Recovery);
                    break;

                case KnightStateId.Recovery:
                    if (stateTime >= Def(CurrentAttack).Recovery)
                        Enter(KnightStateId.Approach);
                    break;

                case KnightStateId.Stagger:
                    if (stateTime < staggerFor) break;
                    Enter(KnightStateId.Approach);
                    StaggerEnded?.Invoke();
                    break;
            }
        }

        private void ChooseMounted(float distance)
        {
            if (distance >= ChargeFrom)
                Begin(KnightAttack.Charge);
            else if (distance <= Def(KnightAttack.Trample).MaxRange - 0.3f && !ridingBack)
            {
                ridingBack = true;
                Begin(KnightAttack.Trample);
            }
            else
                Enter(KnightStateId.Retreat);
        }

        private void ChooseOnFoot(float distance)
        {
            if (distance <= Def(KnightAttack.Delayed).MaxRange && sinceDelayed >= DelayedEvery - 1)
            {
                sinceDelayed = 0;
                Begin(KnightAttack.Delayed);
            }
            else if (distance <= Def(KnightAttack.Sweep).MaxRange)
            {
                sinceDelayed++;
                Begin(KnightAttack.Sweep);
            }
            else if (distance <= Def(KnightAttack.Thrust).MaxRange)
            {
                sinceDelayed++;
                Begin(KnightAttack.Thrust);
            }
        }

        private void Begin(KnightAttack attack)
        {
            CurrentAttack = attack;
            if (attack == KnightAttack.Charge) ridingBack = false;
            AttackChosen?.Invoke(attack);
            Enter(KnightStateId.Windup);
        }

        private void CloseWindow()
        {
            if (!windowOpen) return;
            windowOpen = false;
            HitboxClose?.Invoke();
        }

        private void Enter(KnightStateId next)
        {
            CurrentState = next;
            stateTime = 0f;
            StateChanged?.Invoke(next);
        }
    }
}
