Shader "TouchGrass/Sky"
{
    Properties
    {
        _Clouds ("Daylight cloud panorama", 2D) = "black" {}
        _Ground ("Below horizon", Color) = (0.16, 0.30, 0.08, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "TGCommon.cginc"
            fixed4 _Ground;
            sampler2D _Clouds;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert (float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.dir = vertex.xyz;
                return o;
            }
            half4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 c = tgSky(d);
                float mu = dot(d, _TGSunDir);
                // sun disc with a hot core: the bloom and shafts take it from here
                c += _TGSunCol * (smoothstep(0.99955, 0.99975, mu) * 24.0 + pow(saturate(mu), 900.0) * 3.0);
                float2 skyUV = float2(atan2(d.x,d.z) * .159154943 + .5, asin(saturate(d.y)) * .636619772);
                half4 cloud = tex2D(_Clouds,skyUV);
                c = lerp(c,cloud.rgb * 1.18,cloud.a * smoothstep(0,.055,d.y));
                // below the horizon only reflections see this: the lawn's green bounce
                c = lerp(c, _Ground.rgb, smoothstep(0.0, -0.08, d.y));
                return half4(c, 1);
            }
            ENDCG
        }
    }
}
