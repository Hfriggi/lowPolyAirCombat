Shader "FlightLab/Exhaust"
{
    Properties { _Heat ("Heat", Range(0, 1)) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha One
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Heat;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };

            Varyings Vert(Attributes a)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(a.positionOS);
                o.uv = a.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = i.uv.y;
                float core = 1.0 - smoothstep(0.08, 0.5, abs(i.uv.x - 0.5));
                float ripple = 0.84 + 0.16 * sin(t * 25.0 - _Time.y * 24.0);
                half3 hot = lerp(half3(0.55, 0.67, 1.35), half3(1.65, 0.55, 0.19), smoothstep(0.05, 0.8, t));
                hot = lerp(hot, half3(1.5, 1.32, 1.1), core * (1.0 - t) * 0.72);
                float alpha = pow(core, 1.9) * (1.0 - smoothstep(0.12, 1.0, t)) * ripple * _Heat * 0.72;
                return half4(MixFogColor(hot, half3(0, 0, 0), i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
