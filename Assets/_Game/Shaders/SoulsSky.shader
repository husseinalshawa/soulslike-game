Shader "SoulsGame/NightSky"
{
    // سماء كاملة: نجوم تتلألأ، مجرة، غيوم متحركة، قمر بفوهات (وخسوف)، جبال بعيدة وبرق.
    // كل القيم يكتبها SkyDirector حسب المنطقة.
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex V
            #pragma fragment P
            #include "SoulsLighting.hlsl"
            half4 _SoulsHorizon, _SoulsZenith, _SoulsMoonColor, _SoulsCloudColor; float4 _SoulsMoonDir;
            float4 _SoulsSky;   // x حجم القمر، y الغيوم، z النجوم، w الخسوف
            float4 _SoulsFlash; // xyz اتجاه البرق، w شدته
            struct F { float4 cs : SV_POSITION; float3 d : TEXCOORD0; };
            F V(float4 p : POSITION) { F o; o.cs = TransformObjectToHClip(p.xyz); o.d = p.xyz; return o; }
            float3 H33(float3 p) { p = frac(p * float3(0.1031, 0.1030, 0.0973)); p += dot(p, p.yxz + 33.33); return frac((p.xxy + p.yxx) * p.zyx); }
            float Stars(float3 d, float scale, float cut)
            {
                float3 q = d * scale, c = floor(q); float s = 0;
                float3 h = H33(c); float3 o = frac(q) - 0.5 - (h - 0.5) * 0.6;
                float on = step(cut, h.x); float r = length(o);
                float tw = 0.65 + 0.35 * sin(_Time.y * (1.5 + h.y * 4) + h.z * 40);
                s = on * smoothstep(0.16, 0.0, r) * (0.3 + h.z * h.z * 1.7) * tw; return s;
            }
            float Fbm5(float2 p) { float a = 0.5, s = 0; for (int i = 0; i < 5; i++) { s += Noise2(p) * a; p = mul(float2x2(1.6, 1.2, -1.2, 1.6), p) + 3.1; a *= 0.5; } return s; }
            float Craters(float2 p)
            {
                float2 c = floor(p); float v = 0;
                for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
                { float2 g = c + float2(x, y); float2 o = g + 0.5 + (float2(Hash21(g), Hash21(g + 9.7)) - 0.5) * 0.8; float r = 0.14 + 0.3 * Hash21(g + 4.1); float d = length(p - o) / r; v += (smoothstep(1.15, 0.95, d) * smoothstep(0.7, 1.0, d)) * 0.8 - smoothstep(0.9, 0.3, d) * 0.45; }
                return v;
            }
            float Ridge(float az, float s, float f) { return (Noise2(float2(az * f, s)) * 0.6 + Noise2(float2(az * f * 2.7, s + 5)) * 0.28 + Noise2(float2(az * f * 7, s + 9)) * 0.12); }
            half4 P(F i) : SV_Target
            {
                float3 d = normalize(i.d); float up = saturate(d.y);
                float3 M = normalize(_SoulsMoonDir.xyz); float md = dot(d, M);
                half3 col = lerp(_SoulsHorizon.rgb, _SoulsZenith.rgb, pow(up, 0.55));
                // هالة القمر تلوّن السماء حوله
                float ang = acos(clamp(md, -1, 1)); float size = _SoulsSky.x;
                col += _SoulsMoonColor.rgb * (0.16 * exp(-ang * 3.2) + 0.30 * exp(-ang / max(size, 0.01) * 0.9)) * (1 - 0.35 * _SoulsSky.w);
                // نجوم ومجرة
                float band = exp(-pow(dot(d, normalize(float3(0.6, 0.35, -0.5))) * 3.4, 2));
                float neb = Fbm(d.xz * 5 + d.y * 3) * band;
                half3 st = Stars(d, 90, 0.90) * half3(0.85, 0.92, 1.1) + Stars(d, 170, 0.86 - band * 0.12) * half3(1, 0.9, 0.8) * 0.6 + neb * half3(0.05, 0.05, 0.085);
                col += st * _SoulsSky.z * smoothstep(0.02, 0.25, d.y) * smoothstep(size, size * 1.25, ang);
                // قرص القمر
                float3 rt = normalize(cross(float3(0, 1, 0), M)); float3 ut = cross(M, rt);
                float2 q = float2(dot(d, rt), dot(d, ut)) / sin(size); float r2 = dot(q, q);
                if (r2 < 1.12 && md > 0)
                {
                    float r = sqrt(r2); float disk = smoothstep(1.0, 0.985, r); float z = sqrt(saturate(1 - r2));
                    float2 sp = q / (0.55 + 0.45 * z);
                    float maria = smoothstep(0.38, 0.66, Fbm5(sp * 1.5 + 4.3)); float cr = Craters(sp * 3.1) * 0.5 + Craters(sp * 7.3 + 5) * 0.28;
                    float lum = (0.62 + 0.4 * Fbm5(sp * 6)) * lerp(1.0, 0.42, maria) + cr * 0.32; lum *= 0.42 + 0.58 * z;
                    half3 moon = _SoulsMoonColor.rgb * lum * 1.7;
                    // خسوف: قرص أسود وإكليل
                    float ec = _SoulsSky.w; moon = lerp(moon, _SoulsMoonColor.rgb * 0.05 * (1 + 3 * pow(r, 12)), ec);
                    col = lerp(col, moon, disk);
                    col += _SoulsMoonColor.rgb * 3.5 * ec * smoothstep(0.05, 0.0, abs(r - 1.0));
                }
                if (_SoulsSky.w > 0.01 && md > 0) { float r = sqrt(r2); float2 ray = q / max(r, 0.001); col += _SoulsMoonColor.rgb * _SoulsSky.w * step(1, r) * exp(-(r - 1) * 2.2) * (0.5 + 0.8 * Noise2(ray * 2.6 + float2(9, 9 + _Time.y * 0.12))); }
                // غيوم بطبقتين، حافتها مضاءة بالقمر
                if (d.y > 0.01)
                {
                    float2 uv = d.xz / (d.y + 0.16); float2 dr = _SoulsWind.xz * _Time.y * 0.018;
                    float warp = Fbm(uv * 0.8 + dr); float n = Fbm5(uv * 1.15 + dr + warp * 0.9); float n2 = Fbm5(uv * 2.4 + dr * 2.1 + 8 - warp * 0.5);
                    float cover = _SoulsSky.y; float dens = smoothstep(1 - cover * 0.95, 1.12 - cover * 0.55, n * 0.78 + n2 * 0.34 + 0.12);
                    dens *= smoothstep(0.01, 0.14, d.y);
                    float edge = dens * (1 - dens) * 4; float lit = exp(-ang * 2.4);
                    half3 cl = _SoulsCloudColor.rgb * (0.55 + 0.7 * n2) + _SoulsMoonColor.rgb * (lit * (0.25 + 1.1 * edge) * (1 - 0.6 * dens));
                    float fl = _SoulsFlash.w * exp(-acos(clamp(dot(d, normalize(_SoulsFlash.xyz)), -1, 1)) * 2.2); cl += half3(0.7, 0.8, 1.1) * fl * (0.4 + n2);
                    col = lerp(col, cl, dens * 0.93);
                }
                // سلاسل جبال بعيدة
                float az = atan2(d.x, d.z);
                float2 cyc = float2(cos(az), sin(az)) * 1.0;
                float m1 = 0.03 + 0.17 * pow(0.0001 + Noise2(cyc * 2.6 + 4) * 0.62 + Noise2(cyc * 7 + 1) * 0.26 + Noise2(cyc * 19) * 0.12, 1.7);
                float m2 = 0.0 + 0.12 * pow(0.0001 + Noise2(cyc * 3.7 + 21) * 0.6 + Noise2(cyc * 11 + 3) * 0.28 + Noise2(cyc * 31) * 0.12, 1.4);
                col = lerp(col, lerp(_SoulsHorizon.rgb, _SoulsZenith.rgb * 0.5, 0.42), smoothstep(m1 + 0.002, m1 - 0.002, d.y));
                col = lerp(col, lerp(_SoulsHorizon.rgb, _SoulsZenith.rgb * 0.35, 0.22), smoothstep(m2 + 0.002, m2 - 0.002, d.y));
                col = lerp(col, _SoulsHorizon.rgb, smoothstep(0.05, -0.02, d.y));
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
