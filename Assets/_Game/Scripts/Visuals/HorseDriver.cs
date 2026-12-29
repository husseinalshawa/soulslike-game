using SoulsGame.Audio;
using SoulsGame.World;
using UnityEngine;

namespace SoulsGame.Visuals
{
    // «الرفيق» بجسد حقيقي: مشي وخبب وعدو بسرعة تطابق الحوافر للأرض، وثبة،
    // وشبّة عند الاستدعاء. يسبق PlayerDriver ليجد الراكب سرجه في مكانه.
    [DefaultExecutionOrder(-5)]
    public class HorseDriver : ActorDriver
    {
        // المسافة المقطوعة في دورة خطو واحدة كما صُنعت في Blender (متر)
        public const float WalkStride = 1.38f, TrotStride = 2.4f, GallopStride = 6f;

        private HorseAvatar horse;
        private Transform seat;
        private Quaternion seatRest;
        private float oneShot, slope, airborne;

        public Vector3 SeatPosition => seat.position;
        public Quaternion SeatRotation => seat.rotation * seatRest;
        public float Speed => velocity.magnitude;
        public string Gait => body.Clips.CurrentId;

        public static void Attach(CharacterCatalog catalog, HorseAvatar horse)
        {
            var entry = catalog.FindCharacter("Horse");
            if (horse == null || entry == null) return;
            var body = ActorBody.Create(catalog, horse.transform, Casting.Steed(entry.height));
            if (body == null) return;
            var d = horse.gameObject.AddComponent<HorseDriver>();
            d.horse = horse;
            body.AlwaysAnimate();
            foreach (var t in body.GetComponentsInChildren<Transform>(true)) if (t.name == "Saddle") d.seat = t;
            d.seatRest = Quaternion.Inverse(d.seat.rotation) * body.Model.rotation;
            d.Init(catalog, body, null);
            horse.Jumped += d.OnJump;
        }

        private void OnEnable()
        {
            if (body == null) return;
            slope = 0f; airborne = 0f;
            body.Clips.Once(Own("Rear"), 1.3f, 0.01f);
            oneShot = 1.25f;
            Spirit();
            Sfx.At("horse.summon", transform.position);
        }

        private void OnDisable()
        {
            if (body != null) Spirit();
        }

        // يتشكل من نور ويعود إليه
        private void Spirit()
        {
            if (Fx.Instance == null) return;
            for (int i = -1; i <= 1; i++)
                Fx.Instance.Burst(body.Feet + transform.forward * i * 0.8f + Vector3.up, Fx.Soul, 16, 2.6f, 0.14f);
            Fx.Instance.Puff(body.Feet + Vector3.up * 0.1f, 1.6f);
        }

        private void OnJump()
        {
            body.Clips.Once(Own("Jump"), 0.9f, 0.08f);
            oneShot = 0.82f;
            Sfx.At("horse.jump", body.Feet);
            Fx.Instance?.Puff(body.Feet + Vector3.up * 0.1f, 1.5f);
        }

        protected override void TickAlive(float dt)
        {
            // الشبّة تنقطع حين يبدأ الانطلاق
            if (oneShot > 0f && (Speed < 2f || body.Clips.CurrentId == "Jump")) { oneShot -= dt; return; }
            oneShot = 0f;
            Play(Speed);
            Hooves(Speed, dt);
        }

        // إيقاع الحوافر في الدورة الواحدة: مشي رباعي، خبب ثنائي، عدو بثلاث ثم صمت
        private static readonly float[] WalkBeats = { 0f, 0.25f, 0.5f, 0.75f }, TrotBeats = { 0f, 0.5f }, GallopBeats = { 0f, 0.14f, 0.3f, 0.42f };
        private float stridePhase;

        public static int BeatsBetween(string gait, float from, float to)
        {
            int n = 0;
            foreach (float b in gait == "Walk" ? WalkBeats : gait == "Run_Trot" ? TrotBeats : GallopBeats)
                n += Mathf.FloorToInt(to - b) - Mathf.FloorToInt(from - b);
            return n;
        }

