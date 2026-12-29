using System.Collections.Generic;
using SoulsGame.Enemies;
using UnityEngine;

namespace SoulsGame.Visuals
{
    // وصف مظهر ممثل واحد: أي نموذج، بأي خامات وقطع وسلاح ولون.
    public class Look
    {
        public string character = "Knight";
        public float height = 1.9f;
        public string right, left;                       // أسلحة اليدين (أسماء نماذج)
        public string parts = "Cape EyeGlow";            // القطع الاختيارية الظاهرة
        public Dictionary<string, Color> tint = new Dictionary<string, Color>();
        public Dictionary<string, string> swap = new Dictionary<string, string>();
        public Color accent = Fx.Ember;                  // لون الأثر والعين والشرر
        public bool fleshy;                              // ينزف دماً أم شرراً
        public float aura;                               // جمر دائم (زعماء)
        public Style style = Style.Sword;
        public string voice;                             // عائلة الصوت — أو تُستنتج من النموذج

        public string Voice => voice ?? (character == "Goblin" ? "goblin" : character == "Ghoul" ? "ghoul" : character == "Skeleton" ? "skeleton" : "hollow");
        public string Material => fleshy ? "flesh" : character == "Skeleton" ? "bone" : style == Style.Golem ? "stone" : style == Style.Treant ? "wood" : "armor";
    }

    // عائلة الحركات: أسماء مقاطع في كتالوج الحركات أو في النموذج نفسه
    public enum Style { Sword, Zombie, Goblin, Golem, Treant }

    // جدول التوزيع: من يمثّل من. الأسماء تطابق ما يبنيه GameBootstrap.
    public static class Casting
    {
        private static Look L(string character, float height) => new Look { character = character, height = height };

        public static Look Hero() => new Look
        {
            height = 1.92f, left = "KiteShield", parts = "Cape",
            tint = { ["Cloth"] = new Color(0.75f, 0.08f, 0.06f) }, accent = Fx.Soul, fleshy = true
        };

        public static Look Steed(float height) => new Look
        {
            character = "Horse", height = height, parts = "",
            tint = { ["Cloth"] = new Color(0.45f, 0.05f, 0.05f), ["Leather"] = Grey(0.42f) }, accent = Fx.Soul, fleshy = true
        };

        public static Look Enemy(EnemyAvatar e, int index)
        {
            string n = e.name;
            if (n.StartsWith("ShadeWarden"))
                return new Look
                {
                    height = 2.5f, right = index % 2 == 0 ? "Cleaver" : "GreatAxe", parts = "Cape EyeGlow Horns",
                    tint = { ["Steel"] = Grey(0.3f), ["Trim"] = Grey(0.12f), ["Cloth"] = Grey(0.05f), ["Leather"] = Grey(0.12f), ["Chain"] = Grey(0.1f) },
                    accent = new Color(0.75f, 0.2f, 1f), aura = 0.25f, voice = "shade"
                };
            if (n.StartsWith("DrownedChanter"))
                return new Look
                {
                    height = 1.95f, right = "Partisan", parts = "Cape EyeGlow",
                    tint = { ["Steel"] = new Color(0.24f, 0.42f, 0.38f), ["Trim"] = new Color(0.3f, 0.5f, 0.42f), ["Cloth"] = new Color(0.08f, 0.17f, 0.16f) },
                    accent = new Color(0.25f, 1f, 0.75f), voice = "chanter"
                };
            if (e.tier == 1)
                return index % 2 == 0
                    ? new Look
                    {
                        right = "Longsword", swap = { ["Steel"] = "RustSteel" }, parts = "EyeGlow",
                        tint = { ["Trim"] = new Color(0.4f, 0.3f, 0.2f) }
                    }
                    : new Look { character = "Skeleton", height = 1.85f, right = "Saber", parts = "EyeGlow" };
            // المعسكرات عفاريت؛ والكهف غيلان
            bool cave = Vector3.Distance(Flat(e.transform.position), Flat(World.WorldBuilder.CaveRoomCenter)) < 20f;
            if (cave) return new Look { character = "Ghoul", height = 1.95f, parts = "", fleshy = true, style = Style.Zombie, accent = Fx.Rot };
            return e.tier == 3 && index % 2 == 1
                ? new Look { character = "Skeleton", height = 1.95f, right = "BattleAxe", parts = "EyeGlow Horns", accent = Fx.Moon }
                : new Look { character = "Goblin", height = e.tier == 3 ? 2.05f : 1.75f, parts = "", fleshy = true, style = Style.Goblin };
        }

