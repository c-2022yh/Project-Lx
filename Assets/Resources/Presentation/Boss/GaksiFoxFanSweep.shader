Shader "ProjectLx/Gaksi Fox Fan Sweep"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1, 1, 1, 1)
        [PerRendererData] _Sweep ("Sweep Progress", Range(0, 1)) = 0
        [PerRendererData] _Downward ("Downward Sweep", Float) = 0
        [PerRendererData] _FlipArtwork ("Flip Artwork", Float) = 0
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
            float _Sweep;
            float _Downward;
            float _FlipArtwork;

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
                float x = lerp(input.uv.x, 1.0 - input.uv.x, _FlipArtwork);
                float diagonal = lerp(0.4 * x - 0.6 * input.uv.y + 0.6, x, _Downward);
                float front = lerp(-0.08, 1.08, saturate(_Sweep * 1.4));
                float reveal = 1.0 - smoothstep(front - 0.08, front + 0.02, diagonal);
                float fade = 1.0 - smoothstep(0.65, 1.0, _Sweep);
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;
                color.a *= reveal * fade;
                return color;
            }
            ENDHLSL
        }
    }
}
