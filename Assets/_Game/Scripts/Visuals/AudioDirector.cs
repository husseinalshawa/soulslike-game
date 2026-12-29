using System.Collections.Generic;
using SoulsGame.Audio;
using SoulsGame.Core;
using SoulsGame.Enemies;
using SoulsGame.Progression;
using SoulsGame.Story;
using SoulsGame.World;
using UnityEngine;

namespace SoulsGame.Visuals
{
    // أذن العالم: يختار الموسيقى (عنوان، منطقة، مطاردة، زعيم)، ويمزج طبقات الطقس
    // والأجواء، ويعلن بالصوت ما تغيّر في حلقة اللعب. لا يغيّر شيئاً في المنطق.
    public class AudioDirector : MonoBehaviour
    {
        public const float ExploreSeconds = 120f; // تعزف ثم تصمت: الصمت جزء من الوحشة
        public const float ExploreRest = 45f;
        private const float HuntRadius = 32f, HuntHold = 5f, VictoryQuiet = 11f;

        public static AudioDirector Current { get; private set; }

        private class Bed { public AudioSource source; public float volume, level; }
        private class Deck { public AudioSource source; public string id; public float volume, level, rise = 1f; }

        private GameBootstrap game;
        private GameLoop loop;
        private SoundBank bank;
        private readonly Dictionary<string, Bed> beds = new Dictionary<string, Bed>();
        private readonly List<(AudioSource source, float volume)> places = new List<(AudioSource, float)>();
        private readonly Deck[] decks = { new Deck(), new Deck() };
        private readonly List<BossAvatar> bosses = new List<BossAvatar>();
        private int active;

        private float exploring, regionFor, huntedFor, quiet, nextBeat, nextCreak, nextMurmur;
        private int region = -2, heardRegion = -2, souls, level;
        private bool wasTitle, wasDead, wasStained, wasResting, wasPaused, wasDawn;
        private readonly HashSet<GraceSiteMarker> lit = new HashSet<GraceSiteMarker>();

        public string MusicId => decks[active].id;
        public float BedLevel(string id) => beds.TryGetValue(id, out var b) ? b.level : 0f;

        public static AudioDirector Install(GameBootstrap game)
        {
            var bank = SoundBank.Load();
            if (bank == null || game == null || game.Loop == null || game.Player == null) return null;
            if (Sfx.Instance == null) Sfx.Create(bank);
            var d = new GameObject("AudioDirector").AddComponent<AudioDirector>();
            d.game = game; d.loop = game.Loop; d.bank = bank;
            d.Build();
            Current = d;
            return d;
        }

        private void Build()
        {
            foreach (string id in new[] { "rain", "wind", "storm", "water", "ghost", "cave", "drips", "dawn" })
            {
                var cue = bank.Find("amb." + id);
                if (cue == null || cue.clips.Length == 0) continue;
                var s = Source("Bed_" + id, cue.clips[0], 60);
                beds[id] = new Bed { source = s, volume = cue.volume };
            }
            foreach (var d in decks)
            {
                d.source = Source("Music", null, 0);
                d.source.ignoreListenerPause = true;
            }
            Fires();
            Cave();

            foreach (var b in loop.AllBosses())
            {
                bosses.Add(b);
                b.Defeated += () => { quiet = VictoryQuiet; Sfx.Flat("boss.felled"); };
            }
            if (loop.graceMarkers != null)
                foreach (var m in loop.graceMarkers) if (m != null && m.IsLit) lit.Add(m);
            loop.Dialogue.SessionChanged += OnSpeech;
            if (SkyDirector.Current != null) SkyDirector.Current.Struck += OnBolt;
            AudioLevels.Changed += ApplyMaster;

            souls = game.Player.Wallet.Current;
            level = game.Player.Progression.Level;
            wasTitle = Title;
            wasDawn = Dawn;
            ApplyMaster();
        }

        private AudioSource Source(string label, AudioClip clip, int priority)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.loop = true; s.playOnAwake = false; s.volume = 0f;
            s.spatialBlend = 0f; s.reverbZoneMix = 0f; s.priority = priority;
            return s;
        }

