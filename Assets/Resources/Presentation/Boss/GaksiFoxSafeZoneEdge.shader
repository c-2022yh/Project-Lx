Shader "ProjectLx/Gaksi Fox Safety Dome"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1, 1, 1, 1)
        [PerRendererData] _Dome ("World Dome", Vector) = (0, 0, 1, 0)
        [PerRendererData] _Progress ("Progress", Range(0, 1)) = 0
        [PerRendererData] _FillColor ("Fill Color", Vector) = (0.08, 0.34, 0.92, 1)
        [PerRendererData] _RimColor ("Rim Color", Vector) = (0.61, 0.90, 1.0, 1)
        [PerRendererData] _RimWidth ("Rim Width", Float) = 0.22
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

            float4 _Dome;
            float _Progress;
            half4 _FillColor;
            half4 _RimColor;
            float _RimWidth;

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

                clip(-domeDistance);
                float rimWidth = max(0.001, min(_RimWidth, _Dome.z * 0.45));
                float rim = 1.0 - smoothstep(rimWidth * 0.45, rimWidth, -domeDistance);
                float ripple = pow(0.5 + 0.5 * sin(atan2(p.y, p.x) * 12.0 - _Time.y * 7.0), 5.0);
                float charge = smoothstep(0.72, 1.0, _Progress);
                half3 domeColor = lerp(_FillColor.rgb, _RimColor.rgb, rim);
                float alpha = lerp(0.09 + 0.43 * charge, 0.76 + 0.18 * ripple, rim);
                return half4(domeColor, alpha);
            }
            ENDHLSL
        }
    }
}
