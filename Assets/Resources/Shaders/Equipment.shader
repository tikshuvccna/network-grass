Shader "TouchGrass/Equipment"
{
    Properties {
        _MainTex("Albedo",2D)="white" {}
        _Color("Finish",Color)=(.3,.3,.3,1)
        _Smoothness("Polish",Range(0,1))=.2
        _Weave("Cloth weave",Range(0,1))=0
        _Garment("Jacket",Float)=0
        _InHand("Handheld depth",Float)=0
        _Grain("Woodgrain",Float)=0
    }
    SubShader {
        Tags { "RenderType"="Opaque" }
        Pass {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Input { float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; };
            struct Vary { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; float3 local:TEXCOORD2;float2 uv:TEXCOORD3; };
            sampler2D _MainTex;float4 _Color;float _Smoothness,_Weave,_Garment,_InHand,_Grain;
            Vary vert(Input v){
                Vary o;o.pos=UnityObjectToClipPos(v.vertex);
                if(_InHand>.5){
                    #if defined(UNITY_REVERSED_Z)
                    o.pos.z=lerp(o.pos.w,o.pos.z,.09);
                    #else
                    o.pos.z=lerp(UNITY_NEAR_CLIP_VALUE*o.pos.w,o.pos.z,.09);
                    #endif
                }
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.normal=UnityObjectToWorldNormal(v.normal);o.local=v.vertex.xyz;o.uv=v.uv;return o;
            }
            fixed4 frag(Vary i):SV_Target{
                float3 N=normalize(i.normal+1e-7), V=normalize(_WorldSpaceCameraPos-i.world);
                float3 L=normalize(_WorldSpaceLightPos0.xyz+1e-7);
                float diffuse=.38+.56*saturate(dot(N,L))+.15*saturate(N.y);
                float3 fill=lerp(float3(.95,.91,.85),float3(.95,.98,1.04),saturate(.5+.5*N.y));
                float3 albedo=_Color.rgb*tex2D(_MainTex,i.uv).rgb;
                if(_Garment>.5){
                    // The jacket is rolled above the forearm. A compressed cuff and its bound edge
                    // break the silhouette at a different radius from the two muscle bellies.
                    float rolled=smoothstep(.702,.72,i.uv.y);
                    float3 skin=float3(.385,.205,.126)*(1+.03*cos(i.local.z*293+i.local.x*180));
                    float3 cuffColor=lerp(float3(.115,.136,.125),float3(.18,.19,.165),.5+.5*cos(i.uv.y*32));
                    float3 jacket=lerp(cuffColor,albedo,smoothstep(.83,.87,i.uv.y));
                    albedo=lerp(skin,jacket,rolled);
                }
                float annual=sin(i.local.x*230+i.local.y*460+3*sin(i.local.z*14));
                albedo*=1+_Grain*(.09*annual-.12*pow(abs(annual),14));
                float3 c=albedo*fill*diffuse;
                float weavePhase=(i.local.x+i.local.z)*2400+i.local.y*550;
                float attenuation=saturate(1-fwidth(weavePhase)*.3);
                c*=1+_Weave*.075*cos(weavePhase)*attenuation*(_Garment>.5 ? smoothstep(.72,.74,i.uv.y) : 1);
                float cuff=1-smoothstep(.34,.39,i.uv.y);
                float piping=1-smoothstep(.003,.008,abs(frac(i.uv.x+.38)-.5));
                float stitch=piping*smoothstep(0,.35,cos(i.uv.y*120));
                c*=1+_Garment*smoothstep(.72,.74,i.uv.y)*(stitch*.28);
                float3 H=normalize(L+V);
                c+=float3(1,.96,.88)*pow(saturate(dot(N,H)),lerp(12,75,_Smoothness))*(.012+.21*_Smoothness);
                c+=float3(.34,.42,.47)*pow(1-saturate(dot(N,V)),4)*(.035+.13*_Smoothness);
                return float4(c,1);
            }
            ENDCG
        }
    }
}
