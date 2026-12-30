using System.Collections.Generic;
using SoulsGame.Core;
using SoulsGame.Data;
using UnityEngine;

namespace SoulsGame.World
{
    // غابة الرماد (المرحلة 9-1): مخطط حتمي خالص — طريق تدله الفوانيس، أربعة فروع
    // تنتهي بأحجار، وساحة مسيّجة بالشوك — ثم بناؤه من أشكال بسيطة.
    public static class AshForest
    {
        public static readonly Vector3 Center = new Vector3(-104f, 0f, 116f);
        public const float Radius = 48f;
        public static readonly Vector3 ArenaCenter = new Vector3(-120f, 0f, 136f);
        public const float ArenaRadius = 20f;
        public const float ThicketRadius = 20.5f;
        public static readonly Vector3 GateCenter = new Vector3(-99.5f, 0f, 136f); // المدخل شرقاً
        public static readonly Vector3 GraceSpot = new Vector3(-93f, 0f, 135f);

        public const float FogDensity = 0.05f;
        public static readonly Color FogColor = new Color(0.56f, 0.55f, 0.53f);

        // [0] الطريق الرئيسي، [1..4] الفروع بترتيب StoneSpots
        public static readonly Vector3[][] Trails =
        {
            new[] { P(-58, 88), P(-76, 95), P(-90, 86), P(-104, 92), P(-108, 106), P(-94, 114), P(-86, 126), P(-93, 134), P(-99.5f, 136) },
            new[] { P(-104, 92), P(-116, 88), P(-128, 97) },
            new[] { P(-108, 106), P(-122, 104), P(-134, 109) },
            new[] { P(-76, 95), P(-70, 108), P(-73, 121) },
            new[] { P(-86, 126), P(-78, 136), P(-86, 148) }
        };
        public static readonly Vector3[] StoneSpots = { P(-128, 97), P(-134, 109), P(-73, 121), P(-86, 148) };
        // كل رامٍ يغطي مقطعاً من الطريق: يراك وتراه. ولا أحد منهم يبلغ الراحة بنظره
        public static readonly Vector3[] ArcherSpots = { P(-106, 94), P(-91, 109), P(-124, 104), P(-70, 146) };
        public static readonly Vector3[] SoldierSpots = { P(-86, 91), P(-111, 103), P(-72, 116), P(-83, 144) };

        private static Vector3 P(float x, float z) => new Vector3(x, 0f, z);

        private const float TrailClear = 2.5f;
        private const float SpotClear = 2.2f;
        private const float TreeSpacing = 3.5f;
        private const int TreeTarget = 240;

        public static List<ScatterItem> Trees()
        {
            var trees = new List<ScatterItem>();
            uint state = 90210;
            for (int attempt = 0; attempt < 9000 && trees.Count < TreeTarget; attempt++)
            {
                float x = Center.x + (WorldScatter.Next01(ref state) * 2f - 1f) * (Radius - 1f);
                float z = Center.z + (WorldScatter.Next01(ref state) * 2f - 1f) * (Radius - 1f);
                if (!Plantable(x, z, trees))
                    continue;
                trees.Add(new ScatterItem
                {
                    Kind = ScatterKind.DeadTree,
                    Position = new Vector3(x, WorldHeightmap.GetHeight(x, z), z),
                    Scale = 0.8f + WorldScatter.Next01(ref state) * 0.7f,
                    Rotation = WorldScatter.Next01(ref state) * 360f
                });
            }
            return trees;
        }

        private static bool Plantable(float x, float z, List<ScatterItem> trees)
        {
            if (Distance(x, z, Center) > Radius - 1f || Distance(x, z, ArenaCenter) < ThicketRadius + 2f ||
                Distance(x, z, GraceSpot) < 4f)
                return false;
            foreach (var trail in Trails)
                for (int i = 0; i + 1 < trail.Length; i++)
                    if (ToSegment(x, z, trail[i], trail[i + 1]) < TrailClear)
                        return false;
            foreach (var spots in new[] { StoneSpots, ArcherSpots, SoldierSpots })
                foreach (var spot in spots)
                    if (Distance(x, z, spot) < SpotClear)
                        return false;
            foreach (var tree in trees)
                if (Distance(x, z, tree.Position) < TreeSpacing)
                    return false;
            return true;
        }

