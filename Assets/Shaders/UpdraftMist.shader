// 물보라 상승 구간의 옅은 안개. SprayUpdraftFx 부품이 만든 사각형 메시에 쓴다.
//   uv = 구간 왼쪽 아래에서 간 거리(칸)
// 뽀얀 안개 덩어리가 아래에서 위로 빠르게 빨려 올라가고, 양옆 · 위아래 끝은 부드럽게 사라진다.
// 아래쪽(물보라가 피어오르는 곳)이 조금 더 진하다. 그림 파일은 쓰지 않는다.
Shader "ProjectLx/UpdraftMist"
{
    Properties
    {
        _Color ("안개 색", Color) = (0.9, 0.97, 1, 0.14)
        _Speed ("올라가는 빠르기 (칸/초)", Float) = 6
        _Scale ("덩어리 크기 (칸)", Float) = 3
        _Width ("폭 (칸)", Float) = 15
        _Height ("높이 (칸)", Float) = 27
        _SideFade ("양옆 흐림 (칸)", Float) = 3
        _BottomBoost ("아래쪽 진하기 더하기", Range(0, 2)) = 0.6
        _Alpha ("전체 진하기", Range(0, 1)) = 1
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

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Speed, _Scale, _Width, _Height, _SideFade, _BottomBoost;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            float Hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash2(i), Hash2(i + float2(1, 0)), f.x), lerp(Hash2(i + float2(0, 1)), Hash2(i + float2(1, 1)), f.x), f.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.uv / max(_Scale, 0.1);
                // 위로 빨려 올라가는 두 겹 (속도가 달라서 일렁인다). 세로로 조금 늘여 상승감을 준다.
                float n1 = Noise2(float2(p.x, (p.y - t * _Speed / max(_Scale, 0.1)) * 0.55));
                float n2 = Noise2(float2(p.x * 2.1 + 5.2, (p.y - t * _Speed * 1.6 / max(_Scale, 0.1)) * 1.1));
                float n = n1 * 0.65 + n2 * 0.35;
                float cloud = smoothstep(0.35, 0.85, n);

                float side = saturate(min(i.uv.x, _Width - i.uv.x) / max(_SideFade, 0.01));
                side = side * side * (3.0 - 2.0 * side);
                float yk = i.uv.y / max(_Height, 0.01);
                float ends = smoothstep(0.0, 0.15, yk) * smoothstep(1.0, 0.6, yk);
                float bottom = 1.0 + _BottomBoost * saturate(1.0 - yk * 2.5);

                half4 c = _Color;
                c.a *= (0.15 + cloud * 0.85) * side * ends * bottom * _Alpha;   // 덩어리 사이는 거의 비어 듬성듬성하다
                return c;
            }
            ENDHLSL
        }
    }
}