        private void Fires()
        {
            var cue = bank.Find("amb.fire");
            if (cue == null) return;
            foreach (var t in FindObjectsByType<Transform>())
            {
                if (t.name != "Campfire") continue;
                var s = Source("Fire", cue.clips[0], 140);
                s.transform.position = t.position + Vector3.up * 0.5f;
                s.spatialBlend = 1f; s.dopplerLevel = 0f; s.spread = 50f;
                s.rolloffMode = AudioRolloffMode.Custom;
                s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, Sfx.Falloff);
                s.maxDistance = cue.reach;
                s.time = Random.value * cue.clips[0].length * 0.9f; // لا تتطقطق النيران معاً
                s.Play();
                places.Add((s, cue.volume));
            }
        }

        // صدى الكهف لكل ما يحدث داخله
        private void Cave()
        {
            var zone = new GameObject("CaveEcho").AddComponent<AudioReverbZone>();
            zone.transform.SetParent(transform, false);
            zone.transform.position = new Vector3(-152f, WorldHeightmap.GetHeight(-152f, 20f) + 2f, 20f);
            zone.minDistance = 17f; zone.maxDistance = 23f;
            zone.reverbPreset = AudioReverbPreset.Cave;
        }

        private void OnDestroy()
        {
            AudioLevels.Changed -= ApplyMaster;
            if (loop != null) loop.Dialogue.SessionChanged -= OnSpeech;
            if (SkyDirector.Current != null) SkyDirector.Current.Struck -= OnBolt;
            AudioListener.pause = false;
            AudioListener.volume = 1f;
            if (Current == this) Current = null;
        }

        private static void ApplyMaster() => AudioListener.volume = AudioLevels.Gain(AudioChannel.Master);

        private bool Title => loop.titleScreen != null && loop.titleScreen.IsOpen;
        private bool Dawn => loop.Story.IsSet(StoryFlag.AshPlaced);
        private Vector3 Ear => Camera.main != null ? Camera.main.transform.position : game.Player.transform.position;

        // ---- الموسيقى ----

        // الأولوية: العنوان، ثم صمت الموت، ثم الزعيم، ثم صمت النصر، ثم المطاردة، ثم المنطقة
        public static string Choose(bool title, bool dead, string boss, bool quiet, bool hunted, bool dawn, int region)
        {
            if (title) return "music.title";
            if (dead) return null;
            if (boss != null) return "music.boss." + boss;
            if (quiet) return null;
            if (hunted) return "music.battle";
            return dawn ? "music.dawn" : RegionTrack(region);
        }

        public static string RegionTrack(int region)
        {
            switch (region)
            {
                case 0: return null; // الكهف: قطرات وأنين فقط
                case 1: return "music.eyeless";
                case 2: return "music.marsh";
                case 3: return "music.camp";
                case 4: return "music.ember";
                case 5: return "music.grave";
                case 6: return "music.forest";
                case 7: return "music.north";
                case 8: return "music.grace";
                default: return "music.meadow";
            }
        }

        public static string BossId(BossAvatar b) => b.profile != null ? b.profile.Id : BossLibrary.Warden;

        private string FightingBoss()
        {
            foreach (var b in bosses)
                if (b != null && b.FightActive && !b.DefeatedForever) return BossId(b);
            return null;
        }

        // مطاردة تستحق موسيقى: وحشان أو نخبة واحدة قرب اللاعب
        private bool Hunted()
        {
            int count = 0;
            Vector3 p = game.Player.transform.position;
            foreach (var e in game.AllEnemies)
            {
                if (e == null) continue;
                var s = e.Brain.CurrentState;
                if (s == EnemyStateId.Patrol || s == EnemyStateId.Returning || s == EnemyStateId.Dead) continue;
                if ((e.transform.position - p).sqrMagnitude > HuntRadius * HuntRadius) continue;
                count += e.name.StartsWith("ShadeWarden") ? 2 : 1;
            }
            return count >= 2;
        }

        private void Music(float dt, bool dead)
        {
            int now = SkyDirector.Current != null ? SkyDirector.Current.RegionIndex : -1;
            if (now != region) { region = now; regionFor = 0f; }
            regionFor += dt;
            if (heardRegion == -2 || (regionFor > 3f && heardRegion != region)) { heardRegion = region; exploring = 0f; }

            huntedFor = Hunted() ? HuntHold : huntedFor - dt;
            quiet -= dt;
            string id = Choose(Title, dead, FightingBoss(), quiet > 0f, huntedFor > 0f, Dawn, heardRegion);
            if (id != null && (id == RegionTrack(heardRegion) || id == "music.dawn"))
            {
                exploring += dt;
                if (exploring > ExploreSeconds + ExploreRest) exploring = 0f;
                if (exploring > ExploreSeconds) id = null;
            }
            Cut(id);

            float gain = AudioLevels.Gain(AudioChannel.Music) * (loop.Paused ? 0.45f : 1f);
            for (int i = 0; i < decks.Length; i++)
            {
                var d = decks[i];
                bool on = i == active && d.id != null;
                d.level = Mathf.MoveTowards(d.level, on ? 1f : 0f, dt * (on ? d.rise : 0.45f));
                d.source.volume = d.level * d.volume * gain;
                if (!on && d.level <= 0f && d.source.isPlaying) { d.source.Stop(); d.source.clip = null; }
            }
        }

        private void Cut(string id)
        {
            if (decks[active].id == id) return;
            var cue = bank.Find(id);
            active = 1 - active;
            var d = decks[active];
            d.id = id;
            d.level = 0f;
            d.source.Stop();
            d.source.clip = cue != null && cue.clips.Length > 0 ? cue.clips[0] : null;
            if (d.source.clip == null) return;
            d.volume = cue.volume;
            // الزعيم يدخل بقوة، والمناطق تتسلل
            d.rise = id.StartsWith("music.boss") ? 1.6f : id == "music.battle" ? 0.8f : 0.25f;
            d.source.Play();
        }

        // ---- الطقس والأجواء ----

        private void Weather(float dt)
        {
            var sky = SkyDirector.Current;
            if (sky == null) return;
            var m = sky.Now;
            bool inside = SkyDirector.Indoors(Ear);
            bool dawn = Dawn;
            Vector3 toMarsh = Ear - WorldHeightmap.MarshCenter; toMarsh.y = 0f;
            float fight = decks[active].id != null && decks[active].id.StartsWith("music.boss") ? 0.6f : 1f;

            Blend("rain", Mathf.Sqrt(sky.Rain) * (inside ? 0.12f : 1f), dt);
            Blend("wind", inside ? 0.05f : Mathf.Clamp01(0.3f + m.wind * 0.3f) * (dawn ? 0.4f : 1f), dt);
            Blend("storm", inside || dawn ? 0f : m.thunder > 0.5f ? 1f : m.eclipse * 0.8f, dt);
            Blend("water", inside ? 0f : Mathf.InverseLerp(52f, 30f, toMarsh.magnitude), dt);
            Blend("ghost", dawn || inside ? 0f : sky.RegionIndex == 1 || sky.RegionIndex == 5 || sky.RegionIndex == 7 ? fight : 0f, dt);
            Blend("cave", inside ? fight : 0f, dt);
            Blend("drips", inside ? 1f : 0f, dt);
            Blend("dawn", dawn && !inside ? 1f : 0f, dt);

            float gain = AudioLevels.Gain(AudioChannel.Effects);
            foreach (var (source, volume) in places) source.volume = volume * gain;
        }

        private void Blend(string id, float target, float dt)
        {
            if (!beds.TryGetValue(id, out var b)) return;
            b.level = Mathf.MoveTowards(b.level, target, dt * 0.4f);
            b.source.volume = b.level * b.volume * AudioLevels.Gain(AudioChannel.Effects);
            if (b.level > 0f && !b.source.isPlaying) b.source.Play();
            else if (b.level <= 0f && b.source.isPlaying) b.source.Pause();
        }

        // الصوت أبطأ من الضوء: القريبة تفرقع فوراً تقريباً والبعيدة تتدحرج بعدها
        private void OnBolt(Vector3 foot)
        {
            float d = Vector3.Distance(foot, Ear);
            bool near = d < 72f;
            Sfx.Later(near ? "thunder.near" : "thunder.far", Vector3.Lerp(Ear, foot, 0.12f), near ? 0.35f : 0.6f + (d - 72f) * 0.06f,
                SkyDirector.Indoors(Ear) ? 0.35f : 1f);
        }

        // ---- ما تغيّر في حلقة اللعب ----

        private void OnSpeech()
        {
            if (loop.Dialogue.IsActive) Sfx.Flat("ui.move", 0.8f, 0.8f);
        }

        private void Notice(bool dead)
        {
            var player = game.Player;
            bool title = Title;
            if (wasTitle && !title) Sfx.Flat("ui.begin");
            wasTitle = title;

            bool stained = loop.Ledger.HasStain;
            int now = player.Wallet.Current;
            if (dead && !wasDead) Sfx.Flat("death.sting");
            else if (wasStained && !stained && !dead) Sfx.Flat("souls.recover");
            else if (now > souls && !dead) Sfx.Flat("souls.gain", Mathf.Lerp(0.6f, 1f, (now - souls) / 800f));
            wasDead = dead; wasStained = stained; souls = now;

            if (player.Progression.Level > level) Sfx.Flat("level.up");
            level = player.Progression.Level;

            bool resting = loop.levelUpMenu != null && loop.levelUpMenu.IsOpen;
            if (resting && !wasResting) Sfx.Flat("grace.rest");
            else if (!resting && wasResting) Sfx.Flat("ui.close");
            wasResting = resting;

            bool dawn = Dawn;
            if (dawn && !wasDawn) { Sfx.Flat("altar"); quiet = 5f; exploring = 0f; }
            wasDawn = dawn;

            if (loop.graceMarkers != null)
                foreach (var m in loop.graceMarkers)
                    if (m != null && m.IsLit && lit.Add(m)) Sfx.At("grace.light", m.transform.position);

            float health = player.Damageable.Health.Current / Mathf.Max(1f, player.Damageable.Health.Max);
            if (!dead && !title && health < 0.28f && Time.time > nextBeat)
            {
                nextBeat = Time.time + Mathf.Lerp(0.75f, 1.25f, health / 0.28f);
                Sfx.Flat("heartbeat");
            }
            if (title || dead) return;
            if (heardRegion == 6 && Time.time > nextCreak)
            {
                if (nextCreak > 0f) Sfx.At("creak", Ear + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * 11f + Vector3.up * 5f);
                nextCreak = Time.time + Random.Range(14f, 34f);
            }
            if (Time.time > nextMurmur) Murmur();
        }

        // وحش قريب لم يرك بعد يهمهم: تسمعه قبل أن تراه
        private void Murmur()
        {
            nextMurmur = Time.time + Random.Range(3.5f, 8f);
            EnemyAvatar pick = null; int seen = 0;
            foreach (var e in game.AllEnemies)
            {
                if (e == null || e.Brain.CurrentState != EnemyStateId.Patrol) continue;
                if ((e.transform.position - Ear).sqrMagnitude > 26f * 26f) continue;
                if (Random.Range(0, ++seen) == 0) pick = e;
            }
            if (pick != null && pick.TryGetComponent(out EnemyDriver d)) d.Cry("alert", 0.4f, 0.88f);
        }

        private void Update()
        {
            if (game == null || game.Player == null || loop == null) return;
            bool paused = loop.Paused;
            if (paused != wasPaused)
            {
                AudioListener.pause = paused;
                Sfx.Flat(paused ? "ui.open" : "ui.close");
                wasPaused = paused;
            }
            bool dead = game.Player.Damageable.Health.IsDead;
            // لا قفزة في المزج بعد إطار طويل (تحميل المشهد)
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            Music(dt, dead);
            if (paused) return;
            Weather(dt);
            Notice(dead);
        }
    }
}
