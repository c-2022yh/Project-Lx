Shader "ProjectLx/Mirage Projectile Glow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _GlowStrength ("Body Glow Strength", Range(0, 3)) = 0.45
        _SparkleStrength ("Sparkle Strength", Range(0, 2)) = 0
        _SparkleSpeed ("Sparkle Speed", Range(0.25, 6)) = 2.5
        _SparkleSize ("Sparkle Size", Range(0.5, 1.5)) = 1
        [HideInInspector] _ScatterSparkles ("Sparkle Irregularity", Range(0, 1)) = 0
        [HideInInspector] _TintSparkleOnly ("Tint Sparkle Only", Float) = 0
        [HideInInspector] _SparkleBaseCap ("Sparkle Contrast", Vector) = (0.56, 0.76, 0.96, 0)
        [HideInInspector] _SparkleColor ("Sparkle Color", Vector) = (0.84, 0.94, 1, 0)
        [HideInInspector] _SweepProgress ("Sweep Progress", Float) = -1
        [HideInInspector] _SweepSpan ("Sweep Span", Vector) = (-1, 2, 0, 0)
        [HideInInspector] _SweepBaseCap ("Sweep Contrast", Vector) = (0.30, 0.65, 1, 0)
        [HideInInspector] _SweepColor ("Sweep Color", Vector) = (1.35, 1.65, 2, 0)
        [Toggle] _KeepBodyOpacity ("Keep Body Opacity", Float) = 1
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "CanUseSpriteAtlas"="True" }
        Blend One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Name "PROJECTILEGLOW"
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex GlowVertex
            #pragma fragment GlowFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _GlowStrength;
                half _SparkleStrength;
                half _SparkleSpeed;
                half _SparkleSize;
                half _ScatterSparkles;
                half _TintSparkleOnly;
                half4 _SparkleBaseCap;
                half4 _SparkleColor;
                float _SweepProgress;
                float4 _SweepSpan;
                half4 _SweepBaseCap;
                half4 _SweepColor;
                half _KeepBodyOpacity;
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
                half4 color : TEXCOORD1;
                float2 sparklePosition : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings GlowVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                SetUpSpriteInstanceProperties();
                Varyings output = (Varyings)0;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                output.positionCS = TransformObjectToHClip(positionOS);
                output.uv = input.uv;
                output.color = input.color * unity_SpriteColor;
                output.sparklePosition = input.positionOS.xy;
                return output;
            }

            float SparkleHash(float2 cell)
            {
                return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
            }

            half SampleScatteredSparkle(float2 cellPosition, float2 cell, float seed)
            {
                float shape = SparkleHash(cell + float2(29.0, 71.0));
                float pace = SparkleHash(cell + float2(83.0, 37.0));
                float2 center = (float2(seed, shape) - 0.5) * 0.54;
                float2 p = (cellPosition - center) / (_SparkleSize * lerp(0.35, 0.82, pace));
                float tilt = lerp(-0.65, 0.75, shape);
                float2 axis = float2(cos(tilt), sin(tilt));
                p = abs(float2(dot(p, axis), dot(p, float2(-axis.y, axis.x))));
                float shard = 1.0 - smoothstep(0.65, 1.0, p.x * lerp(2.4, 5.0, seed) + p.y * lerp(10.0, 24.0, shape));
                float phase = frac(_Time.y * _SparkleSpeed * lerp(0.8, 2.1, pace) + shape);
                float pulse = smoothstep(0.36, 0.4, phase) * (1.0 - smoothstep(0.4, lerp(0.49, 0.68, seed), phase));
                return shard * pulse * lerp(0.5, 1.0, seed);
            }

            half SampleSparkle(float2 position)
            {
                // Use sprite-local coordinates so glints follow the projectile and survive frame/atlas changes.
                float2 grid = position * 3.8;
                float2 cell = floor(grid);
                float seed = SparkleHash(cell);
                float2 jitter = (float2(seed, SparkleHash(cell + 17.0)) - 0.5) * 0.12;
                float2 p = abs(frac(grid) - 0.5 - jitter) / _SparkleSize;

                float phase = frac(_Time.y * _SparkleSpeed * lerp(0.75, 1.25, seed) + seed);
                half pulse = smoothstep(0.57, 0.69, phase) * (1.0h - smoothstep(0.70, 0.90, phase));
                half rays = (1.0h - smoothstep(0.012, 0.053, min(p.x, p.y)))
                    * (1.0h - smoothstep(0.045, 0.23, max(p.x, p.y)));
                half core = 1.0h - smoothstep(0.025, 0.10, length(p));
                half regular = max(core, rays * 0.82h) * pulse;
                if (_ScatterSparkles <= 0.0h) return regular;
                return lerp(regular, SampleScatteredSparkle(frac(grid) - 0.5, cell, seed), _ScatterSparkles);
            }

            half4 GlowFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 sprite = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half alpha = sprite.a * _Color.a * lerp(input.color.a, 1.0h, _KeepBodyOpacity);
                half3 body = sprite.rgb * _Color.rgb * input.color.rgb * (1.0h + _GlowStrength);
                if (_SparkleStrength > 0.0h)
                {
                    half solidBody = smoothstep(0.40h, 0.90h, sprite.a);
                    half sparkle = SampleSparkle(input.sparklePosition) * _SparkleStrength * solidBody;
                    if (_TintSparkleOnly > 0.5h)
                    {
                        // Blend only inside the active glint so color is readable on a white body.
                        body = lerp(body, _SparkleColor.rgb, saturate(sparkle * 1.6h));
                    }
                    else
                    {
                        half3 baseHighlights = min(body, _SparkleBaseCap.rgb);
                        body = lerp(body, baseHighlights, saturate(_SparkleStrength * 2.0h) * solidBody);
                        body += _SparkleColor.rgb * sparkle;
                    }
                }
                if (_SweepProgress >= 0.0)
                {
                    float width = max(_SweepSpan.y, 0.001);
                    float along = (input.sparklePosition.x - _SweepSpan.x
                        + (input.sparklePosition.y - _SweepSpan.z) * 0.25) / width;
                    float distanceToSweep = abs(along - lerp(-0.25, 1.25, _SweepProgress));
                    half bodyMask = smoothstep(0.35h, 0.88h, sprite.a);
                    half tintBand = (1.0h - smoothstep(0.022, 0.12, distanceToSweep)) * bodyMask;
                    half sweep = (1.0h - smoothstep(0.006, 0.046, distanceToSweep)) * bodyMask;
                    // Keep the highlight visible on an already bright blade.
                    body = lerp(body, min(body, _SweepBaseCap.rgb), tintBand * 0.85h);
                    body += _SweepColor.rgb * sweep;
                }
                return half4(body * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
