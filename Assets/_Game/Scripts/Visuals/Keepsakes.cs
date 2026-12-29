using System.Collections.Generic;
using SoulsGame.Core;
using UnityEngine;

namespace SoulsGame.Visuals
{
    // آخر الأشكال البدائية في العالم: الجرس الصدئ، وبلورة أرواح الكهف، ونار
    // المخيمات. يُستبدل الشكل على نفس الراسم، فيبقى إخفاؤه عند الالتقاط كما هو.
    public class Keepsakes : MonoBehaviour
    {
        private readonly List<Transform> fires = new List<Transform>();
        private Renderer cache;
        private Light cacheLight;
        private float debt;

        public static Keepsakes Install(GameBootstrap game, CharacterCatalog catalog, ArtLibrary art)
        {
            var k = new GameObject("Keepsakes").AddComponent<Keepsakes>();
            if (game.BellPickup != null)
                Reshape(game.BellPickup.transform, BellMesh(), ActorBody.Variant(catalog, "RustSteel", new Color(0.34f, 0.27f, 0.2f), null), Vector3.one * 0.42f);
            if (game.Cache != null)
            {
                var glow = ActorBody.Variant(catalog, "Blade", new Color(1f, 0.72f, 0.3f), new Color(0.55f, 0.3f, 0.07f));
                Reshape(game.Cache.transform, CrystalMesh(), glow, Vector3.one * 0.55f);
                k.cache = game.Cache.GetComponent<Renderer>();
                k.cacheLight = new GameObject("CacheLight").AddComponent<Light>();
                k.cacheLight.transform.SetParent(k.transform, false);
                k.cacheLight.transform.position = game.Cache.transform.position + Vector3.up * 0.2f;
                k.cacheLight.type = LightType.Point; k.cacheLight.color = Fx.Soul;
                k.cacheLight.range = 8f; k.cacheLight.intensity = 3f; k.cacheLight.shadows = LightShadows.None;
            }
            var wood = art != null && art.kitWood != null ? art.kitWood : catalog.FindMaterial("Leather");
            foreach (var t in FindObjectsByType<Transform>())
            {
                if (t.name != "Campfire") continue;
                Reshape(t, LogsMesh(), wood, Vector3.one);
                k.fires.Add(t);
            }
            return k;
        }

        private void Update()
        {
            if (Fx.Instance == null) return;
            bool full = cache != null && cache.enabled;
            if (cacheLight != null) cacheLight.enabled = full;
            if (full) cache.transform.Rotate(0f, Time.deltaTime * 25f, 0f, Space.World);

            var cam = Camera.main;
            if (cam == null) return;
            debt += Time.deltaTime * 46f;
            int n = Mathf.FloorToInt(debt);
            debt -= n;
            foreach (var f in fires)
            {
                if (f == null || (f.position - cam.transform.position).sqrMagnitude > 4900f) continue;
                for (int i = 0; i < n; i++)
                {
                    Vector2 c = Random.insideUnitCircle * 0.2f;
                    bool spark = Random.value < 0.15f;
                    Fx.Instance.Rise(f.position + new Vector3(c.x, Random.Range(-0.1f, 0.35f), c.y),
                        spark ? Fx.Ember * 3f : Color.Lerp(Fx.Ember, Fx.Soul, Random.value * 0.5f) * 1.5f,
                        spark ? 0.05f : Random.Range(0.22f, 0.42f), spark ? 1.8f : 0.5f);
                }
            }
        }

        private static void Reshape(Transform t, Mesh mesh, Material material, Vector3 scale)
        {
            var filter = t.GetComponent<MeshFilter>();
            var renderer = t.GetComponent<Renderer>();
            if (filter == null || renderer == null) return;
            filter.sharedMesh = mesh;
            if (material != null) renderer.sharedMaterial = material;
            renderer.enabled = true;
            t.localScale = scale;
        }

        // ---- أشكال ----

        private static readonly Vector2[] Bell =
        {
            new Vector2(0f, 0.5f), new Vector2(0.09f, 0.5f), new Vector2(0.1f, 0.4f), new Vector2(0.24f, 0.36f), new Vector2(0.31f, 0.24f),
            new Vector2(0.33f, 0f), new Vector2(0.38f, -0.25f), new Vector2(0.5f, -0.44f), new Vector2(0.51f, -0.5f), new Vector2(0.45f, -0.5f),
            new Vector2(0.33f, -0.22f), new Vector2(0.27f, 0.2f), new Vector2(0f, 0.3f)
        };

        public static Mesh BellMesh() => Lathe("Bell", Bell, 28, false);

        private static Mesh CrystalMesh() => Lathe("Crystal",
            new[] { new Vector2(0f, 1f), new Vector2(0.34f, 0.35f), new Vector2(0.4f, 0.05f), new Vector2(0f, -0.9f) }, 6, true);

        private static Mesh LogsMesh()
        {
            var log = Lathe("Log", new[] { new Vector2(0f, 0.5f), new Vector2(0.055f, 0.5f), new Vector2(0.075f, -0.5f), new Vector2(0f, -0.5f) }, 8, false);
            var parts = new CombineInstance[6];
            for (int i = 0; i < parts.Length; i++)
            {
                float a = i * 60f + (i % 2) * 14f;
                parts[i].mesh = log;
                parts[i].transform = Matrix4x4.TRS(Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.02f, 0.17f), Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(-34f, 0f, 0f), new Vector3(1f, 0.72f, 1f));
            }
            var mesh = new Mesh { name = "Logs" };
            mesh.CombineMeshes(parts);
            mesh.RecalculateTangents();
            Destroy(log);
            return mesh;
        }

        // جسم دوراني من مقطع جانبي (نصف قطر، ارتفاع) من الأعلى إلى الأسفل
        private static Mesh Lathe(string name, Vector2[] profile, int sides, bool faceted)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int r = 0; r < profile.Length; r++)
                for (int s = 0; s <= sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    v.Add(new Vector3(Mathf.Cos(a) * profile[r].x, profile[r].y, Mathf.Sin(a) * profile[r].x));
                    uv.Add(new Vector2((float)s / sides, (float)r / (profile.Length - 1)));
                }
            for (int r = 0; r < profile.Length - 1; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a = r * (sides + 1) + s, b = a + sides + 1;
                    tris.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                }
            if (faceted)
            {
                var fv = new List<Vector3>(); var fu = new List<Vector2>();
                for (int i = 0; i < tris.Count; i++) { fv.Add(v[tris[i]]); fu.Add(uv[tris[i]]); tris[i] = i; }
                v = fv; uv = fu;
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            return mesh;
        }
    }
}
