using SoulsGame.Audio;
using SoulsGame.Combat;
using SoulsGame.Data;
using SoulsGame.Enemies;
using SoulsGame.Player;
using UnityEngine;

namespace SoulsGame.Visuals
{
    // القاعدة المشتركة: مشي/سكون من السرعة الفعلية، إصابات، وموت برماد متطاير.
    public abstract class ActorDriver : MonoBehaviour
    {
        protected ActorBody body;
        protected CharacterCatalog catalog;
        protected Vector3 velocity;
        private Vector3 lastPosition;
        private float stepDistance;
        protected float deadFor = -1f;
        private bool burned;

        protected bool Dead => deadFor >= 0f;

        protected void Init(CharacterCatalog c, ActorBody b, Damageable damageable)
        {
            catalog = c; body = b;
            lastPosition = transform.position;
            if (damageable == null) return;
            damageable.Damaged += packet =>
            {
                body.Flash();
                HitSound(packet, damageable.Health.IsDead);
                Vector3 away = transform.position - packet.SourcePosition;
                away.y = 0f;
                if (!packet.IsEffect)
                    Fx.Instance?.Hit(body.Chest - away.normalized * 0.3f, away.normalized, body.Look.fleshy,
                        packet.PoiseDamage >= 35f, body.Look.accent);
                else
                    Fx.Instance?.Burst(body.Chest, Fx.Ember, 5, 1.5f, 0.12f);
            };
        }

        // ---- الصوت ----

        // المادة تحدد صوت الضربة: لحم، درع، عظم، صخر، خشب
        private void HitSound(DamagePacket packet, bool dying)
        {
            if (packet.IsEffect) return; // نبض الحرق والنزف له صوته من السلاح
            bool heavy = packet.PoiseDamage >= 35f;
            float size = Mathf.Clamp(2.1f / body.Look.height, 0.7f, 1.1f);
            Sfx.At("hit." + body.Look.Material, body.Chest, heavy ? 1f : 0.85f, size);
            if (heavy) Sfx.At("hit.heavy", body.Chest, 0.9f, size);
            if (!dying) Pain(heavy);
        }

        protected virtual void Pain(bool heavy)
        {
            if (heavy || Random.value < 0.55f) Cry("hurt", 0.85f);
        }

        // صرخة بصوت هذا الجسد: الأضخم أخفض طبقة
        public void Cry(string what, float volume = 1f, float pitch = 1f) =>
            Sfx.At(body.Look.Voice + "." + what, body.Chest, volume, pitch * Mathf.Clamp(Mathf.Sqrt(1.9f / body.Look.height), 0.75f, 1.08f));

        protected virtual void StepSound(float speed)
        {
            if (body.Look.height > 2.7f) { Sfx.At("step.giant", body.Feet, Mathf.Clamp01(body.Look.height / 4.5f)); return; }
            Sfx.At("step." + GroundMap.Surface(body.Feet), body.Feet, 0.55f + speed * 0.05f, body.Look.fleshy ? 1f : 0.92f);
            if (body.Look.Material == "armor") Sfx.At("step.armor", body.Feet);
        }

        protected CharacterCatalog.Move Own(string id) =>
            System.Array.Find(catalog.FindCharacter(body.Look.character).moves, m => m.id == id);
        protected CharacterCatalog.Move Human(string id) => catalog.FindHumanMove(id);

        protected virtual Quaternion Facing => transform.rotation;

        protected virtual void LateUpdate()
        {
            if (body == null) return;
            float dt = Time.deltaTime;
            if (dt > 0f)
            {
                Vector3 v = (transform.position - lastPosition) / dt;
                v.y = 0f;
                if (v.magnitude > 30f) v = Vector3.zero; // نقل فوري
                velocity = Vector3.Lerp(velocity, v, 1f - Mathf.Exp(-dt * 14f));
            }
            lastPosition = transform.position;
            if (!body.UpdateVisibility()) return;

            if (Dead) TickDeath(dt);
            else TickAlive(dt);
            body.Tick(dt, Facing);
            if (Treads) Footsteps(dt);
        }

