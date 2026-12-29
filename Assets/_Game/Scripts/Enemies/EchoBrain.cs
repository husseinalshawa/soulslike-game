using System;

namespace SoulsGame.Enemies
{
    public enum EchoAttack { Slash, Thrust, Wave }

    public enum EchoStateId { Dormant, Approach, Windup, Active, Recovery, Stagger, Dead }

    // عقل «صدى الجوقة»: مبارز رشيق نقيض الحارس — إعلانات قصيرة ونوافذ عقاب
    // ضيقة، وعند نصف الصحة يدخل الطور الثاني: ترنح هدية ثم ×0.8 على
    // الإعلان/الاستراحة وموجة جرس تُفرض كل ثالث هجمة. منطق خالص.
    public class EchoBrain
    {
        private struct AttackDef
        {
            public float Windup;
            public float ActivePhase;
            public (float open, float close)[] Windows;
            public float Recovery;
            public float MaxRange;
        }

        // الطعنتان متقاربتان (0 و0.22) كي تغطيهما حصانة تدحرجة واحدة
        // موقوتة بإتقان — حكم موازنة مسجل (الأصل 0.35 كان غير قابل للتفادي)
        private static readonly AttackDef Slash = new AttackDef
        {
            Windup = 0.45f, ActivePhase = 0.4f,
            Windows = new[] { (0f, 0.15f), (0.22f, 0.37f) },
            Recovery = 0.9f, MaxRange = 2.5f
        };
        private static readonly AttackDef Thrust = new AttackDef
        {
            Windup = 0.6f, ActivePhase = 0.2f,
            Windows = new[] { (0f, 0.2f) },
            Recovery = 1.1f, MaxRange = 6f
        };
        private static readonly AttackDef Wave = new AttackDef
        {
            Windup = 0.8f, ActivePhase = 0.2f,
            Windows = new[] { (0f, 0.2f) },
            Recovery = 1.3f, MaxRange = 5f
        };

        private const float StaggerDuration = 0.8f;
        private const float GiftStaggerDuration = 1.0f; // هدية تحول الطور
        private const int WaveEvery = 3;
        private const float PhaseTwoHealthRatio = 0.5f;
        private const float PhaseTwoTimingScale = 0.8f;

        private float stateTime;
        private float currentStaggerDuration = StaggerDuration;
        private int attacksSinceWave;
        private int windowIndex;
        private bool windowOpen;

        public EchoStateId CurrentState { get; private set; } = EchoStateId.Dormant;
        public EchoAttack CurrentAttack { get; private set; }
        public bool PhaseTwo { get; private set; }

        public event Action<EchoStateId> StateChanged;
        public event Action<EchoAttack> AttackChosen;
        public event Action<EchoAttack> HitboxOpen;
        public event Action HitboxClose;
        public event Action StaggerEnded;
        public event Action PhaseChanged;

        // ×0.8 على الإعلان والاستراحة فقط — نوافذ الضرر مطلقة.
        private float TimingScale => PhaseTwo ? PhaseTwoTimingScale : 1f;

        private AttackDef Current => CurrentAttack switch
        {
            EchoAttack.Slash => Slash,
            EchoAttack.Thrust => Thrust,
            _ => Wave
        };

        public void Activate()
        {
            if (CurrentState == EchoStateId.Dormant)
                Enter(EchoStateId.Approach);
        }

        public void ResetFight()
        {
            CloseWindowIfOpen();
            PhaseTwo = false;
            attacksSinceWave = 0;
            currentStaggerDuration = StaggerDuration;
            Enter(EchoStateId.Dormant);
        }

        public void NotifyPoiseBroken()
        {
            if (CurrentState == EchoStateId.Dead || CurrentState == EchoStateId.Dormant)
                return;
            // ترنح أطول قائم (هدية التحول): كسر التوازن من الضربة نفسها لا يقصّره
            if (CurrentState == EchoStateId.Stagger &&
                currentStaggerDuration - stateTime > StaggerDuration)
                return;
            CloseWindowIfOpen();
            currentStaggerDuration = StaggerDuration;
            Enter(EchoStateId.Stagger);
        }

        public void NotifyDied()
        {
            CloseWindowIfOpen();
            Enter(EchoStateId.Dead);
        }

        // الغلاف يبلغ نسبة الصحة بعد كل ضربة — أول هبوط ≤ 50% يشعل الطور الثاني.
        public void NotifyHealthRatio(float ratio)
        {
            if (PhaseTwo || ratio > PhaseTwoHealthRatio)
                return;
            if (CurrentState == EchoStateId.Dormant || CurrentState == EchoStateId.Dead)
                return;
            PhaseTwo = true;
            attacksSinceWave = 0; // عدّ «كل ثالثة» يبدأ من التحول نفسه
            CloseWindowIfOpen();
            PhaseChanged?.Invoke();
            currentStaggerDuration = GiftStaggerDuration;
            Enter(EchoStateId.Stagger);
        }

        public void Tick(float deltaTime, float distanceToPlayer)
        {
            stateTime += deltaTime;

            switch (CurrentState)
            {
                case EchoStateId.Approach:
                    ChooseAttack(distanceToPlayer);
                    break;

                case EchoStateId.Windup:
                    if (stateTime >= Current.Windup * TimingScale)
                        Enter(EchoStateId.Active);
                    break;

                case EchoStateId.Active:
                    TickActive();
                    break;

                case EchoStateId.Recovery:
                    if (stateTime >= Current.Recovery * TimingScale)
                        Enter(EchoStateId.Approach);
                    break;

                case EchoStateId.Stagger:
                    if (stateTime >= currentStaggerDuration)
                    {
                        currentStaggerDuration = StaggerDuration;
                        Enter(EchoStateId.Approach);
                        StaggerEnded?.Invoke();
                    }
                    break;
            }
        }

        private void ChooseAttack(float distance)
        {
            if (PhaseTwo && attacksSinceWave >= WaveEvery - 1 && distance <= Wave.MaxRange)
            {
                attacksSinceWave = 0;
                Begin(EchoAttack.Wave);
            }
            else if (distance <= Slash.MaxRange)
            {
                attacksSinceWave++;
                Begin(EchoAttack.Slash);
            }
            else if (distance <= Thrust.MaxRange)
            {
                attacksSinceWave++;
                Begin(EchoAttack.Thrust);
            }
            // أبعد من 6م: يواصل الاقتراب (الغلاف يحركه)
        }

        private void Begin(EchoAttack attack)
        {
            CurrentAttack = attack;
            AttackChosen?.Invoke(attack);
            Enter(EchoStateId.Windup);
        }

        private void TickActive()
        {
            var def = Current;

            if (!windowOpen && windowIndex < def.Windows.Length &&
                stateTime >= def.Windows[windowIndex].open)
            {
                windowOpen = true;
                HitboxOpen?.Invoke(CurrentAttack);
            }
            if (windowOpen && stateTime >= def.Windows[windowIndex].close)
            {
                windowOpen = false;
                windowIndex++;
                HitboxClose?.Invoke();
            }
            if (stateTime >= def.ActivePhase && !windowOpen && windowIndex >= def.Windows.Length)
                Enter(EchoStateId.Recovery);
        }

        private void CloseWindowIfOpen()
        {
            if (windowOpen)
            {
                windowOpen = false;
                HitboxClose?.Invoke();
            }
        }

        private void Enter(EchoStateId next)
        {
            CurrentState = next;
            stateTime = 0f;
            windowIndex = 0;
            windowOpen = false;
            StateChanged?.Invoke(next);
        }
    }
}
