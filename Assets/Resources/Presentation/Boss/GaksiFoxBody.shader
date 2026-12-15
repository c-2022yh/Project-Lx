Shader "ProjectLx/Gaksi Fox Body"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1, 1, 1, 1)
        [PerRendererData] _Brightness ("Brightness", Range(1, 2)) = 1.25
        [PerRendererData] _AuraStrength ("Body Aura", Range(0, 1)) = 0.72
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            float _Brightness;
            float _AuraStrength;

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                SetUpSpriteInstanceProperties();
                Varyings output = (Varyings)0;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(UnityFlipSprite(input.positionOS, unity_SpriteProps.xy));
                output.uv = input.uv;
                output.color = input.color * unity_SpriteColor;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;
                color.rgb = saturate(color.rgb * _Brightness + 0.08 * (_Brightness - 1.0));
                float2 texel = _MainTex_TexelSize.xy;
                float wave = sin(input.uv.y * 28.0 - _Time.y * 4.8 + input.uv.x * 8.0);
                float2 delta = texel * (5.0 + 2.0 * wave);
                half left = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv - float2(delta.x, 0)).a;
                half right = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(delta.x, 0)).a;
                half below = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv - float2(0, delta.y)).a;
                half above = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(0, delta.y)).a;
                half outer = max(max(left, right), max(below, above));
                half inner = min(min(left, right), min(below, above));
                half band = _AuraStrength * (0.42 + 0.32 * wave);
                half3 aura = lerp(half3(0.15, 0.50, 0.92), half3(0.56, 0.87, 1.0), (wave + 1.0) * 0.5);
                half glowAlpha = outer * band * input.color.a * (1.0 - color.a);
                half alpha = color.a + glowAlpha;
                half3 body = lerp(color.rgb, aura, (1.0 - inner) * band * 0.45);
                return half4((body * color.a + aura * glowAlpha) / max(alpha, 0.001), alpha);
            }
            ENDHLSL
        }
    }
}
