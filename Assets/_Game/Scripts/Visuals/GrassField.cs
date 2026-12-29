using System.Collections.Generic;
using SoulsGame.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SoulsGame.Visuals
{
    // عشب ونباتات حول الكاميرا فقط: خلايا 16م تُولّد حتمياً عند الاقتراب وتُرسم
    // بالتكرار — آلاف النصال بعشرات نداءات الرسم وبلا كائنات في المشهد.
    public class GrassField : MonoBehaviour
    {
        public const float Cell = 16f;
        private const float Reach = 56f;
        private const int TuftsPerCell = 1000;

        private Material material;
        private Mesh tuft;
        private Transform player;
        private readonly Dictionary<Vector2Int, Matrix4x4[]> cells = new Dictionary<Vector2Int, Matrix4x4[]>();
        private readonly List<Vector2Int> stale = new List<Vector2Int>();
        private static readonly int PlayerId = Shader.PropertyToID("_SoulsPlayer");

        public static GrassField Install(Material material, Transform player)
        {
            if (material == null) return null;
            var f = new GameObject("GrassField").AddComponent<GrassField>();
            f.material = material; f.player = player; f.tuft = BuildTuft();
            return f;
        }

        private void OnDestroy() { if (tuft != null) Destroy(tuft); }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (player != null) Shader.SetGlobalVector(PlayerId, player.position - Vector3.up * 0.9f);
            Vector3 eye = cam.transform.position;
            int budget = cells.Count == 0 ? 100 : 2;
            int cx = Mathf.FloorToInt(eye.x / Cell), cz = Mathf.FloorToInt(eye.z / Cell), n = Mathf.CeilToInt(Reach / Cell);
            var rp = new RenderParams(material) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, lightProbeUsage = LightProbeUsage.Off };
            for (int x = cx - n; x <= cx + n; x++)
                for (int z = cz - n; z <= cz + n; z++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs((x + 0.5f) * Cell - eye.x) - Cell * 0.5f);
                    float dz = Mathf.Max(0f, Mathf.Abs((z + 0.5f) * Cell - eye.z) - Cell * 0.5f);
                    if (dx * dx + dz * dz > Reach * Reach) continue;
                    var key = new Vector2Int(x, z);
                    if (!cells.TryGetValue(key, out var list))
                    {
                        if (budget-- <= 0) continue;
                        cells[key] = list = Grow(x, z);
                    }
                    if (list.Length == 0) continue;
                    var mid = new Vector3((x + 0.5f) * Cell, list[0].m13, (z + 0.5f) * Cell);
                    rp.worldBounds = new Bounds(mid, new Vector3(Cell + 2f, 14f, Cell + 2f));
                    Graphics.RenderMeshInstanced(rp, tuft, 0, list);
                }
            if (cells.Count < 160) return;
            stale.Clear();
            foreach (var k in cells.Keys)
                if (Mathf.Abs(k.x - cx) > n + 2 || Mathf.Abs(k.y - cz) > n + 2) stale.Add(k);
            foreach (var k in stale) cells.Remove(k);
        }

        public static Matrix4x4[] Grow(int cellX, int cellZ)
        {
            var rng = new System.Random(cellX * 73856093 ^ cellZ * 19349663);
            var list = new List<Matrix4x4>(TuftsPerCell);
            for (int i = 0; i < TuftsPerCell; i++)
            {
                float x = (cellX + (float)rng.NextDouble()) * Cell, z = (cellZ + (float)rng.NextDouble()) * Cell;
                float yaw = (float)rng.NextDouble() * 360f, size = (float)rng.NextDouble(), keep = (float)rng.NextDouble();
                if (!WorldHeightmap.IsInsideWorld(x, z)) continue;
                float g = GroundMap.Grass(x, z);
                if (keep > g) continue;
                float h = Mathf.Lerp(0.55f, 1.25f, size) * (0.55f + 0.6f * g);
                list.Add(Matrix4x4.TRS(new Vector3(x, WorldHeightmap.GetHeight(x, z) - 0.03f, z),
                    Quaternion.Euler(0f, yaw, 0f), new Vector3(0.9f + size * 0.5f, h, 0.9f + size * 0.5f)));
            }
            return list.ToArray();
        }

        // حزمة 16 نصلاً مقوّسة، ارتفاعها ~0.5م
        private static Mesh BuildTuft()
        {
            var rng = new System.Random(5);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i < 16; i++)
            {
                float a = R(0f, 6.28f), r = R(0.02f, 0.42f), h = R(0.28f, 0.56f), w = R(0.013f, 0.024f), lean = R(0.08f, 0.26f), f = R(0f, 6.28f);
                var root = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                var side = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * w; var dir = new Vector3(-Mathf.Sin(f), 0f, Mathf.Cos(f)) * lean;
                int s = v.Count;
                v.Add(root - side); v.Add(root + side);
                v.Add(root - side * 0.75f + dir * 0.3f + Vector3.up * h * 0.55f); v.Add(root + side * 0.75f + dir * 0.3f + Vector3.up * h * 0.55f);
                v.Add(root + dir + Vector3.up * h);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 0.55f)); uv.Add(new Vector2(1, 0.55f)); uv.Add(new Vector2(0.5f, 1));
                tris.AddRange(new[] { s, s + 2, s + 1, s + 1, s + 2, s + 3, s + 2, s + 4, s + 3 });
            }
            var m = new Mesh { name = "GrassTuft" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
