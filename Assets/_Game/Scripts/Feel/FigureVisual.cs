using System.Collections.Generic;
using UnityEngine;

namespace SoulsGame.Feel
{
    public enum FigureStyle { Wanderer, Soldier, Chanter, Warden, Echo, Villager, Knight, Archer }

    // هيئة مرئية من أشكال بسيطة تحل محل كبسولة الشخصية: رأس وجذع وساقان وذراع تلوّح
    // بالسلاح مع آلة الحالات. عرض فقط: بلا تصادم، والكبسولة وصندوق الضرر كما هما
    // (يُخفى رسمهما ويبقى لونهما مصدراً: الوميض والدرع والجثة تظهر على الهيئة).
    public class FigureVisual : MonoBehaviour
    {
        private const float ShoulderHeight = 1.42f;
        private const float HipHeight = 0.86f;
        private static readonly Quaternion OffArmRest = Quaternion.Euler(-18f, 0f, -10f);
        private static readonly Quaternion OffArmSip = Quaternion.Euler(-138f, 34f, 0f);

        private struct Part
        {
            public Renderer Renderer;
            public float Shade;
            public bool FromWeapon;
        }

        private readonly List<Part> parts = new List<Part>();
        private Renderer bodySource;
        private Renderer weaponSource;
        private Transform weapon;
        private Transform tilt;      // يدور حول القدمين
        private Transform arm;
        private Transform offArm;
        private GameObject flask;    // في اليد الأخرى أثناء الشرب فقط
        private float sip;           // 0 راحة، 1 القارورة عند الفم
        private Transform blade;
        private Transform leftLeg;
        private Transform rightLeg;
        private FigurePose current;
        private Color bodyShown;
        private Color weaponShown;
        private Vector3 lastPosition;
        private float walked;
        private float speed;
        private float dodgeTime;
        private SwingStyle swing;
        private Transform tip;       // طرف النصل — مصدر أثر الضربة
        private Vector3 lastArm, lastTip, lastEdge;
        private bool tipKnown;

        public CombatEffects Effects { get; set; }   // بلا مؤثرات = بلا أثر (NPC والاختبارات)
        public Vector2 Jolt { get; private set; }    // درجات: x ميل للأمام، y ميل جانبي

        public System.Func<bool> IsRiding { get; set; } // يجلس بدل أن يمشي على ظهر الحصان

        public FigureAction Action { get; private set; }
        public FigurePose Current => current;
        public int PartCount => parts.Count;

        public static FigureVisual Attach(GameObject body, GameObject weaponGo, FigureStyle style)
        {
            var figure = body.AddComponent<FigureVisual>();
            figure.Build(body, weaponGo, style);
            return figure;
        }

        public void Play(FigureAction action) => Play(action, swing);

        public void Play(FigureAction action, SwingStyle style)
        {
            Action = action;
            swing = action == FigureAction.Windup || action == FigureAction.Strike || action == FigureAction.Recover
                ? style : SwingStyle.Default;
            if (action == FigureAction.Dodge)
                dodgeTime = 0f;
        }

        // ارتداد مضاف فوق أي وضعية: لا يقطع إعلان العدو ولا يغيّر توقيته.
        public void Flinch(Vector3 worldDirection, float strength)
        {
            worldDirection.y = 0f;
            if (Action == FigureAction.Dead || worldDirection.sqrMagnitude < 0.0001f)
                return;
            Vector3 d = worldDirection.normalized;
            Jolt = new Vector2(Vector3.Dot(d, transform.forward), -Vector3.Dot(d, transform.right)) * (24f * strength);
        }

