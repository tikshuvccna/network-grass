Shader "TouchGrass/Prop"
{
    // PBR for the generated models. They only ship a colour texture, so the shader works out
    // what is metal (grey, desaturated) and what is painted plastic, and gives each its own sheen.
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _Metal ("Metal detection", Range(0, 1)) = 1
        _MetalGloss ("Metal smoothness", Range(0, 1)) = 0.78
        _PlasticGloss ("Plastic smoothness", Range(0, 1)) = 0.5
        _Rim ("Sky rim", Float) = 0.35
        _Steel ("Polished steel (hand tools)", Range(0, 1)) = 0
        _Fabric ("Dark fabric: greys darken, accents keep colour", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows nofog finalcolor:fin
        #pragma target 3.0
        #include "TGCommon.cginc"
        sampler2D _MainTex;
        fixed4 _Color;
        half _Metal, _MetalGloss, _PlasticGloss, _Rim, _Steel, _Fabric;
        struct Input { float2 uv_MainTex; float3 worldPos; float3 viewDir; float3 worldNormal; };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            float mx = max(c.r, max(c.g, c.b)), mn = min(c.r, min(c.g, c.b));
            float sat = (mx - mn) / max(mx, 1e-3);
            // gloves: the generated albedo is a pale grey that only looked black through its metal map,
            // so the greys go charcoal while the lime trims keep their colour
            c.rgb *= lerp(1.0, 0.24 + 0.14 * mx, smoothstep(0.35, 0.12, sat) * _Fabric);
            float metal = smoothstep(0.22, 0.08, sat) * smoothstep(0.06, 0.25, mx) * _Metal;
            // Hand tools are polished steel. The blurry sky probe alone turns them white, so they get a
            // studio-chrome reflection instead: sky above, dark lawn below, a hard bright horizon line
            // and a sun glint. The probe only keeps a faint share through a dark F0.
            float3 V = normalize(IN.viewDir), Nw = normalize(IN.worldNormal);
            float ndv = saturate(dot(V, Nw));
            float steelK = metal * _Steel;
            float3 steelF0 = c.rgb * 0.22;
            // hand-tool plastic sits right in front of the lens in full sun: keep it out of bloom range
            float3 plastic = c.rgb * lerp(1.0, 0.72, _Steel);
            o.Albedo = lerp(plastic, lerp(c.rgb * 1.15 + 0.04, steelF0, _Steel), metal);
            o.Metallic = metal;
            o.Smoothness = lerp(_PlasticGloss, lerp(_MetalGloss, 0.9, _Steel), metal);
            o.Emission = _TGSkyHor * pow(1.0 - ndv, 4.0) * _Rim * (1.0 - steelK);
            if (steelK > 0.001)
            {
                float3 R = reflect(-V, Nw);
                float3 env = lerp(_TGGroundAmb * 0.22, tgSky(R) * 1.1, smoothstep(-0.015, 0.03, R.y));
                env += _TGSkyHor * exp(-abs(R.y) * 45.0) * 0.9;
                env = lerp(dot(env, float3(0.3, 0.55, 0.15)).xxx, env, 0.45);   // steel, not blue anodising
                env += _TGSunCol * pow(saturate(dot(R, _TGSunDir)), 300.0) * 6.0;
                float fres = 0.62 + 0.38 * pow(1.0 - ndv, 5.0);
                o.Emission += env * fres * lerp(0.75, 1.0, c.r) * steelK;
            }
        }

        void fin (Input IN, SurfaceOutputStandard o, inout fixed4 color)
        {
            color.rgb = tgFog(color.rgb, IN.worldPos);
        }
        ENDCG
    }
    Fallback "Standard"
}
