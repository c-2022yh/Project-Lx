Shader "ProjectLx/One Strike Q Glow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _GlowStrength ("Body Glow Strength", Range(0, 3)) = 1
        _SparkleStrength ("Sparkle Strength", Range(0, 2)) = 0.7
        _SparkleSpeed ("Sparkle Speed", Range(0.25, 6)) = 2
        _SparkleSize ("Sparkle Size", Range(0.5, 1.5)) = 1.5
        _ScatterSparkles ("Sparkle Irregularity", Range(0, 1)) = 0.85
        [HideInInspector] _TintSparkleOnly ("Tint Sparkle Only", Float) = 1
        [HideInInspector] _SparkleBaseCap ("Sparkle Contrast", Vector) = (0.56, 0.76, 0.96, 0)
        [HDR] _SparkleColor ("Sparkle Color", Color) = (1.35, 0.48, 0.19, 1)
        [HideInInspector] _SweepProgress ("Sweep Progress", Float) = -1
        [HideInInspector] _SweepSpan ("Sweep Span", Vector) = (-1, 2, 0, 0)
        [HideInInspector] _SweepBaseCap ("Sweep Contrast", Vector) = (0.78, 0.11, 0.06, 0)
        [HideInInspector] _SweepColor ("Sweep Color", Vector) = (2.0, 1.14, 0.72, 0)
        [Toggle] _KeepBodyOpacity ("Keep Body Opacity", Float) = 1
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "CanUseSpriteAtlas"="True" }
        Blend One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        UsePass "ProjectLx/Mirage Projectile Glow/PROJECTILEGLOW"
    }
}
