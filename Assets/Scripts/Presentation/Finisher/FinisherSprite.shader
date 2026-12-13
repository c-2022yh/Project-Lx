// 쇄도 막타 연출 전용. 조명 영향 없이 그린다.
// _SrcBlend/_DstBlend로 보통 섞기(연기·실루엣)와 더하기(빛)를 고른다.
// _Solid = 1이면 그림 모양(알파)만 쓰고 색은 정점 색으로 채운다 (흰 실루엣).
//
// Unity 6의 SpriteRenderer는 색(SpriteRenderer.color)과 뒤집기를 정점 색이 아니라
// unity_SpriteColor / unity_SpriteProps로 넘긴다. 그래서 그 값을 곱해야 색·투명도가 먹는다.
// LineRenderer처럼 스프라이트가 아닌 렌더러는 정점 색만 쓰도록 _UseSpriteColor = 0으로 둔다.
//
// _AlphaPow: 그림 알파를 이 값만큼 거듭제곱한다 (기본 1 = 그대로).
// 막타 캔버스(FinisherCanvas)는 2.2로 둔다. HTML 시안은 sRGB에서 더하고 이 프로젝트는 Linear에서 더하므로,
// 반투명 빛이 시안보다 훨씬 밝게 보이지 않게 (색×알파)^2.2 로 맞춘다.
Shader "ProjectLx/Finisher Sprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [HideInInspector] _SrcBlend ("Src", Float) = 5
        [HideInInspector] _DstBlend ("Dst", Float) = 10
        [HideInInspector] _Solid ("Solid", Float) = 0
        [HideInInspector] _UseSpriteColor ("Use Sprite Color", Float) = 1
        [HideInInspector] _AlphaPow ("Alpha Pow", Float) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Blend [_SrcBlend] [_DstBlend]
        Cull Off
        ZWrite Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

        struct Attributes
        {
            float3 positionOS : POSITION;
            float4 color : COLOR;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            half4 color : COLOR;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half _Solid;
            half _UseSpriteColor;
            half _AlphaPow;
        CBUFFER_END

        Varyings vert(Attributes v)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

            float3 pos = v.positionOS;
            half4 col = v.color;
            if (_UseSpriteColor > 0.5)
            {
                SetUpSpriteInstanceProperties();
                pos = UnityFlipSprite(pos, unity_SpriteProps.xy);
                col *= unity_SpriteColor;
            }
            o.positionCS = TransformObjectToHClip(pos);
            o.uv = v.uv;
            o.color = col;
            return o;
        }

        half4 frag(Varyings i) : SV_Target
        {
            half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
            half3 rgb = lerp(t.rgb * i.color.rgb, i.color.rgb, _Solid);
            half a = _AlphaPow == 1 ? t.a : pow(max(t.a, 0), _AlphaPow);
            return half4(rgb, a * i.color.a);
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