        protected abstract void TickAlive(float dt);
        protected virtual float CorpseSeconds => 3.2f;
        protected virtual bool Treads => true;

        protected void Die(CharacterCatalog.Move clip, float seconds)
        {
            deadFor = 0f; burned = false;
            body.Slashing = false;
            body.SetLift(0f);
            if (clip != null) body.Clips.Once(clip, seconds, 0.1f);
            if (body.Look.style != Style.Golem) Sfx.Later("body.fall", body.Feet, seconds * 0.55f, 1f, Mathf.Clamp(1.9f / body.Look.height, 0.6f, 1f));
        }

        protected void Revived()
        {
            if (!Dead) return;
            deadFor = -1f;
            body.Sink = 0f;
            body.SetVisible(true);
        }

        // الجثة تتوهج ثم تتفتت رماداً وجمراً — لا أجساد مكدسة في الساحة
        private void TickDeath(float dt)
        {
            deadFor += dt;
            if (burned) return;
            float t = deadFor - CorpseSeconds;
            if (t > -1.2f) body.Aura(dt, 3f + body.Look.height);
            if (body.Look.style == Style.Golem) body.Sink = Mathf.SmoothStep(0f, body.Look.height * 0.8f, deadFor / CorpseSeconds);
            if (t < 0f) return;
            burned = true;
            Sfx.At("flame.death", body.Feet);
            body.SetVisible(false);
            for (int i = 0; i < 3; i++)
                Fx.Instance?.Burst(body.Feet + Vector3.up * (0.3f + i * 0.3f), body.Look.accent, 18, 2.4f, 0.16f);
        }

        private void Footsteps(float dt)
        {
            float speed = velocity.magnitude;
            if (Dead || speed < 2.5f) return;
            stepDistance += speed * dt;
            if (stepDistance < 1.6f * body.Look.height / 1.9f) return;
            stepDistance = 0f;
            StepSound(speed);
            Fx.Instance?.Puff(body.Feet + Vector3.up * 0.08f, 0.35f * body.Look.height);
        }

        // حركة تنقل بشرية: سكون ← مشي ← هرولة ← عدو، بسرعة تطابق القدم للأرض
        protected void Locomote(CharacterCatalog.Move idle, float direction = 1f)
        {
            float scale = body.Look.height / 1.83f;
            float speed = velocity.magnitude / scale;
            if (speed < 0.25f) { body.Clips.Loop(idle, 1f, 0.25f); return; }
            if (speed < 2.6f) body.Clips.Loop(Human("Walk_Loop"), direction * speed / 1.45f);
            else if (speed < 6.6f) body.Clips.Loop(Human("Jog_Fwd_Loop"), direction * speed / 4.2f);
            else body.Clips.Loop(Human("Sprint_Loop"), direction * speed / 7f);
        }

        protected void LocomoteBeast()
        {
            float speed = velocity.magnitude;
            switch (body.Look.style)
            {
                case Style.Goblin:
                    if (speed < 0.25f) body.Clips.Loop(Own("Idle.000"), 1f);
                    else if (speed < 2.6f) body.Clips.Loop(Own("Walk"), speed / (0.8f * body.Look.height));
                    else body.Clips.Loop(Own("Run"), speed / (2.1f * body.Look.height));
                    break;
                case Style.Golem:
                    if (speed < 0.25f) body.Clips.Loop(Own("idle"), 1f, 0.35f);
                    else body.Clips.Loop(Own("walk"), Mathf.Clamp(speed / 1.6f, 0.6f, 2.4f), 0.35f);
                    break;
                case Style.Treant:
                    if (speed < 0.25f) body.Clips.Loop(Own("Idle"), 1f, 0.35f);
                    else body.Clips.Loop(Own("Walk"), Mathf.Clamp(speed / 1.8f, 0.6f, 2.2f), 0.35f);
                    break;
                default: // زومبي
                    if (speed < 0.25f) body.Clips.Loop(Human("Zombie_Idle_Loop"), 1f);
                    else if (speed < 3f) body.Clips.Loop(Human("Zombie_Walk_Fwd_Loop"), speed / 0.9f);
                    else body.Clips.Loop(Human("Jog_Fwd_Loop"), speed / 3.6f);
                    break;
            }
        }

