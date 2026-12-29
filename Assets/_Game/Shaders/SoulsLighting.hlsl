#ifndef SOULS_LIGHTING_INCLUDED
#define SOULS_LIGHTING_INCLUDED
// إضاءة مشتركة لشيدرات العالم: PBR من URP + بلل المطر + ريح. القيم العامة يكتبها SkyDirector.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float _SoulsWet;        // 0 جاف .. 1 مطر غزير
float4 _SoulsWind;      // xz اتجاه، w شدة
half4 _SoulsAmbSky, _SoulsAmbSide, _SoulsAmbGround;
half3 SoulsAmbient(float3 n) { half3 side = _SoulsAmbSide.rgb; return n.y > 0 ? lerp(side, _SoulsAmbSky.rgb, n.y) : lerp(side, _SoulsAmbGround.rgb, -n.y); }

float Hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float Noise2(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + 1), f.x), f.y);
}
float Fbm(float2 p) { return Noise2(p) * 0.5 + Noise2(p * 2.03 + 7.1) * 0.3 + Noise2(p * 4.1 + 3.7) * 0.2; }

float3 WindOffset(float3 posWS, float bend)
{
    float t = _Time.y;
    float gust = Noise2(posWS.xz * 0.06 - _SoulsWind.xz * t * 0.35);
    float sway = sin(t * 1.7 + dot(posWS.xz, float2(0.7, 0.9))) * 0.5 + sin(t * 3.9 + posWS.x * 2.1) * 0.18;
    return float3(_SoulsWind.x, -0.15, _SoulsWind.z) * ((gust * 1.4 + sway * 0.45) * bend * _SoulsWind.w);
}

half4 SoulsShade(float3 posWS, float4 posCS, float3 N, half3 albedo, half smoothness, half occlusion, half3 emission, float fogFactor)
{
    InputData d = (InputData)0;
    d.positionWS = posWS; d.positionCS = posCS;
    d.normalWS = normalize(N);
    d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(posWS);
    d.shadowCoord = TransformWorldToShadowCoord(posWS);
    d.fogCoord = fogFactor;
    d.bakedGI = SoulsAmbient(d.normalWS);
    d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(posCS);
    d.shadowMask = half4(1, 1, 1, 1);
    SurfaceData s = (SurfaceData)0;
    s.albedo = albedo; s.smoothness = smoothness; s.occlusion = occlusion; s.emission = emission; s.alpha = 1;
    s.normalTS = half3(0, 0, 1);
    // أضواء الكاميرا الاتجاهية (CameraLights) للأجساد فقط: العالم يضيئه القمر والنار وحدهما،
    // لذلك نجمع الإضاءة يدوياً بدل UniversalFragmentPBR.
    BRDFData brdf; half alpha = 1; InitializeBRDFData(albedo, 0, 0, smoothness, alpha, brdf);
    AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(d, s);
    Light mainLight = GetMainLight(d, d.shadowMask, ao);
    BRDFData noCoat = (BRDFData)0;
    half3 c = GlobalIllumination(brdf, noCoat, 0, d.bakedGI, ao.indirectAmbientOcclusion, posWS, d.normalWS, d.viewDirectionWS, d.normalizedScreenSpaceUV);
    c += LightingPhysicallyBased(brdf, mainLight, d.normalWS, d.viewDirectionWS);
    #if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = d; uint count = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(count)
        Light l = GetAdditionalLight(lightIndex, d, d.shadowMask, ao);
        c += LightingPhysicallyBased(brdf, l, d.normalWS, d.viewDirectionWS);
    LIGHT_LOOP_END
    #endif
    c = MixFog(c + emission, fogFactor);
    return half4(c, 1);
}
#endif
