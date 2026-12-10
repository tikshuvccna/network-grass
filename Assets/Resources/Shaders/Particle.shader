Shader "TouchGrass/Particle"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _DstBlend ("Dst blend (10 alpha, 1 additive)", Float) = 10
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha [_DstBlend]
        ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_ST;
            struct a { float4 v : POSITION; fixed4 c : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 c : COLOR; float2 uv : TEXCOORD0; };
            v2f vert (a i) { v2f o; o.pos = UnityObjectToClipPos(i.v); o.c = i.c; o.uv = TRANSFORM_TEX(i.uv, _MainTex); return o; }
            fixed4 frag (v2f i) : SV_Target { return tex2D(_MainTex, i.uv) * i.c; }
            ENDCG
        }
    }
}
