Shader "TouchGrass/Post"
{
    Properties { _MainTex ("", 2D) = "white" {} }

    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _BloomTex, _ShaftTex, _BlurTex, _DirtTex;
    float _Dirt;
    float4 _MainTex_TexelSize;
    float _Threshold, _Knee, _Intensity, _Saturation, _Contrast, _Vignette;
    float _Exposure, _CA, _Sharpen, _Grain, _ShaftAmt, _MenuBlur;
    float4 _Tint, _SunUV, _ShaftCol, _Lift, _Gain;

    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
    v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }

    half3 Box (float2 uv, float d)
    {
        float4 o = _MainTex_TexelSize.xyxy * float4(-d, -d, d, d);
        return (tex2D(_MainTex, uv + o.xy).rgb + tex2D(_MainTex, uv + o.zy).rgb +
                tex2D(_MainTex, uv + o.xw).rgb + tex2D(_MainTex, uv + o.zw).rgb) * 0.25;
    }

    half3 Prefilter (half3 c)
    {
        half br = max(c.r, max(c.g, c.b));
        half soft = clamp(br - _Threshold + _Knee, 0, 2 * _Knee);
        soft = soft * soft / (4 * _Knee + 1e-5);
        return c * (max(soft, br - _Threshold) / max(br, 1e-5));
    }

    float3 ACES (float3 x)
    {
        const float a = 2.51, b = 0.03, c = 2.43, d = 0.59, e = 0.14;
        return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
    }

    float Hash (float2 p) { p = frac(p * float2(443.897, 441.423)); p += dot(p, p.yx + 19.19); return frac((p.x + p.y) * p.x); }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        // 0: bloom prefilter
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment f
            half4 f (v2f i) : SV_Target { return half4(Prefilter(Box(i.uv, 1)), 1); }
        ENDCG }
        // 1: downsample
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment f
            half4 f (v2f i) : SV_Target { return half4(Box(i.uv, 1), 1); }
        ENDCG }
        // 2: upsample (additive)
        Pass { Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment f
            half4 f (v2f i) : SV_Target { return half4(Box(i.uv, 0.5), 1); }
        ENDCG }
        // 3: composite, tone map and grade
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment f
            #pragma target 3.0
            half4 f (v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 dc = uv - 0.5;
                float2 ca = dc * dot(dc, dc) * _CA;
                half3 c;
                c.r = tex2D(_MainTex, uv - ca).r;
                c.g = tex2D(_MainTex, uv).g;
                c.b = tex2D(_MainTex, uv + ca).b;
                float2 t = _MainTex_TexelSize.xy;
                half3 nb = (tex2D(_MainTex, uv + float2(t.x, 0)).rgb + tex2D(_MainTex, uv - float2(t.x, 0)).rgb +
                            tex2D(_MainTex, uv + float2(0, t.y)).rgb + tex2D(_MainTex, uv - float2(0, t.y)).rgb) * 0.25;
                c = max(0, c + (c - nb) * _Sharpen);
                // menus: the world behind them melts into a soft, slightly dimmed blur
                c = lerp(c, tex2D(_BlurTex, uv).rgb * 0.82, _MenuBlur);

                // lens dirt only shows where bloom and shafts light it up
                half dirt = tex2D(_DirtTex, uv).r * _Dirt;
                c += tex2D(_BloomTex, uv).rgb * _Intensity * (1.0 + dirt);
                c += tex2D(_ShaftTex, uv).rgb * _ShaftCol.rgb * _ShaftAmt * (1.0 + dirt * 0.5);
                c *= _Tint.rgb * _Exposure;
                c = ACES(c);

                // grade in perceptual space
                float3 g = pow(max(c, 1e-5), 1.0 / 2.2);
                g = g * _Gain.rgb + _Lift.rgb * (1.0 - g);
                half l = dot(g, half3(0.2126, 0.7152, 0.0722));
                g = lerp(l.xxx, g, _Saturation);
                g = saturate(g);
                g = lerp(g, g * g * (3.0 - 2.0 * g), _Contrast);
                float2 d = dc; d.x *= _ScreenParams.x / _ScreenParams.y;
                g *= saturate(1.0 - dot(d, d) * _Vignette);
                g += (Hash(uv * _ScreenParams.xy + frac(_Time.y * 7.13) * 91.7) - 0.5) * _Grain;
                return half4(pow(saturate(g), 2.2), 1);
            }
        ENDCG }
        // 4: sun shaft source: bright sky around the sun, occluded by everything darker
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment f
            half4 f (v2f i) : SV_Target
            {
                half3 c = Box(i.uv, 1);
                half l = dot(c, half3(0.2126, 0.7152, 0.0722));
                float2 d = i.uv - _SunUV.xy; d.x *= _ScreenParams.x / _ScreenParams.y;
                float fall = saturate(1.0 - length(d) * 1.6);
                return half4(c * smoothstep(0.85, 1.6, l) * fall * fall, 1);
            }
        ENDCG }
        // 5: radial blur towards the sun
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment f
            #pragma target 3.0
            half4 f (v2f i) : SV_Target
            {
                float2 dir = (_SunUV.xy - i.uv) * _SunUV.z;
                float2 uv = i.uv;
                half3 acc = 0; half w = 1, tot = 0;
                for (int k = 0; k < 16; k++) { acc += tex2D(_MainTex, uv).rgb * w; tot += w; w *= 0.93; uv += dir / 16.0; }
                return half4(acc / tot, 1);
            }
        ENDCG }
        // 6: upsample (replace), for the menu blur chain
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment f
            half4 f (v2f i) : SV_Target { return half4(Box(i.uv, 0.5), 1); }
        ENDCG }
    }
}