        private void Build(GameObject body, GameObject weaponGo, FigureStyle style)
        {
            bodySource = body.GetComponent<Renderer>();
            if (bodySource != null) bodySource.enabled = false;
            if (weaponGo != null)
            {
                weapon = weaponGo.transform;
                weaponSource = weaponGo.GetComponent<Renderer>();
                if (weaponSource != null) weaponSource.enabled = false;
            }

            // مقياس الجسم غير المتساوي (الصدى نحيل طويل) يُسوّى هنا كي لا تنحرف الأطراف الدائرة
            Vector3 s = body.transform.localScale;
            var root = Pivot("Figure", body.transform, new Vector3(0f, -1f, 0f));
            root.localScale = new Vector3(s.y / s.x, 1f, s.y / s.z);
            tilt = Pivot("Tilt", root, Vector3.zero);

            bool robed = style == FigureStyle.Chanter || style == FigureStyle.Echo || style == FigureStyle.Villager;
            float bulk = style == FigureStyle.Warden ? 1.35f : style == FigureStyle.Echo ? 0.78f : style == FigureStyle.Knight ? 1.15f : 1f;

            Add(PrimitiveType.Cube, tilt, new Vector3(0f, 1.2f, 0f), new Vector3(0.5f * bulk, 0.56f, 0.3f * bulk), 1f);
            Add(PrimitiveType.Cube, tilt, new Vector3(0f, 0.9f, 0f), new Vector3(0.44f * bulk, 0.12f, 0.32f * bulk), 0.45f);
            Add(PrimitiveType.Sphere, tilt, new Vector3(0f, 1.68f, 0.02f), new Vector3(0.3f, 0.34f, 0.32f), 0.8f);
            Add(PrimitiveType.Sphere, tilt, new Vector3(0.31f * bulk, ShoulderHeight, 0f), Vector3.one * (0.24f * bulk), 0.7f);
            Add(PrimitiveType.Sphere, tilt, new Vector3(-0.31f * bulk, ShoulderHeight, 0f), Vector3.one * (0.24f * bulk), 0.7f);
            offArm = Pivot("OffArm", tilt, new Vector3(-0.33f * bulk, ShoulderHeight, 0f));
            offArm.localRotation = OffArmRest;
            Add(PrimitiveType.Capsule, offArm, new Vector3(0f, -0.3f, 0f), new Vector3(0.15f * bulk, 0.32f, 0.15f * bulk), 0.75f);

            if (robed)
            {
                // رداء يتسع نحو الأرض بدل الساقين
                Add(PrimitiveType.Cylinder, tilt, new Vector3(0f, 0.66f, 0f), new Vector3(0.46f * bulk, 0.22f, 0.4f * bulk), 0.85f);
                Add(PrimitiveType.Cylinder, tilt, new Vector3(0f, 0.24f, 0f), new Vector3(0.6f * bulk, 0.24f, 0.54f * bulk), 0.7f);
            }
            else
            {
                leftLeg = Leg(-0.13f * bulk, bulk);
                rightLeg = Leg(0.13f * bulk, bulk);
            }

            Dress(style);

            arm = Pivot("Arm", tilt, new Vector3(0.33f * bulk, ShoulderHeight, 0f));
            Add(PrimitiveType.Capsule, arm, new Vector3(0f, -0.3f, 0f), new Vector3(0.16f * bulk, 0.32f, 0.16f * bulk), 0.75f);
            if (weaponGo != null)
            {
                blade = Pivot("Blade", arm, new Vector3(0f, -0.58f, 0f));
                bool club = style == FigureStyle.Warden, lance = style == FigureStyle.Knight, bow = style == FigureStyle.Archer;
                if (!bow)
                    Add(PrimitiveType.Cylinder, blade, new Vector3(0f, 0f, 0.02f), new Vector3(0.06f, 0.16f, 0.06f), 0.45f, true, Quaternion.Euler(90f, 0f, 0f));
                if (club)
                    Add(PrimitiveType.Cylinder, blade, new Vector3(0f, 0f, 0.62f), new Vector3(0.26f, 0.42f, 0.26f), 1f, true, Quaternion.Euler(90f, 0f, 0f));
                else if (lance)
                {
                    // عمود طويل بواقية وسنان: الطول يتبع السلاح المجهز
                    Add(PrimitiveType.Cylinder, blade, new Vector3(0f, 0f, 0.4f), new Vector3(0.08f, 0.62f, 0.08f), 0.5f, true, Quaternion.Euler(90f, 0f, 0f));
                    Add(PrimitiveType.Cylinder, blade, new Vector3(0f, 0f, 0.1f), new Vector3(0.26f, 0.05f, 0.26f), 0.7f, true, Quaternion.Euler(90f, 0f, 0f));
                    Add(PrimitiveType.Cube, blade, new Vector3(0f, 0f, 1.08f), new Vector3(0.05f, 0.14f, 0.26f), 1.2f, true);
                }
                else if (bow)
                {
                    // قوس قائم أمام القبضة: ذراعان مائلتان ووتر
                    Add(PrimitiveType.Cube, blade, new Vector3(0f, 0.32f, 0.02f), new Vector3(0.05f, 0.66f, 0.06f), 0.55f, true, Quaternion.Euler(-20f, 0f, 0f));
                    Add(PrimitiveType.Cube, blade, new Vector3(0f, -0.32f, 0.02f), new Vector3(0.05f, 0.66f, 0.06f), 0.55f, true, Quaternion.Euler(20f, 0f, 0f));
                    Add(PrimitiveType.Cube, blade, new Vector3(0f, 0f, -0.09f), new Vector3(0.015f, 1.22f, 0.015f), 1.2f, true);
                }
                else
                {
                    Add(PrimitiveType.Cube, blade, new Vector3(0f, 0f, 0.18f), new Vector3(0.26f, 0.05f, 0.05f), 0.55f, true);
                    Add(PrimitiveType.Cube, blade, new Vector3(0f, 0f, 0.6f), new Vector3(0.03f, 0.075f, 0.8f), 1.15f, true);
                }
                tip = Pivot("Tip", blade, new Vector3(0f, 0f, 1f));
            }

            current = FigurePose.For(FigureAction.Idle);
            lastPosition = body.transform.position;
            Paint(true);
            Apply();
        }