        protected CharacterCatalog.Move DeathClip()
        {
            switch (body.Look.style)
            {
                case Style.Goblin: return Own("Die");
                case Style.Treant: return Own("Dying");
                case Style.Golem: return Own("idle");
                default: return Human("Death01");
            }
        }
    }

    public class PlayerDriver : ActorDriver
    {
        private PlayerAvatar player;
        private WeaponData shown;
        private int recoverStage;
        private CharacterCatalog.Move recoverMove;
        private float strikeLeft, recoverSeconds;
        private bool busy;

        public static void Attach(CharacterCatalog catalog, PlayerAvatar player, WeaponEffects effects)
        {
            var body = ActorBody.Create(catalog, player.transform, Casting.Hero());
            if (body == null) return;
            var d = player.gameObject.AddComponent<PlayerDriver>();
            d.player = player;
            body.AlwaysAnimate();
            d.Init(catalog, body, player.Damageable);
            player.Brain.StateChanged += d.OnState;
            player.Brain.HitboxOpen += d.OnStrike;
            player.Brain.HitboxClose += () => body.Slashing = false;
            player.Brain.SkillWindowOpen += d.OnSkill;
            player.Brain.SkillWindowClose += () => body.Slashing = false;
            player.Brain.Blocked += () => Sfx.At("block", body.Chest);
            player.Brain.FlaskDrunk += () =>
            {
                Sfx.At("effect.Leech", body.Chest, 1f, 0.85f);
                Sfx.At("spell.buff", body.Chest, 0.5f, 1.15f);
                Fx.Instance?.Burst(body.Chest, new Color(1f, 0.35f, 0.2f), 26, 1.8f, 0.12f);
            };
            player.Brain.FlaskRejected += () => Sfx.Flat("ui.denied");
            player.Brain.GuardBroken += () => Sfx.At("guard.break", body.Chest);
            player.GearChanged += _ => Sfx.At("equip", body.Chest);
            player.Brain.SpellReleased += s =>
            {
                Sfx.At(s.isBuff ? "spell.buff" : "spell.bolt", body.Chest);
                Fx.Instance?.Burst(body.Chest + d.transform.forward * 0.5f, s.isBuff ? Fx.Moon : Fx.Moon * 1.2f, s.isBuff ? 40 : 14, 3f, 0.14f);
            };
            if (effects != null) effects.Applied += d.OnEffect;
        }

        // ثقل السلاح يُسمع: الخنجر يصفر والمطرقة تئن
        private static float WeaponPitch(WeaponData w) => Mathf.Clamp(1.32f - w.light.windup * 1.1f, 0.72f, 1.2f);

        private void OnStrike(AttackType type)
        {
            body.Slashing = true;
            var w = player.Brain.CurrentWeapon;
            Sfx.At(type == AttackType.Heavy ? "swing.heavy" : "swing.light", body.Chest, 1f, WeaponPitch(w));
        }

        protected override void Pain(bool heavy) => Sfx.At("player.hurt", body.Chest, heavy ? 1f : 0.8f);

        // عدو اللاعب يسمع درعه: أوضح من خطى غيره
        protected override void StepSound(float speed)
        {
            Sfx.At("step." + GroundMap.Surface(body.Feet), body.Feet, 0.7f + speed * 0.05f);
            Sfx.At("step.armor", body.Feet, 0.5f + speed * 0.07f);
        }

