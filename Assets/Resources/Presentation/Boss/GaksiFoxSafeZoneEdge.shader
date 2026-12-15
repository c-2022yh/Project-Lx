Shader "ProjectLx/Gaksi Fox Safety Dome"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1, 1, 1, 1)
        [PerRendererData] _Dome ("World Dome", Vector) = (0, 0, 1, 0)
        [PerRendererData] _Mode ("Blade Mode", Float) = 0
        [PerRendererData] _Progress ("Progress", Range(0, 1)) = 0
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
            float4 _Dome;
            float _Mode;
            float _Progress;

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 worldXY : TEXCOORD1;
                half4 color : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                SetUpSpriteInstanceProperties();
                Varyings output = (Varyings)0;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 position = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                float3 world = TransformObjectToWorld(position);
                output.positionCS = TransformWorldToHClip(world);
                output.worldXY = world.xy;
                output.uv = input.uv;
                output.color = input.color * unity_SpriteColor;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 p = input.worldXY - _Dome.xy;
                float domeDistance = max(length(p) - _Dome.z, -p.y);

                if (_Mode > 0.5)
                {
                    float x = input.uv.x;
                    float profile = pow(saturate(1.0 - abs(2.0 * x - 1.0)), 0.38);
                    float spine = 0.46 + 0.16 * x * x;
                    float sharpEdge = spine + 0.23 * profile;
                    float backEdge = spine - 0.48 * profile;
                    float y = input.uv.y;
                    float cut = smoothstep(backEdge - 0.016, backEdge + 0.016, y) *
                        (1.0 - smoothstep(sharpEdge - 0.003, sharpEdge + 0.012, y));
                    float glint = cut * (1.0 - smoothstep(0.005, 0.05, sharpEdge - y));
                    float leading = smoothstep(x - 0.09, x, _Progress * 3.8);
                    float fade = 1.0 - smoothstep(0.33, 1.0, _Progress);
                    half3 color = lerp(input.color.rgb * 0.62, half3(1.0, 0.86, 0.79), glint);
                    return half4(color, cut * leading * fade * input.color.a);
                }

                clip(-domeDistance);
                float rim = 1.0 - smoothstep(0.015, 0.10, -domeDistance);
                float ripple = pow(0.5 + 0.5 * sin(atan2(p.y, p.x) * 12.0 - _Time.y * 7.0), 5.0);
                float charge = smoothstep(0.72, 1.0, _Progress);
                half3 domeColor = lerp(half3(0.08, 0.34, 0.92), half3(0.61, 0.90, 1.0), rim);
                return half4(domeColor, 0.09 + 0.43 * charge + rim * (0.42 + 0.18 * ripple));
            }
            ENDHLSL
        }
    }
}
