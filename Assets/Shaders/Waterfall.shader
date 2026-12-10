// 옆에서 본 폭포 (천장에서 수면까지). Waterfall 부품이 만든 사각형 메시에 쓴다.
//   uv.x = 0(왼쪽) ~ 1(오른쪽), uv.y = 위 끝에서 아래로 내려간 거리(칸)
// 반투명한 물 몸통 + 아래로 흐르는 가는 물줄기 결 + 천천히 흘러내리는 하얀 물결 띠
// + 양쪽 가장자리 빛 + 떨어지기 시작하는 위쪽 빛 + 아래 하얀 물보라 덩어리를 한 번에 그린다.
Shader "ProjectLx/Waterfall"
{
    Properties
    {
        _BodyColor ("몸통 색", Color) = (0.55, 0.9, 0.88, 0.42)
        _DeepColor ("가운데 진한 색", Color) = (0.2, 0.55, 0.6, 0.55)
        _FoamColor ("물결 · 물보라 색", Color) = (0.95, 1, 1, 1)
        _EdgeColor ("가장자리 빛", Color) = (0.75, 1, 1, 0.8)
        _Speed ("흐르는 빠르기 (칸/초)", Float) = 5
        _StreakDensity ("물줄기 결 촘촘함", Float) = 3
        _BandEvery ("하얀 물결 띠 간격 (칸)", Float) = 7
        _BandStrength ("하얀 물결 띠 세기", Range(0, 1.5)) = 0.9
        _FoamHeight ("아래 물보라 높이 (칸)", Float) = 2.2
        _TopGlow ("위쪽 빛 높이 (칸)", Float) = 1.2
        _Width ("폭 (칸)", Float) = 3
        _Height ("길이 (칸)", Float) = 20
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
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float seed : TEXCOORD1; };

            CBUFFER_START(UnityPerMaterial)
                half4 _BodyColor, _DeepColor, _FoamColor, _EdgeColor;
                float _Speed, _StreakDensity, _BandEvery, _BandStrength, _FoamHeight, _TopGlow, _Width, _Height;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.uv = v.uv;
                o.seed = frac(TransformObjectToWorld(float3(0, 0, 0)).x * 0.1731) * 50.0;   // 폭포마다 무늬가 다르게
                return o;
            }

            float Hash(float n) { return frac(sin(n) * 43758.5453); }
            float Noise1(float x) { float i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f); return lerp(Hash(i), Hash(i + 1.0), f); }
            float Hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash2(i), Hash2(i + float2(1, 0)), f.x), lerp(Hash2(i + float2(0, 1)), Hash2(i + float2(1, 1)), f.x), f.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float u = i.uv.x;                    // 0~1 가로
                float y = i.uv.y;                    // 위에서 내려간 칸
                float xw = u * _Width;               // 가로 칸
                float t = _Time.y;
                float fall = y - t * _Speed;         // 흐름을 따라 움직이는 좌표

                // 가장자리: 양옆이 살짝 일렁이며 부드럽게 사라진다
                float wob = (Noise1(y * 0.6 - t * 1.3 + i.seed) - 0.5) * 0.08;
                float e = saturate(min(u - wob, 1.0 - u + wob) / 0.16);
                float edgeMask = e * e * (3.0 - 2.0 * e);
                float rim = saturate(1.0 - abs(min(u - wob, 1.0 - u + wob) - 0.05) / 0.06);

                // 몸통: 가운데가 조금 진하다
                float center = 1.0 - abs(u - 0.5) * 2.0;
                half4 c = lerp(_BodyColor, _DeepColor, center * 0.6);

                // 가는 물줄기 결: 가로로는 촘촘한 노이즈, 세로로는 길게 늘여서 흘린다
                float sx = xw * _StreakDensity + i.seed;
                float streak = Noise2(float2(sx, fall * 0.12)) * 0.6 + Noise2(float2(sx * 2.3, fall * 0.25 + 7.0)) * 0.4;
                streak = smoothstep(0.55, 0.95, streak);
                c.rgb += _FoamColor.rgb * streak * 0.35;
                c.a += streak * 0.18;

                // 하얀 물결 띠: 일정 간격으로 내려오는 톱니 모양 띠 (아래로 갈수록 조금 더 퍼진다)
                float bandPos = fall / _BandEvery + Noise1(xw * 0.8 + i.seed) * 0.35;
                float ph = frac(bandPos);
                float jag = (Noise1(xw * 5.0 + floor(bandPos) * 3.1) - 0.5) * 0.12;
                float band = smoothstep(0.08, 0.0, abs(ph - 0.5 - jag)) ;
                float tails = smoothstep(0.3, 0.0, ph - 0.5 - jag) * step(0.5 + jag, ph) * Noise1(xw * 9.0 + floor(bandPos)) ;   // 띠 아래로 늘어지는 물줄기
                float bandK = saturate(band + tails * 0.6) * _BandStrength;
                c.rgb = lerp(c.rgb, _FoamColor.rgb, bandK * 0.85);
                c.a = max(c.a, bandK * 0.85);

                // 위쪽: 떨어지기 시작하는 곳이 밝고, 맨 위는 부드럽게 나타난다
                float topK = exp(-y / max(_TopGlow, 0.01));
                c.rgb += _FoamColor.rgb * topK * 0.5;
                c.a = saturate(c.a + topK * 0.3);
                c.a *= saturate(y / 0.3);

                // 아래 물보라: 수면 근처에서 둥근 하얀 덩어리들이 부글부글 솟았다 꺼진다 (위로 갈수록 듬성듬성)
                float fromBottom = _Height - y;
                float closeK = saturate(1.0 - fromBottom / max(_FoamHeight, 0.01));          // 1 = 수면, 0 = 물보라 높이
                float2 fp = float2(xw * 1.8 + i.seed, fromBottom * 1.6 - t * 1.4);
                float blob = Noise2(fp) * 0.65 + Noise2(fp * 2.1 + 3.3) * 0.35;
                float foam = smoothstep(0.62 - closeK * 0.45, 0.78 - closeK * 0.4, blob) * smoothstep(0.0, 0.4, closeK) * (0.55 + 0.45 * center);
                float mist = closeK * closeK * 0.12 * center;                                  // 수면 바로 위 옅은 물안개 (가운데만)
                c.rgb = lerp(c.rgb, _FoamColor.rgb, saturate(foam + mist));
                c.a = max(c.a, foam * 0.92 + mist);

                // 가장자리 빛
                c.rgb += _EdgeColor.rgb * rim * _EdgeColor.a * 0.6;
                c.a = max(c.a, rim * _EdgeColor.a * 0.5);

                // 물보라는 폭포보다 조금 넓게 퍼지므로 가장자리 흐림을 덜 받는다
                c.a *= lerp(edgeMask, saturate(edgeMask * 1.6 + 0.2), foam);
                c.a *= _Alpha;
                return c;
            }
            ENDHLSL
        }
    }
}
