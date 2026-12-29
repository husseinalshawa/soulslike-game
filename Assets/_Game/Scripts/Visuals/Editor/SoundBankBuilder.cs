using System.Collections.Generic;
using System.IO;
using System.Linq;
using SoulsGame.Audio;
using UnityEditor;
using UnityEngine;

namespace SoulsGame.Visuals.EditorTools
{
    // يجمع مقاطع Art/Audio في كتالوج واحد: اسم الملف «hit.flesh_3» مقطع بديل للحدث
    // «hit.flesh»، والمزج من الجدول أدناه (أطول بادئة مطابقة تفوز).
    public static class SoundBankBuilder
    {
        private const string Root = "Assets/_Game/Art/Audio";
        private const string BankPath = "Assets/_Game/Art/Resources/SoundBank.asset";

        // بادئة، حجم، تذبذب الطبقة، المدى، أقصر فاصل، الأولوية
        private static readonly (string id, float volume, float jitter, float reach, float gap, int priority)[] Mix =
        {
            ("", 0.7f, 0.05f, 40f, 0.04f, 128),
            ("music.", 0.62f, 0f, 1f, 0f, 0), ("music.boss.", 0.72f, 0f, 1f, 0f, 0), ("music.title", 1f, 0f, 1f, 0f, 0), ("music.battle", 0.55f, 0f, 1f, 0f, 0),
            ("amb.rain", 0.5f, 0f, 1f, 0f, 60), ("amb.wind", 0.26f, 0f, 1f, 0f, 60), ("amb.storm", 0.4f, 0f, 1f, 0f, 60), ("amb.water", 0.22f, 0f, 1f, 0f, 60),
            ("amb.ghost", 0.35f, 0f, 1f, 0f, 60), ("amb.cave", 0.42f, 0f, 1f, 0f, 60), ("amb.drips", 0.5f, 0f, 1f, 0f, 60), ("amb.dawn", 0.6f, 0f, 1f, 0f, 60),
            ("amb.fire", 0.55f, 0f, 18f, 0f, 140),
            ("swing.", 0.5f, 0.08f, 30f, 0.05f, 110), ("swing.heavy", 0.62f, 0.07f, 34f, 0.05f, 100), ("swing.beast", 0.5f, 0.1f, 32f, 0.05f, 115),
            ("hit.", 0.85f, 0.07f, 40f, 0.04f, 60), ("hit.heavy", 0.75f, 0.05f, 45f, 0.05f, 55),
            ("block", 0.85f, 0.05f, 40f, 0.05f, 50), ("guard.break", 1f, 0.03f, 50f, 0.2f, 40),
            ("equip", 0.55f, 0.04f, 25f, 0.15f, 120), ("ground.slam", 1f, 0.06f, 80f, 0.1f, 40),
            ("player.", 0.7f, 0.04f, 40f, 0.25f, 45), ("dodge", 0.5f, 0.07f, 25f, 0.1f, 100), ("heartbeat", 0.75f, 0f, 1f, 0.4f, 70),
            ("step.", 0.3f, 0.09f, 20f, 0.06f, 190), ("step.armor", 0.12f, 0.1f, 14f, 0.06f, 210), ("step.water", 0.4f, 0.09f, 22f, 0.06f, 185), ("step.giant", 0.7f, 0.07f, 45f, 0.1f, 120),
            ("body.fall", 0.6f, 0.08f, 28f, 0.1f, 130),
            ("horse.hoof", 0.5f, 0.08f, 30f, 0.035f, 150), ("horse.summon", 0.7f, 0f, 40f, 0.3f, 80), ("horse.jump", 0.6f, 0.05f, 30f, 0.2f, 110),
            ("spell.", 0.75f, 0.04f, 45f, 0.06f, 70), ("effect.", 0.6f, 0.06f, 35f, 0.35f, 100), ("effect.Moon", 0.8f, 0.04f, 60f, 0.1f, 60),
            ("flame.death", 0.6f, 0.06f, 32f, 0.1f, 130), ("nova", 1f, 0.05f, 80f, 0.15f, 40), ("volley", 0.9f, 0.06f, 70f, 0.1f, 50),
            ("grace.", 0.8f, 0f, 60f, 0.5f, 40), ("souls.gain", 0.4f, 0.05f, 1f, 0.2f, 90), ("souls.recover", 0.75f, 0f, 1f, 0.5f, 40),
            ("item.pickup", 0.7f, 0f, 30f, 0.2f, 60), ("weapon.found", 0.8f, 0f, 40f, 0.3f, 50), ("altar", 0.9f, 0f, 1f, 1f, 20),
            ("level.up", 0.7f, 0f, 1f, 0.1f, 40), ("death.sting", 1f, 0f, 1f, 2f, 10), ("boss.felled", 1f, 0f, 1f, 2f, 10), ("region.enter", 0.55f, 0f, 1f, 2f, 60),
            ("thunder.", 1f, 0.06f, 60f, 1.2f, 30), ("thunder.far", 1f, 0.08f, 60f, 1.2f, 35), ("creak", 0.4f, 0.12f, 30f, 5f, 180), ("gate", 0.9f, 0.03f, 50f, 0.5f, 60),
            ("ui.", 0.4f, 0f, 1f, 0.05f, 30), ("ui.move", 0.16f, 0.03f, 1f, 0.06f, 80), ("ui.begin", 0.9f, 0f, 1f, 1f, 20),
            ("goblin.", 0.7f, 0.09f, 42f, 0.12f, 95), ("ghoul.", 0.7f, 0.09f, 42f, 0.12f, 95), ("skeleton.", 0.65f, 0.09f, 42f, 0.12f, 95),
            ("hollow.", 0.65f, 0.08f, 42f, 0.12f, 95), ("shade.", 0.85f, 0.06f, 50f, 0.2f, 80), ("chanter.", 0.75f, 0.07f, 45f, 0.2f, 90),
            ("roar.", 1f, 0.02f, 120f, 1f, 20), ("voice.", 0.9f, 0.06f, 80f, 0.4f, 45), ("fall.", 1f, 0.02f, 120f, 1f, 20),
        };

