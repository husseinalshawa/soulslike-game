Shader "SoulsGame/Far"
{
    // ظل القلعة على الأفق: خارج الضباب العادي، يذوب أسفله في لون الأفق
    Properties { [HDR] _Glow("Glow", Color) = (0,0,0,0) _Base("Base Height", Float) = 10 _Top("Top Height", Float) = 70 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+30" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment P
            #include "SoulsLighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Glow; float _Base, _Top;
            CBUFFER_END
            half4 _SoulsHorizon, _SoulsMoonColor; float4 _SoulsMoonDir;
            struct F { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; };
            F V(float4 p : POSITION, float3 n : NORMAL) { F o; o.ws = TransformObjectToWorld(p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(n); return o; }
            half4 P(F i) : SV_Target
            {
                float up = smoothstep(_Base, _Top, i.ws.y);
                half3 stone = _SoulsHorizon.rgb * 0.22 + _SoulsMoonColor.rgb * 0.05 * saturate(dot(normalize(i.n), normalize(_SoulsMoonDir.xyz * float3(1,1,0.2))));
                return half4(lerp(_SoulsHorizon.rgb, stone, 0.25 + 0.7 * up) + _Glow.rgb * (0.4 + up), 1);
            }
            ENDHLSL
        }
    }
}
