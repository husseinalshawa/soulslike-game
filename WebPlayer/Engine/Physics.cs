using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public class Collider : Component
    {
        public bool enabled = true;
        public bool isTrigger;
        internal bool Live => enabled && !destroyed && owner.activeInHierarchy;
        internal override void Attached() { Physics.All.Add(this); Physics.version++; }
        internal override void Detached() { Physics.All.Remove(this); Physics.version++; }
    }

    public class BoxCollider : Collider { public Vector3 size = Vector3.one; public Vector3 center; }
    public class CapsuleCollider : Collider { public float radius = 0.5f; public float height = 2f; public Vector3 center; }
    public class MeshCollider : Collider { public Mesh sharedMesh; }
    public class Rigidbody : Component { public bool isKinematic; public bool useGravity = true; }
    public enum QueryTriggerInteraction { UseGlobal, Ignore, Collide }

    public struct RaycastHit
    {
        public float distance { get; set; }
        public Collider collider { get; internal set; }
    }

    // صندوق موجّه أو كبسولة رأسية بإحداثيات العالم.
    internal struct Shape
    {
        internal bool box;
        internal Vector3 center, half;      // half للصندوق
        internal Quaternion rotation, inverse;
        internal float radius, halfSegment; // للكبسولة
        internal float reach;               // نصف قطر أفقي محيط

        internal static Shape Of(Collider c)
        {
            var t = c.transform;
            Vector3 s = t.lossyScale;
            var shape = new Shape { rotation = t.rotation };
            shape.inverse = Quaternion.Inverse(shape.rotation);
            if (c is BoxCollider b)
            {
                shape.box = true;
                shape.half = Vector3.Scale(b.size, s) * 0.5f;
                shape.half = new Vector3(MathF.Abs(shape.half.x), MathF.Abs(shape.half.y), MathF.Abs(shape.half.z));
                shape.center = t.position + shape.rotation * Vector3.Scale(b.center, s);
                shape.reach = shape.half.magnitude;
                return shape;
            }
            float r, h; Vector3 o;
            if (c is CharacterController cc) { r = cc.radius; h = cc.height; o = cc.center; }
            else { var k = (CapsuleCollider)c; r = k.radius; h = k.height; o = k.center; }
            shape.radius = r * MathF.Max(MathF.Abs(s.x), MathF.Abs(s.z));
            shape.halfSegment = MathF.Max(0f, h * MathF.Abs(s.y) * 0.5f - shape.radius);
            shape.center = t.position + Vector3.Scale(o, s);
            shape.reach = shape.radius;
            return shape;
        }

        internal Vector3 ClosestInBox(Vector3 p)
        {
            Vector3 l = inverse * (p - center);
            l = new Vector3(Mathf.Clamp(l.x, -half.x, half.x), Mathf.Clamp(l.y, -half.y, half.y), Mathf.Clamp(l.z, -half.z, half.z));
            return center + rotation * l;
        }

        internal bool Touches(in Shape capsule)
        {
            float dx = center.x - capsule.center.x, dz = center.z - capsule.center.z, far = reach + capsule.radius;
            if (dx * dx + dz * dz > far * far) return false;
            float low = capsule.center.y - capsule.halfSegment, high = capsule.center.y + capsule.halfSegment;
            Vector3 p = capsule.center;
            if (box)
            {
                Vector3 q = p;
                for (int i = 0; i < 4; i++)
                {
                    q = ClosestInBox(p);
                    p.y = Mathf.Clamp(q.y, low, high);
                }
                return (ClosestInBox(p) - p).sqrMagnitude <= capsule.radius * capsule.radius;
            }
            float gap = MathF.Max(0f, MathF.Abs(center.y - capsule.center.y) - halfSegment - capsule.halfSegment);
            return dx * dx + dz * dz + gap * gap <= far * far;
        }

        // تقاطع شعاع مع الصندوق مكبّراً بنصف قطر — distance إن لم يصب.
        internal float Ray(Vector3 origin, Vector3 dir, float distance, float grow)
        {
            Vector3 h = box ? half : new Vector3(radius, halfSegment + radius, radius);
            Vector3 o = origin - center, d = dir;
            if (box) { o = inverse * o; d = inverse * d; }
            float near = 0f, far = distance;
            return Slab(o.x, d.x, h.x + grow, ref near, ref far) && Slab(o.y, d.y, h.y + grow, ref near, ref far) &&
                Slab(o.z, d.z, h.z + grow, ref near, ref far) ? near : distance;
        }

        private static bool Slab(float o, float d, float h, ref float near, ref float far)
        {
            if (MathF.Abs(d) < 1e-6f) return MathF.Abs(o) < h;
            float a = (-h - o) / d, b = (h - o) / d;
            if (a > b) (a, b) = (b, a);
            if (a > near) near = a;
            if (b < far) far = b;
            return near <= far;
        }
    }

    public static class Physics
    {
        public const int DefaultRaycastLayers = -5;
        internal static readonly List<Collider> All = new();

        // العوائق الصلبة لا تتحرك في هذه اللعبة: تُخبز مرة في شبكة خلايا 8م.
        private const float Cell = 8f;
        private struct Solid { internal Collider collider; internal Shape shape; internal int stamp; }
        private static readonly List<Solid> solids = new();
        private static readonly Dictionary<(int, int), List<int>> cells = new();
        private static readonly HashSet<Collider> baked = new();
        private static readonly List<CharacterController> movers = new();
        private static readonly List<int> found = new();
        private static int stamp, bakedVersion = -1;
        internal static int version;

        private static void Bake()
        {
            if (bakedVersion == version) return;
            bakedVersion = version;
            movers.Clear();
            foreach (var c in All)
            {
                if (c is CharacterController cc) { movers.Add(cc); continue; }
                if (c.isTrigger || !baked.Add(c)) continue;
                if (c is MeshCollider m) { Ground.Add(m); continue; }
                var shape = Shape.Of(c);
                solids.Add(new Solid { collider = c, shape = shape });
                Vector3 e = Extents(shape);
                for (int x = Index(shape.center.x - e.x); x <= Index(shape.center.x + e.x); x++)
                    for (int z = Index(shape.center.z - e.z); z <= Index(shape.center.z + e.z); z++)
                    {
                        if (!cells.TryGetValue((x, z), out var list)) cells[(x, z)] = list = new List<int>();
                        list.Add(solids.Count - 1);
                    }
            }
        }

        private static Vector3 Extents(in Shape s)
        {
            if (!s.box) return new Vector3(s.radius, 0f, s.radius);
            Vector3 a = s.rotation * new Vector3(s.half.x, 0, 0), b = s.rotation * new Vector3(0, s.half.y, 0),
                c = s.rotation * new Vector3(0, 0, s.half.z);
            return new Vector3(MathF.Abs(a.x) + MathF.Abs(b.x) + MathF.Abs(c.x), 0f,
                MathF.Abs(a.z) + MathF.Abs(b.z) + MathF.Abs(c.z));
        }

        private static int Index(float v) => (int)MathF.Floor(v / Cell);

        private static List<int> Near(float x0, float z0, float x1, float z1)
        {
            Bake();
            found.Clear();
            stamp++;
            for (int x = Index(MathF.Min(x0, x1)); x <= Index(MathF.Max(x0, x1)); x++)
                for (int z = Index(MathF.Min(z0, z1)); z <= Index(MathF.Max(z0, z1)); z++)
                    if (cells.TryGetValue((x, z), out var list))
                        foreach (int i in list)
                        {
                            var s = solids[i];
                            if (s.stamp == stamp || !s.collider.Live || s.collider.isTrigger) continue;
                            s.stamp = stamp;
                            solids[i] = s;
                            found.Add(i);
                        }
            return found;
        }

        // أعلى سطح تحت القدمين لا يعلو عن ceiling
        internal static float Floor(float x, float z, float radius, float ceiling, out float terrainSlope)
        {
            float best = Ground.Height(x, z, out terrainSlope);
            if (best > ceiling + 1.5f) best = float.MinValue; // تحت الأرض: القشرة فوق الرأس لا أرضية
            float r = radius * 0.6f;
            foreach (int i in Near(x - r, z - r, x + r, z + r))
            {
                var s = solids[i].shape;
                for (int k = 0; k < 5; k++)
                {
                    float px = x + (k == 1 ? r : k == 2 ? -r : 0f), pz = z + (k == 3 ? r : k == 4 ? -r : 0f);
                    float d = s.Ray(new Vector3(px, ceiling, pz), new Vector3(0, -1, 0), 60f, 0f);
                    if (d > 0f && d < 60f && ceiling - d > best) best = ceiling - d;
                }
            }
            return best;
        }

        // يدفع الجسم أفقياً خارج العوائق التي تعلو عتبة الخطوة
        internal static void PushOut(CharacterController self, ref Vector3 position, in Shape body, float feet, float step)
        {
            float low = feet + step + 0.02f, high = feet + (body.halfSegment + body.radius) * 2f;
            float r = body.radius;
            for (int pass = 0; pass < 3; pass++)
            {
                bool moved = false;
                foreach (int i in Near(position.x - r, position.z - r, position.x + r, position.z + r))
                    moved |= Separate(solids[i].shape, ref position, r, low, high);
                foreach (var other in movers)
                    if (!ReferenceEquals(other, self) && other.Live)
                        moved |= Separate(Shape.Of(other), ref position, r, low, high);
                if (!moved) return;
            }
        }

        private static bool Separate(in Shape s, ref Vector3 position, float r, float low, float high)
        {
            float dx = position.x - s.center.x, dz = position.z - s.center.z;
            if (!s.box)
            {
                if (s.center.y - s.halfSegment - s.radius > high || s.center.y + s.halfSegment + s.radius < low) return false;
                float need = r + s.radius, d = MathF.Sqrt(dx * dx + dz * dz);
                if (d >= need) return false;
                if (d < 1e-4f) { dx = 1f; dz = 0f; d = 1f; }
                position.x = s.center.x + dx / d * need;
                position.z = s.center.z + dz / d * need;
                return true;
            }
            float far = s.reach + r;
            if (dx * dx + dz * dz > far * far) return false;
            var p = new Vector3(position.x, Mathf.Clamp(s.center.y, low, high), position.z);
            Vector3 q = p;
            for (int i = 0; i < 3; i++) { q = s.ClosestInBox(p); p.y = Mathf.Clamp(q.y, low, high); }
            q = s.ClosestInBox(p);
            Vector3 away = p - q;
            if (MathF.Abs(away.y) > 0.01f && away.sqrMagnitude > 1e-6f) return false; // تحته أو فوقه
            float gap = MathF.Sqrt(away.x * away.x + away.z * away.z);
            if (gap >= r) return false;
            if (gap > 1e-4f)
            {
                position.x += away.x / gap * (r - gap);
                position.z += away.z / gap * (r - gap);
                return true;
            }
            // المركز داخل الصندوق: أقصر مخرج جانبي
            Vector3 l = s.inverse * (p - s.center);
            Vector3 exit = s.half.x - MathF.Abs(l.x) < s.half.z - MathF.Abs(l.z)
                ? new Vector3(MathF.CopySign(s.half.x - MathF.Abs(l.x) + r, l.x), 0, 0)
                : new Vector3(0, 0, MathF.CopySign(s.half.z - MathF.Abs(l.z) + r, l.z));
            exit = s.rotation * exit;
            position.x += exit.x;
            position.z += exit.z;
            return true;
        }

        public static int SphereCastNonAlloc(Vector3 origin, float radius, Vector3 direction, RaycastHit[] results,
            float maxDistance, int layerMask, QueryTriggerInteraction query)
        {
            Vector3 end = origin + direction * maxDistance;
            int count = 0;
            foreach (int i in Near(MathF.Min(origin.x, end.x) - radius, MathF.Min(origin.z, end.z) - radius,
                MathF.Max(origin.x, end.x) + radius, MathF.Max(origin.z, end.z) + radius))
            {
                float d = solids[i].shape.Ray(origin, direction, maxDistance, radius);
                if (d < maxDistance && count < results.Length)
                    results[count++] = new RaycastHit { distance = d, collider = solids[i].collider };
            }
            // التضاريس: وجهها العلوي فقط، كشبكة تصادم من جهة واحدة
            if (count < results.Length && origin.y > Ground.Height(origin.x, origin.z, out _))
                for (float d = 0.2f; d <= maxDistance; d += 0.2f)
                {
                    Vector3 p = origin + direction * d;
                    float h = Ground.Height(p.x, p.z, out _);
                    if (p.y - radius >= h) continue;
                    results[count++] = new RaycastHit { distance = d - 0.2f, collider = Ground.Any };
                    break;
                }
            return count;
        }

        private static readonly HashSet<(Collider, Collider)> touching = new();

        private static readonly List<Collider> struck = new(); // من يصح أن يدخل مشغلاً: عشرات من أصل ألف

        internal static void StepTriggers()
        {
            Bake();
            struck.Clear();
            foreach (var c in All)
                if (c is CharacterController || (c.isTrigger && c is CapsuleCollider)) struck.Add(c);
            for (int i = 0; i < All.Count; i++)
            {
                var zone = All[i];
                if (!zone.isTrigger || !zone.Live)
                {
                    if (touching.Count > 0 && zone.isTrigger) touching.RemoveWhere(p => ReferenceEquals(p.Item1, zone));
                    continue;
                }
                var listener = zone.owner.GetComponent<MonoBehaviour>();
                if (listener is null || listener.onTriggerEnter is null) continue;
                bool body = zone.owner.GetComponent<Rigidbody>() is not null;
                var shape = Shape.Of(zone);
                for (int j = 0; j < struck.Count && zone.Live; j++)
                {
                    var other = struck[j];
                    // Unity: مشغلان يتصادمان فقط إن حمل أحدهما Rigidbody
                    if (!(body || other is CharacterController) || !other.Live) continue;
                    if (shape.Touches(Shape.Of(other)))
                    {
                        if (touching.Add((zone, other))) listener.onTriggerEnter(other);
                    }
                    else touching.Remove((zone, other));
                }
            }
        }
    }

    // تصادم التضاريس: مثلثات الشبكات مفهرسة بخلايا xz.
    internal static class Ground
    {
        private const float Cell = 2f;
        private static readonly Dictionary<(int, int), List<(Vector3 a, Vector3 b, Vector3 c)>> cells = new();
        internal static Collider Any;

        internal static void Add(MeshCollider collider)
        {
            Any = collider;
            Vector3 o = collider.transform.position;
            var v = collider.sharedMesh.vertices;
            var t = collider.sharedMesh.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = v[t[i]] + o, b = v[t[i + 1]] + o, c = v[t[i + 2]] + o;
                var key = Key((a.x + b.x + c.x) / 3f, (a.z + b.z + c.z) / 3f);
                if (!cells.TryGetValue(key, out var list)) cells[key] = list = new(2);
                list.Add((a, b, c));
            }
        }

        private static (int, int) Key(float x, float z) => ((int)MathF.Floor(x / Cell), (int)MathF.Floor(z / Cell));

        internal static float Height(float x, float z, out float slope)
        {
            slope = 1f;
            if (!cells.TryGetValue(Key(x, z), out var list)) return float.MinValue;
            foreach (var (a, b, c) in list)
            {
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                float u = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d;
                float w = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d;
                if (u < -0.001f || w < -0.001f || u + w > 1.001f) continue;
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                slope = MathF.Abs(n.y);
                return u * a.y + w * b.y + (1f - u - w) * c.y;
            }
            return float.MinValue;
        }
    }

    public class CharacterController : Collider
    {
        private const float WalkableSlope = 0.7071f; // slopeLimit 45°
        public float height = 2f;
        public float radius = 0.5f;
        public Vector3 center;
        public float stepOffset = 0.3f;
        public bool isGrounded { get; private set; }
        private float fall;

        public void SimpleMove(Vector3 speed)
        {
            fall = isGrounded ? -1f : fall - 9.81f * Time.deltaTime;
            Move(new Vector3(speed.x, fall, speed.z) * Time.deltaTime);
        }

        public void Move(Vector3 motion)
        {
            if (!Live) return;
            var body = Shape.Of(this);
            Vector3 offset = body.center - transform.position;
            float half = body.halfSegment + body.radius;
            Vector3 p = body.center;
            float feet = p.y - half;

            float planar = MathF.Sqrt(motion.x * motion.x + motion.z * motion.z);
            int steps = Math.Max(1, (int)MathF.Ceiling(planar / (body.radius * 0.6f)));
            for (int i = 0; i < steps; i++)
            {
                Vector3 before = p;
                p.x += motion.x / steps;
                p.z += motion.z / steps;
                Physics.PushOut(this, ref p, body, feet, stepOffset);
                float ground = Physics.Floor(p.x, p.z, body.radius, feet + stepOffset, out float slope);
                float terrain = Ground.Height(p.x, p.z, out _);
                bool cliff = ground == terrain && slope < WalkableSlope && ground > feet + 0.001f;
                if (cliff || (terrain > feet + stepOffset && terrain < feet + 1.5f)) p = before; // منحدر أشد من 45°
                else if (ground > feet) feet = ground; // صعود عتبة
            }

            feet += motion.y;
            float floor = Physics.Floor(p.x, p.z, body.radius, feet - MathF.Min(0f, motion.y) + stepOffset, out _);
            isGrounded = motion.y <= 0f && feet <= floor + 0.001f;
            if (feet < floor) feet = floor;
            p.y = feet + half;
            transform.position = p - offset;
        }
    }
}