        private void OnEffect(Damageable target, WeaponEffect effect, bool burst)
        {
            // الحرق والامتصاص نبض خافت؛ والنزف والصقيع ينفجران
            if (burst || effect == WeaponEffect.Burn || effect == WeaponEffect.Leech)
                Sfx.At("effect." + effect, target.transform.position, burst ? 1f : 0.5f);
            Vector3 p = target.transform.position + Vector3.up * 0.3f;
            Color c = effect == WeaponEffect.Bleed ? new Color(0.9f, 0.03f, 0.02f)
                : effect == WeaponEffect.Frost ? Fx.Moon : effect == WeaponEffect.Leech ? new Color(0.9f, 0.15f, 0.25f) : Fx.Ember;
            Fx.Instance?.Burst(p, c, burst ? 45 : 8, burst ? 6f : 2.2f, burst ? 0.26f : 0.13f);
            if (burst) Fx.Instance?.Shockwave(target.transform.position - Vector3.up * target.transform.localScale.y, 2.2f, c, 0.35f);
            if (effect == WeaponEffect.Leech) Fx.Instance?.Burst(body.Chest, c, 6, 1.2f, 0.1f);
        }

        private void OnSkill()
        {
            body.Slashing = true;
            var skill = player.Brain.CurrentSkill;
            if (skill.radius > 0f) Sfx.At("ground.slam", body.Feet);
            else Sfx.At("swing.heavy", body.Chest, 1f, WeaponPitch(player.Brain.CurrentWeapon) * 1.05f);
            if (skill.radius > 0f)
                Fx.Instance?.Slam(body.Feet, skill.radius, player.Brain.CurrentWeapon.effect == WeaponEffect.Burn ? Fx.Ember : Fx.Soul);
            else
                Fx.Instance?.Burst(body.Chest + transform.forward, Fx.Soul, 12, 4f, 0.12f);
        }

        private void OnState(PlayerStateId state)
        {
            if (body == null) return;
            busy = true;
            recoverMove = null;
            if (Dead && state != PlayerStateId.Death) Revived();
            var w = player.Brain.CurrentWeapon;
            switch (state)
            {
                case PlayerStateId.AttackLight:
                {
                    string[] chain = w.comboLength >= 5
                        ? new[] { "Sword_Regular_A", "Sword_Regular_B", "Melee_Hook", "Sword_Regular_A", "Sword_Regular_B", "Sword_Regular_C" }
                        : new[] { "Sword_Regular_A", "Sword_Regular_B", "Sword_Regular_C" };
                    Swing(chain[player.Brain.ComboStep % chain.Length], w.light);
                    break;
                }
                case PlayerStateId.AttackHeavy:
                    Swing("Sword_Attack", w.heavy);
                    break;
                case PlayerStateId.Skill:
                    Swing(w.skill.radius > 0f ? "Sword_Attack" : w.skill.hitCount > 1 ? "Sword_Regular_Combo"
                        : w.skill.dashDistance > 0f ? "Sword_Dash_RM" : "Sword_Regular_C", w.skill.timeline);
                    break;
                case PlayerStateId.Dodge:
                    Sfx.At("dodge", body.Feet);
                    body.Clips.Once(Human("Roll"), PlayerBrain.DodgeDuration * 1.08f, 0.05f);
                    Fx.Instance?.Puff(body.Feet + Vector3.up * 0.1f, 1.1f);
                    break;
                case PlayerStateId.Stagger:
                    body.Clips.Once(Human("Hit_Knockback"), PlayerBrain.StaggerDuration, 0.05f);
                    break;
                case PlayerStateId.Cast:
                    Sfx.At("spell.cast", body.Chest);
                    body.Clips.Strike(Human("Spell_Simple_Shoot"), 0.35f, 0.15f, 0.4f, 0.12f);
                    break;
                case PlayerStateId.Drink:
                    body.Clips.Once(Human("Consume"), PlayerBrain.DrinkDuration, 0.1f);
                    break;
                case PlayerStateId.Death:
                    Sfx.At("player.death", body.Chest);
                    Die(Human("Death01"), 2.2f);
                    break;
                default:
                    busy = false;
                    break;
            }
        }

