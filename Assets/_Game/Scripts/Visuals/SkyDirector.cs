using SoulsGame.Core;
using SoulsGame.Story;
using SoulsGame.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SoulsGame.Visuals
{
    // يقود السماء: يعرف منطقة اللاعب، ويحجب القمر بالغيم ثم يكشف قمر المنطقة
    // الجديدة، ومعه الضوء والضباب والمطر والبرق. بعد نار المذبح يصير الفجر.
    public class SkyDirector : MonoBehaviour
    {
        public const float BlendSeconds = 6f;

        public static SkyDirector Current { get; private set; }
        // موضع يحدد المنطقة بدل اللاعب (مشهد العنوان)
        public static Vector3? Viewpoint;
        private Vector3 Where => Viewpoint ?? game.Player.transform.position;
        public SkyMood Now { get; private set; }
        public int RegionIndex { get; private set; } = -2;
        public float Rain { get; private set; }
        public event System.Action<Vector3> Struck; // موضع سقوط الصاعقة — للرعد

        private GameBootstrap game;
        private Light sun;
        private SkyMood from, to;
        private float blend = 1f, veil, wet, flash, nextBolt = 6f, spell, splashDebt;
        private Vector3 boltDir = Vector3.forward;
        private ParticleSystem rain, splash;
        private Transform castle;
        private bool dawn, reflectionsStale;

        public static SkyDirector Install(GameBootstrap game, ArtLibrary art)
        {
            if (game == null || game.Player == null || art == null || art.nightSky == null) return null;
            var d = new GameObject("SkyDirector").AddComponent<SkyDirector>();
            d.game = game;
            var sunGo = GameObject.Find("Sun");
            d.sun = sunGo != null ? sunGo.GetComponent<Light>() : null;
            if (d.sun != null) { d.sun.shadows = LightShadows.Soft; d.sun.shadowStrength = 0.92f; RenderSettings.sun = d.sun; }
            RenderSettings.skybox = art.nightSky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            if (Camera.main != null) Camera.main.clearFlags = CameraClearFlags.Skybox;
            d.BuildRain();
            d.BuildCastle(art);
            Current = d;
            d.Snap();
            return d;
        }

        private void OnDestroy() { if (Current == this) Current = null; }

        // انتقال فوري (بداية اللعب، والانتقال السريع، والتصوير)
        public void Snap()
        {
            RegionIndex = SkyMoods.IndexAt(Where, -2);
            from = to = Target(); blend = 1f; Rain = to.rain; wet = to.rain;
            Apply(0f);
            DynamicGI.UpdateEnvironment();
        }

        private SkyMood Target() => dawn ? SkyMoods.Dawn : SkyMoods.Mood(RegionIndex);

        private void LateUpdate()
        {
            if (game == null || game.Player == null) return;
            bool ended = game.Loop != null && game.Loop.Story != null && game.Loop.Story.IsSet(StoryFlag.AshPlaced);
            int region = SkyMoods.IndexAt(Where, RegionIndex);
            if (region != RegionIndex || ended != dawn)
            {
                RegionIndex = region; dawn = ended;
                from = Now; to = Target(); blend = 0f; reflectionsStale = true;
            }
            Apply(Time.deltaTime);
        }

        private void Apply(float dt)
        {
            blend = Mathf.Min(1f, blend + dt / BlendSeconds);
            float t = blend * blend * (3f - 2f * blend);
            var m = SkyMood.Lerp(from, to, t);
            Now = m;
            bool jumps = Mathf.Abs(from.azimuth - to.azimuth) > 0.5f;
            veil = jumps ? 1f - Mathf.Abs(2f * t - 1f) : 0f;
            veil = veil * veil * (3f - 2f * veil);

            // رشقة مطر عابرة في المناطق الجافة كل بضع دقائق
            spell = dawn ? 0f : Mathf.Clamp01((Mathf.PerlinNoise(Time.time * 0.009f, 3.7f) - 0.6f) * 6f) * 0.55f;
            bool sheltered = Indoors(Where);
            float target = m.ashRate > 0.1f ? 0f : Mathf.Max(m.rain, spell);
            Rain = Mathf.MoveTowards(Rain, target, dt * 0.25f);
            wet = Mathf.MoveTowards(wet, Rain, dt * (Rain > wet ? 0.2f : 0.03f));

            Lightning(m.thunder, dt);

            float clouds = Mathf.Clamp01(Mathf.Lerp(m.clouds, 1f, veil * 0.8f) + Rain * 0.15f);
            Quaternion moonRot = Quaternion.Euler(-m.elevation, m.azimuth, 0f);
            Shader.SetGlobalVector("_SoulsMoonDir", moonRot * Vector3.forward);
            Shader.SetGlobalColor("_SoulsHorizon", m.horizon.linear);
            Shader.SetGlobalColor("_SoulsZenith", m.zenith.linear);
            Shader.SetGlobalColor("_SoulsMoonColor", m.moon.linear * (1f - veil));
            Shader.SetGlobalColor("_SoulsCloudColor", m.cloud.linear * 1.6f);
            Shader.SetGlobalVector("_SoulsSky", new Vector4(m.moonSize * Mathf.Deg2Rad, clouds, m.stars, m.eclipse));
            Shader.SetGlobalVector("_SoulsFlash", new Vector4(boltDir.x, boltDir.y, boltDir.z, flash));
            Shader.SetGlobalFloat("_SoulsWet", wet);
            Shader.SetGlobalVector("_SoulsWind", new Vector4(0.8f, 0f, 0.6f, m.wind * (1f + Rain * 0.5f)));
            Shader.SetGlobalColor("_SoulsAmbSky", m.ambientSky.linear * (1f + flash * 2f));
            Shader.SetGlobalColor("_SoulsAmbSide", m.ambientSide.linear * (1f + flash * 2f));
            Shader.SetGlobalColor("_SoulsAmbGround", m.ambientGround.linear);

            if (sun != null)
            {
                // الضوء أعلى قليلاً من القرص كي لا تصير الظلال خطوطاً لا نهائية
                sun.transform.rotation = Quaternion.LookRotation(Quaternion.Euler(-Mathf.Max(34f, m.elevation + 10f), m.azimuth, 0f) * Vector3.back);
                sun.color = Color.Lerp(m.light, new Color(0.75f, 0.85f, 1f), Mathf.Clamp01(flash));
                sun.intensity = m.lightPower * (1f - veil * 0.8f) + flash * 3.4f;
            }
            RenderSettings.fog = true;
            RenderSettings.fogColor = Color.Lerp(m.horizon, Color.white, flash * 0.12f);
            RenderSettings.fogDensity = sheltered ? m.fog * 0.6f : m.fog * (1f + Rain * 0.15f);
            RenderSettings.ambientSkyColor = m.ambientSky;
            RenderSettings.ambientEquatorColor = m.ambientSide;
            RenderSettings.ambientGroundColor = m.ambientGround;

            CameraLights.SetMood(m.light);
            StageDirector.SetWeather(m.horizon, m.ash, m.ashRate);
            if (blend >= 1f && reflectionsStale) { reflectionsStale = false; DynamicGI.UpdateEnvironment(); }

            var cam = Camera.main;
            if (cam == null) return;
            Vector3 eye = cam.transform.position;
            if (castle != null) castle.position = new Vector3(eye.x + 12f - eye.x * 0.12f, 4f, eye.z + 196f - eye.z * 0.1f);
            if (rain == null) return;
            var e = rain.emission; e.rateOverTime = sheltered ? 0f : Rain * 1500f;
            rain.transform.position = eye + Vector3.up * 9f + Vector3.Scale(cam.transform.forward, new Vector3(6f, 0f, 6f));
            splashDebt += sheltered ? 0f : Rain * dt * 260f;
            for (int i = 0; splashDebt >= 1f && i < 12; splashDebt -= 1f, i++)
            {
                float x = eye.x + Random.Range(-13f, 13f), z = eye.z + Random.Range(-13f, 13f);
                float y = WorldHeightmap.GetHeight(x, z);
                Vector3 marsh = WorldHeightmap.MarshCenter;
                if ((x - marsh.x) * (x - marsh.x) + (z - marsh.z) * (z - marsh.z) < 35f * 35f) y = WorldHeightmap.MarshWaterY;
                splash.Emit(new ParticleSystem.EmitParams { position = new Vector3(x, y + 0.04f, z) }, 1);
            }
        }

        private void Lightning(float power, float dt)
        {
            flash = Mathf.Max(0f, flash - dt * 3.2f);
            if (bolts != null)
                foreach (var b in bolts)
                {
                    b.enabled = flash > 0.35f && b.positionCount > 2;
                    float k = Mathf.InverseLerp(0.35f, 0.8f, flash) * 9f;
                    b.startColor = b.endColor = new Color(0.75f, 0.88f, 1f, Mathf.Clamp01(k));
                }
            if (power < 0.5f) return;
            nextBolt -= dt;
            if (nextBolt > 0f) return;
            // ومضة مزدوجة ثم صمت
            bool again = flash < 0.05f && Random.value < 0.6f;
            Strike();
            nextBolt = again ? 0.16f : Random.Range(5f, 14f);
        }

        // صاعقة مرئية على الأفق مع ومضة السماء
        public void Strike()
        {
            flash = Random.Range(0.75f, 1f);
            var cam = Camera.main;
            // أغلبها أمام اللاعب: الصاعقة خلفه لا يراها أحد
            float yaw = (cam != null ? cam.transform.eulerAngles.y : 0f) + Random.Range(-42f, 42f);
            boltDir = Quaternion.Euler(-Random.Range(12f, 30f), yaw, 0f) * Vector3.forward;
            if (bolts == null || cam == null) return;
            Vector3 foot = cam.transform.position + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * Random.Range(60f, 90f);
            foot.y = 0f;
            Struck?.Invoke(foot);
            Vector3 top = foot + new Vector3(Random.Range(-16f, 16f), 58f, Random.Range(-16f, 16f));
            Fork(bolts[0], top, foot, 18, 3.6f, 0.9f);
            for (int i = 1; i < bolts.Length; i++)
            {
                Vector3 from = bolts[0].GetPosition(Random.Range(5, 12));
                Fork(bolts[i], from, from + new Vector3(Random.Range(-20f, 20f), Random.Range(-26f, -12f), Random.Range(-8f, 8f)), 9, 2.2f, 0.4f);
            }
        }

        private static void Fork(LineRenderer line, Vector3 a, Vector3 b, int count, float jag, float width)
        {
            line.positionCount = count;
            for (int i = 0; i < count; i++)
            {
                float t = i / (count - 1f);
                line.SetPosition(i, Vector3.Lerp(a, b, t) + (i == 0 || i == count - 1 ? Vector3.zero : Random.insideUnitSphere * jag));
            }
            line.widthMultiplier = width;
        }

        private LineRenderer[] bolts;

        private void BuildBolts(Material mat)
        {
            bolts = new LineRenderer[4];
            for (int i = 0; i < bolts.Length; i++)
            {
                var l = new GameObject("Bolt").AddComponent<LineRenderer>();
                l.transform.SetParent(transform, false);
                l.sharedMaterial = mat; l.useWorldSpace = true; l.textureMode = LineTextureMode.Stretch;
                l.shadowCastingMode = ShadowCastingMode.Off; l.receiveShadows = false; l.enabled = false;
                l.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, i == 0 ? 0.6f : 0.1f);
                bolts[i] = l;
            }
        }

        public static bool Indoors(Vector3 p) => GroundMap.InCave(p.x, p.z);

        private void BuildRain()
        {
            var catalog = CharacterCatalog.Load();
            var mat = catalog != null ? catalog.FindMaterial("FxSoft") : null;
            if (mat == null) return;
            BuildBolts(catalog.FindMaterial("FxBolt") ?? mat);
            rain = Particles("Rain", mat, 2600);
            var main = rain.main;
            main.startLifetime = 0.62f; main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.022f);
            main.startColor = new Color(0.62f, 0.72f, 0.82f, 0.34f);
            var shape = rain.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(28f, 1f, 28f);
            var v = rain.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(2.6f); v.y = new ParticleSystem.MinMaxCurve(-21f); v.z = new ParticleSystem.MinMaxCurve(1.8f);
            var r = rain.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.035f; r.lengthScale = 1f;
            rain.Play();

            splash = Particles("RainSplash", mat, 260);
            main = splash.main;
            main.startLifetime = 0.22f; main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.2f);
            main.startColor = new Color(0.7f, 0.8f, 0.9f, 0.4f);
            var grow = splash.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.25f, 1f, 1f));
            var fade = splash.colorOverLifetime; fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            splash.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        }

        private ParticleSystem Particles(string label, Material mat, int max)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.maxParticles = max; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = ps.emission; e.rateOverTime = 0f;
            var s = ps.shape; s.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        // قلعة على أفق الشمال تُرى من كل العالم: وجهة الرحلة
        private void BuildCastle(ArtLibrary art)
        {
            if (art.kit == null || art.farSilhouette == null) return;
            var source = art.kit.transform.Find("Castle");
            if (source == null) return;
            castle = new GameObject("FarCastle").transform;
            castle.SetParent(transform, false);
            var body = Instantiate(source.gameObject, castle);
            body.transform.localPosition = Vector3.zero;
            castle.localScale = Vector3.one * 0.62f;
            foreach (var r in body.GetComponentsInChildren<MeshRenderer>())
            {
                var glow = new Material(art.farSilhouette); glow.SetColor("_Glow", new Color(3.2f, 1.3f, 0.35f));
                var set = r.sharedMaterials;
                for (int i = 0; i < set.Length; i++) set[i] = set[i] != null && set[i].name.Contains("Glow") ? glow : art.farSilhouette;
                r.sharedMaterials = set; r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }
    }
}
