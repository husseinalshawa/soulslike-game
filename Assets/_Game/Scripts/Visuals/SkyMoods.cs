using SoulsGame.Core;
using SoulsGame.World;
using UnityEngine;

namespace SoulsGame.Visuals
{
    // مزاج السماء لكل منطقة: قمرها وغيومها ونجومها ومطرها وضبابها وضوؤها
    public struct SkyMood
    {
        public string name;
        public Color horizon, zenith, moon, cloud, light, ash;
        public float lightPower, fog, moonSize, clouds, stars, eclipse, rain, thunder, ashRate, wind;
        public float azimuth, elevation; // موضع القمر بالدرجات
        public Color ambientSky, ambientSide, ambientGround;

        public static SkyMood Lerp(SkyMood a, SkyMood b, float t)
        {
            float F(float x, float y) => Mathf.Lerp(x, y, t);
            Color C(Color x, Color y) => Color.Lerp(x, y, t);
            var m = t < 0.5f ? a : b; // الاسم وموضع القمر ينتقلان دفعة واحدة وهو محجوب
            m.horizon = C(a.horizon, b.horizon); m.zenith = C(a.zenith, b.zenith); m.moon = C(a.moon, b.moon);
            m.cloud = C(a.cloud, b.cloud); m.light = C(a.light, b.light); m.ash = C(a.ash, b.ash);
            m.lightPower = F(a.lightPower, b.lightPower); m.fog = F(a.fog, b.fog);
            m.clouds = F(a.clouds, b.clouds); m.stars = F(a.stars, b.stars);
            m.rain = F(a.rain, b.rain); m.thunder = F(a.thunder, b.thunder); m.ashRate = F(a.ashRate, b.ashRate); m.wind = F(a.wind, b.wind);
            m.ambientSky = C(a.ambientSky, b.ambientSky); m.ambientSide = C(a.ambientSide, b.ambientSide); m.ambientGround = C(a.ambientGround, b.ambientGround);
            return m;
        }
    }

    public static class SkyMoods
    {
        public struct Region { public string name; public Vector3 center; public float radius; public SkyMood mood; }

        public static readonly SkyMood Plain = Make("BloodMoon", 0x4C1A1E, 0x0E0812, 0xFF3A22, 0x2C0C10, 0xFF7E66, 1.15f, 0.0105f, 6.5f, 0.45f, 0.9f, 16f, 20f);
        public static readonly SkyMood Dawn = With(Make("Dawn", 0xC9A274, 0x5E7FA8, 0xFFE9BE, 0xD8B48C, 0xFFE2B0, 2.2f, 0.0055f, 5f, 0.45f, 0f, 140f, 24f), rain: 0f);

