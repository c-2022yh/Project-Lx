// 물방울 · 물보라 · 바람 선 입자. 그림 파일 없이 uv로 둥근(늘이면 가늘고 긴) 부드러운 점을 그린다.
// 색 · 투명도는 입자 색(파티클 시스템의 Start Color, Color over Lifetime)을 그대로 쓴다.
Shader "ProjectLx/WaterParticle"
{
    Properties
    {
        _Softness ("가장자리 부드러움", Range(0.01, 1)) = 0.6
        _Core ("가운데 하얀 심 세기", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            CBUFFER_START(UnityPerMaterial)
                half _Softness, _Core;
            CBUFFER_END

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float r = length(i.uv - 0.5) * 2.0;            // 0 = 가운데, 1 = 가장자리
                float a = smoothstep(1.0, 1.0 - _Softness, r);
                half4 c = i.color;
                c.rgb = lerp(c.rgb, 1.0, smoothstep(0.5, 0.0, r) * _Core);
                c.a *= a;
                return c;
            }
            ENDHLSL
        }
    }
}