        private void Dress(FigureStyle style)
        {
            switch (style)
            {
                case FigureStyle.Wanderer: // خوذة ورداء على الظهر
                    flask = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    flask.name = "FlaskInHand";
                    flask.transform.SetParent(offArm, false);
                    flask.transform.localPosition = new Vector3(0f, -0.66f, 0.04f);
                    flask.transform.localScale = new Vector3(0.13f, 0.12f, 0.13f);
                    flask.GetComponent<Renderer>().material.color = new Color(0.86f, 0.16f, 0.1f);
                    var flaskCollider = flask.GetComponent<Collider>();
                    if (flaskCollider != null) flaskCollider.enabled = false;
                    flask.SetActive(false);
                    Add(PrimitiveType.Cylinder, tilt, new Vector3(0f, 1.76f, 0.02f), new Vector3(0.35f, 0.07f, 0.37f), 0.55f);
                    Add(PrimitiveType.Cube, tilt, new Vector3(0f, 1.74f, 0.02f), new Vector3(0.05f, 0.28f, 0.42f), 0.6f);
                    Add(PrimitiveType.Cube, tilt, new Vector3(0f, 1.0f, -0.21f), new Vector3(0.52f, 0.92f, 0.05f), 0.4f, false, Quaternion.Euler(7f, 0f, 0f));
                    break;
                case FigureStyle.Soldier: // قلنسوة حديد وترس صغير
                    Add(PrimitiveType.Cylinder, tilt, new Vector3(0f, 1.8f, 0.02f), new Vector3(0.46f, 0.03f, 0.48f), 0.5f);
                    Add(PrimitiveType.Cube, tilt, new Vector3(-0.4f, 1.02f, 0.2f), new Vector3(0.4f, 0.5f, 0.05f), 0.5f);
                    break;
                case FigureStyle.Chanter: // قلنسوة مدببة
                    Add(PrimitiveType.Cube, tilt, new Vector3(0f, 1.78f, -0.05f), new Vector3(0.28f, 0.34f, 0.28f), 0.6f, false, Quaternion.Euler(-24f, 45f, 0f));
                    break;
                case FigureStyle.Warden: // قرنان ودرع صدر
                    Add(PrimitiveType.Cylinder, tilt, new Vector3(0.24f, 1.84f, 0f), new Vector3(0.09f, 0.18f, 0.09f), 1.5f, false, Quaternion.Euler(0f, 0f, -42f));
                    Add(PrimitiveType.Cylinder, tilt, new Vector3(-0.24f, 1.84f, 0f), new Vector3(0.09f, 0.18f, 0.09f), 1.5f, false, Quaternion.Euler(0f, 0f, 42f));
                    Add(PrimitiveType.Cube, tilt, new Vector3(0f, 1.26f, 0.2f), new Vector3(0.5f, 0.4f, 0.1f), 0.55f);
                    break;
                case FigureStyle.Echo: // هالة مسننة خلف الرأس
                    for (int i = 0; i < 5; i++)
                    {
                        float angle = -60f + i * 30f;
                        Vector3 direction = Quaternion.Euler(0f, 0f, angle) * Vector3.up;
                        Add(PrimitiveType.Cube, tilt, new Vector3(0f, 1.7f, -0.1f) + direction * 0.3f,
                            new Vector3(0.035f, 0.22f, 0.035f), 1.4f, false, Quaternion.Euler(0f, 0f, angle));
                    }
                    break;
                case FigureStyle.Knight: // خوذة مغلقة بعُرف، كتفان، وعباءة ممزقة
                    Add(PrimitiveType.Cylinder, tilt, new Vector3(0f, 1.72f, 0.02f), new Vector3(0.36f, 0.17f, 0.38f), 0.7f);
                    Add(PrimitiveType.Cube, tilt, new Vector3(0f, 1.72f, 0.21f), new Vector3(0.24f, 0.05f, 0.06f), 0.15f);
                    Add(PrimitiveType.Cube, tilt, new Vector3(0f, 1.98f, -0.08f), new Vector3(0.06f, 0.26f, 0.46f), 1.6f, false, Quaternion.Euler(-14f, 0f, 0f));
                    Add(PrimitiveType.Cube, tilt, new Vector3(0.4f, 1.5f, 0f), new Vector3(0.3f, 0.12f, 0.36f), 1.15f, false, Quaternion.Euler(0f, 0f, -18f));
                    Add(PrimitiveType.Cube, tilt, new Vector3(-0.4f, 1.5f, 0f), new Vector3(0.3f, 0.12f, 0.36f), 1.15f, false, Quaternion.Euler(0f, 0f, 18f));
                    Add(PrimitiveType.Cube, tilt, new Vector3(-0.14f, 0.96f, -0.24f), new Vector3(0.28f, 1f, 0.04f), 0.4f, false, Quaternion.Euler(10f, 0f, 4f));
                    Add(PrimitiveType.Cube, tilt, new Vector3(0.16f, 1.08f, -0.24f), new Vector3(0.24f, 0.76f, 0.04f), 0.35f, false, Quaternion.Euler(12f, 0f, -5f));
                    break;
                case FigureStyle.Archer: // قلنسوة وجعبة على الظهر
                    Add(PrimitiveType.Sphere, tilt, new Vector3(0f, 1.71f, -0.04f), new Vector3(0.38f, 0.42f, 0.38f), 0.55f);
                    Add(PrimitiveType.Cylinder, tilt, new Vector3(0.1f, 1.2f, -0.24f), new Vector3(0.15f, 0.3f, 0.15f), 0.45f, false, Quaternion.Euler(0f, 0f, 24f));
                    break;
                case FigureStyle.Villager:
                    Add(PrimitiveType.Sphere, tilt, new Vector3(0f, 1.7f, -0.05f), new Vector3(0.38f, 0.4f, 0.36f), 0.55f);
                    break;
            }
        }

