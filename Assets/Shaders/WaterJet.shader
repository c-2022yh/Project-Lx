// 좁은 틈에서 솟는(또는 쏟아지는) 물줄기. WaterPillarFx 부품이 만든 사각형 메시에 쓴다.
//   uv.x = 0(왼쪽) ~ 1(오른쪽), uv.y = 틈 입구에서 물줄기 쪽으로 간 거리(칸)
// 폭포(ProjectLx/Waterfall)와 같은 방식: 반투명 파란 몸통 + 흐르는 물줄기 결 + 흘러가는 하얀 물결 띠
// + 하얗게 빛나는 가장자리 + 입구 빛 + 끝의 너덜너덜한 물보라. 그림 파일은 쓰지 않는다.
// _Warn = 1 이면 몸통은 거의 숨기고 입구에서 새어 나오는 약한 빛만 그린다 (예고).
Shader "ProjectLx/WaterJet"
{
    Properties
    {
        _BodyColor ("몸통 색", Color) = (0.45, 0.75, 1, 0.38)
        _DeepColor ("가운데 진한 색", Color) = (0.15, 0.45, 0.85, 0.5)
        _FoamColor ("물결 · 물보라 색", Color) = (0.95, 1, 1, 1)
        _EdgeColor ("가장자리 빛", Color) = (0.9, 1, 1, 0.95)
        _Speed ("흐르는 빠르기 (칸/초, 입구→끝)", Float) = 9
        _StreakDensity ("물줄기 결 촘촘함", Float) = 4
        _BandEvery ("하얀 물결 띠 간격 (칸)", Float) = 2.2
        _BandStrength ("하얀 물결 띠 세기", Range(0, 1.5)) = 0.7
        _MouthNarrow ("입구 폭 비율", Range(0.2, 1)) = 0.55
        _MouthGlow ("입구 빛 길이 (칸)", Float) = 0.7
        _TipFoam ("끝 물보라 길이 (칸)", Float) = 0.9
        _Width ("폭 (칸)", Float) = 1.2
        _Length ("지금 길이 (칸)", Float) = 6
        _Alpha ("전체 진하기", Range(0, 1)) = 1
        _Warn ("예고 (0 = 물줄기, 1 = 빛만)", Range(0, 1)) = 0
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
                float _Speed, _StreakDensity, _BandEvery, _BandStrength, _MouthNarrow, _MouthGlow, _TipFoam, _Width, _Length;
                half _Alpha, _Warn;
            CBUFFER_END

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.uv = v.uv;
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                o.seed = frac(origin.x * 0.1731 + origin.y * 0.0713) * 50.0;   // 기둥마다 무늬가 다르게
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
                float u = i.uv.x;
                float y = i.uv.y;                    // 입구에서 간 칸
                float L = max(_Length, 0.01);
                float t = _Time.y;
                float flow = y - t * _Speed;         // 물을 따라 움직이는 좌표

                // 입구는 좁고 (틈에서 빠져나오는 모양) 위로 갈수록 폭 전체로 퍼진다
                float spread = lerp(_MouthNarrow, 1.0, saturate(y / 1.2));
                float wob = (Noise1(y * 1.3 - t * 4.0 + i.seed) - 0.5) * 0.14;
                float d = abs(u - 0.5 + wob * 0.5) * 2.0 / spread;   // 0 = 가운데, 1 = 가장자리
                if (d > 1.0) return 0;
                float edgeMask = smoothstep(1.0, 0.72, d);
                float rim = smoothstep(0.62, 0.86, d) * smoothstep(1.0, 0.88, d);   // 가장자리 하얀 빛 띠

                // 몸통: 가운데가 조금 진한 파랑
                half4 c = lerp(_BodyColor, _DeepColor, (1.0 - d) * 0.65);

                // 물줄기 결: 가로로 촘촘하고 흐름 방향으로 길게 늘인 무늬가 흘러간다
                float xw = u * _Width;
                float sx = xw * _StreakDensity + i.seed;
                float streak = Noise2(float2(sx, flow * 0.35)) * 0.6 + Noise2(float2(sx * 2.4, flow * 0.7 + 7.0)) * 0.4;
                streak = smoothstep(0.5, 0.92, streak);
                c.rgb += _FoamColor.rgb * streak * 0.45;
                c.a += streak * 0.2;

                // 하얀 물결 띠: 일정 간격으로 흘러가는 톱니 모양 띠
                float bandPos = flow / max(_BandEvery, 0.1) + Noise1(xw * 2.0 + i.seed) * 0.3;
                float ph = frac(bandPos);
                float jag = (Noise1(xw * 7.0 + floor(bandPos) * 3.1) - 0.5) * 0.16;
                float band = smoothstep(0.1, 0.0, abs(ph - 0.5 - jag));
                float bandK = band * _BandStrength;
                c.rgb = lerp(c.rgb, _FoamColor.rgb, bandK * 0.8);
                c.a = max(c.a, bandK * 0.75);

                // 입구: 틈에서 뿜어져 나오는 곳이 하얗게 밝다
                float mouthK = exp(-y / max(_MouthGlow, 0.01));
                c.rgb = lerp(c.rgb, _FoamColor.rgb, mouthK * 0.6);
                c.a = saturate(c.a + mouthK * 0.35);

                // 끝: 너덜너덜하게 부서지는 하얀 물보라
                float fromTip = L - y;
                float tipK = saturate(1.0 - fromTip / max(_TipFoam, 0.01));
                float2 fp = float2(xw * 3.0 + i.seed, fromTip * 3.0 - t * 6.0);
                float blob = Noise2(fp) * 0.65 + Noise2(fp * 2.2 + 3.3) * 0.35;
                float foam = smoothstep(0.7 - tipK * 0.5, 0.85 - tipK * 0.45, blob) * tipK;
                c.rgb = lerp(c.rgb, _FoamColor.rgb, saturate(foam));
                c.a = max(c.a, foam * 0.9);
                // 끝 모양: 가운데가 둥글게 솟고 가장자리는 낮은, 너덜너덜하게 일렁이는 끝
                float ragged = (Noise1(xw * 6.0 + t * 9.0 + i.seed) - 0.5) * 0.6;
                c.a *= smoothstep(0.0, 0.3, fromTip + ragged - d * d * 0.45);

                // 가장자리 빛
                c.rgb = lerp(c.rgb, _EdgeColor.rgb, rim * _EdgeColor.a * 0.85);
                c.a = max(c.a * edgeMask, rim * _EdgeColor.a * 0.8);

                // 예고: 몸통은 숨기고 입구 빛만 (위로 갈수록 빨리 사라진다)
                float warnGlow = exp(-y / max(_MouthGlow * 0.6, 0.01)) * smoothstep(1.0, 0.3, d);
                half4 w = half4(lerp(_EdgeColor.rgb, _FoamColor.rgb, 0.5), warnGlow * 0.7);
                c = lerp(c, w, _Warn);

                c.a *= _Alpha;
                return c;
            }
            ENDHLSL
        }
    }
}
