using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace SoulsGame.Visuals
{
    // جسد ممثل: يصنع النموذج تحت كائن المنطق (الكبسولة تبقى تصادماً ومنطقاً
    // لكن رسمها يُخفى)، يلبسه الخامات والسلاح، ويشغّل حركاته ومؤثراته.
    public class ActorBody : MonoBehaviour
    {
        private const float HumanHeight = 1.83f; // الأسلحة مصنوعة بمقياس هذا الجسد
        private const float DrawDistance = 120f;

        public Look Look { get; private set; }
        public ClipPlayer Clips { get; private set; }
        public Transform Model { get; private set; }
        public float WorldScale { get; private set; }
        // اللاعب والزعماء: عظامهم تتحرك ولو لم ترهم الكاميرا (أثر النصل يقرأها)
        public void AlwaysAnimate() => GetComponent<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;
        public Vector3 Feet => host.position - Vector3.up * footDrop;
        public Vector3 Chest => Feet + Vector3.up * (Look.height * 0.62f);
        public Transform RightWeapon { get; private set; }

        private CharacterCatalog catalog;
        private CharacterCatalog.Character character;
        private Transform host;
        private float footDrop;
        private Quaternion restRight, restLeft;
        private Transform handRight, handLeft;
        private Vector3 gripRight, gripLeft;
        private readonly List<GameObject> held = new List<GameObject>();
        private readonly List<BladeTrail> trails = new List<BladeTrail>();
        private Renderer[] renderers;
        private MaterialPropertyBlock block;
        private float flash, auraDebt;
        private bool flashing;
        private Transform cameraTransform;
        private Vector3 lift;
        private float sink;
        private static readonly Dictionary<string, Material> variants = new Dictionary<string, Material>();

        public static ActorBody Create(CharacterCatalog catalog, Transform host, Look look)
        {
            var character = catalog.FindCharacter(look.character);
            if (character == null || character.prefab == null) return null;
            foreach (var r in host.GetComponentsInChildren<Renderer>()) r.enabled = false;

            var go = Instantiate(character.prefab);
            go.name = "Model_" + look.character;
            var body = go.AddComponent<ActorBody>();
            body.catalog = catalog; body.character = character; body.host = host; body.Look = look;
            body.Model = go.transform;
            body.Build();
            return body;
        }

        private void Build()
        {
            WorldScale = Look.height / Mathf.Max(0.01f, character.height);
            Model.localScale *= WorldScale;
            var cc = host.GetComponent<CharacterController>();
            footDrop = cc != null
                ? (cc.height * 0.5f - cc.center.y) * host.lossyScale.y + cc.skinWidth
                : host.lossyScale.y;
            Model.SetPositionAndRotation(host.position, host.rotation);
            foreach (var c in GetComponentsInChildren<Collider>()) Destroy(c);

            var shown = Look.parts.Split(' ');
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                bool optional = r.name is "Cape" or "EyeGlow" or "Horns" or "Spikes_Left" or "Spikes_Right" or "Crown";
                if (optional && !shown.Contains(r.name)) { r.gameObject.SetActive(false); continue; }
                r.sharedMaterials = r.sharedMaterials.Select(m => Dress(m, r.name)).ToArray();
                if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = false;
            }

            FindHands();
            Model.SetParent(host, true);
            if (shown.Contains("Cape")) CapeSpring.Attach(gameObject);

            var animator = GetComponent<Animator>();
            if (animator == null) animator = gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            Clips = new ClipPlayer(animator, name);
            block = new MaterialPropertyBlock();
            Hold(Look.right, Look.left);
        }

        private void OnDestroy()
        {
            Clips?.Destroy();
            foreach (var t in trails) if (t != null) Destroy(t.gameObject);
        }

        // ---- الخامات ----

        private Material Dress(Material source, string part)
        {
            string key = source != null ? source.name.Replace(" (Instance)", "") : "Steel";
            if (key.StartsWith("M_")) key = key.Substring(2);
            if (key.StartsWith("Goblin")) key = "Goblin";
            string id = Look.swap.TryGetValue(key, out var other) ? other : key;
            Color? tint = Look.tint.TryGetValue(key, out var c) ? c : (Color?)null;
            Color? glow = key == "Glow" ? Look.accent * 5f : (Color?)null;
            return Variant(catalog, id, tint, glow) ?? source;
        }

        public static Material Variant(CharacterCatalog catalog, string id, Color? tint, Color? glow)
        {
            var basis = catalog.FindMaterial(id);
            if (basis == null || (tint == null && glow == null)) return basis;
            string key = id + tint + glow;
            if (variants.TryGetValue(key, out var made) && made != null) return made;
            made = new Material(basis) { name = key };
            if (tint != null) made.SetColor("_BaseColor", tint.Value);
            if (glow != null) made.SetColor("_EmissionColor", glow.Value);
            return variants[key] = made;
        }

        // ---- السلاح ----

        // يُحسب والنموذج في وضع T قبل أي حركة: النصل يخرج أماماً من القبضة،
        // وحدّه باتجاه المفاصل (على امتداد الذراع).
        private void FindHands()
        {
            var all = GetComponentsInChildren<Transform>();
            Transform Bone(params string[] names) => all.FirstOrDefault(t => names.Contains(t.name.ToLowerInvariant().Replace('.', '_')));
            handRight = Bone("righthand", "hand_r");
            handLeft = Bone("lefthand", "hand_l");
            Grip(handRight, 1f, out restRight, out gripRight);
            Grip(handLeft, -1f, out restLeft, out gripLeft);
        }

        private void Grip(Transform hand, float side, out Quaternion local, out Vector3 offset)
        {
            local = Quaternion.identity; offset = Vector3.zero;
            if (hand == null) return;
            Vector3 arm = hand.parent != null ? (hand.position - hand.parent.position).normalized : Model.right * side;
            Vector3 ahead = Vector3.ProjectOnPlane(Model.forward, arm).normalized;
            local = Quaternion.Inverse(hand.rotation) * Quaternion.LookRotation(ahead, arm);
            float s = Look.height / HumanHeight;
            Vector3 palm = Vector3.Cross(ahead, arm).normalized * side;
            if (Vector3.Dot(palm, Vector3.down) < 0f) palm = -palm;
            offset = hand.InverseTransformPoint(hand.position + arm * (0.08f * s) + palm * (0.02f * s));
        }

        public void Hold(string right, string left)
        {
            foreach (var h in held) if (h != null) Destroy(h);
            foreach (var t in trails) if (t != null) Destroy(t.gameObject);
            held.Clear(); trails.Clear();
            RightWeapon = Arm(right, handRight, restRight, gripRight);
            Arm(left, handLeft, restLeft, gripLeft);
            renderers = GetComponentsInChildren<Renderer>();
        }

        private Transform Arm(string id, Transform hand, Quaternion rest, Vector3 grip)
        {
            if (string.IsNullOrEmpty(id) || hand == null) return null;
            var go = BuildWeapon(catalog, id);
            if (go == null) return null;
            float s = Look.height / HumanHeight;
            go.transform.localScale *= s;
            go.transform.SetPositionAndRotation(hand.TransformPoint(grip), hand.rotation * rest);
            go.transform.SetParent(hand, true);
            held.Add(go);
            if (id == "KiteShield")
            {
                // الترس على ظهر اليد: وجهه للخارج وطوله عمودي على الذراع
                go.transform.rotation = go.transform.rotation * Quaternion.Euler(0f, 0f, 0f);
                return go.transform;
            }
            float tip = (catalog.FindWeapon(id)?.tip ?? 1f) * s;
            trails.Add(BladeTrail.Attach(go.transform, tip * 0.3f, tip, catalog.FindMaterial("FxTrail"), TrailColor(id)));
            return go.transform;
        }

        private Color TrailColor(string id)
        {
            var glow = Casting.BladeGlow(id);
            return glow != null ? glow.Value * 5f : Color.Lerp(new Color(0.8f, 0.85f, 1f), Look.accent, 0.45f) * 0.9f;
        }

        public static GameObject BuildWeapon(CharacterCatalog catalog, string id)
        {
            var entry = catalog.FindWeapon(id);
            if (entry == null || entry.prefab == null) return null;
            var root = new GameObject("Weapon_" + id);
            var mesh = Instantiate(entry.prefab, root.transform);
            foreach (var r in root.GetComponentsInChildren<Renderer>())
                r.sharedMaterials = r.sharedMaterials.Select(m =>
                {
                    string key = m != null ? m.name.Replace(" (Instance)", "") : "M_Blade";
                    if (key == "M_Grip") return catalog.FindMaterial("Grip");
                    if (key == "M_Blade") return Variant(catalog, "Blade", null, Casting.BladeGlow(id));
                    return Variant(catalog, "W_" + (key.StartsWith("M_") ? key.Substring(2) : key), null, Casting.BladeGlow(id)) ?? m;
                }).ToArray();
            foreach (var c in root.GetComponentsInChildren<Collider>()) Destroy(c);
            mesh.transform.localPosition = Vector3.zero;
            return root;
        }

        public bool Slashing { set { foreach (var t in trails) if (t != null) t.Emitting = value; } }

        // ---- كل إطار ----

        public void Flash() => flash = 0.12f;

        // رفع الجسد في قفزة (0 = على الأرض)
        public void SetLift(float metres) => lift = Vector3.up * metres;

        public float Sink { set => sink = value; }

        public void Tick(float dt, Quaternion facing)
        {
            Model.SetPositionAndRotation(Feet - Vector3.up * (character.footY * WorldScale + sink) + lift, facing);
            Clips.Tick(dt);

            if (flash > 0f || flashing)
            {
                flash -= dt;
                flashing = flash > 0f;
                float k = Mathf.Clamp01(flash / 0.12f);
                foreach (var r in renderers)
                {
                    if (r == null) continue;
                    if (!flashing) { r.SetPropertyBlock(null); continue; }
                    block.SetColor("_EmissionColor", Color.Lerp(Look.accent, Color.white, 0.6f) * (k * 1.4f));
                    r.SetPropertyBlock(block);
                }
            }
        }

        public void Aura(float dt, float rate)
        {
            if (rate <= 0f || Fx.Instance == null || !NearCamera()) return;
            auraDebt += dt * rate * 26f;
            while (auraDebt >= 1f)
            {
                auraDebt -= 1f;
                Vector2 c = Random.insideUnitCircle * (Look.height * 0.28f);
                Fx.Instance.Rise(Feet + new Vector3(c.x, Random.Range(0.05f, 0.95f) * Look.height, c.y), Look.accent * 1.8f,
                    Random.Range(0.05f, 0.13f) * Mathf.Sqrt(Look.height));
            }
        }

        private bool NearCamera()
        {
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
            return cameraTransform == null || (cameraTransform.position - host.position).sqrMagnitude < 60f * 60f;
        }

        // خلف الضباب لا يُرسم أحد
        public bool UpdateVisibility()
        {
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
            bool near = cameraTransform == null ||
                        (cameraTransform.position - host.position).sqrMagnitude < DrawDistance * DrawDistance;
            if (gameObject.activeSelf != near) gameObject.SetActive(near);
            return near;
        }

        public void SetVisible(bool on)
        {
            foreach (var r in renderers) if (r != null) r.enabled = on;
        }
    }
}
