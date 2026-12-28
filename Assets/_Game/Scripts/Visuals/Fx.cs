using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SoulsGame.Visuals
{
    // كل المؤثرات اللحظية من مجموعة أنظمة جسيمات ثابتة العدد (لا إنشاء لكل حدث):
    // شرر، دم، غبار، جمر، دخان — وحلقات صدمة وأضواء وميض من أحواض معاد تدويرها.
    public class Fx : MonoBehaviour
    {
        public static Fx Instance { get; private set; }

        public static readonly Color Ember = new Color(1f, 0.42f, 0.1f);
        public static readonly Color Moon = new Color(0.45f, 0.72f, 1f);
        public static readonly Color Rot = new Color(0.55f, 0.9f, 0.25f);
        public static readonly Color Soul = new Color(1f, 0.78f, 0.35f);
        public static readonly Color BloodRed = new Color(0.4f, 0.015f, 0.01f);

        private ParticleSystem sparks, blood, embers, dust;
        private readonly List<Ring> rings = new List<Ring>();
        private readonly List<Flash> flashes = new List<Flash>();
        private Material ringMaterial;
        private Mesh quad;
        private MaterialPropertyBlock block;

        private class Ring
        {
            public MeshRenderer renderer;
            public float age, life, from, to, peak;
            public Color color;
            public bool telegraph;
        }

        private class Flash
        {
            public Light light;
            public float age, life, intensity;
        }

        public static Fx Create(CharacterCatalog catalog)
        {
            var fx = new GameObject("Fx").AddComponent<Fx>();
            Instance = fx;
            fx.Build(catalog);
            return fx;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Build(CharacterCatalog c)
        {
            block = new MaterialPropertyBlock();
            ringMaterial = c.FindMaterial("FxRing");
            sparks = System("Sparks", c.FindMaterial("FxSpark"), 600, 2.2f, true);
            blood = System("Blood", c.FindMaterial("FxSmoke"), 500, 1.6f, false);
            embers = System("Embers", c.FindMaterial("FxSoft"), 1500, -0.12f, false);
            dust = System("Dust", c.FindMaterial("FxSmoke"), 400, 0.02f, false);
            quad = new Mesh
            {
                vertices = new[] { new Vector3(-1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, -1) },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            quad.RecalculateNormals();
        }

        private ParticleSystem System(string label, Material material, int max, float gravity, bool stretch)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.gravityModifier = gravity;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = label == "Dust"
                ? new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.45f, 1f, 1f))
                : new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.06f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
            color.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            if (stretch)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.035f;
                r.lengthScale = 1.5f;
            }
            return ps;
        }

        private static void Emit(ParticleSystem ps, Vector3 p, Vector3 velocity, float size, float life, Color color)
        {
            ps.Emit(new ParticleSystem.EmitParams
            {
                position = p, velocity = velocity, startSize = size, startLifetime = life, startColor = color,
                rotation = Random.value * 360f
            }, 1);
        }

        // ---- الأحداث ----

        public void Hit(Vector3 p, Vector3 away, bool fleshy, bool heavy, Color accent)
        {
            int n = heavy ? 26 : 14;
            for (int i = 0; i < n; i++)
            {
                Vector3 v = (away * 1.2f + Random.insideUnitSphere + Vector3.up * 0.4f) * Random.Range(2.5f, heavy ? 9f : 6f);
                if (fleshy && i % 3 != 0)
                    Emit(blood, p + Random.insideUnitSphere * 0.1f, v * 0.55f, Random.Range(0.1f, 0.34f), Random.Range(0.35f, 0.7f), BloodRed);
                else
                    Emit(sparks, p, v, Random.Range(0.04f, 0.1f), Random.Range(0.18f, 0.45f), accent * 2f);
            }
            Light(p, accent, heavy ? 6f : 3f, 5f, 0.12f);
        }

        public void Slam(Vector3 ground, float radius, Color color)
        {
            Shockwave(ground, radius, color, 0.45f);
            int n = Mathf.RoundToInt(18 + radius * 7f);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Emit(dust, ground + dir * Random.Range(0.3f, radius * 0.7f) + Vector3.up * 0.2f,
                    dir * Random.Range(1f, 3.2f) + Vector3.up * Random.Range(0.3f, 1.6f),
                    Random.Range(1.2f, 2.6f), Random.Range(0.7f, 1.3f), new Color(0.24f, 0.22f, 0.2f, 0.55f));
                Emit(sparks, ground + dir * Random.Range(0.2f, radius) + Vector3.up * 0.1f,
                    (dir * 0.6f + Vector3.up * Random.Range(0.6f, 1.6f)) * Random.Range(3f, 7f),
                    Random.Range(0.06f, 0.14f), Random.Range(0.35f, 0.8f), color * 2f);
            }
            Light(ground + Vector3.up, color, 14f, radius * 3f, 0.35f);
        }

        public void Burst(Vector3 p, Color color, int count, float speed, float size)
        {
            for (int i = 0; i < count; i++)
                Emit(embers, p + Random.insideUnitSphere * 0.3f, Random.onUnitSphere * speed * Random.Range(0.3f, 1f),
                    size * Random.Range(0.5f, 1.2f), Random.Range(0.4f, 0.9f), color * 1.6f);
            Light(p, color, 6f, 7f, 0.25f);
        }

        // جمر صاعد من جسد أو نصل — يُستدعى كل إطار بمعدل يحسبه المالك
        public void Rise(Vector3 p, Color color, float size, float life = 1.1f) =>
            Emit(embers, p, new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0.3f, 1.1f), Random.Range(-0.25f, 0.25f)),
                size, life, color);

        public void Puff(Vector3 p, float size) =>
            Emit(dust, p, new Vector3(Random.Range(-0.4f, 0.4f), 0.35f, Random.Range(-0.4f, 0.4f)), size, 0.6f,
                new Color(0.22f, 0.2f, 0.18f, 0.32f));

        public void Shockwave(Vector3 ground, float radius, Color color, float life) =>
            StartRing(ground, 0.3f, radius, color * 2.2f, life, false);

        // حلقة إنذار على الأرض بنصف قطر الضربة الحقيقي: اخرج منها
        public void Telegraph(Vector3 ground, float radius, Color color, float life) =>
            StartRing(ground, radius, radius, color, life, true);

        private void StartRing(Vector3 ground, float from, float to, Color color, float life, bool telegraph)
        {
            Ring ring = rings.Find(r => r.age >= r.life);
            if (ring == null)
            {
                var go = new GameObject("Ring");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                ring = new Ring { renderer = go.AddComponent<MeshRenderer>() };
                ring.renderer.sharedMaterial = ringMaterial;
                ring.renderer.shadowCastingMode = ShadowCastingMode.Off;
                rings.Add(ring);
            }
            // الحافة المضيئة في الخامة عند 0.9 من نصف المربع
            ring.from = from / 0.9f; ring.to = to / 0.9f; ring.age = 0f; ring.life = life;
            ring.color = color; ring.telegraph = telegraph;
            ring.renderer.transform.position = ground + Vector3.up * 0.12f;
            ring.renderer.enabled = true;
        }

        public void Light(Vector3 p, Color color, float intensity, float range, float life)
        {
            Flash f = flashes.Find(x => x.age >= x.life);
            if (f == null)
            {
                if (flashes.Count >= 8) return; // سقف الأضواء اللحظية
                var go = new GameObject("Flash");
                go.transform.SetParent(transform, false);
                f = new Flash { light = go.AddComponent<Light>() };
                f.light.type = LightType.Point;
                f.light.shadows = LightShadows.None;
                flashes.Add(f);
            }
            f.age = 0f; f.life = life; f.intensity = intensity;
            f.light.transform.position = p;
            f.light.color = color; f.light.range = range; f.light.intensity = intensity;
            f.light.enabled = true;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            foreach (var r in rings)
            {
                if (r.age >= r.life) continue;
                r.age += dt;
                float k = Mathf.Clamp01(r.age / r.life);
                float size = Mathf.Lerp(r.from, r.to, 1f - (1f - k) * (1f - k));
                r.renderer.transform.localScale = new Vector3(size, 1f, size);
                var c = r.color;
                c.a = r.telegraph ? Mathf.Lerp(0.15f, 0.9f, k * k) : 1f - k;
                block.SetColor("_BaseColor", c);
                r.renderer.SetPropertyBlock(block);
                if (r.age >= r.life) r.renderer.enabled = false;
            }
            foreach (var f in flashes)
            {
                if (f.age >= f.life) continue;
                f.age += dt;
                f.light.intensity = f.intensity * Mathf.Clamp01(1f - f.age / f.life);
                if (f.age >= f.life) f.light.enabled = false;
            }
        }
    }

    // شريط ضوئي خلف حد السلاح: عينات القبضة والرأس عبر الزمن مع تنعيم المنحنى
    public class BladeTrail : MonoBehaviour
    {
        private const int MaxSamples = 24;
        private const int Smooth = 4;
        private const float Life = 0.2f;
        private const float Interval = 1f / 100f;

        public Transform blade;
        public float root = 0.3f, tip = 1.2f; // متر العالم على طول النصل
        public bool Emitting;

        private readonly List<(Vector3 a, Vector3 b, float t)> samples = new List<(Vector3, Vector3, float)>();
        private readonly List<Vector3> verts = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int> tris = new List<int>();
        private Mesh mesh;
        private MeshRenderer view;
        private MaterialPropertyBlock block;

        public static BladeTrail Attach(Transform blade, float root, float tip, Material material, Color color)
        {
            var go = new GameObject("BladeTrail");
            var trail = go.AddComponent<BladeTrail>();
            trail.blade = blade; trail.root = root; trail.tip = tip;
            trail.mesh = new Mesh();
            trail.mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = trail.mesh;
            trail.view = go.AddComponent<MeshRenderer>();
            trail.view.sharedMaterial = material;
            trail.view.shadowCastingMode = ShadowCastingMode.Off;
            trail.block = new MaterialPropertyBlock();
            trail.block.SetColor("_BaseColor", color);
            trail.view.SetPropertyBlock(trail.block);
            return trail;
        }

        private void LateUpdate()
        {
            if (blade == null) { Destroy(gameObject); return; }
            float now = Time.time;
            while (samples.Count > 0 && now - samples[0].t > Life) samples.RemoveAt(0);
            if (Emitting && blade.gameObject.activeInHierarchy)
            {
                Vector3 d = blade.forward;
                var sample = (blade.position + d * root, blade.position + d * tip, now);
                // عينات بالزمن لا بالإطار: القوس نفسه على 60 أو 500 إطار في الثانية.
                // آخر عينة تلاحق النصل حتى يمر الفاصل ثم تثبت.
                int n = samples.Count;
                if (n >= 2 && now - samples[n - 2].t < Interval) samples[n - 1] = sample;
                else samples.Add(sample);
                if (samples.Count > MaxSamples) samples.RemoveAt(0);
            }
            if (samples.Count < 2) { if (view.enabled) { mesh.Clear(); view.enabled = false; } return; }
            Rebuild(now);
        }

        private void Rebuild(float now)
        {
            verts.Clear(); uvs.Clear(); tris.Clear();
            int n = samples.Count;
            for (int i = 0; i < n - 1; i++)
            {
                var p0 = samples[Mathf.Max(0, i - 1)]; var p1 = samples[i];
                var p2 = samples[i + 1]; var p3 = samples[Mathf.Min(n - 1, i + 2)];
                for (int s = 0; s < Smooth || (i == n - 2 && s == Smooth); s++)
                {
                    float k = s / (float)Smooth;
                    verts.Add(CatmullRom(p0.a, p1.a, p2.a, p3.a, k));
                    verts.Add(CatmullRom(p0.b, p1.b, p2.b, p3.b, k));
                    float u = 1f - Mathf.Clamp01((now - Mathf.Lerp(p1.t, p2.t, k)) / Life);
                    uvs.Add(new Vector2(u, 0f));
                    uvs.Add(new Vector2(u, 1f));
                }
            }
            for (int i = 0; i + 3 < verts.Count; i += 2)
            {
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                tris.Add(i + 2); tris.Add(i + 1); tris.Add(i + 3);
            }
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            view.enabled = true;
        }

        private static Vector3 CatmullRom(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) =>
            0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }

    // عباءة بعظام: كل سلسلة نقاط Verlet مشدودة إلى وضع السكون، لا تعبر الظهر
    public class CapeSpring : MonoBehaviour
    {
        private const float Damping = 0.9f, Stiffness = 0.06f, Step = 1f / 60f;

        private class Chain
        {
            public Transform[] bones;
            public Quaternion[] restLocal;
            public Vector3[] points, old;
            public float[] length;
            public Vector3 tailLocal;
        }

        private readonly List<Chain> chains = new List<Chain>();
        private Transform body;
        private float carry;

        public static void Attach(GameObject model)
        {
            var all = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) all[t.name] = t;
            var cape = model.AddComponent<CapeSpring>();
            cape.body = model.transform;
            for (int c = 0; c < 3; c++)
            {
                var bones = new List<Transform>();
                for (int r = 0; r < 4 && all.TryGetValue($"Cape{c}_{r}", out var bone); r++) bones.Add(bone);
                if (bones.Count < 2) continue;
                int n = bones.Count;
                var chain = new Chain
                {
                    bones = bones.ToArray(), restLocal = new Quaternion[n], points = new Vector3[n + 1],
                    old = new Vector3[n + 1], length = new float[n]
                };
                for (int i = 0; i < n; i++)
                {
                    chain.restLocal[i] = bones[i].localRotation;
                    chain.points[i] = bones[i].position;
                }
                chain.points[n] = bones[n - 1].position + (bones[n - 1].position - bones[n - 2].position);
                chain.tailLocal = bones[n - 1].InverseTransformPoint(chain.points[n]);
                for (int i = 0; i < n; i++) chain.length[i] = Vector3.Distance(chain.points[i], chain.points[i + 1]);
                chain.points.CopyTo(chain.old, 0);
                cape.chains.Add(chain);
            }
            if (cape.chains.Count == 0) Destroy(cape);
        }

        private void LateUpdate()
        {
            carry = Mathf.Min(carry + Time.deltaTime, 0.05f);
            int steps = Mathf.FloorToInt(carry / Step);
            carry -= steps * Step;
            Vector3 back = -body.forward;
            Vector3 wind = back * (0.7f + 0.6f * Mathf.PerlinNoise(Time.time * 0.8f, 3f)) +
                           body.right * (Mathf.PerlinNoise(Time.time * 0.6f, 9f) - 0.5f);
            foreach (var c in chains)
            {
                int n = c.bones.Length;
                for (int i = 0; i < n; i++) c.bones[i].localRotation = c.restLocal[i];
                Vector3 anchor = c.bones[0].position;
                // انتقال مفاجئ (إحياء/عودة): لا تمتط العباءة عبر العالم
                if ((anchor - c.points[0]).sqrMagnitude > 9f)
                {
                    Vector3 shift = anchor - c.points[0];
                    for (int i = 0; i <= n; i++) { c.points[i] += shift; c.old[i] = c.points[i]; }
                }
                var rest = new Vector3[n + 1];
                for (int i = 0; i < n; i++) rest[i] = c.bones[i].position;
                rest[n] = c.bones[n - 1].TransformPoint(c.tailLocal);
                for (int s = 0; s < steps; s++)
                {
                    c.points[0] = anchor;
                    for (int i = 1; i <= n; i++)
                    {
                        Vector3 p = c.points[i];
                        Vector3 v = (p - c.old[i]) * Damping;
                        c.old[i] = p;
                        p += v + (Physics.gravity * 0.6f + wind) * (Step * Step);
                        p = Vector3.Lerp(p, rest[i], Stiffness);
                        float inside = Vector3.Dot(p - rest[i], back);
                        if (inside < 0f) p -= back * inside; // لا اختراق للظهر والساقين
                        c.points[i] = c.points[i - 1] + (p - c.points[i - 1]).normalized * c.length[i - 1];
                    }
                }
                for (int i = 0; i < n; i++)
                {
                    Vector3 from = (i + 1 < n ? c.bones[i + 1].position : c.bones[i].TransformPoint(c.tailLocal)) - c.bones[i].position;
                    Vector3 to = c.points[i + 1] - c.bones[i].position;
                    c.bones[i].rotation = Quaternion.FromToRotation(from, to) * c.bones[i].rotation;
                }
            }
        }
    }
}