        private Transform Leg(float x, float bulk)
        {
            var leg = Pivot("Leg", tilt, new Vector3(x, HipHeight, 0f));
            Add(PrimitiveType.Capsule, leg, new Vector3(0f, -0.4f, 0f), new Vector3(0.18f * bulk, 0.42f, 0.18f * bulk), 0.5f);
            Add(PrimitiveType.Cube, leg, new Vector3(0f, -0.8f, 0.06f), new Vector3(0.17f * bulk, 0.12f, 0.3f), 0.35f);
            return leg;
        }

        private static Transform Pivot(string name, Transform parent, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.identity;
            return go.transform;
        }

        private void Add(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, float shade,
            bool fromWeapon = false, Quaternion? rotation = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = "FigurePart";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            go.transform.localScale = scale;
            var solid = go.GetComponent<Collider>();
            if (solid != null)
            {
                solid.enabled = false; // Destroy يؤجَّل لآخر الإطار: التعطيل يمنع إطاراً صلباً
                Destroy(solid);
            }
            parts.Add(new Part { Renderer = go.GetComponent<Renderer>(), Shade = shade, FromWeapon = fromWeapon });
        }

        private void LateUpdate() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            if (tilt == null || dt <= 0f)
                return;

            Vector3 step = transform.position - lastPosition;
            lastPosition = transform.position;
            step.y = 0f;
            float moved = Mathf.Min(step.magnitude, 1f); // الانتقال الفوري ليس مشياً
            walked += moved;
            speed = Mathf.Lerp(speed, moved / dt, 10f * dt);

            FigurePose target = FigurePose.For(Action, swing);
            float k = 1f - 1f / (1f + target.Sharpness * dt);
            current.ArmPitch = Mathf.Lerp(current.ArmPitch, target.ArmPitch, k);
            current.ArmYaw = Mathf.Lerp(current.ArmYaw, target.ArmYaw, k);
            current.BladePitch = Mathf.Lerp(current.BladePitch, target.BladePitch, k);
            current.Lean = Mathf.Lerp(current.Lean, target.Lean, k);
            current.Twist = Mathf.Lerp(current.Twist, target.Twist, k);
            sip = Mathf.Lerp(sip, Action == FigureAction.Drink ? 1f : 0f, k);
            dodgeTime += dt;
            Jolt = Jolt * (1f / (1f + 10f * dt));

            Paint(false);
            Apply();
            DrawTrail();
        }

