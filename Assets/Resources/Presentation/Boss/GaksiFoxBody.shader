Shader "ProjectLx/Gaksi Fox Body"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1, 1, 1, 1)
        [PerRendererData] _Brightness ("Brightness", Range(1, 2)) = 1.25
        [PerRendererData] _AuraStrength ("Body Aura", Range(0, 1)) = 0.72
        [PerRendererData] _AuraWidth ("Aura Width (pixels)", Range(2, 32)) = 18
        [PerRendererData] _AuraColor ("Aura Color", Color) = (1, 0.47, 0.76, 1)
        [PerRendererData] _AuraBurstAt ("Aura Burst Time", Float) = -10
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
            float _AuraWidth;
            half4 _AuraColor;
            float _AuraBurstAt;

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

            half SampleAura(float2 uv, float2 d)
            {
                float2 diagonal = d * 0.7071;
                half cardinal = max(
                    max(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(d.x, 0)).a,
                        SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - float2(d.x, 0)).a),
                    max(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(0, d.y)).a,
                        SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - float2(0, d.y)).a));
                half corners = max(
                    max(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + diagonal).a,
                        SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - diagonal).a),
                    max(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(diagonal.x, -diagonal.y)).a,
                        SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(-diagonal.x, diagonal.y)).a));
                return max(cardinal, corners);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 baseSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half3 body = saturate(baseSample.rgb * input.color.rgb * _Brightness + 0.08 * (_Brightness - 1.0));
                if (_AuraStrength <= 0.001) return half4(body, baseSample.a * input.color.a);

                float age = _Time.y - _AuraBurstAt;
                half burst = step(0.0, age) * (1.0 - smoothstep(0.05, 0.32, age));
                float2 width = _MainTex_TexelSize.xy * _AuraWidth;
                half inner = smoothstep(0.04, 0.85, SampleAura(input.uv, width * (0.62 + burst * 0.28)));
                half outer = smoothstep(0.03, 0.9, SampleAura(input.uv, width * (1.0 + burst * 0.72)));
                half intensity = saturate(_AuraStrength * (1.0 + burst * 0.65)) * _AuraColor.a;
                half coreAlpha = inner * intensity;
                half rimAlpha = max(0.0, outer - inner) * intensity * (0.72 + 0.28 * burst);
                half3 coreColor = lerp(_AuraColor.rgb, half3(1.0, 0.96, 1.0), 0.52 + 0.4 * burst);
                half3 rimColor = lerp(_AuraColor.rgb, half3(0.5, 0.25, 0.88), 0.28);
                half outside = 1.0 - baseSample.a;
                half alpha = baseSample.a + (coreAlpha + rimAlpha) * outside;
                half3 color = body * baseSample.a + (coreColor * coreAlpha + rimColor * rimAlpha) * outside;
                return half4(color / max(alpha, 0.001), alpha * input.color.a);
            }
            ENDHLSL
        }
    }
}
