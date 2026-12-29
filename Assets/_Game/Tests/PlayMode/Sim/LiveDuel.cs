using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using SoulsGame.Combat;
using SoulsGame.Core;
using SoulsGame.Data;
using SoulsGame.Enemies;
using SoulsGame.Player;
using SoulsGame.Progression;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SoulsGame.Tests.Sim
{
    // لاعب آلي يقاتل الزعماء داخل اللعبة الحية عبر يد تحكم افتراضية: نفس الأزرار
    // والحركة والتصادم التي يعيشها اللاعب. يخطئ كالبشر بقدر مهارته، بعشوائية مثبتة.
    public class LiveDuel : MonoBehaviour
    {
        public class Skill
        {
            public string Name;
            public float Jitter;   // انحراف توقيت التفادي (ث)
            public float Miss;     // احتمال ألا يقرأ الضربة أصلاً
            public float Greed;    // احتمال ضربة إضافية لا وقت لها
            public float React;    // تأخر الرد بالهجوم (ث)
        }

        public static readonly Skill New = new Skill { Name = "new", Jitter = 0.13f, Miss = 0.35f, Greed = 0.35f, React = 0.35f };
        public static readonly Skill Average = new Skill { Name = "average", Jitter = 0.09f, Miss = 0.18f, Greed = 0.18f, React = 0.25f };
        public static readonly Skill Good = new Skill { Name = "good", Jitter = 0.055f, Miss = 0.07f, Greed = 0.06f, React = 0.18f };

        public class Result
        {
            public string Boss, Skill, Weapon, Trace;
            public bool Won, TimedOut;
            public float Seconds, BossLeft, LongestLull;
            public int Hits, Landed, Staggers, Flasks;
            public Dictionary<string, (int used, int hit)> Moves = new Dictionary<string, (int, int)>();

            public override string ToString() =>
                $"{Boss,-13} {Skill,-7} {Weapon,-18} {(Won ? "WIN " : TimedOut ? "TIME" : "loss")} {Seconds,5:0}s boss {BossLeft * 100f,3:0}% taken {Hits,2} dealt {Landed,3} stagger {Staggers} flask {Flasks} lull {LongestLull:0.0} | " +
                string.Join(" ", Moves.Select(m => $"{m.Key} {m.Value.hit}/{m.Value.used}")) + (Trace != null ? " STUCK " + Trace : "");
        }

        public const float TimeCap = 300f;

        public GameBootstrap game;
        public StringBuilder Path; // تتبع اختياري لتشخيص نزال واحد
        public Result Last { get; private set; }
        private Gamepad pad;
        private InputSettings.BackgroundBehavior background;

        public static LiveDuel Create(GameBootstrap game)
        {
            var d = new GameObject("LiveDuel").AddComponent<LiveDuel>();
            d.game = game;
            d.background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            d.pad = InputSystem.AddDevice<Gamepad>("DuelPad");
            foreach (var e in game.AllEnemies) if (e != null) e.gameObject.SetActive(false); // نزال فردي
            return d;
        }

        private void OnDestroy()
        {
            if (pad != null) InputSystem.RemoveDevice(pad);
            InputSystem.settings.backgroundBehavior = background;
        }

        // يرفع اللاعب إلى مستوى معين بتوزيع لاعب عادي: صحة ثم قوة ثم جلد
        public void LevelTo(int level)
        {
            var p = game.Player;
            var plan = new[] { StatId.Vigor, StatId.Strength, StatId.Vigor, StatId.Endurance, StatId.Strength };
            while (p.Progression.Level < level)
            {
                p.Wallet.Add(p.Progression.NextLevelCost);
                p.Progression.TryLevelUp(plan[(p.Progression.Level - 1) % plan.Length], p.Wallet);
            }
            p.ApplyProgression();
        }

        public IEnumerator Fight(BossAvatar boss, Skill skill, WeaponData weapon, ArmorData armor, int seed)
        {
            var player = game.Player;
            var rng = new System.Random(seed);
            float Rand() => (float)rng.NextDouble();
            float Gauss() => Mathf.Sqrt(-2f * Mathf.Log(1f - Rand() * 0.9999f)) * Mathf.Cos(2f * Mathf.PI * Rand());

            boss.ResetFight();
            Release();
            for (int i = 0; i < 70; i++) yield return null; // يهدأ كل التزام سابق
            Vector3 away = boss == game.Boss ? Vector3.back : (Vector3.zero - boss.transform.position);
            away.y = 0f;
            Place(boss.transform.position + away.normalized * 9f, boss.transform.position, boss.transform.position.y - boss.transform.localScale.y);
            player.AcquireWeapon(weapon);
            player.AcquireArmor(armor);
            player.Damageable.ResetToFull();
            player.Stamina.ResetToFull();
            player.Focus.ResetToFull();
            player.Brain.Flask.Refill();
            yield return null;

            var r = Last = new Result { Boss = AudioId(boss), Skill = skill.Name, Weapon = weapon.weaponName };
            // نهاية النزال بلا موت فعلي: الموت النهائي للزعيم لا رجعة فيه
            bool won = false, lost = false;
            float clock = 0f, stateAt = 0f, lastContact = 0f;
            float lead = 0.25f;
            int planned = -1, dodged = -1;
            bool skip = false;
            Func<DamagePacket, DamagePacket> bossBefore = boss.Damageable.DamageTransform, playerBefore = player.Damageable.DamageTransform;
            boss.Damageable.DamageTransform = k =>
            {
                if (k.HealthDamage < boss.Damageable.Health.Current) return k;
                won = true;
                return new DamagePacket(boss.Damageable.Health.Current - 1f, 0f, k.SourcePosition, k.IsEffect);
            };
            player.Damageable.DamageTransform = k =>
            {
                k = playerBefore != null ? playerBefore(k) : k;
                if (k.HealthDamage < player.Damageable.Health.Current) return k;
                lost = true;
                return new DamagePacket(player.Damageable.Health.Current - 1f, 0f, k.SourcePosition, k.IsEffect);
            };
            string moveName = "";
            string trace = null;
            void OnState(BossStateId s)
            {
                stateAt = clock;
                if (s == BossStateId.Windup)
                {
                    moveName = boss.Brain.CurrentAttack.ToString();
                    r.Moves.TryGetValue(moveName, out var m);
                    r.Moves[moveName] = (m.used + 1, m.hit);
                    planned = dodged = -1;
                }
                if (s == BossStateId.Stagger) r.Staggers++;
            }
            void OnHurt(DamagePacket k)
            {
                r.Hits++;
                Path?.AppendLine($"HURT {moveName} at {clock - stateAt:0.00} in {boss.Brain.CurrentState} player {player.Brain.CurrentState} dodged {dodged} skip {skip} lead {lead:0.00} dist {(boss.transform.position - player.transform.position).magnitude:0.0} stamina {player.Stamina.Current:0}");
                lastContact = clock;
                if (r.Moves.TryGetValue(moveName, out var m)) r.Moves[moveName] = (m.used, m.hit + 1);
            }
            void OnDealt(DamagePacket k) { r.Landed++; r.LongestLull = Mathf.Max(r.LongestLull, clock - lastContact); lastContact = clock; }
            boss.Brain.StateChanged += OnState;
            player.Damageable.Damaged += OnHurt;
            boss.Damageable.Damaged += OnDealt;
            if (boss == game.Boss) boss.BeginFight();

            float lightAt = 0f, side = 1f;
            while (!won && !lost && clock < TimeCap)
            {
                yield return null;
                clock += Time.deltaTime;
                if (Path != null && Time.frameCount % 15 == 0)
                    Path.AppendLine($"{clock:0.0} p {player.transform.position} {player.Brain.CurrentState} lock {player.lockOn.IsLocked} cam {player.cameraRig.transform.eulerAngles.y:0} b {boss.transform.position} {boss.Brain.CurrentState} {boss.Brain.CurrentMove.Attack}");
                if (clock - lastContact > 25f && trace == null)
                    trace = $"player {player.transform.position} {player.Brain.CurrentState} boss {boss.transform.position} {boss.Brain.CurrentState} {boss.Brain.CurrentMove.Attack}";
                var brain = boss.Brain;
                var state = brain.CurrentState;
                var move = brain.CurrentMove;
                var w = player.Brain.CurrentWeapon;
                Vector3 to = boss.transform.position - player.transform.position; to.y = 0f;
                float dist = to.magnitude, gap = dist - 0.5f * boss.transform.localScale.x;
                Vector3 dir = to / Mathf.Max(0.01f, dist);
                float inState = clock - stateAt;

                Vector3 walk = Vector3.zero;
                bool dodge = false, light = false, sprint = false;
                bool lockOn = !player.lockOn.IsLocked && dist < 14f && Time.frameCount % 12 == 0;
                if (lockOn) Aim(dir);

                // الضربة القادمة: أي نافذة لم تُفتح بعد، ومتى تصل إلى اللاعب
                float eta = float.MaxValue;
                int hit = -1;
                if (state == BossStateId.Windup || state == BossStateId.Active)
                {
                    for (int i = 0; i < move.Windows.Length; i++)
                    {
                        float t = move.Windows[i].open + (state == BossStateId.Windup ? brain.WindupTime : 0f) - inState + Travel(move, dist);
                        if (i <= dodged || t < 0.02f) continue;
                        eta = t; hit = i; break;
                    }
                }
                if (hit >= 0 && hit != planned)
                {
                    planned = hit;
                    skip = Rand() < skill.Miss;
                    lead = 0.25f + Gauss() * skill.Jitter;
                    side = Rand() < 0.5f ? -1f : 1f;
                }

                if (hit >= 0)
                {
                    bool canEscape = move.Radius > 0f && dist + PlayerMotor.DodgeDistance * 0.8f > move.Radius;
                    Vector3 across = Vector3.Cross(Vector3.up, dir) * side;
                    walk = canEscape ? -dir : across;
                    if (!skip && eta <= lead) { dodge = true; dodged = hit; }
                    // لا يقف في الدائرة منتظراً
                    else if (move.Radius <= 0f) walk = Vector3.zero;
                }
                else
                {
                    float ideal = w.reach * 0.75f + 0.3f;
                    if (gap > ideal) { walk = dir; sprint = dist > 7f; }
                    bool open = state == BossStateId.Recovery || state == BossStateId.Stagger;
                    float left = state == BossStateId.Recovery ? brain.RecoveryTime - inState : 0.8f - inState;
                    float soonest = left + 0.15f; // أقصر إعلان ناقص مهلة التفادي
                    bool safe = soonest > w.light.cancelWindowStart;
                    if (open && inState > skill.React && gap <= w.reach - 0.05f && clock > lightAt)
                    {
                        bool stamina = player.Stamina.Current > w.lightStaminaCost + player.stats.dodgeStaminaCost;
                        if ((safe && stamina) || Rand() < skill.Greed * 0.25f) { light = true; }
                        lightAt = clock + 0.1f;
                    }
                }
                // يشرب حين يهبط تحت النصف وأمامه فرصة؛ المبتدئ يشرب مذعوراً في أي وقت
                float hp = player.Damageable.Health.Current / player.Damageable.Health.Max;
                bool calm = state == BossStateId.Recovery ? brain.RecoveryTime - inState > 0.75f : state == BossStateId.Stagger || dist > 8f;
                bool drink = hp < 0.45f && player.Brain.Flask.Charges > 0 && player.Brain.CurrentState == PlayerStateId.Locomotion
                    && Time.frameCount % 4 == 0 && (calm || (hp < 0.3f && Rand() < skill.Greed * 0.1f));
                if (drink) { light = false; dodge = false; }
                Send(walk, dodge, light, lockOn, sprint, drink);
            }

            boss.Brain.StateChanged -= OnState;
            player.Damageable.Damaged -= OnHurt;
            boss.Damageable.Damaged -= OnDealt;
            r.Trace = trace; r.Won = won; r.Flasks = player.Brain.Flask.Max - player.Brain.Flask.Charges; r.TimedOut = !won && !lost; r.Seconds = clock;
            r.BossLeft = boss.Damageable.Health.Current / boss.Damageable.Health.Max;
            // الزعيم أولاً: ضربة ثانية في الإطار نفسه لا تقتل بعد رفع الحماية
            boss.ResetFight();
            player.Damageable.ResetToFull();
            boss.Damageable.DamageTransform = bossBefore;
            player.Damageable.DamageTransform = playerBefore;
            Release();
        }

        // زمن وصول الأذى بعد فتح النافذة: القذيفة تطير والاندفاعة تقطع المسافة
        private static float Travel(BossMove move, float dist)
        {
            if (move.Projectiles > 0) return Mathf.Max(0f, dist - 2f) / move.ProjectileSpeed;
            if (move.Attack == BossAttack.Charge) return Mathf.Clamp((dist - 4f) / (move.Dash / move.ActivePhase), 0f, 0.4f);
            return 0f;
        }

        public static string AudioId(BossAvatar b) => b.profile != null ? b.profile.Id : BossLibrary.Warden;

        private void Place(Vector3 at, Vector3 look, float floor)
        {
            var p = game.Player;
            var body = p.GetComponent<CharacterController>();
            body.enabled = false;
            at.y = Mathf.Max(World.WorldHeightmap.GetHeight(at.x, at.z), floor) + 1.2f;
            p.transform.position = at;
            look.y = at.y;
            p.transform.rotation = Quaternion.LookRotation(look - at);
            body.enabled = true;
            Aim((look - at).normalized);
        }

        private static readonly FieldInfo Yaw = typeof(ThirdPersonCamera).GetField("yaw", BindingFlags.NonPublic | BindingFlags.Instance);

        private void Aim(Vector3 dir)
        {
            Yaw?.SetValue(game.Player.cameraRig, Quaternion.LookRotation(dir).eulerAngles.y);
            game.Player.cameraRig.transform.rotation = Quaternion.LookRotation(dir);
        }

        private void Release() => InputSystem.QueueStateEvent(pad, new GamepadState());

        private void Send(Vector3 walk, bool dodge, bool light, bool lockOn, bool sprint, bool drink)
        {
            var cam = game.Player.GetComponent<PlayerMotor>().cameraTransform;
            Vector3 f = cam.forward, r = cam.right;
            f.y = r.y = 0f;
            var s = new GamepadState { leftStick = new Vector2(Vector3.Dot(walk, r.normalized), Vector3.Dot(walk, f.normalized)) };
            if (dodge) s = s.WithButton(GamepadButton.East);
            if (light) s = s.WithButton(GamepadButton.RightShoulder);
            if (lockOn) s = s.WithButton(GamepadButton.RightStick);
            if (drink) s = s.WithButton(GamepadButton.DpadUp);
            if (sprint) s = s.WithButton(GamepadButton.LeftStick);
            InputSystem.QueueStateEvent(pad, s);
        }

        // ---- الجدول: أين يُتوقع اللاعب حين يصل لكل زعيم ----
        public static readonly (string id, int level, Func<WeaponData> weapon, Func<ArmorData> armor)[] Journey =
        {
            (BossLibrary.Warden, 7, GearLibrary.Longsword, GearLibrary.Cloth),
            (BossLibrary.GoblinKing, 15, GearLibrary.Longsword, GearLibrary.Leather),
            (BossLibrary.Eyeless, 17, GearLibrary.Katana, GearLibrary.Leather),
            (BossLibrary.Colossus, 25, GearLibrary.GrakhCleaver, GearLibrary.Leather),
            (BossLibrary.DrownedKnight, 28, GearLibrary.GrakhCleaver, GearLibrary.Leather),
            (BossLibrary.BoneKing, 31, GearLibrary.InfernalBlade, GearLibrary.Leather),
            (BossLibrary.Rotroot, 38, GearLibrary.MoonlightElegy, GearLibrary.Leather),
            (BossLibrary.Sovereign, 45, GearLibrary.MoonlightElegy, GearLibrary.Leather),
        };

        public IEnumerator Campaign(Skill[] skills, int seeds, StringBuilder report, Action done, string only = null)
        {
            foreach (var step in Journey)
            {
                LevelTo(step.level);
                if (only != null && !only.Contains(step.id)) continue;
                var boss = game.Loop.AllBosses().First(b => AudioId(b) == step.id);
                foreach (var skill in skills)
                    for (int s = 0; s < seeds; s++)
                    {
                        yield return Fight(boss, skill, step.weapon(), step.armor(), 1000 + s * 77);
                        report.AppendLine(Last.ToString());
                    }
            }
            done?.Invoke();
        }
    }
}