        private void Swing(string id, AttackTimeline t)
        {
            var move = Human(id);
            recoverMove = Human(id + "_Rec");
            strikeLeft = t.windup + t.active;
            recoverSeconds = t.recovery;
            body.Clips.Strike(move, t.windup, t.active, recoverMove != null ? 0.12f : t.recovery, 0.07f);
        }

        // راكباً: الحوافر وحدها تثير الغبار، والجسد يلتصق بالسرج بعد حركته
        protected override bool Treads => !player.IsRiding;
        private HorseDriver mount;
        private RiderPose saddle;

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (body == null || !player.IsRiding || Dead || player.horse == null) return;
            if (mount == null && !player.horse.TryGetComponent(out mount)) return;
            saddle ??= new RiderPose(body);
            saddle.Sit(mount);
        }

        // الهيكل لا يختفي رماداً عند موت اللاعب بسرعة — شاشة الموت تسبقه
        protected override float CorpseSeconds => 60f;

        // عند القفل: الجسد يواجه الهدف والساقان نحو اتجاه الحركة ضمن حدود معقولة
        protected override Quaternion Facing
        {
            get
            {
                if (busy || velocity.magnitude < 0.8f) return Turn(0f);
                float angle = Vector3.SignedAngle(transform.forward, velocity, Vector3.up);
                if (Mathf.Abs(angle) > 105f) angle -= Mathf.Sign(angle) * 180f; // للخلف: مشية معكوسة
                return Turn(Mathf.Clamp(angle, -70f, 70f));
            }
        }

        private float yaw;
        private Quaternion Turn(float target)
        {
            yaw = Mathf.LerpAngle(yaw, target, 1f - Mathf.Exp(-Time.deltaTime * 12f));
            return transform.rotation * Quaternion.Euler(0f, yaw, 0f);
        }