        // شريط على القوس بين موضعي النصل في إطارين؛ يُقسَّم كي يبقى منحنياً مع الضربة السريعة.
        private void DrawTrail()
        {
            if (Effects == null || tip == null || (Action != FigureAction.Strike && Action != FigureAction.Windup))
            {
                tipKnown = false;
                return;
            }
            Vector3 shoulder = arm.position, point = tip.position, edge = point - blade.position;
            if (tipKnown && Action == FigureAction.Strike)
            {
                float sweep = Vector3.Distance(point, lastTip);
                if (sweep <= 0.08f)
                    return; // يُجمع مع الإطار التالي: الأثر نفسه عند 240 إطاراً
                int pieces = (int)Mathf.Min(5f, Mathf.CeilToInt(sweep / 0.28f));
                Color steel = Color.white;
                if (weaponSource != null) steel = weaponSource.material.color;
                steel = new Color(steel.r * 0.35f + 0.6f, steel.g * 0.35f + 0.6f, steel.b * 0.35f + 0.62f);
                float height = edge.magnitude * 0.34f; // الثلث الأبعد من النصل: قوس رفيع لا ستارة
                Vector3 from = OnArc(0f, shoulder, point, edge);
                for (int i = 1; i <= pieces; i++)
                {
                    float t = i / (float)pieces;
                    Vector3 to = OnArc(t, shoulder, point, edge);
                    Effects.Trail(from, to, Bend(lastEdge, edge, t), height, steel);
                    from = to;
                }
            }
            lastArm = shoulder;
            lastTip = point;
            lastEdge = edge;
            tipKnown = true;
        }

        private Vector3 OnArc(float t, Vector3 shoulder, Vector3 point, Vector3 edge) =>
            lastArm + (shoulder - lastArm) * t + Bend(lastTip - lastArm, point - shoulder, t) - Bend(lastEdge, edge, t) * 0.17f;

        // استيفاء يحفظ الطول: القوس لا يُقطع بخط مستقيم
        private static Vector3 Bend(Vector3 a, Vector3 b, float t)
        {
            Vector3 mix = a + (b - a) * t;
            float length = mix.magnitude;
            return length < 0.0001f ? b : mix * (Mathf.Lerp(a.magnitude, b.magnitude, t) / length);
        }

        private void Apply()
        {
            float stride = FigurePose.LegSwing(walked, speed);
            // التفادي: خفضة سريعة للأمام ثم نهوض، لا دوران كامل يربك العين
            float duck = Action == FigureAction.Dodge ? Mathf.Sin(Mathf.Clamp01(dodgeTime / 0.6f) * Mathf.PI) : 0f;
            bool riding = IsRiding != null && IsRiding();
            tilt.localPosition = new Vector3(0f, riding ? -0.1f : -0.35f * duck + Mathf.Abs(stride) * 0.0012f, 0f);
            tilt.localRotation = Quaternion.Euler(current.Lean + 25f * duck + Jolt.x, current.Twist, Jolt.y);
            arm.localRotation = Quaternion.Euler(current.ArmPitch, current.ArmYaw, 0f);
            offArm.localRotation = Quaternion.Slerp(OffArmRest, OffArmSip, sip);
            if (flask != null)
                flask.SetActive(Action == FigureAction.Drink);
            if (blade != null)
            {
                blade.localRotation = Quaternion.Euler(-current.BladePitch, 0f, 0f);
                blade.localScale = new Vector3(1f, 1f, Mathf.Max(0.5f, weapon.localScale.z / 1.4f)); // الطول يتبع السلاح المجهز
            }
            if (leftLeg != null)
            {
                leftLeg.localRotation = riding ? Quaternion.Euler(-35f, 0f, -38f)
                    : Quaternion.Euler(stride - 40f * duck, 0f, 0f);
                rightLeg.localRotation = riding ? Quaternion.Euler(-35f, 0f, 38f)
                    : Quaternion.Euler(-stride - 60f * duck, 0f, 0f);
            }
        }

        private void Paint(bool force)
        {
            if (bodySource == null)
                return;
            Color body = bodySource.material.color;
            Color steel = weaponSource != null ? weaponSource.material.color : body;
            bool bodyChanged = force || !Same(body, bodyShown), steelChanged = force || !Same(steel, weaponShown);
            if (!bodyChanged && !steelChanged)
                return;
            bodyShown = body;
            weaponShown = steel;
            foreach (var part in parts)
            {
                if (part.Renderer == null || !(part.FromWeapon ? steelChanged : bodyChanged))
                    continue;
                Color c = part.FromWeapon ? steel : body;
                part.Renderer.material.color = new Color(
                    Mathf.Clamp01(c.r * part.Shade), Mathf.Clamp01(c.g * part.Shade), Mathf.Clamp01(c.b * part.Shade), 1f);
            }
        }

        private static bool Same(Color a, Color b) => a.r == b.r && a.g == b.g && a.b == b.b;
    }
}
