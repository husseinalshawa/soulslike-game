using System;
using System.Collections.Generic;

namespace SoulsGame.Enemies
{
    public enum BossAttack { Smash, Sweep, Slam, Charge, Volley, Nova, Leap }

    public enum BossStateId { Dormant, Approach, Windup, Active, Recovery, Stagger, Dead }

    // عقل الزعماء. بلا ملف (profile) هو «حارس الساحة» الأصلي بجدوله المثبت
    // بالمواصفة: الضربة الأرضية تُفرض دورياً حتى لا يكون الالتصاق آمناً.
    // بملف: يختار من جدول الزعيم الهجمة الصالحة للمسافة الأقدم استعمالاً،
    // ويدخل مرحلة غضب أسرع عند حد الصحة.
    public class BossBrain
    {
        public static readonly BossMove Smash = new BossMove
        {
            Attack = BossAttack.Smash, Windup = 0.9f, ActivePhase = 0.25f, Windows = new[] { (0f, 0.25f) },
            Recovery = 1.6f, MaxRange = 3f, Damage = 40f, Poise = 40f
        };
        public static readonly BossMove Sweep = new BossMove
        {
            Attack = BossAttack.Sweep, Windup = 0.7f, ActivePhase = 0.9f, Windows = new[] { (0f, 0.2f), (0.5f, 0.7f) },
            Recovery = 1.2f, MaxRange = 4f, Damage = 25f, Poise = 25f
        };
        public static readonly BossMove Slam = new BossMove
        {
            Attack = BossAttack.Slam, Windup = 1.1f, ActivePhase = 0.2f, Windows = new[] { (0f, 0.2f) },
            Recovery = 1.4f, MaxRange = 2.5f, Damage = 35f, Poise = 30f, Radius = 4f
        };

        private const float StaggerDuration = 0.8f;
        private const float RoarDuration = 1.2f; // لحظة الغضب: توقف مقروء قبل المرحلة الثانية
        private const int SlamEvery = 3;

        private readonly BossProfile profile;
        private readonly Dictionary<BossMove, int> lastUsed = new Dictionary<BossMove, int>();

        private float stateTime;
        private int normalAttacksSinceSlam;
        private int attackCounter;
        private int windowIndex;
        private bool windowOpen;
        private bool phaseTwoPending;
        private float staggerFor = StaggerDuration;

        public BossBrain(BossProfile profile = null) => this.profile = profile;

        public BossStateId CurrentState { get; private set; } = BossStateId.Dormant;
        public BossAttack CurrentAttack => CurrentMove.Attack;
        public BossMove CurrentMove { get; private set; } = Smash;
        public int Phase { get; private set; } = 1;

        // توقيت الهجمة الجارية بعد أثر المرحلة — تقرؤه طبقة العرض لضبط الحركة
        public float WindupTime => CurrentMove.Windup * Tempo;
        public float RecoveryTime => CurrentMove.Recovery * Tempo;
        public float DamageMultiplier => Phase == 2 && profile != null ? profile.PhaseTwoDamage : 1f;
        private float Tempo => Phase == 2 && profile != null ? profile.PhaseTwoTempo : 1f;

        public event Action<BossStateId> StateChanged;
        public event Action<BossAttack> AttackChosen;
        public event Action<BossAttack> HitboxOpen;
        public event Action HitboxClose;
        public event Action StaggerEnded;
        public event Action PhaseTwoStarted;

        public void Activate()
        {
            if (CurrentState == BossStateId.Dormant)
                Enter(BossStateId.Approach);
        }

        public void ResetFight()
        {
            CloseWindowIfOpen();
            normalAttacksSinceSlam = 0;
            attackCounter = 0;
            lastUsed.Clear();
            Phase = 1;
            phaseTwoPending = false;
            Enter(BossStateId.Dormant);
        }

        public void NotifyPoiseBroken()
        {
            if (CurrentState == BossStateId.Dead || CurrentState == BossStateId.Dormant)
                return;
            CloseWindowIfOpen();
            staggerFor = StaggerDuration;
            Enter(BossStateId.Stagger);
        }

