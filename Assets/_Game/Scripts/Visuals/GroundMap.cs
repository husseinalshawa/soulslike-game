using SoulsGame.Core;
using SoulsGame.World;
using UnityEngine;

namespace SoulsGame.Visuals
{
    // خريطة الأرض: أين الطرق والغابة والرماد والطين والحصى. دوال حتمية صافية
    // يقرؤها شيدر الأرض (كخامة) والعشب والتفاصيل (مباشرة) فتتطابق الثلاثة.
    public static class GroundMap
    {
        public const int Size = 512;

        // خطوط الطرق (x,z) — تصل الحصن بكل موقع كي يقود الطريق عين اللاعب
        public static readonly Vector2[][] Roads =
        {
            new[] { new Vector2(0, -19), new Vector2(3, -45), new Vector2(-2, -70), new Vector2(0, -92) },
            new[] { new Vector2(0, -98), new Vector2(24, -96), new Vector2(50, -88), new Vector2(76, -86) },
            new[] { new Vector2(50, -88), new Vector2(57, -68) },
            new[] { new Vector2(0, -100), new Vector2(-34, -112), new Vector2(-62, -126), new Vector2(-104, -136), new Vector2(-137, -143) },
            new[] { new Vector2(3, -45), new Vector2(-30, -52), new Vector2(-66, -36), new Vector2(-98, -16) },
            new[] { new Vector2(-98, -16), new Vector2(-116, 6), new Vector2(-138, 20) },
            new[] { new Vector2(2, -102), new Vector2(12, -128), new Vector2(34, -148), new Vector2(72, -153), new Vector2(108, -140), new Vector2(136, -144) },
            new[] { new Vector2(3, -45), new Vector2(44, -34), new Vector2(72, 0), new Vector2(84, 32), new Vector2(90, 50) },
            new[] { new Vector2(72, 0), new Vector2(64, 48), new Vector2(46, 98), new Vector2(30, 130), new Vector2(26, 147) },
            new[] { new Vector2(46, 98), new Vector2(-4, 92), new Vector2(-50, 98), new Vector2(-80, 112), new Vector2(-106, 136) },
            new[] { new Vector2(-116, 6), new Vector2(-126, 48), new Vector2(-108, 88), new Vector2(-80, 112) },
        };

        public static float RoadDistance(float x, float z)
        {
            float wx = x + Mathf.Sin(z * 0.11f) * 1.6f + Mathf.Sin(z * 0.31f + x * 0.2f) * 0.5f;
            float wz = z + Mathf.Sin(x * 0.09f + 1f) * 1.6f;
            var p = new Vector2(wx, wz);
            float best = 1e9f;
            foreach (var road in Roads)
                for (int i = 1; i < road.Length; i++)
                {
                    Vector2 a = road[i - 1], ab = road[i] - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                    float d = (p - a - ab * t).sqrMagnitude;
                    if (d < best) best = d;
                }
            return Mathf.Sqrt(best);
        }

        // أقرب نقطة على محور الطريق المرسوم (المتموج)
        public static Vector2 SnapToRoad(Vector2 p)
        {
            for (int n = 0; n < 14; n++)
            {
                float d = RoadDistance(p.x, p.y);
                if (d < 0.12f) break;
                p -= new Vector2(RoadDistance(p.x + 0.1f, p.y) - d, RoadDistance(p.x, p.y + 0.1f) - d) * (d * 8f);
            }
            return p;
        }

        public static bool InCave(float x, float z) => x < -133.5f && x > -171f && z > 11f && z < 29f;

