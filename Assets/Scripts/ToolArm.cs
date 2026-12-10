using UnityEngine;
using UnityEngine.Rendering;

// The player wears a twill work jacket. The garment follows the wrist socket and
// wraps around the bent elbow; its roll never drives the hand or the tool.
[DefaultExecutionOrder(110)]
public sealed class ToolArm : MonoBehaviour
{
    const int Sides = 28, Rings = 29, Stride = Sides + 1;
    static Material twill;
    // Rows contain longitudinal station and 28 measured radii around the human arm.
    static float[] pattern;
    Transform palm, torso;
    Vector3 cuff, shoulder;
    int side;
    bool seated;
    Mesh mesh;
    readonly Vector3[] centers = new Vector3[Rings];
    readonly Vector2[] section = new Vector2[Stride];
    readonly float[] ripples = new float[Stride*Rings];
    readonly Vector3[] vertices = new Vector3[Stride*Rings], normals = new Vector3[Stride*Rings];

    public void Bind(Transform hand,Vector3 wrist,Transform body,Vector3 socket,int handedness,bool isSeated)
    {
        palm=hand; cuff=wrist; torso=body; shoulder=socket; side=handedness; seated=isSeated;
        if(pattern==null)
        {
            var bytes=Resources.Load<TextAsset>("Models/Equipment/ArmPattern").bytes;
            pattern=new float[bytes.Length/sizeof(float)];
            System.Buffer.BlockCopy(bytes,0,pattern,0,bytes.Length);
        }
        if(twill==null)
        {
            twill=new Material(Shader.Find("TouchGrass/Equipment")){name="Work jacket twill"};
            twill.SetColor("_Color", new Color(.23f,.27f,.26f)); twill.SetFloat("_Garment",1); twill.SetFloat("_Weave",1);
        }
        mesh=new Mesh{name="Tailored sleeve"};mesh.MarkDynamic();
        var uv=new Vector2[vertices.Length];
        var indices=new int[(Rings-1)*Sides*6];
        for(int j=0;j<=Sides;j++)
        {
            float a=j*2*Mathf.PI/Sides;
            section[j]=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
            for(int i=0;i<Rings;i++)
            {
                int k=i*Stride+j;
                uv[k]=new Vector2(j/(float)Sides,pattern[i*Stride]);
                float ripple = i<12 ? 0f : .037f;
                ripples[k]=1+ripple*Mathf.Sin(i*2.42f+2f*Mathf.Cos(a+.32f*i));
            }
        }
        for(int i=0,k=0;i<Rings-1;i++)
        for(int j=0;j<Sides;j++)
        {
            int a=i*Stride+j;
            indices[k++]=a; indices[k++]=a+1; indices[k++]=a+Stride;
            indices[k++]=a+1; indices[k++]=a+Stride+1; indices[k++]=a+Stride;
        }
        mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=indices;
        gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=twill;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        LateUpdate();
    }

    void LateUpdate()
    {
        if(palm==null) return;
        Vector3 w=transform.InverseTransformPoint(palm.TransformPoint(cuff));
        Vector3 s=transform.InverseTransformPoint(torso.TransformPoint(shoulder));
        var span=w-s;
        float length=Mathf.Max(span.magnitude,.001f);
        var direction=span/length;
        var pole=transform.InverseTransformDirection(torso.TransformDirection(new Vector3(side*.68f,-1f,-.28f)));
        var wristAxis=transform.InverseTransformDirection(-palm.forward);
        var preferredElbow=w+wristAxis*.275f;
        Vector3 e;
        if (seated)
        {
            // Brace each elbow alongside the seat. The wrist follows the rim while the
            // elbow travels only slightly with it, including when steering through centre.
            var wristInSeat = torso.InverseTransformPoint(palm.TransformPoint(cuff));
            var rest = new Vector3(side*.31f,.935f,-.055f);
            var travel = wristInSeat - new Vector3(side*.19f,1.04f,.30f);
            var hint = rest + Vector3.Scale(travel,new Vector3(.23f,.32f,.24f));
            e = transform.InverseTransformPoint(torso.TransformPoint(hint));
        }
        else
        {
            var bend=Vector3.ProjectOnPlane(preferredElbow-s+pole*.075f,direction).normalized;
            float upper=Mathf.Max(.305f,length*.49f),fore=Mathf.Max(.278f,length*.52f);
            float along=Mathf.Clamp((length*length+upper*upper-fore*fore)/(2f*length),0,upper);
            e=s+direction*along+bend*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
        }
        var outOfCuff=Vector3.Slerp(wristAxis,(e-w).normalized,.51f).normalized;
        for(int i=0;i<Rings;i++)
        {
            float t=pattern[i*Stride];
            if(t<.16f)
            {
                var transition=Vector3.Lerp(w,e,.16f);
                float u=t/.16f;
                var startControl=w+outOfCuff*(transition-w).magnitude*.42f;
                centers[i]=Vector3.Lerp(Vector3.Lerp(w,startControl,u),Vector3.Lerp(startControl,transition,u),u);
            }
            else if(t<.88f) centers[i]=Vector3.Lerp(w,e,t);
            else if(t<1.16f)
            {
                float u=(t-.88f)/.28f;
                var a=Vector3.Lerp(w,e,.88f);
                var b=Vector3.Lerp(e,s,.16f);
                centers[i]=Vector3.Lerp(Vector3.Lerp(a,e,u),Vector3.Lerp(e,b,u),u);
            }
            else centers[i]=Vector3.Lerp(e,s,t-1);
        }
        Vector3 lateral=transform.InverseTransformDirection(palm.right);
        for(int i=0;i<Rings;i++)
        {
            Vector3 axis=(centers[Mathf.Min(i+1,Rings-1)]-centers[Mathf.Max(0,i-1)]).normalized;
            lateral=Vector3.ProjectOnPlane(lateral,axis).normalized;
            if(lateral.sqrMagnitude<.01f) lateral=Vector3.Cross(axis,Mathf.Abs(axis.y)<.9f?Vector3.up:Vector3.right).normalized;
            var depth=Vector3.Cross(axis,lateral);
            for(int j=0;j<=Sides;j++)
            {
                int k=i*Stride+j;
                float t=pattern[i*Stride];
                int radialIndex=side>0 ? j%Sides : (Sides+Sides/2-j)%Sides;
                float measured=pattern[i*Stride+1+radialIndex];
                // Inside the glove opening, taper to the cuff and then follow the scanned radius
                // and ulna. The three expanded stations are the rolled edge of the shirt.
                float cuffFit=Mathf.Lerp(.80f,1f,Mathf.Clamp01(t/.12f));
                float cloth=t<.72f ? 1f : t<.75f ? 1.10f : t<.78f ? 1.18f : t<.81f ? 1.09f : t<.84f ? 1.16f : 1.10f;
                var radial=section[j].x*lateral+section[j].y*depth;
                vertices[k]=centers[i]+radial*measured*cuffFit*cloth*ripples[k];

            }
        }
        for(int i=0;i<Rings;i++)
        for(int j=0;j<=Sides;j++)
        {
            var around=vertices[i*Stride+(j+1)%Sides]-vertices[i*Stride+(j+Sides-1)%Sides];
            var longitudinal=vertices[Mathf.Min(Rings-1,i+1)*Stride+j]-vertices[Mathf.Max(0,i-1)*Stride+j];
            normals[i*Stride+j]=Vector3.Cross(around,longitudinal).normalized;
        }
        mesh.vertices=vertices;mesh.normals=normals;mesh.RecalculateBounds();
    }
    void OnDestroy(){if(mesh!=null)Destroy(mesh);}
}

