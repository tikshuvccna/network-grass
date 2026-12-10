Shader "TouchGrass/Cloud"
{
    Properties
    {
        _Lit ("Lit", Color) = (1, 1, 1, 1)
        _Shade ("Shade", Color) = (0.72, 0.82, 0.95, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Lit, _Shade;
            struct v2f { float4 pos : SV_POSITION; float ny : TEXCOORD0; };
            v2f vert (float4 vertex : POSITION, float3 normal : NORMAL)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.ny = UnityObjectToWorldNormal(normal).y;
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                return lerp(_Shade, _Lit, smoothstep(-0.5, 0.35, i.ny));
            }
            ENDCG
        }
    }
}
