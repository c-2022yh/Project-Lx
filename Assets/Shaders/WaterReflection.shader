// 물에 비친 그림. WaterReflections가 물체 그림을 수면 기준으로 뒤집어 그릴 때 쓴다.
//   수면(_SurfaceY) 위로는 안 그리고, 아래로 내려갈수록 흐려진다. 가로로 살짝 일렁인다.
Shader "ProjectLx/Water Reflection"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _SurfaceY ("수면 높이(월드)", Float) = 0
        _FadeDepth ("비침이 사라지는 깊이(칸)", Float) = 1.6
        _Strength ("비침 세기", Range(0, 1)) = 0.35
        _Tint ("물빛", Color) = (0.3, 0.62, 0.66, 1)
        _TintAmount ("물빛 섞기", Range(0, 1)) = 0.45
        _WaveAmp ("일렁임 크기(uv)", Float) = 0.006
        _WaveFreq ("일렁임 촘촘함", Float) = 14
        _WaveSpeed ("일렁임 속도", Float) = 2.2
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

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
                float worldY : TEXCOORD1;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _SurfaceY;
                float _FadeDepth;
                half _Strength;
                half4 _Tint;
                half _TintAmount;
                float _WaveAmp;
                float _WaveFreq;
                float _WaveSpeed;
            CBUFFER_END

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.uv = v.uv;
                o.color = v.color;
                o.worldY = ws.y;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float depth = _SurfaceY - i.worldY;          // 수면에서 아래로 내려간 거리
                clip(depth);
                float2 uv = i.uv;
                uv.x += sin(i.worldY * _WaveFreq + _Time.y * _WaveSpeed) * _WaveAmp * saturate(depth * 3.0);
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv) * i.color;
                c.rgb = lerp(c.rgb, _Tint.rgb * max(max(c.r, c.g), c.b), _TintAmount);
                float fade = saturate(1.0 - depth / max(_FadeDepth, 0.01));
                c.a *= _Strength * fade * fade;
                return c;
            }
            ENDHLSL
        }
    }
}
