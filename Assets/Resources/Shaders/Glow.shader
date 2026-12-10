// Additive HDR glow for the endgame effects: the orbital beam (soft-edged by view angle), shockwave
// rings and the black hole's accretion disk (alpha from the texture).
Shader "TouchGrass/Glow"
{
    Properties
    {
        _MainTex ("Mask", 2D) = "white" {}
        _Color ("Colour (HDR)", Color) = (1, 1, 1, 1)
        _Soft ("View-angle softness (0 = off)", Float) = 0
        _Spin ("Texture spin, turns per second", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _Color; float _Soft, _Spin;
            struct a { float4 v : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 vd : TEXCOORD2; };
            v2f vert (a i)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(i.v);
                float ang = _Time.y * _Spin * 6.2831853;
                float2 c = i.uv - 0.5;
                float s = sin(ang), co = cos(ang);
                o.uv = float2(c.x * co - c.y * s, c.x * s + c.y * co) + 0.5;
                o.n = UnityObjectToWorldNormal(i.n);
                o.vd = normalize(WorldSpaceViewDir(i.v));
                return o;
            }
            half4 frag (v2f i) : SV_Target
            {
                half4 t = tex2D(_MainTex, i.uv);
                half k = t.a;
                if (_Soft > 0) k *= pow(saturate(abs(dot(normalize(i.n), normalize(i.vd)))), _Soft);
                return half4(_Color.rgb * t.rgb * k * _Color.a, 1);
            }
            ENDCG
        }
    }
}
