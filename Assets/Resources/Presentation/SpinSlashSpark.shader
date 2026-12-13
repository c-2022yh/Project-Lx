Shader "ProjectLx/Spin Slash Spark"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Cull Off
        ZWrite Off
        Blend One One
        ColorMask RGB

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 offset = input.uv * 2.0 - 1.0;
                float distanceFromCenter = length(offset * float2(1.0, 1.5));
                half halo = 1.0 - smoothstep(0.10, 1.0, distanceFromCenter);
                half core = 1.0 - smoothstep(0.0, 0.35, distanceFromCenter);
                half3 spark = input.color.rgb * halo * 0.65 + lerp(input.color.rgb, half3(1, 1, 1), 0.65) * core;
                return half4(spark * input.color.a, 0.0);
            }
            ENDHLSL
        }
    }
}
