Shader "SoulsGame/Ground"
{
    // أرض العالم: سبع طبقات (عشب، غابة، طريق، طين، رماد، حصى الحصن، صخر المنحدرات)
    Properties
    {
        _Albedos("Albedo Layers", 2DArray) = "" {}
        _Normals("Normal Layers", 2DArray) = "" {}
        _Splat0("Path Forest Ash Mud", 2D) = "black" {}
        _Splat1("Cobble", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
        HLSLINCLUDE
        #include "SoulsLighting.hlsl"
        TEXTURE2D_ARRAY(_Albedos); SAMPLER(sampler_Albedos); TEXTURE2D_ARRAY(_Normals); SAMPLER(sampler_Normals);
        TEXTURE2D(_Splat0); SAMPLER(sampler_Splat0); TEXTURE2D(_Splat1); SAMPLER(sampler_Splat1);
        struct A { float4 p : POSITION; float3 n : NORMAL; };
        struct F { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float fog : TEXCOORD2; };
        F Vert(A i) { F o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); o.fog = ComputeFogFactor(o.cs.z); return o; }
        ENDHLSL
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
            static const float Tile[7] = { 3.2, 3.6, 3.4, 3.0, 4.0, 2.6, 6.0 };
            static const float3 Tint[7] = { float3(.20,.25,.14), float3(.40,.36,.27), float3(.66,.60,.52), float3(.40,.34,.29), float3(.38,.33,.31), float3(.52,.55,.54), float3(.42,.44,.46) };
            half4 Frag(F i) : SV_Target
            {
                float2 w = i.ws.xz; float2 suv = (w + 200) / 400;
                float ragged = Fbm(w * 0.55) - 0.5;
                suv += (float2(Noise2(w * 0.8), Noise2(w * 0.8 + 31)) - 0.5) * 0.005;
                float4 s0 = SAMPLE_TEXTURE2D_LOD(_Splat0, sampler_Splat0, suv, 0); float s1 = SAMPLE_TEXTURE2D_LOD(_Splat1, sampler_Splat1, suv, 0).r;
                float3 n = normalize(i.n);
                float macro = Fbm(w * 0.035);
                float W[7];
                W[2] = s0.r; W[1] = max(s0.g, smoothstep(0.62, 0.78, macro) * 0.55); W[4] = s0.b; W[3] = max(s0.a, smoothstep(0.36, 0.26, macro) * 0.6); W[5] = s1;
                W[6] = smoothstep(0.93, 0.80, n.y);
                float3 col = 0; float3 nt = 0; float sum = 0; float hBase = 0;
                W[0] = saturate(1 - max(max(W[2], W[1]), max(max(W[3], W[4]), max(W[5], W[6]))));
                float2 dx = ddx(w), dy = ddy(w);
                [loop] for (int k = 0; k < 7; k++)
                {
                    float k0 = W[k]; if (k0 < 0.02) continue;
                    float2 uv = w / Tile[k];
                    float3 c = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Albedos, sampler_Albedos, uv, k, dx / Tile[k], dy / Tile[k]).rgb;
                    // نسخة أكبر ومدوّرة تكسر تكرار البلاط
                    float2 uv2 = float2(uv.y, -uv.x) * 0.31 + 0.37;
                    float3 c2 = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Albedos, sampler_Albedos, uv2, k, dx.yx * float2(1,-1) * 0.31 / Tile[k], dy.yx * float2(1,-1) * 0.31 / Tile[k]).rgb;
                    c = lerp(c, c2, 0.38) * Tint[k];
                    float h = dot(c, 0.33) * 1.6 + ragged * 0.55;
                    float ww = pow(saturate(k0 * (0.55 + h)), 2.2) + 1e-4;
                    float3 nn = UnpackNormal(SAMPLE_TEXTURE2D_ARRAY_GRAD(_Normals, sampler_Normals, uv, k, dx / Tile[k], dy / Tile[k]));
                    col += c * ww; nt += nn * ww; hBase += h * ww; sum += ww;
                }
                col /= sum; nt = nt / sum; hBase /= sum;
                col *= 0.72 + 0.56 * macro;
                // برك المطر في الطرق والطين والحصى
                float hollow = smoothstep(0.52, 0.30, Fbm(w * 0.33 + 11)) * saturate(W[2] + W[3] + W[5] * 0.8 + 0.12) * smoothstep(0.96, 0.995, n.y);
                float puddle = hollow * smoothstep(0.25, 0.8, _SoulsWet + saturate(s0.a) * 0.45);
                float2 rip = float2(Noise2(w * 9 + _Time.y * 5), Noise2(w * 9 - _Time.y * 4.3 + 17)) - 0.5;
                nt.xy = lerp(nt.xy * 1.25, rip * 0.12 * _SoulsWet, puddle);
                float3 N = normalize(float3(n.x + nt.x, n.y, n.z + nt.y));
                col *= 1 - 0.42 * saturate(_SoulsWet * 0.8 + puddle);
                half smooth = lerp(0.12 + 0.42 * _SoulsWet, 0.93, puddle);
                return SoulsShade(i.ws, i.cs, N, col, smooth, saturate(0.55 + hBase * 0.8), 0, i.fog);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FS
            half4 FS(F i) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FD
            half FD(F i) : SV_Target { return i.cs.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FN
            half4 FN(F i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
