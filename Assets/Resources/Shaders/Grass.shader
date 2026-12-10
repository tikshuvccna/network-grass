Shader "TouchGrass/Grass"
{
    Properties
    {
        _MainTex ("Unused", 2D) = "white" {}
        _Color ("Unused", Color) = (1,1,1,1)
        _Base ("Base", Color) = (0.07, 0.30, 0.04, 1)
        _Tip ("Tip", Color) = (0.42, 0.74, 0.16, 1)
        _Dry ("Dry tint", Color) = (0.78, 0.74, 0.30, 1)
        _Wind ("Flutter", Float) = 0.08
        _WidthMul ("Width multiplier", Float) = 1
        _Stub ("Stubble", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Cull Off
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:setup
            #pragma target 4.5
            #include "UnityCG.cginc"
            #include "TGCommon.cginc"
            #include "GrassPass.cginc"
            ENDCG
        }
    }
    // browsers (WebGL2) have no SM4.5: plain DrawMeshInstanced, used by GrassField when compute is missing
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Cull Off
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "TGCommon.cginc"
            #include "GrassPass.cginc"
            ENDCG
        }
    }
}
