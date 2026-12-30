using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace SoulsGame.Core
{
    // حقائق الرحلة الدائمة ونصها: سطر «مفتاح=قيمة» لكل حقل. إصدار أحدث أو نص
    // مبتور (بلا سطر النهاية) لا يُقرأ — والمفاتيح المجهولة تُتجاهل.
    public class SaveData
    {
        public const int Version = 2; // 2: أحجار ودرجات الأسلحة — نسخة أقدم مفتوحة لا تقرؤه فلا تمحوها

        public string Run = "";    // هوية اللعبة: «لعبة جديدة» تعني هوية جديدة
        public int Seq;            // يزيد مع كل كتابة
        public long SavedAt;       // ثوانٍ منذ 1970

        public int LastRest;
        public List<int> Sites = new List<int>();
        public int Souls;
        public int Vigor, Endurance, Strength, Mind;
        public List<string> Flags = new List<string>();
        public List<string> KeyItems = new List<string>();
        public List<string> Weapons = new List<string>();
        public List<string> Armors = new List<string>();
        public string Weapon = "", Armor = "", Spell = "";
        public bool CacheTaken;
        public List<int> Shards = new List<int>();
        public int Stones;         // أحجار الترقية المحمولة
        public List<int> StoneIds = new List<int>(); // الملتقطة من العالم
        public Dictionary<string, int> Levels = new Dictionary<string, int>();
        public int StainSouls;     // صفر = لا بقعة دم
        public Vector3 Stain;

        // المحتوى بلا الختم: يُقارن لمعرفة إن تغيّر شيء.
        public string Body()
        {
            var text = new StringBuilder();
            void Line(string key, string value) => text.Append(key).Append('=').Append(value).Append('\n');
            Line("run", Run);
            Line("rest", Str(LastRest));
            Line("sites", Join(Sites));
            Line("souls", Str(Souls));
            Line("stats", Join(new[] { Vigor, Endurance, Strength, Mind }));
            Line("flags", string.Join("|", Flags));
            Line("items", string.Join("|", KeyItems));
            Line("weapons", string.Join("|", Weapons));
            Line("armors", string.Join("|", Armors));
            Line("weapon", Weapon);
            Line("armor", Armor);
            Line("spell", Spell);
            Line("cache", CacheTaken ? "1" : "0");
            Line("shards", Join(Shards));
            Line("stones", Str(Stones));
            Line("stoneids", Join(StoneIds));
            Line("levels", JoinLevels(Levels));
            if (StainSouls > 0)
                Line("stain", $"{Str(StainSouls)}|{Str(Stain.x)}|{Str(Stain.y)}|{Str(Stain.z)}");
            return text.ToString();
        }

        public string Write() =>
            $"v={Str(Version)}\nseq={Str(Seq)}\nat={SavedAt.ToString(CultureInfo.InvariantCulture)}\n{Body()}end=1\n";

        public static bool TryRead(string text, out SaveData data)
        {
            data = null;
            if (string.IsNullOrEmpty(text))
                return false;

            var fields = new Dictionary<string, string>();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                int cut = line.IndexOf('=');
                if (cut > 0)
                    fields[line.Substring(0, cut)] = line.Substring(cut + 1);
            }
            string Get(string key) => fields.TryGetValue(key, out string value) ? value : "";

            int version = Int(Get("v"));
            if (version < 1 || version > Version || Get("run") == "" || Get("end") != "1")
                return false;

            long.TryParse(Get("at"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long at);
            var stats = Ints(Get("stats"));
            data = new SaveData
            {
                Run = Get("run"), Seq = Int(Get("seq")),
                SavedAt = System.Math.Clamp(at, 0L, 253402300799L), // حتى سنة 9999
                LastRest = Int(Get("rest")), Sites = Ints(Get("sites")),
                Souls = System.Math.Max(0, Int(Get("souls"))),
                Vigor = At(stats, 0), Endurance = At(stats, 1), Strength = At(stats, 2), Mind = At(stats, 3),
                Flags = Words(Get("flags")), KeyItems = Words(Get("items")),
                Weapons = Words(Get("weapons")), Armors = Words(Get("armors")),
                Weapon = Get("weapon"), Armor = Get("armor"), Spell = Get("spell"),
                CacheTaken = Get("cache") == "1", Shards = Ints(Get("shards")),
                Stones = System.Math.Max(0, Int(Get("stones"))), StoneIds = Ints(Get("stoneids")),
                Levels = ReadLevels(Get("levels"))
            };
            string[] stain = Get("stain").Split('|');
            if (stain.Length == 4 && Float(stain[1], out float x) && Float(stain[2], out float y) && Float(stain[3], out float z))
            {
                data.StainSouls = System.Math.Max(0, Int(stain[0]));
                data.Stain = new Vector3(x, y, z);
            }
            return true;
        }

        private static string Str(int value) => value.ToString(CultureInfo.InvariantCulture);
        private static string Str(float value) => value.ToString("R", CultureInfo.InvariantCulture);
        private static int Int(string text) =>
            int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : 0;
        private static bool Float(string text, out float value) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
            !float.IsNaN(value) && !float.IsInfinity(value);
        private static int At(List<int> list, int index) => index < list.Count ? list[index] : 0;

        private static string Join(IEnumerable<int> values)
        {
            var parts = new List<string>();
            foreach (int value in values) parts.Add(Str(value));
            return string.Join("|", parts);
        }

        private static string JoinLevels(Dictionary<string, int> levels)
        {
            var names = new List<string>(levels.Keys);
            names.Sort(string.CompareOrdinal);
            return string.Join("|", names.ConvertAll(name => $"{name}:{Str(levels[name])}"));
        }

        private static Dictionary<string, int> ReadLevels(string text)
        {
            var levels = new Dictionary<string, int>();
            foreach (string word in Words(text))
            {
                int cut = word.LastIndexOf(':');
                if (cut > 0) levels[word.Substring(0, cut)] = Int(word.Substring(cut + 1));
            }
            return levels;
        }

        private static List<string> Words(string text) =>
            new List<string>(text.Split(new[] { '|' }, System.StringSplitOptions.RemoveEmptyEntries));

        private static List<int> Ints(string text)
        {
            var values = new List<int>();
            foreach (string part in Words(text))
                if (int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
                    values.Add(value);
            return values;
        }
    }
}