        public static Look Boss(BossAvatar b)
        {
            float h = b.transform.localScale.y * 2f; // ارتفاع كبسولة المنطق
            switch (b.profile != null ? b.profile.Id : BossLibrary.Warden)
            {
                case BossLibrary.GoblinKing:
                    return new Look
                    {
                        character = "Goblin", height = h, parts = "", fleshy = true, style = Style.Goblin, aura = 0.4f,
                        tint = { ["Goblin"] = new Color(0.95f, 0.62f, 0.45f) }
                    };
                case BossLibrary.Eyeless:
                    return new Look
                    {
                        character = "Ghoul", height = h, parts = "Spikes_Left Spikes_Right", fleshy = true, style = Style.Zombie,
                        accent = Fx.Rot, aura = 0.4f, tint = { ["Flesh"] = new Color(0.8f, 0.72f, 0.7f) }
                    };
                case BossLibrary.Colossus:
                    return new Look { character = "Golem", height = h, parts = "", style = Style.Golem, aura = 1f };
                case BossLibrary.DrownedKnight:
                    return new Look
                    {
                        height = h, right = "Moonlight", parts = "Cape EyeGlow", accent = Fx.Moon, aura = 0.7f,
                        tint = { ["Steel"] = new Color(0.34f, 0.46f, 0.55f), ["Trim"] = new Color(0.45f, 0.6f, 0.7f), ["Cloth"] = new Color(0.06f, 0.12f, 0.24f) }
                    };
                case BossLibrary.BoneKing:
                    return new Look
                    {
                        character = "Skeleton", height = h, right = "GreatAxe", parts = "Cape EyeGlow Crown", accent = Fx.Soul, aura = 0.6f,
                        tint = { ["Cloth"] = new Color(0.2f, 0.03f, 0.2f) }
                    };
                case BossLibrary.Rotroot:
                    return new Look { character = "Treant", height = h * 1.15f, parts = "", style = Style.Treant, accent = Fx.Rot, aura = 0.8f };
                case BossLibrary.Sovereign:
                    return new Look
                    {
                        height = h, right = "DragonFang", parts = "Cape EyeGlow Horns Crown Spikes_Left Spikes_Right", aura = 1.4f,
                        tint = { ["Steel"] = Grey(0.3f), ["Trim"] = new Color(0.75f, 0.42f, 0.14f), ["Cloth"] = new Color(0.16f, 0.02f, 0.01f), ["Leather"] = Grey(0.12f), ["Chain"] = Grey(0.1f) }
                    };
                default: // حارس الساحة
                    return new Look
                    {
                        height = h, right = "TitanMaul", parts = "Cape EyeGlow Horns Spikes_Left Spikes_Right", aura = 0.7f,
                        tint = { ["Steel"] = Grey(0.42f), ["Cloth"] = new Color(0.12f, 0.04f, 0.14f) }, accent = new Color(1f, 0.25f, 0.2f)
                    };
            }
        }

        public static Look Npc(string npcName)
        {
            if (npcName.Contains("Valion"))
                return new Look
                {
                    height = 1.95f, right = "Greatsword", parts = "Cape", accent = Fx.Soul,
                    tint = { ["Cloth"] = new Color(0.08f, 0.12f, 0.28f), ["Steel"] = new Color(0.75f, 0.77f, 0.82f) }
                };
            return new Look
            {
                height = npcName.Contains("Sila") ? 1.75f : 1.8f, parts = "Cape", accent = Fx.Soul, swap = { ["Steel"] = "Leather" },
                tint = npcName.Contains("Sila")
                    ? new Dictionary<string, Color> { ["Cloth"] = new Color(0.55f, 0.52f, 0.45f), ["Steel"] = new Color(0.62f, 0.58f, 0.5f) }
                    : new Dictionary<string, Color> { ["Cloth"] = new Color(0.4f, 0.24f, 0.08f), ["Steel"] = new Color(0.5f, 0.36f, 0.24f) }
            };
        }

        // اسم السلاح في اللعبة ← نموذجه (اليسرى للأسلحة المزدوجة)
        public static (string right, string left) WeaponModel(string weaponName)
        {
            switch (weaponName)
            {
                case "Greatsword": return ("Greatsword", null);
                case "Twin Daggers": return ("TwinDagger", "TwinDagger");
                case "Spear": return ("Partisan", "KiteShield");
                case "Warhammer": return ("WarHammer", null);
                case "Nightfall Katana": return ("Katana", null);
                case "Mourner's Estoc": return ("Estoc", "KiteShield");
                case "Raider Saber": return ("Saber", "KiteShield");
                case "Penitent Mace": return ("Mace", "KiteShield");
                case "Woodcutter's Axe": return ("BattleAxe", "KiteShield");
                case "Warden's Titan Maul": return ("TitanMaul", null);
                case "Grakh's Cleaver": return ("Cleaver", null);
                case "Grave Twins": return ("TwinGrave", "TwinGrave");
                case "Infernal Blade": return ("Infernal", null);
                case "Moonlight Elegy": return ("Moonlight", null);
                case "Ossuary Greataxe": return ("GreatAxe", null);
                case "Rotroot Thornmaul": return ("SpikeHammer", null);
                case "Sovereign's Dragonfang": return ("DragonFang", null);
                default: return ("Longsword", "KiteShield");
            }
        }

        public static Color? BladeGlow(string model)
        {
            switch (model)
            {
                case "Moonlight": return Fx.Moon * 0.45f;
                case "DragonFang": return Fx.Ember * 0.1f;
                case "Infernal": return Fx.Ember * 0.14f;
                default: return null;
            }
        }

        private static Color Grey(float v) => new Color(v, v, v * 1.08f);
        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