        protected override void TickAlive(float dt)
        {
            var w = player.Weapons.Current;
            if (!ReferenceEquals(w, shown) && !busy)
            {
                shown = w;
                var (right, left) = Casting.WeaponModel(w.weaponName);
                body.Hold(right, left);
            }

            if (recoverMove != null)
            {
                strikeLeft -= dt;
                if (strikeLeft <= 0f)
                {
                    body.Clips.Once(recoverMove, recoverSeconds, 0.1f);
                    recoverMove = null;
                }
            }

            if (player.Buff.IsActive && body.RightWeapon != null && Random.value < dt * 60f)
                Fx.Instance?.Rise(body.RightWeapon.position + body.RightWeapon.forward * Random.Range(0.2f, 1.1f), Fx.Moon * 1.8f, 0.08f, 0.5f);
            else if (shown != null && shown.effect == WeaponEffect.Burn && body.RightWeapon != null && Random.value < dt * 40f)
                Fx.Instance?.Rise(body.RightWeapon.position + body.RightWeapon.forward * Random.Range(0.2f, 1.2f), Fx.Ember * 1.8f, 0.09f, 0.6f);

            if (player.IsRiding) { body.Clips.Loop(Human("Sitting_Idle_Loop"), 1f); return; }
            if (busy) return;
            if (player.Brain.IsBlocking)
            {
                body.Clips.Loop(Human("Idle_Shield_Loop"), 1f, 0.1f);
                return;
            }
            bool backwards = Vector3.Dot(velocity, transform.forward) < -0.3f * velocity.magnitude;
            Locomote(Human("Sword_Idle"), backwards ? -1f : 1f);
        }
    }

    public class EnemyDriver : ActorDriver
    {
        private EnemyAvatar enemy;
        private int attacks;
        private EnemyStateId before = EnemyStateId.Patrol;

        public static void Attach(CharacterCatalog catalog, EnemyAvatar enemy, int index)
        {
            var body = ActorBody.Create(catalog, enemy.transform, Casting.Enemy(enemy, index));
            if (body == null) return;
            var d = enemy.gameObject.AddComponent<EnemyDriver>();
            d.enemy = enemy;
            d.Init(catalog, body, enemy.Damageable);
            enemy.Brain.StateChanged += d.OnState;
        }

        private void OnState(EnemyStateId state)
        {
            if (body == null) return;
            if (Dead && state != EnemyStateId.Dead) Revived();
            body.Slashing = state == EnemyStateId.AttackActive;
            var last = before;
            before = state;
            var t = enemy.weapon.light;
            switch (state)
            {
                case EnemyStateId.Chase:
                    if (last == EnemyStateId.Patrol || last == EnemyStateId.Returning) Cry("alert");
                    break;
                case EnemyStateId.AttackActive:
                    Sfx.At(body.RightWeapon != null ? "swing.light" : "swing.beast", body.Chest, 0.9f, 1.75f / body.Look.height);
                    break;
                case EnemyStateId.AttackWindup:
                    Cry("attack", 0.9f);
                    body.Clips.Strike(AttackClip(), t.windup, t.active, t.recovery * 0.8f, 0.15f);
                    // بريق عند بداية الإعلان: لحظة التفادي مقروءة حتى في العتمة
                    if (body.RightWeapon != null)
                        Fx.Instance?.Light(body.RightWeapon.position, body.Look.accent, 2.5f, 3f, t.windup);
                    break;
                case EnemyStateId.Stagger:
                    if (body.Look.style == Style.Goblin) body.Clips.Once(Own("Idle.001"), 0.8f, 0.05f);
                    else body.Clips.Once(Human("Hit_Knockback"), 0.8f, 0.05f);
                    break;
                case EnemyStateId.Dead:
                    Cry("death");
                    Die(DeathClip(), 1.6f);
                    break;
            }
        }

        private CharacterCatalog.Move AttackClip()
        {
            attacks++;
            switch (body.Look.style)
            {
                case Style.Goblin: return Own("Attack.00" + attacks % 3);
                case Style.Zombie: return Human("Zombie_Scratch");
                default: return Human(attacks % 3 == 0 ? "Sword_Attack" : attacks % 3 == 1 ? "Sword_Regular_A" : "Sword_Regular_B");
            }
        }

        protected override void TickAlive(float dt)
        {
            body.Aura(dt, body.Look.aura);
            var s = enemy.Brain.CurrentState;
            if (s != EnemyStateId.Patrol && s != EnemyStateId.Chase && s != EnemyStateId.Returning) return;
            if (body.Look.style != Style.Sword) LocomoteBeast();
            else Locomote(Human(s == EnemyStateId.Chase ? "Sword_Idle" : "Idle_Loop"));
        }
    }

    public class BossDriver : ActorDriver
    {
        private BossAvatar boss;
        private Light aura;
        private int swingsLeft, swing;
        private float nextSwing;
        private float leapTime = -1f;
        private bool roused;

        private void Voice(string kind, float volume = 1f) => Sfx.At(kind + "." + AudioDirector.BossId(boss), body.Chest, volume);

        // الزعيم لا يصرخ مع كل ضربة — صوته في إعلان هجومه
        protected override void Pain(bool heavy) { }

        public static void Attach(CharacterCatalog catalog, BossAvatar boss)
        {
            var body = ActorBody.Create(catalog, boss.transform, Casting.Boss(boss));
            if (body == null) return;
            var d = boss.gameObject.AddComponent<BossDriver>();
            d.boss = boss;
            body.AlwaysAnimate();
            d.Init(catalog, body, boss.Damageable);
            boss.Brain.StateChanged += d.OnState;
            boss.Brain.HitboxClose += () => body.Slashing = false;
            boss.Brain.PhaseTwoStarted += d.OnEnraged;
            boss.MoveReleased += d.OnReleased;

            var go = new GameObject("BossLight");
            go.transform.SetParent(boss.transform, false);
            go.transform.localPosition = Vector3.up * 0.4f + Vector3.forward * 0.9f;
            d.aura = go.AddComponent<Light>();
            d.aura.type = LightType.Point;
            d.aura.color = body.Look.accent;
            d.aura.range = body.Look.height * 2.6f;
            d.aura.intensity = 2.2f;
            d.aura.shadows = LightShadows.None;
        }

        private void OnState(BossStateId state)
        {
            if (body == null) return;
            body.SetLift(0f);
            leapTime = -1f;
            var move = boss.Brain.CurrentMove;
            if (state == BossStateId.Dormant) roused = false;
            else if (!roused && state != BossStateId.Dead) { roused = true; Voice("roar"); }
            else if (state == BossStateId.Windup && (move.Radius > 0f || Random.value < 0.7f)) Voice("voice");
            switch (state)
            {
                case BossStateId.Windup:
                {
                    float wind = boss.Brain.WindupTime;
                    swing = 0;
                    swingsLeft = move.Windows.Length;
                    var w = move.Windows[0];
                    bool chained = swingsLeft > 1;
                    body.Clips.Strike(ClipFor(move, 0), wind + w.open, w.close - w.open,
                        chained ? 0.35f : boss.Brain.RecoveryTime * 0.7f, 0.18f);
                    nextSwing = chained ? wind + w.close + 0.1f : -1f;
                    if (move.Radius > 0f && move.Attack != BossAttack.Leap)
                        Fx.Instance?.Telegraph(body.Feet, move.Radius, body.Look.accent * 1.3f, wind);
                    else if (body.RightWeapon != null)
                        Fx.Instance?.Light(body.RightWeapon.position, body.Look.accent, 7f, 6f, wind);
                    break;
                }
                case BossStateId.Active:
                    if (move.Attack == BossAttack.Leap)
                    {
                        leapTime = 0f;
                        if (boss.player != null)
                            Fx.Instance?.Telegraph(Ground(boss.player.position), move.Radius, body.Look.accent * 1.5f, move.Windows[0].open);
                    }
                    break;
                case BossStateId.Stagger:
                    body.Slashing = false;
                    nextSwing = -1f;
                    if (Humanoid) body.Clips.Once(Human("Hit_Knockback"), 0.9f, 0.06f);
                    else LocomoteBeast();
                    break;
                case BossStateId.Dead:
                    Voice("fall");
                    Die(DeathClip(), 2.6f);
                    if (aura != null) aura.enabled = false;
                    Fx.Instance?.Slam(body.Feet, 7f, Fx.Soul);
                    break;
            }
        }

        private static Vector3 Ground(Vector3 p) =>
            new Vector3(p.x, Mathf.Max(World.WorldHeightmap.GetHeight(p.x, p.z), p.y - 1.1f), p.z);

        private bool Humanoid => body.Look.style == Style.Sword || body.Look.style == Style.Zombie;

        private void OnEnraged()
        {
            Voice("roar");
            Sfx.At("nova", body.Feet, 0.8f);
            Fx.Instance?.Slam(body.Feet, 6f, body.Look.accent);
            Fx.Instance?.Burst(body.Chest, body.Look.accent, 70, 8f, 0.3f);
            if (Humanoid) body.Clips.Once(Human("Spell_Simple_Enter"), 1.2f, 0.1f);
        }

        private void OnReleased(BossMove move)
        {
            if (move.Projectiles > 0) Sfx.At("volley", body.Chest);
            else if (move.Attack == BossAttack.Nova) Sfx.At("nova", body.Feet);
            else if (move.Radius > 0f || move.Attack == BossAttack.Smash) Sfx.At("ground.slam", body.Feet);
            if (move.Radius <= 0f) Sfx.At(body.RightWeapon != null ? "swing.heavy" : "swing.beast", body.Chest, 1f, Mathf.Clamp(2.4f / body.Look.height, 0.6f, 1f));
            if (move.Radius > 0f) Fx.Instance?.Slam(body.Feet, move.Radius, body.Look.accent);
            else if (move.Projectiles > 0) Fx.Instance?.Burst(body.Chest + transform.forward * body.Look.height * 0.4f, body.Look.accent, 26, 5f, 0.22f);
            else
            {
                body.Slashing = true;
                if (!Humanoid || body.RightWeapon == null) return;
                if (move.Attack == BossAttack.Smash)
                    Fx.Instance?.Slam(Ground(transform.position + transform.forward * (move.MaxRange * 0.75f)), 1.6f, body.Look.accent);
            }
        }

        private CharacterCatalog.Move ClipFor(BossMove move, int index)
        {
            switch (body.Look.style)
            {
                case Style.Golem: return Own("smash");
                case Style.Treant: return Own("Attack");
                case Style.Goblin: return Own("Attack.00" + (index + (int)move.Attack) % 3);
                case Style.Zombie:
                    return Human(move.Radius > 0f ? "Sword_Attack" : index % 2 == 0 ? "Zombie_Scratch" : "Melee_Hook");
            }
            switch (move.Attack)
            {
                case BossAttack.Sweep: return Human(index == 0 ? "Sword_Regular_A" : index == 1 ? "Sword_Regular_B" : "Sword_Regular_C");
                case BossAttack.Charge: return Human("Sword_Dash_RM");
                case BossAttack.Volley: return Human(move.Projectiles == 1 ? "Sword_Regular_C" : "Spell_Simple_Shoot");
                case BossAttack.Nova: return Human("Sword_Regular_C");
                default: return Human("Sword_Attack");
            }
        }

        protected override float CorpseSeconds => 4.5f;

        protected override void TickAlive(float dt)
        {
            bool active = boss.FightActive;
            float fury = boss.Brain.Phase == 2 ? 2.6f : 1f;
            body.Aura(dt, body.Look.aura * (active ? fury : 0.35f));
            if (aura != null)
                aura.intensity = (active ? 2.6f : 1.2f) * fury * (0.8f + 0.4f * Mathf.PerlinNoise(Time.time * 5f, 1f));

            if (nextSwing > 0f)
            {
                nextSwing -= dt;
                if (nextSwing <= 0f) ChainSwing();
            }
            if (leapTime >= 0f)
            {
                leapTime += dt;
                float k = Mathf.Clamp01(leapTime / boss.Brain.CurrentMove.Windows[0].open);
                body.SetLift(4f * k * (1f - k) * body.Look.height * 0.8f);
            }

            var s = boss.Brain.CurrentState;
            if (s != BossStateId.Approach && s != BossStateId.Dormant) return;
            if (body.Look.style == Style.Sword) Locomote(Human("Sword_Idle"));
            else LocomoteBeast();
        }

        // الضربة التالية في السلسلة: تبدأ بعد إغلاق النافذة السابقة وتصل مع التالية
        private void ChainSwing()
        {
            var move = boss.Brain.CurrentMove;
            swing++;
            if (swing >= swingsLeft) { nextSwing = -1f; return; }
            var before = move.Windows[swing - 1];
            var w = move.Windows[swing];
            float lead = Mathf.Max(0.08f, w.open - before.close - 0.1f);
            bool last = swing == swingsLeft - 1;
            body.Clips.Strike(ClipFor(move, swing), lead, w.close - w.open, last ? boss.Brain.RecoveryTime * 0.6f : 0.35f, 0.1f);
            nextSwing = last ? -1f : lead + (w.close - w.open) + 0.1f;
        }
    }

    public class NpcDriver : ActorDriver
    {
        private string idle;

        public static void Attach(CharacterCatalog catalog, Story.NpcAvatar npc)
        {
            string who = npc.Questline.NpcName;
            var body = ActorBody.Create(catalog, npc.transform, Casting.Npc(who));
            if (body == null) return;
            var d = npc.gameObject.AddComponent<NpcDriver>();
            d.idle = who.Contains("Valion") ? "Idle_Loop" : who.Contains("Mara") ? "Idle_FoldArms_Loop" : "Idle_Talking_Loop";
            d.Init(catalog, body, null);
        }

        protected override void TickAlive(float dt) => body.Clips.Loop(Human(idle), 0.9f);
    }
}
