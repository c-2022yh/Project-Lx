Shader "ProjectLx/2D/Player Motion Afterimage"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _SpriteUVRect ("Sprite UV Rect", Vector) = (0, 0, 1, 1)
        _BlurPixels ("Blur (Texture Pixels)", Range(0, 8)) = 2.5
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "CanUseSpriteAtlas"="True" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex AfterimageVertex
            #pragma fragment AfterimageFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            CBUFFER_START(UnityPerMaterial)
                float4 _SpriteUVRect;
                float _BlurPixels;
            CBUFFER_END

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings AfterimageVertex(Attributes input)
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

            half SampleAlpha(float2 uv)
            {
                float2 inside = step(_SpriteUVRect.xy, uv) * step(uv, _SpriteUVRect.zw);
                float2 halfTexel = _MainTex_TexelSize.xy * 0.5;
                float2 safeUv = clamp(uv, _SpriteUVRect.xy + halfTexel, _SpriteUVRect.zw - halfTexel);
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, safeUv).a * inside.x * inside.y;
            }

            half4 AfterimageFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 r = _MainTex_TexelSize.xy * _BlurPixels;
                half alpha = SampleAlpha(input.uv) * 0.32h;
                alpha += (SampleAlpha(input.uv + float2(r.x, 0)) + SampleAlpha(input.uv - float2(r.x, 0))
                    + SampleAlpha(input.uv + float2(0, r.y)) + SampleAlpha(input.uv - float2(0, r.y))) * 0.12h;
                alpha += (SampleAlpha(input.uv + r) + SampleAlpha(input.uv - r)
                    + SampleAlpha(input.uv + float2(r.x, -r.y)) + SampleAlpha(input.uv + float2(-r.x, r.y))) * 0.05h;
                return half4(input.color.rgb, alpha * input.color.a);
            }
            ENDHLSL
        }
    }
}