        public static float Distance(float x, float z, Vector3 to) =>
            Mathf.Sqrt((x - to.x) * (x - to.x) + (z - to.z) * (z - to.z));

        private static float ToSegment(float x, float z, Vector3 a, Vector3 b)
        {
            float dx = b.x - a.x, dz = b.z - a.z;
            float t = Mathf.Clamp01(((x - a.x) * dx + (z - a.z) * dz) / (dx * dx + dz * dz));
            return Distance(x, z, new Vector3(a.x + dx * t, 0f, a.z + dz * t));
        }

        public struct Segment
        {
            public Vector3 Position;
            public Vector3 Scale;
            public float Yaw;
        }

        // 36 مقطعاً كل 10 درجات؛ مقطع الزاوية صفر هو المدخل
        public static List<Segment> ThicketSegments()
        {
            var segments = new List<Segment>();
            for (int i = 1; i < 36; i++)
            {
                float angle = i * 10f * Mathf.Deg2Rad;
                segments.Add(new Segment
                {
                    Position = ArenaCenter + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * ThicketRadius,
                    Scale = new Vector3(3.7f, 4.4f, 1f),
                    Yaw = 90f - i * 10f
                });
            }
            return segments;
        }

        // 0 خارج الغابة، 1 في عمقها، وأخف داخل الساحة
        public static float FogAt(Vector3 position)
        {
            float d = Distance(position.x, position.z, Center);
            float t = Mathf.Clamp01((Radius + 6f - d) / 18f);
            float amount = t * t * (3f - 2f * t);
            float open = Mathf.Clamp01((ArenaRadius + 3f - Distance(position.x, position.z, ArenaCenter)) / 5f);
            return amount * Mathf.Lerp(1f, 0.28f, open);
        }

        // غطاء الرماد على الأرض: يتلاشى عند الحافة
        public static float Cover(float x, float z) =>
            Mathf.Clamp01((Radius + 4f - Distance(x, z, Center)) / 10f) * 0.9f;

        // ---- البناء ----

        public static void Build(Transform parent, WorldTheme theme)
        {
            var bark = new Color(0.36f, 0.34f, 0.33f);
            foreach (var tree in Trees())
                BuildTree(parent, tree, bark);

            float level = WorldHeightmap.GetHeight(ArenaCenter.x, ArenaCenter.z);
            var thorn = new Color(0.2f, 0.17f, 0.17f);
            uint state = 4711;
            foreach (var segment in ThicketSegments())
            {
                // جدار تصادم غير مرئي، وقلب داكن منخفض تغطيه سيقان متشابكة
                var wall = GameBootstrap.CreateBox("Thicket", segment.Position + Vector3.up * (level + 1.4f), segment.Scale, thorn);
                var hiddenCore = wall.GetComponent<Renderer>();
                if (hiddenCore != null) hiddenCore.enabled = false; // تصادم فقط: الشوك هو ما يُرى
                wall.transform.rotation = Quaternion.Euler(0f, segment.Yaw, 0f);
                wall.transform.SetParent(parent, true);
                Quaternion facing = Quaternion.Euler(0f, segment.Yaw, 0f);
                var core = Decoration(PrimitiveType.Cube, "BrambleCore", parent, thorn);
                core.transform.position = segment.Position + Vector3.up * (level + 0.9f);
                core.transform.rotation = facing;
                core.transform.localScale = new Vector3(3.8f, 2.6f, 0.7f);
                for (int i = 0; i < 15; i++)
                {
                    float Next(float low, float high) => low + WorldScatter.Next01(ref state) * (high - low);
                    float reach = Next(1.5f, 3f), shade = Next(0.75f, 1.35f);
                    var stem = Decoration(PrimitiveType.Cylinder, "Bramble", parent,
                        new Color(bark.r * 0.62f * shade, bark.g * 0.58f * shade, bark.b * 0.56f * shade));
                    Quaternion lean = facing * Quaternion.Euler(Next(-16f, 16f), 0f, Next(-42f, 42f));
                    stem.transform.position = segment.Position + facing * new Vector3(Next(-1.8f, 1.8f), 0f, Next(-0.75f, 0.75f))
                        + Vector3.up * (level + reach * 0.86f);
                    stem.transform.rotation = lean;
                    float thick = Next(0.14f, 0.38f);
                    stem.transform.localScale = new Vector3(thick, reach, thick);
                }
            }

            var main = Trails[0];
            for (int i = 1; i < main.Length - 1; i++)
                BuildLantern(parent, i, Beside(main[i], main[i + 1]));
        }

