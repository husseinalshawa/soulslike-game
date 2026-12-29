using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SoulsGame.Visuals.EditorTools
{
    // يجهّز طقم البيئة (Assets/_Game/Art/World): إعدادات الاستيراد، مواد شيدرات
    // العالم، وربط كل شيء بكتالوج ArtLibrary. آمن لإعادة التشغيل.
    public static class WorldKitBuilder
    {
        private const string Root = "Assets/_Game/Art/World";
        private const string Tex = Root + "/Tex/";
        private const string Mats = Root + "/Materials/";
        private static readonly string[] Ground = { "withered_grass", "forest_ground_04", "stony_dirt_path", "brown_mud_03", "burned_ground_01", "mossy_cobblestone", "rock_face_03" };

        [MenuItem("Tools/SoulsGame/5 - Build World Kit")]
        public static void Build()
        {
            var art = ArtLibrary.Load();
            if (art == null) { Debug.LogError("شغّل Tools/SoulsGame/3 أولاً"); return; }
            Directory.CreateDirectory(Mats);
            ImportTextures();

            var slots = new Dictionary<string, Material>
            {
                ["Stone"] = Prop("Stone", "rock_wall_10", new Color(0.72f, 0.76f, 0.80f), 0.18f, 0.35f, 0.55f),
                ["Mossy"] = Prop("Mossy", "mossy_rock", new Color(0.62f, 0.66f, 0.64f), 0.45f, 0.35f, 0.75f),
                ["Wood"] = Prop("Wood", "weathered_planks", new Color(0.72f, 0.64f, 0.56f), 0.7f, 0.3f, 0.25f),
                ["Thatch"] = Prop("Thatch", "thatch_roof_angled", new Color(0.62f, 0.55f, 0.42f), 0.8f, 0.15f, 0.7f),
                ["Tiles"] = Prop("Tiles", "grey_roof_tiles_02", new Color(0.5f, 0.52f, 0.56f), 0.6f, 0.4f, 0.6f),
                ["Plaster"] = Prop("Plaster", "plaster_stone_wall_01", new Color(0.66f, 0.6f, 0.52f), 0.7f, 0.25f, 0.2f),
                ["Bark"] = Prop("Bark", "bark_brown_02", new Color(0.55f, 0.5f, 0.46f), 0.6f, 0.2f, 0.45f),
                ["Dirt"] = Prop("Dirt", "brown_mud_03", new Color(0.5f, 0.45f, 0.4f), 0.8f, 0.25f, 0.3f),
                ["Iron"] = Flat("Iron", new Color(0.07f, 0.07f, 0.08f), 0.55f, Color.black),
                ["Bone"] = Flat("Bone", new Color(0.52f, 0.47f, 0.37f), 0.3f, Color.black),
                ["Cloth"] = Flat("Cloth", new Color(0.24f, 0.035f, 0.035f), 0.1f, Color.black),
                ["Glow"] = Flat("Glow", new Color(1f, 0.6f, 0.25f), 0.1f, new Color(5f, 1.9f, 0.45f)),
                ["Rune"] = Flat("Rune", new Color(0.2f, 0.7f, 1f), 0.1f, new Color(0.35f, 1.9f, 3.4f)),
                ["Shroom"] = Flat("Shroom", new Color(0.2f, 0.7f, 0.5f), 0.4f, new Color(0.12f, 0.75f, 0.5f)),
                ["Far"] = Simple("Far", "SoulsGame/Far"),
                ["Bough"] = Leaf("Bough", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Bough.png"), null, new Color(0.42f, 0.5f, 0.42f), 0.35f, 0.3f)
            };
            slots["Cloth"].SetFloat("_Cull", 0f);
            string kitPath = Root + "/WorldKit.fbx";
            var kit = (ModelImporter)AssetImporter.GetAtPath(kitPath);
            kit.isReadable = true; kit.importAnimation = false; kit.animationType = ModelImporterAnimationType.None;
            kit.importNormals = ModelImporterNormals.Import; kit.importTangents = ModelImporterTangents.CalculateMikk;
            foreach (var s in slots) kit.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), s.Key), s.Value);
            kit.SaveAndReimport();

            art.kit = AssetDatabase.LoadAssetAtPath<GameObject>(kitPath);
            art.cliffs = Scans(false, 0.7f, "rock_face_01", "rock_face_02");
            art.boulders = Scans(false, 0.75f, "namaqualand_boulder_04", "rock_moss_set_02");
            art.plants = Scans(true, 0.8f, "nettle_plant", "weed_plant_02", "shrub_04");
            art.branches = Scans(false, 0.6f, "dry_branches_medium_01");
            art.groundAlbedo = Ground.Select(g => Load(g, "diffuse")).ToArray();
            art.groundNormal = Ground.Select(g => Load(g, "nor_gl")).ToArray();
            art.groundLayers = Simple("Ground", "SoulsGame/Ground");
            art.grass = Simple("Grass", "SoulsGame/Grass"); art.grass.enableInstancing = true;
            art.water = Simple("Water", "SoulsGame/Water");
            art.farSilhouette = slots["Far"];
            art.nightSky = Simple("Sky", "SoulsGame/NightSky");
            art.kitStone = slots["Stone"]; art.kitMossy = slots["Mossy"]; art.kitWood = slots["Wood"];
            art.caveRock = Prop("CaveRock", "rock_face_03", new Color(0.5f, 0.52f, 0.56f), 0.5f, 0.5f, 0.1f);
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            Debug.Log($"SoulsGame: World kit ready — {art.kit.transform.childCount} pieces.");
        }

        private static Texture2D Load(string set, string kind) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Tex}{set}_{kind}.jpg");

        private static void ImportTextures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var i = AssetImporter.GetAtPath(p) as TextureImporter;
                if (i == null) continue;
                bool normal = p.Contains("_nor_gl"), data = p.EndsWith("_arm.jpg") || p.Contains("_alpha_"), bough = p.EndsWith("Bough.png");
                var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (i.textureType == type && i.sRGBTexture == !(normal || data) && i.anisoLevel == 6 && i.alphaIsTransparency == bough) continue;
                i.textureType = type; i.sRGBTexture = !(normal || data); i.anisoLevel = 6; i.maxTextureSize = 1024;
                i.alphaIsTransparency = bough; i.mipMapsPreserveCoverage = bough; i.alphaTestReferenceValue = 0.4f;
                i.SaveAndReimport();
            }
        }

        private static Material Simple(string name, string shader)
        {
            string path = Mats + "World_" + name + ".mat";
            var s = Shader.Find(shader);
            if (s == null) throw new System.InvalidOperationException("Shader مفقود: " + shader);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, path); }
            m.shader = s;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Prop(string name, string set, Color tint, float saturation, float smoothness, float moss)
        {
            var m = Simple(name, "SoulsGame/Prop");
            m.SetTexture("_BaseMap", Load(set, "diffuse")); m.SetTexture("_BumpMap", Load(set, "nor_gl")); m.SetTexture("_ArmMap", Load(set, "arm"));
            m.SetColor("_BaseColor", tint); m.SetFloat("_Saturation", saturation); m.SetFloat("_Smoothness", smoothness); m.SetFloat("_Moss", moss);
            m.enableInstancing = true;
            return m;
        }

        private static Material Flat(string name, Color color, float smoothness, Color emission)
        {
            var m = Simple(name, "SoulsGame/Prop");
            m.SetColor("_BaseColor", color); m.SetFloat("_Smoothness", smoothness); m.SetColor("_Emission", emission); m.enableInstancing = true;
            return m;
        }

        private static Material Leaf(string name, Texture2D albedo, Texture2D normal, Color tint, float sway, float smoothness)
        {
            var m = Simple(name, "SoulsGame/Prop");
            m.SetTexture("_BaseMap", albedo); if (normal != null) m.SetTexture("_BumpMap", normal);
            m.SetColor("_BaseColor", tint); m.SetFloat("_Smoothness", smoothness); m.SetFloat("_Sway", sway);
            m.SetFloat("_AlphaClip", 1f); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_Cutoff", 0.4f); m.SetFloat("_Cull", 0f); m.enableInstancing = true;
            return m;
        }

        // نماذج Poly Haven الممسوحة: مادة واحدة بشيدر العالم لكل نموذج
        private static GameObject[] Scans(bool leaves, float saturation, params string[] names)
        {
            var list = new List<GameObject>();
            foreach (var n in names)
            {
                string dir = $"{Root}/Models/{n}/", path = dir + n + ".fbx";
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) { Debug.LogWarning("ناقص: " + path); continue; }
                var diff = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + n + "_diff_1k.jpg");
                var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + n + "_nor_gl_1k.exr");
                Material m;
                if (leaves)
                {
                    var alpha = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + n + "_alpha_1k.png");
                    m = Leaf(n, ArtLibraryBuilder.MergeAlpha(diff, alpha, n), nor, new Color(0.6f, 0.62f, 0.52f), 0.5f, 0.3f);
                }
                else
                {
                    m = Simple(n, "SoulsGame/Prop");
                    m.SetTexture("_BaseMap", diff); m.SetTexture("_BumpMap", nor); m.SetColor("_BaseColor", new Color(0.6f, 0.62f, 0.64f));
                    m.SetFloat("_Moss", 0.55f); m.enableInstancing = true;
                }
                m.SetFloat("_Saturation", saturation);
                importer.generateMeshLods = true;
                foreach (var src in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), src.name), m);
                importer.SaveAndReimport();
                list.Add(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            }
            return list.ToArray();
        }
    }
}
