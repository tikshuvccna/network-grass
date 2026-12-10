// Unlit alpha-blended quad: soft cloud billboards and the 3D sign text.
// _AlphaOnly = 1 takes only alpha from the texture (font atlases), colour from _Color.
Shader "TouchGrass/Sprite"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Color", Color) = (1, 1, 1, 1)
        _AlphaOnly ("Alpha only", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_ST; fixed4 _Color; float _AlphaOnly;
            struct a { float4 v : POSITION; fixed4 c : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 c : COLOR; float2 uv : TEXCOORD0; };
            v2f vert (a i) { v2f o; o.pos = UnityObjectToClipPos(i.v); o.c = i.c * _Color; o.uv = TRANSFORM_TEX(i.uv, _MainTex); return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 t = tex2D(_MainTex, i.uv);
                t.rgb = lerp(t.rgb, fixed3(1, 1, 1), _AlphaOnly);
                return t * i.c;
            }
            ENDCG
        }
    }
}
