using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulsGame.UI
{
    // هوية الواجهة في مكان واحد: الألوان والخطان والرسوم الصغيرة. الإطارات
    // والزخارف تُرسم بالحساب (لا ملفات صور)، وأيقونات الأسلحة صور مخبوزة من نماذجها.
    public static class UiArt
    {
        public static readonly Color Gold = new Color(0.82f, 0.69f, 0.42f);
        public static readonly Color Bone = new Color(0.92f, 0.88f, 0.78f);
        public static readonly Color Dim = new Color(0.8f, 0.76f, 0.67f);
        public static readonly Color Ink = new Color(0.025f, 0.022f, 0.028f);
        public static readonly Color Blood = new Color(0.66f, 0.07f, 0.06f);
        public static readonly Color Focus = new Color(0.2f, 0.38f, 0.78f);
        public static readonly Color Stamina = new Color(0.25f, 0.55f, 0.28f);

        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        private static Font title, body;

        public static Font Title => title != null ? title : title = LoadFont("Cinzel");
        public static Font Body => body != null ? body : body = LoadFont("EBGaramond");

        private static Font LoadFont(string name)
        {
            var f = Resources.Load<Font>("Ui/Fonts/" + name);
            return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        // اسم القطعة -> اسم ملف أيقونتها ("Grakh's Cleaver" -> "GrakhsCleaver")
        public static string IconKey(string itemName)
        {
            var b = new System.Text.StringBuilder();
            foreach (char c in itemName ?? "") if (char.IsLetterOrDigit(c)) b.Append(c);
            return b.ToString();
        }

        public static Sprite Icon(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return null;
            string key = "icon:" + itemName;
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            return cache[key] = Resources.Load<Sprite>("Ui/Icons/" + IconKey(itemName));
        }

        // ---- رسوم محسوبة ----

        // لمعة رأسية على شرائط الموارد: أعلى فاتح وأسفل داكن
        public static Sprite Bar => Get("bar", 4, 32, 0, (x, y) =>
        {
            float v = Mathf.Lerp(0.5f, 1f, Mathf.SmoothStep(0f, 1f, y));
            v += 0.28f * Mathf.Exp(-Mathf.Pow((y - 0.76f) / 0.09f, 2f));
            return Grey(Mathf.Clamp01(v), 1f);
        });

        // إطار رفيع: خط ذهبي بين ظلين — يتمدد بلا تشوه
        public static Sprite Frame => Get("frame", 32, 32, 8, (x, y) =>
        {
            float d = Mathf.Min(Mathf.Min(x, 1f - x), Mathf.Min(y, 1f - y)) * 32f;
            float line = Band(d, 2.6f, 0.95f), shade = Band(d, 2.6f, 2.6f) * 0.85f;
            return Over(Grey(1f, line), Grey(0f, shade));
        });

        public static Sprite Diamond => Get("diamond", 128, 128, 0, (x, y) =>
        {
            float d = (0.5f - (Mathf.Abs(x - 0.5f) + Mathf.Abs(y - 0.5f))) * 90f;
            return Grey(1f, Mathf.Clamp01(d));
        });

        public static Sprite DiamondFrame => Get("diamondFrame", 128, 128, 0, (x, y) =>
        {
            float d = (0.5f - (Mathf.Abs(x - 0.5f) + Mathf.Abs(y - 0.5f))) * 90f;
            float line = Mathf.Max(Band(d, 2.5f, 1.3f), Band(d, 6.5f, 0.55f) * 0.55f);
            return Over(Grey(1f, line), Grey(0f, Band(d, 3f, 4f) * 0.8f));
        });

        public static Sprite Glow => Get("glow", 64, 64, 0, (x, y) =>
        {
            float r = Mathf.Clamp01(1f - new Vector2(x - 0.5f, y - 0.5f).magnitude * 2f);
            return Grey(1f, r * r * (3f - 2f * r));
        });

        // شريط يذوب عند طرفيه: خلفية الإشعارات والعناوين
        public static Sprite Ribbon => Get("band", 128, 32, 0, (x, y) =>
        {
            float ends = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(x, 1f - x) / 0.34f));
            float edge = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(y, 1f - y) / 0.4f));
            return Grey(1f, ends * edge);
        });

        public static Sprite Line => Get("line", 128, 4, 0, (x, y) =>
            Grey(1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(x, 1f - x) / 0.42f)) * (y > 0.2f && y < 0.8f ? 1f : 0.25f)));

        // فاصل: خطان يلتقيان عند معيّن صغير
        public static Sprite Divider => Get("divider", 512, 24, 0, (x, y) =>
        {
            float px = Mathf.Abs(x - 0.5f) * 512f, py = Mathf.Abs(y - 0.5f) * 24f;
            float fade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((256f - px) / 190f));
            float line = px > 13f ? Mathf.Clamp01(1.3f - py) * fade : 0f;
            float gem = Mathf.Clamp01(1.2f - Mathf.Abs(px + py - 8f)) + Mathf.Clamp01(3.6f - px - py);
            return Grey(1f, Mathf.Clamp01(line + gem));
        });

        public static Sprite Vignette => Get("vignette", 128, 128, 0, (x, y) =>
        {
            float r = new Vector2((x - 0.5f) * 1.9f, (y - 0.5f) * 1.9f).magnitude;
            return Grey(1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.25f, r)));
        });

        // تعتيم من الأسفل إلى الأعلى: خلفية الحوار والعنوان
        public static Sprite Rise => Get("rise", 4, 128, 0, (x, y) => Grey(1f, Mathf.Pow(1f - y, 0.85f)));

        public static Sprite Key => Get("key", 48, 48, 14, (x, y) =>
        {
            Vector2 q = new Vector2(Mathf.Abs(x - 0.5f), Mathf.Abs(y - 0.5f)) * 48f - Vector2.one * 12f;
            float d = 10f - (Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f));
            return Over(Grey(1f, Band(d, 1.8f, 1.1f)), new Color(0.05f, 0.045f, 0.05f, Mathf.Clamp01(d) * 0.88f));
        });

        // قارورة: بطن مستدير وعنق وسدادة، ممتلئة إلى ثلثيها
        public static Sprite Flask => Get("flask", 96, 96, 0, (x, y) =>
        {
            float px = Mathf.Abs(x - 0.5f);
            float belly = 0.33f - new Vector2(px, y - 0.37f).magnitude;
            float neck = Mathf.Min(0.1f - px, Mathf.Min(y - 0.55f, 0.84f - y));
            float cork = Mathf.Min(0.15f - px, Mathf.Min(y - 0.82f, 0.94f - y));
            float d = Mathf.Max(belly, Mathf.Max(neck, cork)) * 96f;
            float fill = y < 0.46f ? Mathf.Clamp01(belly * 96f - 5f) : 0f;
            float shine = Mathf.Exp(-((x - 0.38f) * (x - 0.38f) * 260f + (y - 0.46f) * (y - 0.46f) * 90f)) * 0.5f;
            return Grey(1f, Mathf.Clamp01(Mathf.Max(Band(d, 2.5f, 1.8f), fill * 0.72f) + shine * Mathf.Clamp01(d)));
        });

        // شعلة روح: قطرة تعلوها ذؤابة
        public static Sprite Soul => Get("soul", 96, 96, 0, (x, y) =>
        {
            float px = x - 0.5f + 0.05f * Mathf.Sin(y * 7f) * y, w = 0.27f * Mathf.Sqrt(Mathf.Clamp01(y / 0.32f)) * Mathf.Pow(Mathf.Clamp01(1f - (y - 0.1f) / 0.86f), 1.15f);
            float body_ = Mathf.Clamp01((w - Mathf.Abs(px)) * 34f);
            float heart = Mathf.Exp(-(px * px * 90f + (y - 0.3f) * (y - 0.3f) * 34f));
            float halo = 0.35f * Mathf.Exp(-(px * px * 22f + (y - 0.38f) * (y - 0.38f) * 12f));
            return new Color(1f, 1f, 1f, Mathf.Clamp01(body_ * (0.45f + 0.7f * heart) + halo));
        });

        // سهم سحري بذيل
        public static Sprite Bolt => Get("bolt", 128, 128, 0, (x, y) =>
        {
            var p = new Vector2(x - 0.66f, y - 0.66f);
            float along = -(p.x + p.y) * 0.7071f, side = (p.x - p.y) * 0.7071f;
            float head = Mathf.Exp(-p.sqrMagnitude * 160f) * 1.4f;
            float star = Mathf.Exp(-Mathf.Abs(along) * 9f - side * side * 9000f) + Mathf.Exp(-Mathf.Abs(side) * 14f - along * along * 9000f);
            float tail = along > 0f ? Mathf.Exp(-Mathf.Pow(side / (0.05f * (1f - along / 0.78f) + 0.004f), 2f)) * Mathf.Clamp01(1f - along / 0.72f) : 0f;
            return Grey(1f, Mathf.Clamp01(head + star * 0.8f + tail * 0.75f));
        });

        // نصل متوهج
        public static Sprite Edge => Get("edge", 128, 128, 0, (x, y) =>
        {
            var p = new Vector2(x - 0.5f, y - 0.5f);
            float along = (p.x + p.y) * 0.7071f, side = Mathf.Abs(p.x - p.y) * 0.7071f;
            float w = along > 0.3f ? 0.045f * Mathf.Clamp01((0.5f - along) / 0.2f) : 0.045f;
            float blade = along > -0.2f && along < 0.5f ? Mathf.Clamp01((w - side) * 120f) * (side < 0.008f ? 0.55f : 0.95f) : 0f;
            float guard = Mathf.Abs(along + 0.215f) < 0.018f && side < 0.13f ? 1f : 0f;
            float grip = along < -0.23f && along > -0.42f && side < 0.018f ? 0.9f : 0f;
            float halo = along > -0.2f ? 0.4f * Mathf.Exp(-side * side * 160f) * Mathf.Clamp01((0.55f - along) * 6f) : 0f;
            return Grey(1f, Mathf.Clamp01(Mathf.Max(blade, Mathf.Max(guard, grip)) + halo));
        });

        // درع صدر
        public static Sprite Cuirass => Get("cuirass", 128, 128, 0, (x, y) =>
        {
            float px = Mathf.Abs(x - 0.5f);
            float w = y > 0.72f ? Mathf.Lerp(0.33f, 0.2f, (y - 0.72f) / 0.14f) : y > 0.4f ? Mathf.Lerp(0.23f, 0.33f, Mathf.SmoothStep(0f, 1f, (y - 0.4f) / 0.32f)) : Mathf.Lerp(0.29f, 0.23f, Mathf.Clamp01((y - 0.14f) / 0.26f));
            if (y < 0.14f || y > 0.86f) return Grey(1f, 0f);
            float neck = Mathf.Clamp01((new Vector2(px, (y - 0.9f) * 1.1f).magnitude - 0.13f) * 90f);
            float fill = Mathf.Clamp01((w - px) * 90f) * neck;
            float shade = 0.55f + 0.45f * Mathf.Exp(-Mathf.Pow((px - 0.11f) / 0.09f, 2f));
            if (px < 0.008f) shade *= 0.45f;
            foreach (float s in new[] { 0.4f, 0.31f, 0.22f }) if (Mathf.Abs(y - s - px * 0.12f) < 0.008f) shade *= 0.4f;
            return Grey(shade, fill);
        });

        private static Color Grey(float v, float a) => new Color(v, v, v, Mathf.Clamp01(a));
        private static float Band(float d, float center, float half) => Mathf.Clamp01(half + 0.5f - Mathf.Abs(d - center));

        private static Color Over(Color top, Color under)
        {
            float a = top.a + under.a * (1f - top.a);
            if (a < 0.0001f) return Color.clear;
            var c = (top * top.a + under * (under.a * (1f - top.a))) / a;
            c.a = a;
            return c;
        }

        private static Sprite Get(string key, int w, int h, int border, Func<float, float, Color> paint)
        {
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Ui_" + key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = paint((x + 0.5f) / w, (y + 0.5f) / h);
            t.SetPixels(px);
            t.Apply(false, true);
            s = Sprite.Create(t, new Rect(0, 0, w, h), Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect, Vector4.one * border);
            s.name = t.name;
            s.hideFlags = HideFlags.HideAndDontSave;
            return cache[key] = s;
        }
    }
}
