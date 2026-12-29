Shader "SoulsGame/Prop"
{
    // حجر وخشب ونبات العالم: طحلب على الأسطح العلوية، بلل بالمطر، وريح للأوراق.
    Properties
    {
        _BaseMap("Albedo", 2D) = "white" {}
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _ArmMap("AO Rough Metal", 2D) = "white" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        _Saturation("Saturation", Range(0,1.5)) = 1
        _Smoothness("Smoothness", Range(0,1)) = 0.35
        _Moss("Moss", Range(0,1)) = 0
        _MossColor("Moss Color", Color) = (0.09,0.13,0.05,1)
        [HDR] _Emission("Emission", Color) = (0,0,0,0)
        _Sway("Wind Sway", Range(0,1)) = 0
        _Cutoff("Cutoff", Range(0,1)) = 0.4
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha Clip", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "SoulsLighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap); TEXTURE2D(_ArmMap); SAMPLER(sampler_ArmMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST; half4 _BaseColor, _MossColor, _Emission; half _Saturation, _Smoothness, _Moss, _Sway, _Cutoff, _AlphaClip, _Cull;
        CBUFFER_END
        struct A { float4 p : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct F { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; float3 n : TEXCOORD2; float4 t : TEXCOORD3; float fog : TEXCOORD4; };
        float3 World(A i)
        {
            float3 ws = TransformObjectToWorld(i.p.xyz);
            if (_Sway > 0)
            {
                float h = max(0, ws.y - TransformObjectToWorld(float3(0,0,0)).y);
                ws += WindOffset(ws, _Sway * min(h * 0.05, 0.9));
            }
            return ws;
        }
        F Vert(A i)
        {
            UNITY_SETUP_INSTANCE_ID(i);
            F o; o.ws = World(i); o.cs = TransformWorldToHClip(o.ws); o.uv = i.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
            o.n = TransformObjectToWorldNormal(i.n); o.t = float4(TransformObjectToWorldDir(i.t.xyz), i.t.w * GetOddNegativeScale());
            o.fog = ComputeFogFactor(o.cs.z); return o;
        }
        void Clip(float2 uv)
        {
            #ifdef _ALPHATEST_ON
            clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - _Cutoff);
            #endif
        }
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            half4 Frag(F i, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                #ifdef _ALPHATEST_ON
                clip(c.a - _Cutoff);
                #endif
                half3 arm = SAMPLE_TEXTURE2D(_ArmMap, sampler_ArmMap, i.uv).rgb;
                half3 nt = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv));
                float3 n = normalize(i.n);
                #ifndef _ALPHATEST_ON
                float3 b = cross(n, i.t.xyz) * i.t.w;
                float3 N = normalize(nt.x * i.t.xyz + nt.y * b + nt.z * n + n * 1e-4);
                #else
                float3 N = n;
                #endif
                half3 a = lerp(dot(c.rgb, half3(0.3,0.59,0.11)).xxx, c.rgb, _Saturation) * _BaseColor.rgb;
                float patchy = Fbm(i.ws.xz * 0.9 + i.ws.y * 0.7);
                float moss = saturate((N.y * 0.9 + patchy * 1.3 - 1.05) * 2.4) * _Moss;
                a = lerp(a, _MossColor.rgb * (0.55 + patchy), moss);
                a *= 0.82 + 0.36 * Noise2(i.ws.xz * 0.35 + i.ws.y * 0.2);
                half smooth = saturate((1 - arm.g) * 0.7 + 0.05) * _Smoothness * 2 * (1 - moss);
                float wet = _SoulsWet * saturate(0.45 + N.y * 0.7);
                a *= 1 - 0.38 * wet; smooth = lerp(smooth, 0.78, wet * (1 - moss * 0.6));
                return SoulsShade(i.ws, i.cs, N, a, smooth, arm.r, _Emission.rgb, i.fog);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } ColorMask 0
            HLSLPROGRAM
            #pragma vertex VS
            #pragma fragment FS
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            F VS(A i)
            {
                F o = Vert(i);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 L = normalize(_LightPosition - o.ws);
                #else
                float3 L = _LightDirection;
                #endif
                o.cs = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.ws, o.n, L))); return o;
            }
            half4 FS(F i) : SV_Target { Clip(i.uv); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FD
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            half FD(F i) : SV_Target { Clip(i.uv); return i.cs.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FN
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            half4 FN(F i) : SV_Target { Clip(i.uv); return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