        // بجانب الطريق لا فيه
        private static Vector3 Beside(Vector3 at, Vector3 next)
        {
            Vector3 along = (next - at).normalized;
            Vector3 p = at + new Vector3(along.z, 0f, -along.x) * 1.7f;
            return WorldBuilder.OnGround(p.x, p.z, 0f);
        }

        private static void BuildLantern(Transform parent, int index, Vector3 foot)
        {
            var post = Decoration(PrimitiveType.Cylinder, "LanternPost", parent, new Color(0.2f, 0.18f, 0.17f));
            post.transform.position = foot + Vector3.up * 1.1f;
            post.transform.localScale = new Vector3(0.12f, 1.1f, 0.12f);
            var light = Decoration(PrimitiveType.Sphere, $"Lantern_{index}", parent, new Color(1f, 0.72f, 0.36f));
            light.transform.position = foot + Vector3.up * 2.35f;
            light.transform.localScale = new Vector3(0.34f, 0.42f, 0.34f);
            var glow = WorldBuilder.Unlit(new Color(1f, 0.72f, 0.36f));
            if (glow != null) light.GetComponent<Renderer>().material = glow;
        }

        private static void BuildTree(Transform parent, ScatterItem tree, Color bark)
        {
            float height = 7f * tree.Scale;
            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "AshTree";
            trunk.transform.SetParent(parent, false);
            trunk.transform.position = tree.Position + Vector3.up * (height * 0.5f - 0.2f);
            trunk.transform.localScale = new Vector3(0.42f * tree.Scale, height * 0.5f, 0.42f * tree.Scale);
            trunk.transform.rotation = Quaternion.Euler(0f, tree.Rotation, 0f);
            GameBootstrap.Tint(trunk, bark);
            for (int i = 0; i < 3; i++)
            {
                var branch = Decoration(PrimitiveType.Cylinder, "Branch", parent, bark);
                Quaternion lean = Quaternion.Euler(0f, tree.Rotation + i * 125f, 0f) * Quaternion.Euler(48f - i * 8f, 0f, 0f);
                float reach = (1.5f - i * 0.25f) * tree.Scale;
                branch.transform.position = tree.Position + Vector3.up * (height * (0.55f + i * 0.16f)) + lean * Vector3.up * reach;
                branch.transform.rotation = lean;
                branch.transform.localScale = new Vector3(0.16f, reach, 0.16f) * tree.Scale;
            }
        }

        private static GameObject Decoration(PrimitiveType type, string name, Transform parent, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            GameBootstrap.Tint(go, color);
            var solid = go.GetComponent<Collider>();
            if (solid != null)
            {
                solid.enabled = false;
                Object.Destroy(solid); // آلاف الزينة: المتصفح يفحص كل متصادم مسجل كل إطار
            }
            return go;
        }
    }
}
