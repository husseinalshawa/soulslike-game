using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SoulsGame.Visuals.EditorTools
{
    // يضبط استيراد نماذج الشخصيات والأسلحة (المجهزة في Blender) ويصنع موادها
    // وخامات المؤثرات، ثم يملأ CharacterCatalog الذي تقرؤه طبقة العرض وقت اللعب.
    public static class CharacterCatalogBuilder
    {
        private const string Art = "Assets/_Game/Art";
        private const string Chars = Art + "/Characters";
        private const string Arms = Art + "/Weapons";
        private const string Mats = Art + "/Materials/Characters";
        private const string Vfx = Art + "/Vfx";
        private const string CatalogPath = Art + "/Resources/CharacterCatalog.asset";
        private static readonly string[] Humans = { "Knight", "Skeleton", "Ghoul" };
        private static readonly string[] Beasts = { "Golem", "Goblin", "Treant", "Horse" };

        private static List<CharacterCatalog.NamedMaterial> made;

        [MenuItem("Tools/SoulsGame/4 - Build Character Catalog")]
        public static void Build()
        {
            foreach (var d in new[] { Mats, Vfx, Path.GetDirectoryName(CatalogPath) }) Directory.CreateDirectory(d);
            MarkNormals();
            foreach (var h in Humans) ImportHumanoid($"{Chars}/{h}/{h}.fbx");
            foreach (var m in new[] { "Moves1", "Moves2" }) ImportHumanoid($"{Art}/Animations/{m}.fbx");
            foreach (var b in Beasts) ImportGeneric($"{Chars}/{b}/{b}.fbx");

            var cat = AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CatalogPath);
            if (cat == null)
            {
                cat = ScriptableObject.CreateInstance<CharacterCatalog>();
                AssetDatabase.CreateAsset(cat, CatalogPath);
            }
            made = new List<CharacterCatalog.NamedMaterial>();
            BuildMaterials();
            cat.materials = null;

            var sampler = Object.Instantiate(Load($"{Chars}/Knight/Knight.fbx"));
            cat.humanMoves = new[] { "Moves1", "Moves2" }
                .SelectMany(m => Clips($"{Art}/Animations/{m}.fbx"))
                .Select(c => Analyse(c, sampler, "RightHand", "RightHand")).ToArray();
            Object.DestroyImmediate(sampler);

            cat.characters = Humans.Select(h => Describe(h, true)).Concat(Beasts.Select(b => Describe(b, false))).ToArray();
            cat.weapons = Directory.GetDirectories(Arms).Select(Path.GetFileName).Select(BuildWeapon).Where(w => w != null).ToArray();
            cat.statue = BuildProp("gothic_statue");
            cat.lantern = BuildProp("wooden_lantern_01");
            cat.materials = made.ToArray();
            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
            Debug.Log($"SoulsGame: character catalog ready — {cat.characters.Length} characters, " +
                      $"{cat.humanMoves.Length} moves, {cat.weapons.Length} weapons, {cat.materials.Length} materials.");
        }

        private static GameObject Load(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);

        private static AnimationClip[] Clips(string path) => AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).ToArray();

        // ---- الاستيراد ----

        private static void ImportHumanoid(string path)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            // ملفات الحركات: وضعها الافتراضي أول إطار من أول حركة لا وضع T، فيُبنى
            // المرجع من هيكل ساكن مجاور تُفرد أطرافه يدوياً.
            string restPath = path.Replace(".fbx", "_Rest.fbx");
            bool hasRest = File.Exists(restPath);
            if (hasRest || imp.animationType != ModelImporterAnimationType.Human || imp.humanDescription.human.Length == 0)
            {
                imp.animationType = ModelImporterAnimationType.Generic;
                imp.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                imp.SaveAndReimport();
                GameObject rest = hasRest ? Object.Instantiate(Load(restPath)) : null;
                if (rest != null) { rest.name = Path.GetFileNameWithoutExtension(path); Straighten(rest.transform); }
                var transforms = (rest != null ? rest : Load(path)).GetComponentsInChildren<Transform>(true);
                var human = new List<HumanBone>();
                foreach (var name in HumanTrait.BoneName)
                {
                    string bone = name.Replace(" ", "");
                    if (transforms.All(t => t.name != bone)) continue;
                    human.Add(new HumanBone { humanName = name, boneName = bone, limit = new HumanLimit { useDefaultValues = true } });
                }
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.humanDescription = new HumanDescription
                {
                    human = human.ToArray(),
                    skeleton = transforms.Select(t => new SkeletonBone
                    { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray(),
                    upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                    armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false
                };
                if (rest != null) Object.DestroyImmediate(rest);
            }
            SetClips(imp);
            imp.SaveAndReimport();
        }

        // وضع T: كل طرف يُدار بأقصر قوس إلى محوره — يحفظ لفة العظم الأصلية
        private static void Straighten(Transform root)
        {
            var all = root.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            void Aim(string from, string to, Vector3 direction)
            {
                if (!all.TryGetValue(from, out var a) || !all.TryGetValue(to, out var b)) return;
                a.rotation = Quaternion.FromToRotation(b.position - a.position, direction) * a.rotation;
            }
            float right = Mathf.Sign(all["RightUpperArm"].position.x - all["LeftUpperArm"].position.x);
            foreach (var side in new[] { "Right", "Left" })
            {
                Vector3 outward = Vector3.right * (side == "Right" ? right : -right);
                Aim(side + "UpperArm", side + "LowerArm", outward);
                Aim(side + "LowerArm", side + "Hand", outward);
                Aim(side + "Hand", side + "MiddleProximal", outward);
                foreach (var finger in new[] { "Index", "Middle", "Ring", "Little" })
                {
                    Aim(side + finger + "Proximal", side + finger + "Intermediate", outward);
                    Aim(side + finger + "Intermediate", side + finger + "Distal", outward);
                }
                Aim(side + "UpperLeg", side + "LowerLeg", Vector3.down);
                Aim(side + "LowerLeg", side + "Foot", Vector3.down);
            }
        }

        private static void ImportGeneric(string path)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            SetClips(imp);
            imp.SaveAndReimport();
        }

        private static void SetClips(ModelImporter imp)
        {
            var clips = imp.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.name = c.takeName.Contains("|") ? c.takeName.Substring(c.takeName.LastIndexOf('|') + 1) : c.takeName;
                string n = c.name.ToLowerInvariant();
                c.loopTime = n.Contains("loop") || n.Contains("idle") || n.Contains("walk") || n.Contains("run") || n.Contains("hold");
                c.lockRootRotation = true;
                c.lockRootHeightY = true;
                c.lockRootPositionXZ = false; // إزاحة الجسد يملكها المنطق لا الحركة
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
            }
            imp.clipAnimations = clips;
        }

        private static void MarkNormals()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Chars, Arms, Art + "/Surfaces", Art + "/Props" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;
                bool dirty = false;
                if ((path.Contains("_nor_gl") || path.Contains("_nor.")) && imp.textureType != TextureImporterType.NormalMap)
                { imp.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (path.Contains("Leaves_diff") && !imp.alphaIsTransparency) { imp.alphaIsTransparency = true; dirty = true; }
                if (path.EndsWith("_ms.png") && imp.sRGBTexture) { imp.sRGBTexture = false; dirty = true; }
                if (dirty) imp.SaveAndReimport();
            }
        }

        // ---- الوصف ----

        private static CharacterCatalog.Character Describe(string id, bool human)
        {
            string path = $"{Chars}/{id}/{id}.fbx";
            var go = Object.Instantiate(Load(path));
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (human ? r.name != "Body" : r.name == "Tree") continue;
                var baked = new Mesh();
                r.BakeMesh(baked, true);
                foreach (var v in baked.vertices)
                {
                    float y = r.transform.TransformPoint(v).y;
                    lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y);
                }
                Object.DestroyImmediate(baked);
            }
            var hand = go.GetComponentsInChildren<Transform>().FirstOrDefault(t =>
                t.name.ToLowerInvariant().Replace(".", "_") == "hand_r");
            var hand2 = go.GetComponentsInChildren<Transform>().FirstOrDefault(t =>
                t.name.ToLowerInvariant().Replace(".", "_") == "hand_l");
            var moves = human ? new CharacterCatalog.Move[0]
                : Clips(path).Select(c => Analyse(c, go, hand != null ? hand.name : null, hand2 != null ? hand2.name : null)).ToArray();
            Object.DestroyImmediate(go);
            Debug.Log($"CATALOG {id}: height {hi - lo:F2} foot {lo:F2} hand {(hand != null ? hand.name : "-")} " +
                      string.Join(", ", moves.Select(m => $"{m.id}[{m.strikeStart:F2}-{m.strikeEnd:F2}/{m.clip.length:F2}]")));
            return new CharacterCatalog.Character
            { id = id, prefab = Load(path), height = hi - lo, footY = lo, humanoid = human, moves = moves };
        }

        // لحظة الضربة = أسرع حركة لأي من اليدين؛ منها يُضبط توقيت العرض على نافذة الضرر
        private static CharacterCatalog.Move Analyse(AnimationClip clip, GameObject rig, string right, string left)
        {
            var move = new CharacterCatalog.Move { id = clip.name, clip = clip, strikeStart = clip.length * 0.35f, strikeEnd = clip.length * 0.5f };
            var hands = rig.GetComponentsInChildren<Transform>().Where(t => t.name == right || t.name == left).ToArray();
            if (hands.Length == 0) return move;
            const int steps = 90;
            var speed = new float[steps];
            foreach (var hand in hands)
            {
                Vector3 last = Vector3.zero;
                for (int i = 0; i <= steps; i++)
                {
                    clip.SampleAnimation(rig, clip.length * i / steps);
                    Vector3 p = rig.transform.InverseTransformPoint(hand.position);
                    if (i > 0) speed[i - 1] = Mathf.Max(speed[i - 1], (p - last).magnitude);
                    last = p;
                }
            }
            int peak = 0;
            for (int i = 1; i < steps; i++) if (speed[i] > speed[peak]) peak = i;
            int a = peak, b = peak;
            while (a > 0 && speed[a - 1] > speed[peak] * 0.45f) a--;
            while (b < steps - 1 && speed[b + 1] > speed[peak] * 0.45f) b++;
            move.strikeStart = clip.length * a / steps;
            move.strikeEnd = clip.length * (b + 1) / steps;
            return move;
        }

        private static CharacterCatalog.Weapon BuildWeapon(string id)
        {
            string dir = $"{Arms}/{id}", path = $"{dir}/{id}.fbx";
            var prefab = Load(path);
            if (prefab == null) return null;
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            var textures = AssetDatabase.FindAssets("t:Texture2D", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).ToArray();
            var diffs = textures.Where(p => p.Contains("_diff")).ToArray();
            int k = 0;
            foreach (var src in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().OrderBy(m => m.name))
            {
                if (src.name == "M_Blade" || src.name == "M_Grip") continue; // تُلبس وقت اللعب حسب السلاح
                string diff = diffs.Length == 0 ? null : diffs[Mathf.Min(k++, diffs.Length - 1)];
                var normal = diff == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(diff.Replace("_diff", "_nor_gl"));
                Make("W_" + src.name.Substring(2), diff == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(diff), normal,
                    Color.white, 0.3f, 0.45f);
            }
            imp.animationType = ModelImporterAnimationType.None;
            imp.SaveAndReimport();
            prefab = Load(path);
            var go = Object.Instantiate(prefab);
            float tip = 0.5f;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) tip = Mathf.Max(tip, r.bounds.max.z);
            Object.DestroyImmediate(go);
            return new CharacterCatalog.Weapon { id = id, prefab = prefab, tip = tip };
        }

        private static GameObject BuildProp(string id)
        {
            string dir = $"{Art}/Props/{id}", path = $"{dir}/{id}.fbx";
            var prefab = Load(path);
            if (prefab == null) return null;
            var tex = AssetDatabase.FindAssets("t:Texture2D", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
            Texture2D T(string kind) => AssetDatabase.LoadAssetAtPath<Texture2D>(tex.FirstOrDefault(p => p.Contains(kind)) ?? "");
            var mat = Make("P_" + id, T("_diff"), T("_nor_gl"), new Color(0.6f, 0.6f, 0.62f), 0f, 0.2f);
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            foreach (var src in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), src.name), mat);
            imp.generateMeshLods = true;
            imp.SaveAndReimport();
            return Load(path);
        }

        // ---- المواد ----

        private static Texture2D Surface(string file) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/Surfaces/{file}_1k.jpg");

        private static Texture2D CharTex(string character, string file) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>($"{Chars}/{character}/{file}");

        private static void BuildMaterials()
        {
            Texture2D plate = Surface("metal_plate_diff"), plateN = Surface("metal_plate_nor_gl");
            Texture2D worn = Surface("metal_plate_02_diff"), wornN = Surface("metal_plate_02_nor_gl");
            Texture2D rust = Surface("rusty_metal_02_diff"), rustN = Surface("rusty_metal_02_nor_gl");
            Texture2D coarse = Surface("rust_coarse_01_diff"), coarseN = Surface("rust_coarse_01_nor_gl");
            Texture2D hide = Surface("brown_leather_albedo"), hideN = Surface("brown_leather_nor_gl");

            Make("Steel", worn, wornN, new Color(1.25f, 1.3f, 1.42f), 0.3f, 0.48f);
            Make("RustSteel", rust, rustN, new Color(0.75f, 0.68f, 0.62f), 0.35f, 0.3f);
            Make("Trim", plate, plateN, new Color(0.8f, 0.55f, 0.27f), 0.35f, 0.5f);
            Make("Leather", hide, hideN, new Color(0.8f, 0.66f, 0.56f), 0f, 0.3f);
            Make("Chain", plate, plateN, new Color(0.6f, 0.62f, 0.7f), 0.25f, 0.4f);
            Make("Skin", hide, hideN, new Color(0.7f, 0.58f, 0.5f), 0f, 0.25f);
            TwoSided(Make("Cloth", hide, hideN, new Color(0.5f, 0.08f, 0.07f), 0f, 0.1f));
            Make("Horn", coarse, coarseN, new Color(0.32f, 0.28f, 0.26f), 0.1f, 0.4f);
            Make("Bone", coarse, coarseN, new Color(1.35f, 1.3f, 1.12f), 0f, 0.25f, desaturate: true);
            Glow(Make("Glow", null, null, Color.black, 0f, 0f), new Color(1f, 0.35f, 0.08f) * 5f, null);
            Make("Blade", worn, wornN, new Color(0.85f, 0.88f, 0.95f), 0.4f, 0.6f);
            Make("Grip", hide, hideN, new Color(0.4f, 0.3f, 0.24f), 0f, 0.3f);

            var flesh = Make("Flesh", CharTex("Ghoul", "Ghoul_diff.png"), CharTex("Ghoul", "Ghoul_nor.jpg"), new Color(0.95f, 0.88f, 0.85f), 1f, 1f);
            flesh.SetTexture("_MetallicGlossMap", CharTex("Ghoul", "Ghoul_ms.png"));
            flesh.EnableKeyword("_METALLICSPECGLOSSMAP");
            Glow(Make("Golem", CharTex("Golem", "Golem_diff.png"), null, Color.white, 0f, 0.25f), new Color(1f, 0.55f, 0.25f) * 1.7f, CharTex("Golem", "Golem_emit.png"));
            Glow(Make("Goblin", CharTex("Goblin", "Goblin_diff.png"), CharTex("Goblin", "Goblin_nor.png"), new Color(0.75f, 0.78f, 0.7f), 0f, 0.35f),
                Color.white * 2.5f, CharTex("Goblin", "Goblin_emit.png"));
            Make("Treant", CharTex("Treant", "Treant_diff.png"), CharTex("Treant", "Treant_nor.png"), new Color(0.7f, 0.7f, 0.66f), 0f, 0.2f);
            var leaves = Make("Leaves", CharTex("Treant", "Leaves_diff.png"), CharTex("Treant", "Leaves_nor.png"), new Color(0.5f, 0.42f, 0.36f), 0f, 0.1f);
            leaves.SetFloat("_AlphaClip", 1f); leaves.SetFloat("_Cutoff", 0.35f); leaves.EnableKeyword("_ALPHATEST_ON"); TwoSided(leaves);

            var coat = Make("Horse", CharTex("Horse", "Horse_diff.jpg"), CharTex("Horse", "Horse_nor.jpg"), new Color(0.27f, 0.26f, 0.3f), 0f, 0.42f);
            coat.SetTexture("_OcclusionMap", CharTex("Horse", "Horse_ao.jpg")); coat.EnableKeyword("_OCCLUSIONMAP");
            TwoSided(Make("HorseHair", CharTex("Horse", "HorseHair_diff.jpg"), CharTex("Horse", "HorseHair_nor.jpg"), new Color(0.17f, 0.16f, 0.19f), 0f, 0.35f));

            // مؤثرات: خامات مولّدة + مواد جسيمات إضافية/شفافة
            Particle("FxSoft", Paint("soft", 128, (x, y) => Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y)), 2f)), true);
            Particle("FxBolt", Paint("bolt", 64, (x, y) => Mathf.Clamp01(Mathf.Exp(-y * y * 60f) + 0.25f * Mathf.Exp(-y * y * 7f) - 0.02f)), true);
            made[made.Count - 1].material.SetColor("_BaseColor", new Color(5f, 6f, 8f));
            Particle("FxSpark", Paint("spark", 64, (x, y) => Mathf.Clamp01(1f - Mathf.Abs(x)) * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(y) * 4f), 2f)), true);
            Particle("FxRing", Paint("ring", 512, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y);
                float edge = Mathf.Exp(-Mathf.Pow((r - 0.9f) / 0.035f, 2f));
                float body = r < 0.9f ? Mathf.Pow(r / 0.9f, 5f) * 0.45f * (0.6f + 0.8f * Fbm(x * 5f + 9f, y * 5f + 9f)) : 0f;
                return Mathf.Clamp01(edge + body);
            }), true);
            Particle("FxSmoke", Paint("smoke", 256, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y);
                return Mathf.Clamp01(1f - r) * Mathf.Clamp01(Fbm(x * 2.2f + 4f, y * 2.2f + 4f) * 1.7f - 0.35f);
            }), false);
            Particle("FxTrail", Paint("trail", 256, (x, y) =>
            {
                float u = (x + 1f) * 0.5f, v = (y + 1f) * 0.5f; // u: قديم→جديد، v: القبضة→الرأس
                return Mathf.Pow(u, 1.6f) * (Mathf.Pow(v, 2f) * 0.75f + Mathf.Exp(-Mathf.Pow((v - 0.93f) / 0.04f, 2f)) * 0.8f) *
                       (0.65f + 0.5f * Fbm(u * 3f + 2f, v * 14f + 2f));
            }), true);
        }

        private static float Fbm(float x, float y)
        {
            float s = 0f, a = 0.5f;
            for (int i = 0; i < 4; i++) { s += a * Mathf.PerlinNoise(x, y); x *= 2.03f; y *= 2.03f; a *= 0.5f; }
            return s;
        }

        private static Texture2D Paint(string name, int size, System.Func<float, float, float> alpha)
        {
            string path = $"{Vfx}/{name}.png";
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = new Color(1f, 1f, 1f, alpha((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f));
            tex.SetPixels(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material Asset(string id, Shader shader)
        {
            string path = $"{Mats}/{id}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            made.Add(new CharacterCatalog.NamedMaterial { id = id, material = mat });
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material Make(string id, Texture2D albedo, Texture2D normal, Color tint, float metallic, float smoothness, bool desaturate = false)
        {
            var mat = Asset(id, Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetTexture("_BaseMap", desaturate ? null : albedo);
            mat.SetColor("_BaseColor", desaturate ? new Color(0.62f, 0.57f, 0.46f) : tint);
            mat.SetTexture("_BumpMap", normal);
            if (normal != null) mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            // الانبعاث مفعّل دائماً (أسود): وميض الإصابة يرفعه لحظياً
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            mat.SetColor("_EmissionColor", Color.black);
            return mat;
        }

        private static void Glow(Material mat, Color color, Texture2D map)
        {
            mat.SetTexture("_EmissionMap", map);
            mat.SetColor("_EmissionColor", color);
        }

        private static void TwoSided(Material mat) => mat.SetFloat("_Cull", 0f);

        private static void Particle(string id, Texture2D tex, bool additive)
        {
            var mat = Asset(id, Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
        }
    }
}