        [MenuItem("Tools/SoulsGame/7 - Build Sound Bank")]
        public static void Build()
        {
            var groups = new SortedDictionary<string, List<AudioClip>>(System.StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Root }).Distinct())
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Tune(path);
                string name = Path.GetFileNameWithoutExtension(path);
                string id = name.Substring(0, name.LastIndexOf('_'));
                if (!groups.TryGetValue(id, out var list)) groups[id] = list = new List<AudioClip>();
                list.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(path));
            }

            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
            if (bank == null)
            {
                bank = ScriptableObject.CreateInstance<SoundBank>();
                AssetDatabase.CreateAsset(bank, BankPath);
            }
            bank.cues = groups.Select(g =>
            {
                var m = Mix.Where(x => g.Key.StartsWith(x.id, System.StringComparison.Ordinal)).OrderByDescending(x => x.id.Length).First();
                return new SoundBank.Cue
                {
                    id = g.Key, clips = g.Value.OrderBy(c => c.name, System.StringComparer.Ordinal).ToArray(),
                    volume = m.volume, pitchJitter = m.jitter, reach = m.reach, cooldown = m.gap, priority = m.priority
                };
            }).ToArray();
            EditorUtility.SetDirty(bank);
            AssetDatabase.SaveAssets();
            Debug.Log($"[SoundBank] {bank.cues.Length} cues, {bank.cues.Sum(c => c.clips.Length)} clips");
        }

        // الطويل يُبث من القرص، والأجواء تبقى مضغوطة، والقصير جاهز فوراً
        private static void Tune(string path)
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            bool music = path.Contains("/Music/");
            bool ambience = path.Contains("/Ambience/");
            var want = importer.defaultSampleSettings;
            want.compressionFormat = AudioCompressionFormat.Vorbis;
            want.quality = music ? 0.55f : 0.6f;
            want.loadType = music ? AudioClipLoadType.Streaming
                : ambience || clip.length > 2.2f ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            want.preloadAudioData = !music;
            bool background = music || ambience;
            if (importer.defaultSampleSettings.Equals(want) && importer.loadInBackground == background) return;
            importer.defaultSampleSettings = want;
            importer.loadInBackground = background;
            importer.SaveAndReimport();
        }
    }
}