        // أرضية الكهف تراب لا عشب
        public static float Path(float x, float z) => InCave(x, z) ? 1f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.3f, 3.1f, RoadDistance(x, z)));

        public static float Forest(float x, float z) => Disc(x, z, GameBootstrap.DarkForestCenter, 46f, 66f);

        public static float Ash(float x, float z) =>
            Mathf.Max(Disc(x, z, GameBootstrap.BossGrounds[2], 24f, 52f), Disc(x, z, GameBootstrap.BossGrounds[6], 15f, 34f));

        public static float Mud(float x, float z)
        {
            float m = Mathf.Max(Disc(x, z, WorldHeightmap.MarshCenter, 34f, 52f), Disc(x, z, GameBootstrap.BossGrounds[4], 12f, 40f) * 0.75f);
            return Mathf.Max(m, Disc(x, z, GameBootstrap.BossGrounds[0], 10f, 24f) * 0.8f);
        }

        // حصى الحصن: داخل الأسوار وغرفة الزعيم وساحة القرية
        public static float Cobble(float x, float z)
        {
            float fort = Mathf.Max(Mathf.Abs(x) - 21f, Mathf.Max(-22f - z, z - 43f));
            float inside = 1f - Mathf.InverseLerp(0f, 3f, fort);
            return Mathf.Max(inside, Disc(x, z, WorldDetails.Village, 4f, 9f));
        }

        // ما تحت القدم — يختار صوت الخطوة
        public static string Surface(Vector3 p)
        {
            float dx = p.x - WorldHeightmap.MarshCenter.x, dz = p.z - WorldHeightmap.MarshCenter.z;
            if (dx * dx + dz * dz < 36f * 36f && WorldHeightmap.GetHeight(p.x, p.z) < WorldHeightmap.MarshWaterY) return "water";
            return InCave(p.x, p.z) || Cobble(p.x, p.z) > 0.5f ? "stone" : "dirt";
        }

        // كثافة العشب 0..1
        public static float Grass(float x, float z)
        {
            float g = 1f - Mathf.Max(Path(x, z), Cobble(x, z));
            g *= 1f - Ash(x, z) * 0.95f;
            g *= 1f - Mud(x, z) * 0.7f;
            g *= 1f - Forest(x, z) * 0.45f;
            float dx = x - WorldHeightmap.MarshCenter.x, dz = z - WorldHeightmap.MarshCenter.z;
            if (dx * dx + dz * dz < 38f * 38f) return 0f;
            if (x < -132f && x > -172f && z > 9f && z < 31f) return 0f; // الكهف
            foreach (var b in GameBootstrap.BossGrounds) g *= 0.35f + 0.65f * (1f - Disc(x, z, b, 9f, 15f));
            return Mathf.Clamp01(g * (0.55f + 1.1f * Mathf.PerlinNoise(x * 0.07f + 40f, z * 0.07f + 90f)));
        }

        private static float Disc(float x, float z, Vector3 c, float inner, float outer)
        {
            float dx = x - c.x, dz = z - c.z;
            float t = Mathf.InverseLerp(outer, inner, Mathf.Sqrt(dx * dx + dz * dz));
            return t * t * (3f - 2f * t);
        }

        public static void Bake(out Texture2D splat0, out Texture2D splat1)
        {
            var a = new Color32[Size * Size];
            var b = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float wx = ((x + 0.5f) / Size - 0.5f) * WorldHeightmap.HalfSize * 2f;
                    float wz = ((y + 0.5f) / Size - 0.5f) * WorldHeightmap.HalfSize * 2f;
                    float cobble = Cobble(wx, wz);
                    a[y * Size + x] = new Color32(To8(Path(wx, wz) * (1f - cobble)), To8(Forest(wx, wz)), To8(Ash(wx, wz)), To8(Mud(wx, wz)));
                    b[y * Size + x] = new Color32(To8(cobble), 0, 0, 255);
                }
            splat0 = Make(a); splat1 = Make(b);
        }

        private static byte To8(float v) => (byte)(Mathf.Clamp01(v) * 255f);

        private static Texture2D Make(Color32[] px)
        {
            var t = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px); t.Apply(false, true);
            return t;
        }

        // مصفوفة طبقات من خامات مضغوطة متطابقة المقاس (نسخ على المعالج الرسومي)
        public static Texture2DArray Stack(Texture2D[] layers, bool linear)
        {
            var first = layers[0];
            var arr = new Texture2DArray(first.width, first.height, layers.Length, first.format, true, linear) { anisoLevel = 8, wrapMode = TextureWrapMode.Repeat };
            for (int i = 0; i < layers.Length; i++) Graphics.CopyTexture(layers[i], 0, arr, i);
            return arr;
        }
    }
}
