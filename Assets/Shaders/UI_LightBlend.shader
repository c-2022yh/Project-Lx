// UI용 빛 섞기 셰이더. 검은 배경 그림에서 빛만 보이게 한다 (SlashFlash가 쓴다).
//   Additive: 밑그림 + 빛 (Blend One One)
//   Screen  : 1-(1-밑)(1-빛)  (Blend OneMinusDstColor One) → 밝은 곳이 덜 하얗게 타 버린다
// 그림의 검은 부분은 0이 되어 사라진다. _Intensity로 1보다 밝게 끌어올릴 수 있다 (번쩍임).
Shader "Ludens/UI Light Blend"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "black" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Intensity ("Intensity", Float) = 1
        [HideInInspector] _SrcBlend ("Src Blend", Float) = 1
        [HideInInspector] _DstBlend ("Dst Blend", Float) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend [_SrcBlend] [_DstBlend]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _Intensity;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                // 투명도(그림 알파 × 색 알파)를 빛 세기에 곱한다. 섞기는 One/One 계열이라 알파는 쓰이지 않는다.
                float3 rgb = c.rgb * c.a * _Intensity;
                return fixed4(saturate(rgb), c.a);
            }
            ENDCG
        }
    }
}
