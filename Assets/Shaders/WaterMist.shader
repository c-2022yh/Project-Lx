// 물안개: 물 위·폭포 아래에 낮게 깔려 천천히 흘러가는 뽀얀 안개. WaterMist가 만든 판에 쓴다.
//   uv.x = 왼쪽에서부터 거리(칸), uv.y = 0(아래) ~ 1(위)
//   아래가 짙고 위로 갈수록 옅어진다. 노이즈 두 겹이 서로 다른 속도로 흘러 뭉게뭉게 움직인다.
Shader "ProjectLx/Water Mist"
{
    Properties
    {
        _Color ("안개 색", Color) = (0.86, 0.96, 0.95, 0.55)
        _Width ("폭(칸)", Float) = 10
        _Height ("높이(칸)", Float) = 2.5
        _Scale ("뭉치 크기", Float) = 0.35
        _Speed ("흐르는 빠르기", Float) = 0.12
        _Softness ("위쪽 흐려짐", Range(0.5, 4)) = 1.6
        _EdgeFade ("양끝 흐려짐(칸)", Float) = 2
        _Breath ("숨쉬듯 짙어졌다 옅어짐", Range(0, 1)) = 0.25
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
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 ws : TEXCOORD1; };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
                float _Height;
                float _Scale;
                float _Speed;
                float _Softness;
                float _EdgeFade;
                half _Breath;
            CBUFFER_END

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.uv = v.uv;
                o.ws = ws.xy;
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int k = 0; k < 4; k++) { v += a * Noise(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return v;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _Speed;
                float2 p = i.ws * _Scale;
                // 두 겹: 하나는 오른쪽으로, 하나는 왼쪽 위로 → 뭉게뭉게
                float n = Fbm(p * float2(1.0, 1.8) + float2(t, -t * 0.3)) * 0.65
                        + Fbm(p * float2(1.7, 2.6) + float2(-t * 1.3, t * 0.45) + 5.3) * 0.35;
                float v = saturate(i.uv.y);
                float body = pow(saturate(1.0 - v), _Softness);                 // 아래가 짙다
                float wisps = smoothstep(0.35, 0.85, n + (1.0 - v) * 0.35);     // 위쪽은 뭉치만 남는다
                float breath = 1.0 - _Breath * (0.5 + 0.5 * sin(_Time.y * 0.6 + i.ws.x * 0.15));
                float edge = saturate(i.uv.x / max(_EdgeFade, 0.01)) * saturate((_Width - i.uv.x) / max(_EdgeFade, 0.01));
                edge = edge * edge * (3.0 - 2.0 * edge);
                float a = _Color.a * body * wisps * breath * edge;
                return half4(_Color.rgb, a);
            }
            ENDHLSL
        }
    }
}
