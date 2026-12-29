using SoulsGame.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SoulsGame.Visuals
{
    // طبقة الأجواء المظلمة فوق العالم المبني برمجياً: معالجة لاحقة (URP Volume)
    // ونيران مخيم مضيئة. تعيش في تجميعة منفصلة لأنها تحتاج URP — منطق اللعبة
    // نفسه لا يعرف عنها شيئاً ويبقى قابلاً للاختبار بلا خط رسم.
    public class DarkAtmosphere : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (FindAnyObjectByType<GameBootstrap>() == null) return; // مشاهد أخرى لا تُلمس
            if (FindAnyObjectByType<DarkAtmosphere>() != null) return;
            new GameObject("DarkAtmosphere").AddComponent<DarkAtmosphere>();
        }

        private VolumeProfile profile;

        private void Start()
        {
            var art = ArtLibrary.Load();
            var game = FindAnyObjectByType<GameBootstrap>();
            WorldDresser.Dress(art, game); // فن حقيقي فوق الأشكال البدائية (إن وُجد الكتالوج)
            BuildVolume();
            EnablePostOnCamera();
            LightCampfires();
            CameraLights.Install();
            StageDirector.Install(game, CharacterCatalog.Load());
            if (game != null && game.Player != null && art != null) GrassField.Install(art.grass, game.Player.transform);
            SkyDirector.Install(game, art);
            TitleStage.Install(game);
            AudioDirector.Install(game);
        }

        private void BuildVolume()
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.value = TonemappingMode.ACES;

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.value = 0.95f;     // ACES يعتّم — نعوّض قليلاً كي يبقى القتال مقروءاً
            color.contrast.value = 18f;
            color.saturation.value = -4f;         // لون كل قمر يجب أن يُقرأ
            color.colorFilter.value = Color.white;

            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.value = 0.9f;         // النيران وأضواء الراحة تتوهج في العتمة
            bloom.threshold.value = 0.9f;
            bloom.scatter.value = 0.7f;

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.value = 0.38f;
            vignette.smoothness.value = 0.45f;

            var grain = profile.Add<FilmGrain>(true);
            grain.type.value = FilmGrainLookup.Thin1;
            grain.intensity.value = 0.25f;

            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
        }

        private static void EnablePostOnCamera()
        {
            var camera = Camera.main;
            if (camera == null) return;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            // الضباب يبتلع كل شيء بعد ~150م — لا داعي لرسم ما لا يُرى
            camera.farClipPlane = 260f;
        }

        // كل نار مخيم تصير مصدر ضوء برتقالي يرتعش — منارات في الظلام
        private static void LightCampfires()
        {
            foreach (var t in FindObjectsByType<Transform>())
            {
                if (t.name != "Campfire") continue;
                var lightGo = new GameObject("CampfireLight");
                lightGo.transform.SetParent(t, false);
                lightGo.transform.localPosition = Vector3.up * 1.2f;
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.55f, 0.2f);
                light.range = 14f;
                light.intensity = 3f;
                light.shadows = LightShadows.Soft;
                lightGo.AddComponent<Flicker>();
            }
        }

        private void OnDestroy()
        {
            if (profile != null) Destroy(profile);
        }
    }

    // حافة قمرية باردة خلف كل جسد وضوء خافت من جهة الكاميرا: الصورة تبقى ليلاً
    // لكن الدروع والوحوش تنفصل عن الخلفية من أي زاوية نظر.
    public class CameraLights : MonoBehaviour
    {
        private Transform view, rim, fill;
        private Light rimLight;
        private static CameraLights active;

        // الحافة تأخذ لون قمر المنطقة كي ينتمي الجسد إلى سمائه
        public static void SetMood(Color moon)
        {
            if (active != null && active.rimLight != null)
                active.rimLight.color = Color.Lerp(new Color(0.55f, 0.72f, 1f), moon, 0.65f);
        }

        public static void Install()
        {
            if (Camera.main == null) return;
            var c = new GameObject("CameraLights").AddComponent<CameraLights>();
            c.view = Camera.main.transform;
            c.rim = c.Make("Rim", new Color(0.55f, 0.72f, 1f), 0.95f);
            c.fill = c.Make("Fill", new Color(1f, 0.88f, 0.75f), 0.5f);
            c.rimLight = c.rim.GetComponent<Light>();
            active = c;
        }

        private Transform Make(string label, Color color, float intensity)
        {
            var light = new GameObject(label).AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light.transform;
        }

        private void LateUpdate()
        {
            if (view == null) return;
            float yaw = view.eulerAngles.y;
            rim.rotation = Quaternion.Euler(28f, yaw + 152f, 0f);
            fill.rotation = Quaternion.Euler(24f, yaw + 32f, 0f);
        }
    }

    public class Flicker : MonoBehaviour
    {
        private Light target;
        private float baseIntensity;
        private float seed;

        private void Awake()
        {
            target = GetComponent<Light>();
            baseIntensity = target.intensity;
            seed = Random.value * 100f;
        }

        private void Update()
        {
            float n = Mathf.PerlinNoise(seed, Time.time * 6f);
            target.intensity = baseIntensity * (0.75f + 0.5f * n);
        }
    }
}
