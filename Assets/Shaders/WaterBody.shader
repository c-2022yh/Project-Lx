// 잔잔한 물 (옆에서 본 물웅덩이·못). WaterSurface가 만든 메시에 쓴다.
//   uv.x = 왼쪽 끝에서부터 거리(칸), uv.y = 수면에서 아래로 내려간 깊이(칸, 수면 위 빛 번짐은 음수)
//   정점 색 r = 물결이 높은 곳(물마루) → 수면 선을 더 밝게
// 수면 선 · 수면 위 빛 번짐 · 깊이 그라데이션 · 일렁이는 빛 무늬(코스틱) · 물속 빛줄기를 한 번에 그린다.
Shader "ProjectLx/Water Body"
{
    Properties
    {
        _TopColor ("수면 가까운 색", Color) = (0.32, 0.62, 0.64, 0.5)
        _DeepColor ("깊은 색", Color) = (0.02, 0.09, 0.12, 0.95)
        _RimColor ("수면 선 색", Color) = (0.82, 1, 0.98, 1)
        _GlowColor ("수면 위 빛 번짐", Color) = (0.45, 0.9, 0.95, 0.12)
        _GlowHeight ("빛 번짐 높이", Float) = 0.35
        _Depth ("그라데이션 깊이", Float) = 1.3
        _RimWidth ("수면 선 굵기", Float) = 0.028
        _CausticStrength ("빛 무늬 세기", Range(0, 2)) = 0.3
        _CausticScale ("빛 무늬 크기", Float) = 1.6
        _CausticSpeed ("빛 무늬 속도", Float) = 0.9
        _ShaftStrength ("물속 빛줄기", Range(0, 1)) = 0.12
        _EdgeFade ("양끝 흐려짐(칸)", Float) = 1.0
        _Width ("물 폭(칸)", Float) = 8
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 ws : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _DeepColor;
                half4 _RimColor;
                half4 _GlowColor;
                float _GlowHeight;
                float _Depth;
                float _RimWidth;
                half _CausticStrength;
                float _CausticScale;
                float _CausticSpeed;
                half _ShaftStrength;
                float _EdgeFade;
                float _Width;
            CBUFFER_END

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.uv = v.uv;
                o.color = v.color;
                o.ws = ws.xy;
                return o;
            }

            // 얇은 빛 그물 무늬: 사인 두 개를 서로 비틀어 겹친 뒤, 0 근처만 밝게
            float Caustic(float2 p, float t)
            {
                float a = sin(p.x * 1.7 + t + sin(p.y * 2.3 - t * 0.7) * 1.3);
                float b = sin(-p.x * 1.1 + p.y * 1.9 + t * 1.3 + sin(p.x * 0.7 + t) * 1.1);
                float n = a + b;
                return pow(saturate(1.0 - abs(n) * 0.85), 6.0);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float d = i.uv.y;
                float t = _Time.y * _CausticSpeed;
                float edge = saturate(i.uv.x / _EdgeFade) * saturate((_Width - i.uv.x) / _EdgeFade);
                edge = edge * edge * (3.0 - 2.0 * edge);
                half crest = saturate(i.color.r);

                half4 c;
                if (d < 0.0)
                {
                    // 수면 위로 살짝 번지는 빛
                    float k = saturate(1.0 + d / max(_GlowHeight, 0.001));
                    c = half4(_GlowColor.rgb, _GlowColor.a * k * k * (1.0 + crest));
                }
                else
                {
                    float depthT = saturate(d / max(_Depth, 0.001));
                    c = lerp(_TopColor, _DeepColor, depthT);

                    float near = 1.0 - depthT;
                    // 수면 선: 아주 얇고 밝은 선 + 그 아래 부드러운 띠
                    float rim = exp(-d / max(_RimWidth, 0.001)) + 0.35 * exp(-d / (_RimWidth * 6.0));
                    rim *= 1.0 + crest * 1.5;

                    float2 p = i.ws * _CausticScale;
                    float caus = (Caustic(p, t) + 0.6 * Caustic(p * 1.9 + 3.1, t * 1.37)) * near * near;

                    // 물속으로 비스듬히 내려가는 빛줄기 (천천히 흔들림)
                    float sx = i.ws.x * 0.9 + i.ws.y * 0.25 + sin(i.ws.x * 0.33 + t * 0.2) * 2.0 + t * 0.15;
                    float shaft = pow(saturate(sin(sx) * 0.5 + 0.5), 8.0) * near;

                    c.rgb += _RimColor.rgb * (rim * _RimColor.a + caus * _CausticStrength + shaft * _ShaftStrength);
                    c.a = max(c.a, saturate(rim) * _RimColor.a);
                    c.a = saturate(c.a + caus * _CausticStrength * 0.25);
                }
                c.a *= edge;
                return c;
            }
            ENDHLSL
        }
    }
}