        // الترتيب أولوية: الأصغر والأخص أولاً
        public static readonly Region[] Regions =
        {
            At("Cave", new Vector3(-150f, 0f, 20f), 34f, Make("PaleBlue", 0x16242F, 0x050A14, 0xBFE4FF, 0x0E1720, 0xA9D0FF, 1.0f, 0.014f, 4.5f, 0.35f, 1.2f, 262f, 24f)),
            At("Eyeless", GameBootstrap.BossGrounds[1], 34f, Make("PaleBlue", 0x16242F, 0x050A14, 0xBFE4FF, 0x0E1720, 0xA9D0FF, 1.0f, 0.012f, 5.5f, 0.35f, 1.3f, 262f, 22f)),
            At("Marsh", new Vector3(112f, 0f, 72f), 52f, With(Make("DrownedTeal", 0x12302F, 0x040E12, 0x8CFFE6, 0x0B1D1F, 0x8FE8DC, 0.95f, 0.0165f, 5f, 0.8f, 0.25f, 58f, 25f), rain: 1f, thunder: 1f, wind: 1.5f)),
            At("GoblinCamp", GameBootstrap.BossGrounds[0], 38f, Make("AmberMoon", 0x3A2410, 0x0C0A10, 0xFFB348, 0x21150C, 0xFFC27A, 1.15f, 0.0115f, 6f, 0.4f, 0.8f, 104f, 20f)),
            At("Ember", GameBootstrap.BossGrounds[2], 58f, With(Make("EmberMoon", 0x5A2208, 0x120605, 0xFF7A1E, 0x2B0F06, 0xFF9A55, 1.25f, 0.0135f, 7.5f, 0.6f, 0.35f, 134f, 19f), ash: 1f, wind: 1.3f)),
            At("Graveyard", GameBootstrap.BossGrounds[4], 58f, With(Make("BoneMoon", 0x2A2140, 0x0A0714, 0xE9DBFF, 0x191327, 0xC9B4FF, 1.05f, 0.0145f, 6f, 0.62f, 0.5f, 226f, 21f), rain: 0.35f)),
            At("Forest", GameBootstrap.DarkForestCenter, 66f, With(Make("WitchMoon", 0x15291A, 0x050B08, 0x9CFF86, 0x0D190F, 0xA8E8A0, 1.0f, 0.0185f, 5.5f, 0.55f, 0.6f, 322f, 26f), rain: 0.2f)),
            At("North", GameBootstrap.BossGrounds[6], 62f, With(Make("Eclipse", 0x4A0C10, 0x070308, 0xFF2A18, 0x1C0508, 0xFF6A50, 1.05f, 0.0110f, 11f, 0.35f, 1.1f, 6f, 23f), eclipse: 1f, ash: 0.6f)),
            At("SouthGrace", WorldHeightmap.MidGraceCenter, 34f, Make("SilverMoon", 0x222A3A, 0x080B16, 0xF1F4FF, 0x151A26, 0xC6D4FF, 1.15f, 0.0105f, 5f, 0.35f, 1.2f, 176f, 22f)),
        };

        // رقم المنطقة عند الموضع أو -1 للسهل الأوسط. المنطقة الحالية تتمسك بهامش
        // كي لا يرتجف القمر لمن يمشي على الحد.
        public static int IndexAt(Vector3 p, int current)
        {
            for (int i = 0; i < Regions.Length; i++)
            {
                float r = Regions[i].radius + (i == current ? 7f : 0f);
                float dx = p.x - Regions[i].center.x, dz = p.z - Regions[i].center.z;
                if (dx * dx + dz * dz < r * r) return i;
            }
            return -1;
        }

        public static SkyMood Mood(int index) => index < 0 ? Plain : Regions[index].mood;

        private static Region At(string name, Vector3 c, float r, SkyMood m) => new Region { name = name, center = c, radius = r, mood = m };

        private static Color Hex(int rgb) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);

        private static SkyMood Make(string name, int horizon, int zenith, int moon, int cloud, int light, float power,
            float fog, float size, float clouds, float stars, float azimuth, float elevation)
        {
            Color h = Hex(horizon), l = Color.Lerp(Hex(light), Color.white, 0.22f); power *= 1.75f;
            return new SkyMood
            {
                name = name, horizon = h, zenith = Hex(zenith), moon = Hex(moon), cloud = Hex(cloud), light = l, lightPower = power,
                fog = fog, moonSize = size, clouds = clouds, stars = stars, azimuth = azimuth, elevation = elevation, wind = 1f,
                ash = new Color(1f, 0.5f, 0.22f),
                ambientSky = Color.Lerp(h, l, 0.35f) * 1.5f, ambientSide = Color.Lerp(h, l, 0.18f) * 1.45f, ambientGround = h * 0.7f
            };
        }

        private static SkyMood With(SkyMood m, float rain = 0f, float thunder = 0f, float eclipse = 0f, float ash = 0f, float wind = 1f)
        {
            m.rain = rain; m.thunder = thunder; m.eclipse = eclipse; m.ashRate = ash; m.wind = wind;
            return m;
        }
    }
}