        // الغضب لا يقطع ضربة معلنة: يُؤجَّل إلى أول لحظة تقدم.
        public void NotifyHealth(float fraction)
        {
            if (profile == null || Phase == 2 || CurrentState == BossStateId.Dead ||
                CurrentState == BossStateId.Dormant)
                return;
            if (fraction <= profile.PhaseTwoAt)
                phaseTwoPending = true;
        }

        public void NotifyDied()
        {
            CloseWindowIfOpen();
            Enter(BossStateId.Dead);
        }

        public void Tick(float deltaTime, float distanceToPlayer)
        {
            stateTime += deltaTime;

            switch (CurrentState)
            {
                case BossStateId.Approach:
                    if (phaseTwoPending)
                    {
                        phaseTwoPending = false;
                        Phase = 2;
                        staggerFor = RoarDuration;
                        Enter(BossStateId.Stagger);
                        PhaseTwoStarted?.Invoke();
                        break;
                    }
                    ChooseAttack(distanceToPlayer);
                    break;

                case BossStateId.Windup:
                    if (stateTime >= WindupTime)
                        Enter(BossStateId.Active);
                    break;

                case BossStateId.Active:
                    TickActive();
                    break;

                case BossStateId.Recovery:
                    if (stateTime >= RecoveryTime)
                        Enter(BossStateId.Approach);
                    break;

                case BossStateId.Stagger:
                    if (stateTime >= staggerFor)
                    {
                        Enter(BossStateId.Approach);
                        StaggerEnded?.Invoke();
                    }
                    break;
            }
        }

        private void ChooseAttack(float distance)
        {
            if (profile != null)
            {
                ChooseFromProfile(distance);
                return;
            }

            if (normalAttacksSinceSlam >= SlamEvery && distance <= Slam.MaxRange)
            {
                normalAttacksSinceSlam = 0;
                Begin(Slam);
            }
            else if (distance <= Smash.MaxRange)
            {
                normalAttacksSinceSlam++;
                Begin(Smash);
            }
            else if (distance <= Sweep.MaxRange)
            {
                normalAttacksSinceSlam++;
                Begin(Sweep);
            }
            // أبعد من 4م: يواصل التقدم (الغلاف يمشي به نحو اللاعب)
        }

        // الأقدم استعمالاً بين الصالح للمسافة — تنوع بلا عشوائية (قابل للاختبار).
        // الهجمات البعيدة لا تتكرر متتالية: بعدها يجب أن يقترب.
        private void ChooseFromProfile(float distance)
        {
            BossMove best = null;
            int bestUsed = int.MaxValue;
            foreach (var move in profile.Moves)
            {
                if (move.PhaseTwoOnly && Phase < 2) continue;
                if (distance < move.MinRange || distance > move.MaxRange) continue;
                int used = lastUsed.TryGetValue(move, out int at) ? at : 0;
                if (move.MinRange > 0f && used > 0 && attackCounter - used < 1) continue;
                if (used < bestUsed) { bestUsed = used; best = move; }
            }
            if (best == null)
                return;
            attackCounter++;
            lastUsed[best] = attackCounter;
            Begin(best);
        }

        private void Begin(BossMove move)
        {
            CurrentMove = move;
            AttackChosen?.Invoke(move.Attack);
            Enter(BossStateId.Windup);
        }

        private void TickActive()
        {
            var def = CurrentMove;

            if (!windowOpen && windowIndex < def.Windows.Length && stateTime >= def.Windows[windowIndex].open)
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
                Enter(BossStateId.Recovery);
        }

        private void CloseWindowIfOpen()
        {
            if (windowOpen)
            {
                windowOpen = false;
                HitboxClose?.Invoke();
            }
        }

        private void Enter(BossStateId next)
        {
            CurrentState = next;
            stateTime = 0f;
            windowIndex = 0;
            windowOpen = false;
            StateChanged?.Invoke(next);
        }
    }
}
