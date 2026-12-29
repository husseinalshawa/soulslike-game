Shader "SoulsGame/Water"
{
    Properties { _Deep("Deep", Color) = (0.02,0.06,0.065,0.9) _Shallow("Shallow", Color) = (0.11,0.22,0.2,0.5) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite Off
        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "SoulsLighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Deep, _Shallow;
            CBUFFER_END
            half4 _SoulsHorizon, _SoulsZenith;
            struct F { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float fog : TEXCOORD1; };
            F Vert(float4 p : POSITION) { F o; o.ws = TransformObjectToWorld(p.xyz); o.cs = TransformWorldToHClip(o.ws); o.fog = ComputeFogFactor(o.cs.z); return o; }
            float Wave(float2 p) { float t = _Time.y; return Noise2(p * 0.7 + t * 0.25) + Noise2(p * 1.9 - t * 0.4) * 0.5 + Noise2(p * 6 + t * 1.6) * (0.10 + 0.5 * _SoulsWet); }
            half4 Frag(F i) : SV_Target
            {
                float2 p = i.ws.xz; float e = 0.07; float h = Wave(p);
                float3 N = normalize(float3((h - Wave(p + float2(e, 0))) * 0.9, 1.0, (h - Wave(p + float2(0, e))) * 0.9));
                float3 V = GetWorldSpaceNormalizeViewDir(i.ws);
                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.cs)), _ZBufferParams);
                float depth = saturate((scene - i.cs.w) * 0.55);
                float fres = 0.04 + 0.96 * pow(1 - saturate(dot(N, V)), 5);
                float3 R = reflect(-V, N);
                half3 sky = lerp(_SoulsHorizon.rgb, _SoulsZenith.rgb, saturate(R.y * 1.6));
                Light m = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half4 c = lerp(_Shallow, _Deep, depth);
                c.rgb = c.rgb * (SoulsAmbient(N) * 2 + m.color * 0.25) + sky * fres * 1.5 + m.color * pow(saturate(dot(R, m.direction)), 160) * 3 * m.shadowAttenuation;
                c.rgb += smoothstep(0.12, 0.0, depth) * 0.05 * (0.5 + Noise2(p * 7 + _Time.y));
                c.a = saturate(c.a + fres); c.rgb = MixFog(c.rgb, i.fog); return c;
            }
            ENDHLSL
        }
    }
}
