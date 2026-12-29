using System.Collections.Generic;
using SoulsGame.Audio;
using SoulsGame.Combat;
using SoulsGame.Core;
using SoulsGame.Enemies;
using SoulsGame.Progression;
using SoulsGame.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SoulsGame.Visuals
{
    // يوزّع الأدوار بعد بناء العالم: شخصيات حقيقية بدل الكبسولات، قذائف وغنائم
    // مضيئة، حلبات للزعماء، وجمر وضباب أرضي يتبعان الكاميرا.
    public class StageDirector : MonoBehaviour
    {
        private CharacterCatalog catalog;
        private GameBootstrap game;
        private readonly List<Orb> orbs = new List<Orb>();
        private readonly List<Relic> relics = new List<Relic>();
        private readonly List<(GraceSiteMarker marker, Light light)> graces = new List<(GraceSiteMarker, Light)>();
        private float graceDebt;
        private static StageDirector active;

        // ضباب الأرض والجمر يتبعان مزاج المنطقة
        public static void SetWeather(Color haze, Color ember, float amount)
        {
            if (active == null || active.mist == null) return;
            var m = active.mist.main; haze = Color.Lerp(haze, Color.white, 0.25f); haze.a = 0.085f; m.startColor = haze;
            var a = active.ash.main; ember.a = 0.9f; a.startColor = ember;
            var e = active.ash.emission; e.rateOverTime = 5f + amount * 45f;
        }

        private class Orb { public Transform body; public Color color; public float size, debt; public Vector3 last; public string end; }
        private class Relic { public GearPickup pickup; public Transform show; public Color color; public float debt; }

        public static void Install(GameBootstrap game, CharacterCatalog catalog)
        {
            if (catalog == null || game == null || game.Player == null) return;
            var d = new GameObject("StageDirector").AddComponent<StageDirector>();
            d.catalog = catalog; d.game = game; active = d;
            d.Stage();
        }

        private void Stage()
        {
            Fx.Create(catalog);
            PlayerDriver.Attach(catalog, game.Player, game.PlayerEffects);
            HorseDriver.Attach(catalog, game.Horse);
            for (int i = 0; i < game.AllEnemies.Length; i++) EnemyDriver.Attach(catalog, game.AllEnemies[i], i);
            foreach (var boss in game.Loop.AllBosses()) BossDriver.Attach(catalog, boss);
            if (game.Loop.npcs != null)
                foreach (var npc in game.Loop.npcs) NpcDriver.Attach(catalog, npc);

            foreach (var p in game.Pickups) ShowRelic(p);
            foreach (var p in game.WorldWeapons) ShowRelic(p);
            game.WeaponDropped += OnDropped;
            ProjectileAvatar.Spawned += OnPlayerShot;
            BossProjectile.Spawned += OnBossShot;

            Keepsakes.Install(game, catalog, ArtLibrary.Load());
            LightGraces();
            for (int i = 0; i < GameBootstrap.BossGrounds.Length; i++) BuildArena(i);
            BuildFog();
        }

        private void OnDestroy()
        {
            ProjectileAvatar.Spawned -= OnPlayerShot;
            BossProjectile.Spawned -= OnBossShot;
            if (game != null) game.WeaponDropped -= OnDropped;
        }

        // ---- القذائف ----

        private void OnPlayerShot(ProjectileAvatar shot)
        {
            if (shot.name == "BladeWave") Sfx.At("effect.Moon", shot.transform.position);
            AddOrb(shot.transform, Fx.Moon, shot.name == "BladeWave" ? 0.75f : 0.4f);
        }

        private void OnBossShot(BossProjectile shot)
        {
            Color c = shot.OwnerId == BossLibrary.DrownedKnight ? Fx.Moon
                : shot.OwnerId == BossLibrary.BoneKing ? Fx.Soul : Fx.Ember;
            AddOrb(shot.transform, c, 0.7f);
        }

        private void AddOrb(Transform t, Color color, float size)
        {
            var r = t.GetComponent<Renderer>();
            if (r != null) r.enabled = false;
            var light = t.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color; light.range = 7f; light.intensity = 5f; light.shadows = LightShadows.None;
            orbs.Add(new Orb { body = t, color = color, size = size, last = t.position, end = color == Fx.Ember ? "effect.Burn" : "spell.impact" });
        }

        // ---- الغنائم ----

        private void OnDropped(GearPickup p)
        {
            ShowRelic(p);
            Fx.Instance.Burst(p.transform.position, Fx.Soul, 50, 5f, 0.2f);
        }

        private void ShowRelic(GearPickup p)
        {
            if (p == null) return;
            foreach (var r in p.GetComponentsInChildren<Renderer>()) r.enabled = false;
            string id = p.weapon != null ? Casting.WeaponModel(p.weapon.weaponName).right : "KiteShield";
            var go = ActorBody.BuildWeapon(catalog, id);
            if (go == null) return;
            var holder = new GameObject("Relic").transform;
            holder.SetParent(transform, false);
            holder.position = p.transform.position;
            go.transform.SetParent(holder, false);
            float tip = catalog.FindWeapon(id).tip;
            // مغروس في الأرض ونصله إلى أسفل كسيف قبر
            go.transform.localRotation = p.weapon != null ? Quaternion.Euler(82f, 0f, 0f) : Quaternion.Euler(-70f, 0f, 0f);
            go.transform.localPosition = p.weapon != null ? Vector3.up * (tip * 0.72f - 0.5f) : Vector3.zero;
            var light = holder.gameObject.AddComponent<Light>();
            light.type = LightType.Point; light.range = 5f; light.intensity = 2.2f; light.shadows = LightShadows.None;
            Color c = p.weapon != null && p.weapon.effect == Data.WeaponEffect.Frost ? Fx.Moon
                : p.weapon != null && p.weapon.effect == Data.WeaponEffect.Burn ? Fx.Ember : Fx.Soul;
            light.color = c;
            relics.Add(new Relic { pickup = p, show = holder, color = c });
        }

        // ---- مواقع الراحة ----

        private void LightGraces()
        {
            if (game.Loop.graceMarkers == null) return;
            foreach (var m in game.Loop.graceMarkers)
            {
                if (m == null) continue;
                var r = m.GetComponent<Renderer>();
                if (r != null) r.enabled = false;
                var go = new GameObject("GraceLight");
                go.transform.SetParent(transform, false);
                go.transform.position = m.transform.position + Vector3.up * 0.7f;
                var light = go.AddComponent<Light>();
                light.type = LightType.Point; light.color = Fx.Soul; light.range = 12f; light.shadows = LightShadows.None;
                graces.Add((m, light));
            }
        }

        // ---- حلبات الزعماء ----

        // حلقة تماثيل وفوانيس تعلن المكان من بعيد — خارج مسار القتال
        private void BuildArena(int index)
        {
            Vector3 c = GameBootstrap.BossGrounds[index];
            var boss = game.WorldBosses[index];
            Color color = Casting.Boss(boss).accent;
            const int posts = 6;
            for (int i = 0; i < posts; i++)
            {
                float a = (i + (index == 6 ? 0f : 0.5f)) * Mathf.PI * 2f / posts; // الشمال: الفجوة تواجه البوابة
                var p = new Vector3(c.x + Mathf.Cos(a) * GameBootstrap.BossGroundRadius, 0f, c.z + Mathf.Sin(a) * GameBootstrap.BossGroundRadius);
                p.y = WorldHeightmap.GetHeight(p.x, p.z);
                bool statue = i % 2 == 0 && catalog.statue != null;
                var prefab = statue ? catalog.statue : catalog.lantern;
                if (prefab == null) continue;
                var go = Instantiate(prefab, p, Quaternion.LookRotation(new Vector3(c.x - p.x, 0f, c.z - p.z)) * prefab.transform.rotation, transform);
                Fit(go, statue ? 4.6f : 1.1f, p);
                foreach (var col in go.GetComponentsInChildren<Collider>()) Destroy(col);
                if (statue)
                {
                    var box = new GameObject("StatueBlock").AddComponent<CapsuleCollider>();
                    box.transform.SetParent(transform, false);
                    box.transform.position = p + Vector3.up * 2f;
                    box.radius = 0.9f; box.height = 4.5f;
                    continue;
                }
                var light = new GameObject("ArenaLight").AddComponent<Light>();
                light.transform.SetParent(transform, false);
                light.transform.position = p + Vector3.up * 0.9f;
                light.type = LightType.Point; light.color = color; light.range = 10f; light.intensity = 2.4f;
                light.shadows = LightShadows.None;
                light.gameObject.AddComponent<Flicker>();
            }
        }

        private static void Fit(GameObject go, float height, Vector3 ground)
        {
            Bounds b = default; bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; }
            }
            if (!any || b.size.y < 0.001f) return;
            float k = height / b.size.y;
            go.transform.localScale *= k;
            go.transform.position = ground - Vector3.up * ((b.min.y - ground.y) * k + 0.05f);
        }

        // ---- الضباب والجمر ----

        private ParticleSystem mist, ash;

        private void BuildFog()
        {
            // الحاجز الصلب يبقى بلا رسم خاص: الستارة نفسها تملأ الفتحة
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (t.name != "FogVisual" && t.name != "FogBarrier") continue;
                var r = t.GetComponent<Renderer>();
                if (r == null) continue;
                if (t.name == "FogBarrier") { r.enabled = false; continue; }
                r.sharedMaterial = catalog.FindMaterial("FxSmoke");
                var curtain = Loop("Curtain", "FxSmoke", 60, 14f, 3.2f, 2.6f, new Color(0.62f, 0.5f, 0.85f, 0.5f));
                curtain.transform.SetParent(t.parent, false);
                curtain.transform.position = t.position;
                var shape = curtain.shape;
                shape.scale = new Vector3(4f, 4f, 0.2f);
                StartCoroutine(FollowRenderer(r, curtain));
            }

            mist = Loop("GroundMist", "FxSmoke", 90, 9f, 9f, 11f, new Color(0.42f, 0.48f, 0.6f, 0.085f));
            var ms = mist.shape; ms.scale = new Vector3(70f, 0.4f, 70f);
            ash = Loop("DriftingAsh", "FxSoft", 420, 22f, 7f, 0.045f, new Color(1f, 0.62f, 0.35f, 0.9f));
            var s2 = ash.shape; s2.scale = new Vector3(40f, 10f, 40f);
            var noise = ash.noise; noise.enabled = true; noise.strength = 0.5f; noise.frequency = 0.25f;
        }

        // منطق اللعبة يطفئ رسم حاجز الضباب عند النصر — الستارة تتبعه
        private static System.Collections.IEnumerator FollowRenderer(Renderer r, ParticleSystem curtain)
        {
            while (r != null && r.enabled) yield return new WaitForSeconds(0.25f);
            if (curtain != null) curtain.Stop();
        }

        private ParticleSystem Loop(string label, string material, int max, float rate, float life, float size, Color color)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life * 1.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.3f);
            main.startSpeed = 0f;
            main.startColor = color;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var emission = ps.emission; emission.rateOverTime = rate;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.45f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.12f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            var fade = ps.colorOverLifetime; fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = catalog.FindMaterial(material);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.maxParticleSize = 3f;
            ps.Play();
            return ps;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            Vector3 centre = game.Player.transform.position;
            if (mist != null) mist.transform.position = new Vector3(centre.x, centre.y - 0.6f, centre.z);
            if (ash != null) ash.transform.position = centre + Vector3.up * 4f;

            for (int i = orbs.Count - 1; i >= 0; i--)
            {
                var o = orbs[i];
                if (o.body == null) { Sfx.At(o.end, o.last); orbs.RemoveAt(i); continue; }
                o.last = o.body.position;
                o.debt += dt * 90f;
                for (; o.debt >= 1f; o.debt -= 1f)
                    Fx.Instance.Rise(o.body.position + o.body.right * Random.Range(-1f, 1f) * o.body.localScale.x * 0.5f +
                        Random.insideUnitSphere * 0.12f, o.color * 2f, o.size * Random.Range(0.4f, 1f), 0.35f);
            }

            for (int i = relics.Count - 1; i >= 0; i--)
            {
                var r = relics[i];
                if (r.pickup == null || r.pickup.Collected)
                {
                    Fx.Instance.Burst(r.show.position, r.color, 40, 4.5f, 0.18f);
                    Sfx.At(r.pickup != null && r.pickup.weapon != null ? "weapon.found" : "item.pickup", r.show.position);
                    Destroy(r.show.gameObject);
                    relics.RemoveAt(i);
                    continue;
                }
                if ((r.show.position - centre).sqrMagnitude > 2500f) continue;
                r.debt += dt * 9f;
                for (; r.debt >= 1f; r.debt -= 1f)
                    Fx.Instance.Rise(r.show.position + new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(-0.4f, 0.6f), Random.Range(-0.3f, 0.3f)),
                        r.color * 1.6f, 0.08f, 1.6f);
            }

            graceDebt += dt * 22f;
            int puffs = Mathf.FloorToInt(graceDebt);
            graceDebt -= puffs;
            foreach (var (marker, light) in graces)
            {
                float target = marker.IsLit ? 3.4f : 0.5f;
                light.intensity = target * (0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 3f, marker.siteId * 7f));
                if (!marker.IsLit || (light.transform.position - centre).sqrMagnitude > 3600f) continue;
                for (int i = 0; i < puffs; i++)
                {
                    float a = Random.value * Mathf.PI * 2f, d = Random.Range(0.05f, 0.45f);
                    Fx.Instance.Rise(marker.transform.position + new Vector3(Mathf.Cos(a) * d, -0.35f, Mathf.Sin(a) * d), Fx.Soul * 1.8f, 0.11f, 1.9f);
                }
            }
        }
    }
}
