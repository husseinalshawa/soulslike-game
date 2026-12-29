using System.IO;
using System.Linq;
using SoulsGame.Data;
using SoulsGame.UI;
using UnityEditor;
using UnityEngine;

namespace SoulsGame.Visuals.EditorTools
{
    // يصوّر كل سلاح من نموذجه إلى أيقونة شفافة للواجهة. يعمل أثناء Play فقط
    // (المواد والنماذج تُركّب وقت التشغيل كما في اللعبة).
    public static class UiIconBaker
    {
        private const string Dir = "Assets/_Game/Art/Resources/Ui/Icons";
        private const int Size = 256;

        [MenuItem("Tools/SoulsGame/6 - Bake Weapon Icons (Play Mode)")]
        public static void Bake()
        {
            if (!Application.isPlaying) { Debug.LogError("UiIconBaker: ادخل Play Mode أولاً"); return; }
            Directory.CreateDirectory(Dir);
            var catalog = CharacterCatalog.Load();
            var names = typeof(GearLibrary).GetMethods()
                .Where(m => m.IsStatic && m.ReturnType == typeof(WeaponData) && m.GetParameters().Length == 0)
                .Select(m => ((WeaponData)m.Invoke(null, null)).weaponName).Distinct().ToArray();

            var stage = new GameObject("IconStage").transform;
            stage.position = new Vector3(0f, 900f, 0f);
            var cam = new GameObject("IconCamera").AddComponent<Camera>();
            cam.transform.SetParent(stage, false);
            cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.allowHDR = false;
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 20f; cam.enabled = false;
            Lamp(stage, new Vector3(-1.6f, 2.2f, -3f), new Color(1f, 0.93f, 0.82f), 26f);
            Lamp(stage, new Vector3(2.4f, -0.6f, -1.6f), new Color(0.55f, 0.68f, 1f), 12f);
            Lamp(stage, new Vector3(-1f, 1.5f, 2.2f), new Color(1f, 0.8f, 0.5f), 16f);
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            foreach (var name in names) Shoot(catalog, stage, cam, name);
            RenderSettings.fog = fog;
            Object.Destroy(stage.gameObject);
            Debug.Log("UiIconBaker: " + names.Length);
        }

        private static void Lamp(Transform stage, Vector3 at, Color color, float power)
        {
            var l = new GameObject("Lamp").AddComponent<Light>();
            l.transform.SetParent(stage, false);
            l.transform.localPosition = at;
            l.type = LightType.Point; l.color = color; l.intensity = power; l.range = 12f;
        }

        private static void Shoot(CharacterCatalog catalog, Transform stage, Camera cam, string weaponName)
        {
            var pair = Casting.WeaponModel(weaponName);
            bool twin = pair.left != null && pair.left == pair.right;
            var pivot = new GameObject("Weapon").transform;
            pivot.SetParent(stage, false);
            for (int i = 0; i < (twin ? 2 : 1); i++)
            {
                var go = ActorBody.BuildWeapon(catalog, pair.right);
                if (go == null) { Debug.LogWarning("UiIconBaker: " + weaponName); return; }
                go.transform.SetParent(pivot, false);
                // النصل على +Z: قائم قليلاً نحو الكاميرا ومائل إلى أعلى اليمين
                go.transform.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? -45f : 45f) * Quaternion.Euler(-90f, 0f, 0f) * Quaternion.Euler(0f, 0f, 72f);
                go.transform.localPosition = new Vector3(0f, 0f, i * 0.12f);
            }
            var bounds = pivot.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            cam.transform.position = bounds.center - Vector3.forward * 6f;
            cam.transform.rotation = Quaternion.identity;
            cam.orthographicSize = Mathf.Max(bounds.extents.x, bounds.extents.y) * 1.04f;

            // لقطتان على أسود وأبيض: الفرق بينهما هو الشفافية الحقيقية
            var dark = Snap(cam, Color.black);
            var light = Snap(cam, Color.white);
            var outTex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            for (int i = 0; i < dark.Length; i++)
            {
                float a = Mathf.Clamp01(1f - (light[i].g - dark[i].g));
                var c = a > 0.004f ? dark[i] / a : Color.clear;
                dark[i] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), a);
            }
            outTex.SetPixels(dark);
            string path = $"{Dir}/{UiArt.IconKey(weaponName)}.png";
            File.WriteAllBytes(path, outTex.EncodeToPNG());
            Object.Destroy(outTex);
            Object.DestroyImmediate(pivot.gameObject);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }

        private static Color[] Snap(Camera cam, Color back)
        {
            var rt = RenderTexture.GetTemporary(Size * 2, Size * 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.backgroundColor = back;
            cam.targetTexture = rt;
            cam.Render();
            var small = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(rt, small);
            RenderTexture.active = small;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            var px = tex.GetPixels();
            RenderTexture.active = null;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            RenderTexture.ReleaseTemporary(small);
            Object.Destroy(tex);
            return px;
        }
    }
}
