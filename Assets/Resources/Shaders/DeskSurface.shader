Shader "TouchGrass/DeskSurface"
{
    Properties {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Finish", Color) = (1,1,1,1)
        _Style ("Surface", Float) = 0
        _Smoothness ("Polish", Range(0,1)) = .28
        _Metallic ("Metal", Range(0,1)) = 0
        _Cutoff ("Cutout", Range(0,1))=.32
    }
    SubShader {
        Tags {"RenderType"="TransparentCutout" "Queue"="AlphaTest"}
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow alphatest:_Cutoff
        #pragma target 3.0
        sampler2D _MainTex; half4 _Color; half _Style,_Smoothness,_Metallic;
        float4 _DeskOrigin;
        struct Input { float2 uv_MainTex; float3 worldPos; };
        void surf(Input IN, inout SurfaceOutputStandard o) {
            fixed4 base=tex2D(_MainTex,IN.uv_MainTex)*_Color;
            float3 p=IN.worldPos-_DeskOrigin.xyz;
            float grain=1;
            if(_Style>.5 && _Style<1.5) {
                float ring=p.z*109 + 2.9*sin(p.x*5.2+p.z*9)+1.2*sin(p.x*11.3-p.z*21);
                grain=.94+.055*sin(ring)+.055*sin(ring*3.1)+.025*sin(ring*11.+p.x*29);
            }
            // The window is above the left end of the desk. The sill and Venetian
            // slats interrupt the sun on the back wall and the wooden desktop.
            float windowLight=smoothstep(-.10,.14,.48-p.x-.32*p.z);
            float slatPhase=p.y*12.0+p.z*5.6+p.x*2.4;
            float bands=smoothstep(.20,.34,frac(slatPhase))*(1-smoothstep(.83,.97,frac(slatPhase)));
            float slats=(_Style>.5 && _Style<2.5)?windowLight*bands:0;
            o.Albedo=base.rgb*grain*lerp(float3(1,1,1),float3(1.22,1.12,.93),slats*.85);
            o.Emission=base.rgb*slats*.085;
            o.Smoothness=_Smoothness;o.Metallic=_Metallic;o.Alpha=base.a;
        }
        ENDCG
    }
    FallBack "Standard"
}

