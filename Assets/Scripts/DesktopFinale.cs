using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Victory takes place on the CRT. Its wallpaper is a render of this run's cleared hill.
public sealed class DesktopFinale : MonoBehaviour
{
    const int RoomLayer = 29;
    public const float RevealTime = 1.65f, SwitchTime = 7.36f;
    static readonly Vector3 ScreenCentre = new Vector3(-.145f,.316f,.003f);
    static readonly Vector3 SwitchFace = new Vector3(.286f,.169f,-.037f);
    readonly List<Material> owned = new List<Material>();
    readonly Dictionary<Material,Material> finishes = new Dictionary<Material,Material>();
    Camera shot;
    RenderTexture wallpaper;
    Material glass, led, monitorLed;
    Transform hand, cloth, button;
    ToolArm wipingArm, pressingArm;
    Mesh glassMesh;
    Vector3 closeEye;
    float previousTime;

    public void Begin(Camera hillCamera)
    {
        transform.position = new Vector3(0,-230f,0);
        Shader.SetGlobalVector("_DeskOrigin",transform.position);
        float aspect = Screen.width/(float)Mathf.Max(1,Screen.height);
        const float lens = 34f;
        float visibleHeight = .90f*Mathf.Min(.329f,.441f/aspect);
        closeEye = ScreenCentre-Vector3.forward*(visibleHeight/(2f*Mathf.Tan(lens*.5f*Mathf.Deg2Rad)));
        var oldTarget = hillCamera.targetTexture;
        float oldFov = hillCamera.fieldOfView;
        wallpaper = new RenderTexture(1440,1080,24,RenderTextureFormat.ARGB32) {name="Cleared hill", antiAliasing=1};
        wallpaper.Create();
        hillCamera.targetTexture=wallpaper;
        hillCamera.aspect=4f/3f;
        hillCamera.fieldOfView=2f*Mathf.Atan(Mathf.Tan(oldFov*.5f*Mathf.Deg2Rad)*.334f/visibleHeight)*Mathf.Rad2Deg;
        hillCamera.Render();
        hillCamera.targetTexture=oldTarget;
        hillCamera.fieldOfView=oldFov;
        hillCamera.ResetAspect();
        hillCamera.enabled=false;

        Spawn("Desk");
        hand=Spawn("DeskHand");
        cloth=Spawn("DeskCloth");
        CreateGlass();
        button=Disc("Power switch", SwitchFace+Vector3.forward*.005f,.028f,.003f,Finish("Button",new Color(.73f,.72f,.65f)));
        led=Finish("Power indicator",new Color(.12f,.18f,.10f));
        led.EnableKeyword("_EMISSION");
        Disc("Power indicator",new Vector3(.314f,.169f,-.025f),.006f,.001f,led);
        monitorLed=Finish("On-screen indicator",new Color(.25f,.55f,.20f));
        monitorLed.EnableKeyword("_EMISSION");
        Disc("CRT indicator", new Vector3(.052f,.120f,-.009f),.0035f,.001f,monitorLed);

        // Isolate the room's tabletop lighting from the outdoor sun.
        foreach(var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            light.cullingMask &= ~(1<<RoomLayer);
        var sun = RoomObject("Window light").AddComponent<Light>();
        sun.type=LightType.Directional;
        sun.transform.localRotation=Quaternion.LookRotation(new Vector3(.70f,-.92f,.64f));
        sun.color=new Color(1f,.89f,.73f); sun.intensity=1.05f;sun.shadows=LightShadows.Soft;
        sun.shadowStrength=.72f;sun.shadowBias=.003f;sun.shadowNormalBias=.025f;sun.cullingMask=1<<RoomLayer;
        var bounce=RoomObject("Table bounce").AddComponent<Light>();
        bounce.type=LightType.Point;bounce.transform.localPosition=new Vector3(.28f,.72f,-.43f);
        bounce.range=2.4f;bounce.intensity=.58f;bounce.color=new Color(.77f,.87f,1f);bounce.cullingMask=1<<RoomLayer;
        shot=RoomObject("Desktop camera").AddComponent<Camera>();
        shot.cullingMask=1<<RoomLayer;shot.nearClipPlane=.012f;shot.farClipPlane=5f;shot.fieldOfView=lens;
        shot.clearFlags=CameraClearFlags.SolidColor;shot.backgroundColor=new Color(.25f,.30f,.29f);shot.depth=3;
        shot.allowHDR=true;shot.allowMSAA=true;
        wipingArm=AttachSleeve(cloth,new Vector3(-.082f,-.059f,-.046f),
            Quaternion.LookRotation(new Vector3(.82f,.57f,0),Vector3.back),-1);
        pressingArm=AttachSleeve(hand,new Vector3(.02363f,.01864f,-.16890f),Quaternion.identity,1);
        SetTime(RevealTime);
    }

    ToolArm AttachSleeve(Transform glove,Vector3 wrist,Quaternion orientation,int side)
    {
        var socket=new GameObject("Glove opening").transform;
        socket.SetParent(glove,false);
        socket.SetLocalPositionAndRotation(wrist,orientation);
        var sleeve=RoomObject(side<0?"Left sleeve":"Right sleeve").AddComponent<ToolArm>();
        sleeve.Bind(socket,Vector3.zero,shot.transform,new Vector3(side*.19f,-.245f,-.09f),side,false);
        return sleeve;
    }

    Vector3 BelowFrame(float x)
    {
        return transform.InverseTransformPoint(shot.ViewportToWorldPoint(new Vector3(x,-.65f,.36f)));
    }

    GameObject RoomObject(string label)
    {
        var go=new GameObject(label);go.layer=RoomLayer;go.transform.SetParent(transform,false);return go;
    }

    Material Finish(string label,Color color)
    {
        var m=new Material(Shader.Find("Standard")){name=label,color=color};
        m.SetFloat("_Glossiness",.32f);owned.Add(m);return m;
    }

    Transform Spawn(string asset)
    {
        var item=Instantiate(Resources.Load<GameObject>("Finale/"+asset),transform,false);
        foreach(var t in item.GetComponentsInChildren<Transform>(true))t.gameObject.layer=RoomLayer;
        foreach(var r in item.GetComponentsInChildren<Renderer>(true))
        {
            var materials=r.sharedMaterials;
            for(int i=0;i<materials.Length;i++)
            {
                var src=materials[i];
                if(!finishes.TryGetValue(src,out var m))
                {
                    m=new Material(Shader.Find("TouchGrass/DeskSurface")){name=src.name};
                    m.SetColor("_Color",src.GetColor("baseColorFactor").linear);
                    var tex=src.GetTexture("baseColorTexture");if(tex!=null)m.mainTexture=tex;
                    m.SetFloat("_Style",src.name=="Wood"?1:src.name=="Wall"?2:0);
                    m.SetFloat("_Smoothness",src.name=="GloveLeather"?.29f:1f-src.GetFloat("roughnessFactor"));
                    m.SetFloat("_Metallic",src.GetFloat("metallicFactor"));
                    finishes.Add(src,m);owned.Add(m);
                }
                materials[i]=m;
            }
            r.sharedMaterials=materials;r.shadowCastingMode=ShadowCastingMode.On;r.receiveShadows=true;
        }
        return item.transform;
    }

    Transform Disc(string label,Vector3 pos,float diameter,float depth,Material m)
    {
        var obj=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        obj.name=label;obj.layer=RoomLayer;obj.transform.SetParent(transform,false);
        obj.transform.SetLocalPositionAndRotation(pos,Quaternion.Euler(90,0,0));
        obj.transform.localScale=new Vector3(diameter,depth,diameter);
        Destroy(obj.GetComponent<Collider>());obj.GetComponent<Renderer>().sharedMaterial=m;return obj.transform;
    }

    void CreateGlass()
    {
        var obj=RoomObject("CRT phosphor");
        obj.transform.localPosition=ScreenCentre;
        glassMesh=new Mesh{name="Curved CRT glass"};
        const int nx=32,ny=24;
        var v=new Vector3[(nx+1)*(ny+1)];var uv=new Vector2[v.Length];var tris=new int[nx*ny*6];
        int k=0;
        for(int y=0;y<=ny;y++)
        for(int x=0;x<=nx;x++)
        {
            int i=y*(nx+1)+x;float u=x/(float)nx,w=y/(float)ny;
            float a=2*u-1,b=2*w-1;
            v[i]=new Vector3(a*.224f,b*.167f,-.008f*(1-a*a)*(1-b*b));uv[i]=new Vector2(u,w);
            if(x<nx && y<ny)
            {
                tris[k++]=i;tris[k++]=i+nx+1;tris[k++]=i+1;
                tris[k++]=i+1;tris[k++]=i+nx+1;tris[k++]=i+nx+2;
            }
        }
        glassMesh.vertices=v;glassMesh.uv=uv;glassMesh.triangles=tris;glassMesh.RecalculateBounds();
        obj.AddComponent<MeshFilter>().sharedMesh=glassMesh;
        glass=new Material(Shader.Find("TouchGrass/DeskGlass")){mainTexture=wallpaper};owned.Add(glass);
        glass.SetTexture("_Desktop",Resources.Load<Texture2D>("Finale/Desktop"));
        var renderer=obj.AddComponent<MeshRenderer>();renderer.sharedMaterial=glass;renderer.shadowCastingMode=ShadowCastingMode.Off;
    }

    static float Ease(float t,float a,float b)
    {
        float v=Mathf.InverseLerp(a,b,t);
        return v*v*(3f-2f*v);
    }

    public void SetTime(float t)
    {
        float pull=Ease(t,RevealTime,4.18f);
        float turn=Ease(t,6.40f,7.12f)*(1-Ease(t,8.05f,9.5f));
        var eye=Vector3.Lerp(closeEye,new Vector3(.015f,.43f,-.735f),pull);
        eye+=new Vector3(.16f,-.025f,.075f)*turn;
        var target=Vector3.Lerp(ScreenCentre,new Vector3(-.025f,.246f,.014f),pull);
        target.x+=.105f*turn;
        shot.fieldOfView=Mathf.Lerp(34f,46f,pull);
        shot.transform.SetLocalPositionAndRotation(eye,Quaternion.LookRotation(target-eye,Vector3.up));
        glass.SetFloat("_Collapse",1-Ease(t,SwitchTime+.10f,SwitchTime+.31f));
        glass.SetFloat("_Power",1-Ease(t,SwitchTime+.25f,SwitchTime+.38f));
        glass.SetFloat("_DesktopOn",Ease(t,2.4f,3.30f));
        glass.SetFloat("_Glass",pull);

        float stroke=Ease(t,4.82f,5.91f);
        float wipeX=Mathf.Lerp(-.228f,.165f,stroke);
        float wipeY=-.075f+.118f*stroke+.028f*Mathf.Sin(stroke*Mathf.PI);
        var contact=ScreenCentre+new Vector3(wipeX,wipeY,-.005f);
        var belowDesk=BelowFrame(.13f);
        var pad=Vector3.Lerp(belowDesk,contact,Ease(t,4.41f,4.82f));
        pad=Vector3.Lerp(pad,belowDesk,Ease(t,5.91f,6.44f));
        bool wiping=t>4.41f && t<6.44f;
        cloth.gameObject.SetActive(wiping);wipingArm.gameObject.SetActive(wiping);
        cloth.SetLocalPositionAndRotation(pad,Quaternion.Euler(0,0,Mathf.Lerp(-10,7,stroke)));
        glass.SetFloat("_Dust",Ease(t,3.7f,4.57f)*(1-stroke*.08f));
        glass.SetFloat("_Wipe",Mathf.Lerp(-.13f,1.14f,stroke));
        var rest=BelowFrame(.88f);
        var near=SwitchFace+new Vector3(.035f,.018f,-.10f);
        var tip=Vector3.Lerp(rest,near,Ease(t,6.46f,7.06f));
        float push=Ease(t,7.06f,SwitchTime);
        tip=Vector3.Lerp(tip,SwitchFace,push);
        float travel=Ease(t,SwitchTime,7.45f)*(1-Ease(t,7.72f,7.94f));
        tip.z+=.0045f*travel;
        tip=Vector3.Lerp(tip,rest,Ease(t,7.72f,8.61f));
        bool pressing=t>6.46f && t<8.61f;
        hand.gameObject.SetActive(pressing);pressingArm.gameObject.SetActive(pressing);
        hand.SetLocalPositionAndRotation(tip,Quaternion.LookRotation(new Vector3(-.55f,-.14f,.825f),Vector3.up));
        button.localPosition=SwitchFace+Vector3.forward*(.005f+.0045f*travel);
        float power=1-Ease(t,SwitchTime+.04f,SwitchTime+.25f);
        var lamp=Color.Lerp(new Color(.13f,.15f,.12f),new Color(.29f,.65f,.22f),power);
        Color glow=new Color(.10f,1.12f,.32f)*power;
        led.color=monitorLed.color=lamp;
        led.SetColor("_EmissionColor",glow);monitorLed.SetColor("_EmissionColor",glow);
        if(previousTime<SwitchTime && t>=SwitchTime)
        {
            Sfx.I.Play("click",.56f,.82f); Sfx.I.Play("desktop_off",.85f);
        }
        Sfx.I.roomMix=pull;
        previousTime=t;
    }

    void OnDestroy()
    {
        if(wallpaper!=null){wallpaper.Release();Destroy(wallpaper);}
        if(glassMesh!=null)Destroy(glassMesh);
        foreach(var material in owned)Destroy(material);
    }
}
