Shader "SoulsGame/Grass"
{
    // نصال عشب حقيقية بالتكرار على المعالج الرسومي: تنحني للريح وتبتعد عن اللاعب
    Properties
    {
        _Root("Root", Color) = (0.07,0.09,0.04,1)
        _Tip("Tip", Color) = (0.42,0.48,0.22,1)
        _Dry("Dry Tip", Color) = (0.60,0.50,0.28,1)
        _Reach("Fade Distance", Float) = 54
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+20" }
        Cull Off
        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "SoulsLighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Root, _Tip, _Dry; float _Reach;
            CBUFFER_END
            float4 _SoulsPlayer;
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct F { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float3 uvf : TEXCOORD2; };
            F Vert(A i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                F o; float3 root = TransformObjectToWorld(float3(0,0,0)); float3 ws = TransformObjectToWorld(i.p.xyz);
                float d = distance(root.xz, _WorldSpaceCameraPos.xz);
                float keep = 1 - smoothstep(_Reach * 0.7, _Reach, d);
                float h = i.uv.y; ws.y = lerp(root.y - 0.05, ws.y, keep);
                ws += WindOffset(ws, h * h * 0.34);
                float3 away = ws - _SoulsPlayer.xyz; float r = length(away.xz);
                ws.xz += away.xz / max(r, 0.05) * saturate(0.9 - r) * h * 0.6; ws.y -= saturate(0.9 - r) * h * 0.25;
                o.ws = ws; o.cs = TransformWorldToHClip(ws);
                float3 side = TransformObjectToWorldDir(float3(i.uv.x - 0.5, 0, 0.35));
                o.n = normalize(float3(0,1,0) + side * 0.55); o.uvf = float3(i.uv, ComputeFogFactor(o.cs.z)); return o;
            }
            half4 Frag(F i) : SV_Target
            {
                float dry = smoothstep(0.35, 0.7, Fbm(i.ws.xz * 0.11));
                half3 c = lerp(_Root.rgb, lerp(_Tip.rgb, _Dry.rgb, dry), i.uvf.y * i.uvf.y) * (0.7 + 0.6 * Noise2(i.ws.xz * 1.7));
                half4 r = SoulsShade(i.ws, i.cs, i.n, c * (1 - 0.25 * _SoulsWet), 0.18 + 0.4 * _SoulsWet * i.uvf.y, 0.35 + 0.65 * i.uvf.y, 0, i.uvf.z);
                // ضوء القمر ينفذ من النصل عند النظر باتجاهه
                Light m = GetMainLight(TransformWorldToShadowCoord(i.ws));
                float back = pow(saturate(dot(normalize(i.ws - _WorldSpaceCameraPos), m.direction)), 4) * i.uvf.y;
                r.rgb += MixFogColor(c * m.color * back * m.shadowAttenuation * 1.6, half3(0,0,0), i.uvf.z);
                return r;
            }
            ENDHLSL
        }
    }
}