        private void Hooves(float speed, float dt)
        {
            if (speed < 0.5f || !horse.IsGrounded) return;
            string gait = GaitFor(speed);
            float next = stridePhase + speed * dt / (gait == "Walk" ? WalkStride : gait == "Run_Trot" ? TrotStride : GallopStride);
            if (BeatsBetween(gait, stridePhase, next) > 0)
            {
                Sfx.At("horse.hoof", body.Feet, gait == "Walk" ? 0.55f : gait == "Run_Trot" ? 0.8f : 1f);
                if (GroundMap.Surface(body.Feet) == "water") Sfx.At("step.water", body.Feet);
            }
            stridePhase = next % 1f;
        }

        protected override void StepSound(float speed) { }

        private void Play(float speed)
        {
            if (speed < 0.3f) { body.Clips.Loop(Own("Idle"), 1f, 0.3f); return; }
            string gait = GaitFor(speed);
            float stride = gait == "Walk" ? WalkStride : gait == "Run_Trot" ? TrotStride : GallopStride;
            var move = Own(gait);
            body.Clips.Loop(move, speed * move.clip.length / stride, 0.22f);
        }

        public static string GaitFor(float speed) => speed < 2.4f ? "Walk" : speed < 6.5f ? "Run_Trot" : "Run_Gallop";

        // الجسد يميل مع ميل الأرض تحت حوافره
        protected override Quaternion Facing
        {
            get
            {
                Vector3 p = transform.position, f = transform.forward;
                airborne = horse.IsGrounded ? 0f : airborne + Time.deltaTime;
                float rise = WorldHeightmap.GetHeight(p.x + f.x, p.z + f.z) - WorldHeightmap.GetHeight(p.x - f.x, p.z - f.z);
                float target = airborne > 0.15f ? 0f : Mathf.Clamp(-Mathf.Atan2(rise, 2f) * Mathf.Rad2Deg, -24f, 24f);
                slope = Mathf.Lerp(slope, target, 1f - Mathf.Exp(-Time.deltaTime * 9f));
                return transform.rotation * Quaternion.Euler(slope, 0f, 0f);
            }
        }
    }

    // جلسة الفارس: الحوض على السرج، ساق على كل جانب، ويسراه على اللجام.
    // توجيه مطلق للعظام، فلا يتراكم إن توقف الزمن.
    public class RiderPose
    {
        private const float HipAboveSeat = 0.1f, HipBehind = -0.14f;
        private readonly ActorBody body;
        private readonly Animator animator;
        private float lean;

        public Transform Hips { get; }

        public RiderPose(ActorBody body)
        {
            this.body = body;
            animator = body.GetComponent<Animator>();
            Hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        }

        public void Sit(HorseDriver horse)
        {
            Quaternion seat = horse.SeatRotation;
            lean = Mathf.Lerp(lean, Mathf.InverseLerp(2f, 15f, horse.Speed) * 20f, 1f - Mathf.Exp(-Time.deltaTime * 5f));
            // الفارس يوازن نفسه: يأخذ نصف ميل الحصان فقط
            Quaternion level = Quaternion.LookRotation(Vector3.ProjectOnPlane(seat * Vector3.forward, Vector3.up), Vector3.up);
            Quaternion facing = Quaternion.Slerp(level, seat, 0.5f) * Quaternion.Euler(lean, 0f, 0f);
            body.Model.rotation = facing;
            body.Model.position += horse.SeatPosition + seat * new Vector3(0f, HipAboveSeat, HipBehind) - Hips.position;

            for (int side = -1; side <= 1; side += 2)
            {
                bool left = side < 0;
                Aim(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg, left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg, seat * new Vector3(side * 0.62f, -0.55f, 0.6f));
                Aim(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg, left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot, seat * new Vector3(side * 0.02f, -1f, -0.22f));
                Aim(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot, left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes, seat * new Vector3(side * 0.15f, -0.12f, 1f));
            }
            Aim(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, facing * new Vector3(-0.3f, -1f, 0.35f));
            Aim(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, facing * new Vector3(0.45f, -0.1f, 1f));
            Aim(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, facing * new Vector3(0.45f, -1f, -0.1f));
            Aim(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, facing * new Vector3(0.3f, -0.75f, 0.6f));
        }

        private void Aim(HumanBodyBones bone, HumanBodyBones child, Vector3 direction)
        {
            var a = animator.GetBoneTransform(bone); var b = animator.GetBoneTransform(child);
            if (a == null || b == null) return;
            a.rotation = Quaternion.FromToRotation(b.position - a.position, direction) * a.rotation;
        }
    }
}
