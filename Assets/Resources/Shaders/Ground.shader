Shader "TouchGrass/Ground"
{
    Properties
    {
        _Lawn ("Lawn", Color) = (0.27, 0.47, 0.07, 1)
        _LawnB ("Lawn shade", Color) = (0.16, 0.33, 0.05, 1)
        _Under ("Under the grass", Color) = (0.07, 0.20, 0.03, 1)
        _Mowed ("Mowed", Color) = (0.21, 0.44, 0.08, 1)
        _Soil ("Soil", Color) = (0.26, 0.22, 0.12, 1)
        _Region ("Field cx, cz, 1/rx, 1/rz", Vector) = (0, 0, 0.03, 0.03)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert fullforwardshadows nofog finalcolor:fin
        #pragma target 3.0
        #include "TGCommon.cginc"
        fixed4 _Lawn, _LawnB, _Under, _Mowed, _Soil;
        float4 _Region;
        sampler2D _TGMow;
        float4 _TGMowRect;
        struct Input { float3 worldPos; };

        void surf (Input IN, inout SurfaceOutput o)
        {
            float2 w = IN.worldPos.xz;
            float2 q = (w - _Region.xy) * _Region.zw;
            q *= q;
            float e = q.x * q.x + q.y * q.y;
            float inField = 1.0 - smoothstep(0.9, 1.04, e);

            float2 muv = (w - _TGMowRect.xy) * _TGMowRect.zw;
            float mown = tex2D(_TGMow, muv).r;
            mown = (muv.x < 0 || muv.y < 0 || muv.x > 1 || muv.y > 1) ? 0 : smoothstep(0.3, 0.75, mown);

            float grain = tgNoise(w * 9.0) * 0.5 + tgNoise(w * 23.0) * 0.5;
            float clump = tgFbm(w * 0.9);
            float mid = tgFbm(w * 0.12 + 5.0);
            float big = tgFbm(w * 0.03 + 2.0);

            // freshly mown: the classic stripes, clumps of clippings, the odd bare spot
            float stripe = smoothstep(0.42, 0.58, abs(frac(w.x / 3.0 + 0.15 * sin(w.y * 0.05)) - 0.5) * 2.0);
            float3 mow = _Mowed.rgb * lerp(0.84, 1.12, stripe);
            mow *= lerp(0.80, 1.12, grain) * lerp(0.9, 1.08, clump) * lerp(0.92, 1.08, big);
            mow = lerp(mow, _Soil.rgb, smoothstep(0.66, 0.8, clump * 0.6 + grain * 0.4) * 0.3);

            // the dark, dense floor between standing blades
            float3 under = _Under.rgb * lerp(0.75, 1.2, grain) * lerp(0.85, 1.15, clump);

            // open lawn beyond the field: mottled like grass seen from afar, never a flat fill
            float3 lawn = lerp(_LawnB.rgb, _Lawn.rgb, saturate(mid * 1.3 - 0.1));
            lawn *= lerp(0.86, 1.1, big) * lerp(0.88, 1.08, grain) * lerp(0.92, 1.06, clump);
            lawn.r += 0.025 * big;

            float3 alb = lerp(lawn, lerp(under, mow, mown), inField);
            o.Albedo = alb * tgCloudShadow(w);
        }

        void fin (Input IN, SurfaceOutput o, inout fixed4 color)
        {
            #ifdef UNITY_PASS_FORWARDBASE
            color.rgb = tgMeadow(color.rgb, IN.worldPos.xz);
            #endif
            color.rgb = tgFog(color.rgb, IN.worldPos);
        }
        ENDCG
    }
    Fallback "Diffuse"
}
