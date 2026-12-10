Shader "TouchGrass/DeskGlass"
{
    Properties {
        _MainTex ("Hill camera",2D)="black"{}
        _Desktop ("Desktop",2D)="black"{}
        _Power ("Phosphor",Float)=1
        _DesktopOn ("Desktop visibility",Float)=0
        _Collapse ("Vertical deflection",Float)=1
        _Glass ("Room reflections",Float)=0
        _Wipe ("Cleaning stroke",Float)=0
        _Dust ("Visible dust",Float)=0
    }
    SubShader { Tags {"RenderType"="Opaque"} Pass {
        Cull Off
        CGPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #include "UnityCG.cginc"
        struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
        v2f vert(appdata_base v) {v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord;return o;}
        sampler2D _MainTex,_Desktop;float _Power,_DesktopOn,_Collapse,_Glass,_Wipe,_Dust;
        half4 frag(v2f i):SV_Target {
            float2 uv=i.uv;float2 d=uv*2-1;
            float2 sampleUV=uv;sampleUV.y=(uv.y-.5)/max(.007,_Collapse)+.5;
            half3 image=tex2D(_MainTex,saturate(sampleUV)).rgb;
            half4 bars=tex2D(_Desktop,saturate(sampleUV));
            image=lerp(image,bars.rgb,bars.a*_DesktopOn);
            float envelope=1-smoothstep(_Collapse-.006,_Collapse+.007,abs(d.y));
            float window=saturate(1-abs(uv.x+.48*uv.y-.33)*4);
            float3 glass=float3(.008,.014,.015)+_Glass*window*float3(.014,.019,.018);
            float u=uv.x;
            float smudgeLine=.32+.34*u+.08*sin(4.1*u);
            float band=exp(-120*pow(uv.y-smudgeLine,2));
            float2 grainUV=floor(uv*float2(730,530));
            float noise=frac(sin(dot(grainUV,float2(12.989,78.233)))*43758.54);
            float streak=.5+.5*sin(uv.y*247+7*sin(uv.x*9)+2*sin(uv.y*51));
            float dirt=band*(.024+.023*streak+.035*smoothstep(.94,.995,noise));
            float unwiped=smoothstep(_Wipe-.04,_Wipe+.05,uv.x);
            image=lerp(image,float3(.63,.60,.48),saturate(dirt*5*_Dust*unwiped));
            float scan=1-.026*_Glass*(.5+.5*cos(uv.y*1800))*saturate(1-fwidth(uv.y)*270);
            return half4(glass+image*_Power*envelope*scan*(1-.13*_Glass*dot(d,d)),1);
        }
        ENDCG
    } }
}
