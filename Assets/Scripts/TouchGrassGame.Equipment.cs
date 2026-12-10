using UnityEngine;
using UnityEngine.Rendering;

public partial class TouchGrassGame
{
    static readonly string[] Equipment = { "Held_tweezers", "Held_nail_scissors", "Held_shears", "Scythe", "Push", "Rider", "Held_drone", "Held_laser", "Held_button" };
    // Metres in bind-pose hand coordinates (wrist origin, +Z along the metacarpals).
    static readonly Vector3 BarCenter = new Vector3(0,-.035f,.089f);
    static readonly Vector3 Wrist = new Vector3(.001f,-.001f,.004f);
    static readonly System.Collections.Generic.Dictionary<Material,Material> finishes = new System.Collections.Generic.Dictionary<Material,Material>();
    static readonly Vector3 WheelUp = new Vector3(0,.63f,.78f).normalized;
    static readonly Vector3 SteeringAxis = new Vector3(0,.78f,-.63f).normalized;
    SkinnedMeshRenderer[] actuators;
    Transform steering;
    readonly Transform[] mowerWheels = new Transform[4];
    Vector3 lastMachinePosition;
    float wheelTravel, steeringAngle, rideVelocity, controlPress;

    GameObject EquipmentModel(string asset, Transform parent)
    {
        var prefab = Resources.Load<GameObject>("Models/Equipment/" + asset);
        if (prefab == null) return null;
        var model = Instantiate(prefab,parent,false);
        model.name = asset;
        foreach (var renderer in model.GetComponentsInChildren<Renderer>())
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var mats=renderer.sharedMaterials;
            for(int i=0;i<mats.Length;i++)
            {
                var original=mats[i];
                if (!finishes.TryGetValue(original,out var finish))
                {
                    finish=new Material(Shader.Find("TouchGrass/Equipment")){name=original.name};
                    var albedo = original.GetTexture("baseColorTexture");
                    if (albedo != null) finish.mainTexture = albedo;
                    finish.SetColor("_Color",original.GetColor("baseColorFactor").linear);
                    finish.SetFloat("_Smoothness",1f-original.GetFloat("roughnessFactor"));
                    finish.SetFloat("_Grain",original.name=="wood" ? 1f : 0f);
                    finish.SetFloat("_Weave",original.name=="canvas" || original.name=="wristband" ? 1f : 0f);
                    finishes[original]=finish;
                }
                mats[i]=finish;
            }
            renderer.sharedMaterials=mats;
            if(parent==handRoot || parent.IsChildOf(handRoot)) MarkHandheld(renderer);
        }
        return model;
    }

    static MaterialPropertyBlock handheldProperties;

    static void MarkHandheld(Renderer renderer)
    {
        if(handheldProperties==null) handheldProperties=new MaterialPropertyBlock();
        handheldProperties.SetFloat("_InHand",1);
        renderer.SetPropertyBlock(handheldProperties);
    }

    bool SpawnToolModel()
    {
        bool vehicle = toolTier == 4 || toolTier == 5;
        var root = vehicle ? bodyRoot : handRoot;
        actuators = null;
        steering = null;
        System.Array.Clear(mowerWheels,0,mowerWheels.Length);
        wheelTravel = steeringAngle = rideVelocity = controlPress = 0;
        lastMachinePosition = cc.transform.position;
        var item = EquipmentModel(Equipment[toolTier], root);
        if (item == null) return false;
        actuators = item.GetComponentsInChildren<SkinnedMeshRenderer>();
        if (toolTier < 3 || toolTier > 5)
        {
            PoseHeld(item.transform);
            return true;
        }
        if (vehicle)
        {
            foreach (var part in item.GetComponentsInChildren<Transform>())
            {
                switch (part.name)
                {
                    case "Steering": steering = part; break;
                    case "WheelFL": mowerWheels[0] = part; break;
                    case "WheelFR": mowerWheels[1] = part; break;
                    case "WheelBL": mowerWheels[2] = part; break;
                    case "WheelBR": mowerWheels[3] = part; break;
                }
            }
        }
        FitMachineHand(item.transform,-1);
        FitMachineHand(item.transform,1);
        return true;
    }

    void PoseHeld(Transform held)
    {
        // View the back of the working hand, with the thumb on its radial side.
        Vector3 wrist = new Vector3(.185f,-.137f,.315f);
        Vector3 view = new Vector3(-.77f,.57f,-.30f);
        Vector3 tip = new Vector3(-.28f,.16f,.94f);
        if(toolTier==1) {view=new Vector3(-.48f,.83f,-.28f);tip=new Vector3(-.28f,.26f,.93f);}
        if(toolTier==6) {wrist=new Vector3(.216f,-.108f,.36f);view=new Vector3(-.53336f,-.68594f,-.48869f);tip=new Vector3(-.931f,.026f,.364f);}
        if(toolTier==2) {wrist=new Vector3(.16f,-.153f,.32f);view=new Vector3(.12f,.90f,-.42f);tip=new Vector3(-.66f,.08f,.75f);}
        if(toolTier==7) {view=new Vector3(-.73f,.60f,-.33f);tip=Vector3.forward;}
        if(toolTier==8) {view=new Vector3(-.37f,.87f,-.32f);tip=Vector3.forward;}
        var rotation=Quaternion.LookRotation(-wrist,toolTier == 6 ? new Vector3(-.50f,.86f,0) : new Vector3(-.86f,.5f,0))*Quaternion.Inverse(Quaternion.LookRotation(view,tip));
        held.SetLocalPositionAndRotation(wrist-HandBase,rotation);
        AddWorkSleeve(handRoot,held,Wrist,1,false);
    }

    void FitMachineHand(Transform model, int side)
    {
        bool rider = toolTier == 5;
        bool vehicle = toolTier >= 4;
        Transform armRoot = vehicle ? bodyRoot : handRoot;
        Transform parent = rider && steering != null ? steering : model;
        Vector3 point, axis, wristDirection;
        if (toolTier == 3)
        {
            bool right = side > 0;
            Vector3 start = right ? new Vector3(.052f,-.10f,.02f) : new Vector3(-.193f,-.10f,.30f);
            Vector3 end = right ? new Vector3(.145f,.005f,.004f) : new Vector3(-.346f,-.014f,.295f);
            point = Vector3.Lerp(start,end,.65f);
            axis = (end-start).normalized * side;
            wristDirection = new Vector3(.18f * side,-.44f,-1f);
        }
        else if (rider)
        {
            float a = (side > 0 ? 36f : 144f)*Mathf.Deg2Rad;
            point = .205f*(Vector3.right*Mathf.Cos(a)+WheelUp*Mathf.Sin(a));
            axis = (Vector3.right*Mathf.Sin(a)-WheelUp*Mathf.Cos(a)).normalized;
            wristDirection = new Vector3(.48f*side,-.65f,-1f);
            if (steering == null) point += new Vector3(0,1.035f,.275f);
        }
        else
        {
            point = new Vector3(side*.172f,1.145f,.49f);
            axis = Vector3.right;
            wristDirection = new Vector3(.24f*side,.32f,-1f);
        }
        // Roll is authored on the grip. Solving the elbow must never spin the wrist around the bar.
        var forward=Vector3.ProjectOnPlane(-wristDirection,axis).normalized;
        var rotation=Quaternion.LookRotation(forward,Vector3.Cross(forward,axis));
        if(rider)
        {
            // The heel of each hand is on the outer face; the thumb hooks over the inner rim.
            Vector3 radial=new Vector3(side*.809f,.370f,.459f);
            var knuckles=Vector3.ProjectOnPlane(radial*.74f+SteeringAxis*.74f,axis).normalized;
            rotation=Quaternion.LookRotation(Vector3.Cross(axis,knuckles),knuckles) * Quaternion.Inverse(Quaternion.FromToRotation(Vector3.right,new Vector3(1f,0,-.45f*side).normalized));
        }
        var glove=EquipmentModel(rider ? "GripWheel" : vehicle ? "GripBar" : "GripNib",parent);
        if(glove==null)return;
        glove.name=side>0 ? "Right glove" : "Left glove";
        var scale=new Vector3(side,1,1);
        glove.transform.localScale=scale;
        glove.transform.SetLocalPositionAndRotation(point-rotation*Vector3.Scale(scale,BarCenter),rotation);
        AddWorkSleeve(armRoot,glove.transform,Wrist,side,vehicle);
    }

    void AddWorkSleeve(Transform root,Transform glove,Vector3 cuff,int side,bool vehicle)
    {
        var sleeve = new GameObject(side > 0 ? "Right jacket sleeve" : "Left jacket sleeve");
        sleeve.transform.SetParent(root,false);
        var shoulder = vehicle ? new Vector3(.205f*side,toolTier == 5 ? 1.22f : 1.405f,toolTier == 5 ? -.31f : -.04f)
                               : new Vector3(side*.20f,-.205f,-.075f);
        sleeve.AddComponent<ToolArm>().Bind(glove,cuff,vehicle ? cc.transform : cam.transform,shoulder,side,toolTier == 5);
        if(!vehicle) MarkHandheld(sleeve.GetComponent<Renderer>());
    }

    Vector3 EyePosition => toolTier == 5 ? new Vector3(0f,1.53f,-.24f) : new Vector3(0f,1.65f,0f);

    void ActuateEquipment(float dt,float closure)
    {
        if (actuators == null || actuators.Length == 0) return;
        float target = toolTier < 3 ? closure : toolTier == 6 ? (In.Fire() ? 1f : 0f) : toolKick;
        controlPress = toolTier < 3 || target > controlPress ? target : Mathf.MoveTowards(controlPress,target,dt*5f);
        foreach (var r in actuators)
            if (r.sharedMesh.blendShapeCount > 0) r.SetBlendShapeWeight(0,Mathf.Clamp01(controlPress)*r.sharedMesh.GetBlendShapeFrameWeight(0,0));
    }

    // Local centres of the cutting decks in Push.glb and Rider.glb.
    Vector3 BladeHub => new Vector3(0f, .14f, toolTier == 5 ? .40f : 1.37f);
    Pose lastMowerCutPose;
    int lastMowerInputFrame = -2;

    int CutUnderDeck(float radius, int limit)
    {
        var current = new Pose(bodyRoot.position, bodyRoot.rotation);
        var previous = lastMowerCutPose;
        lastMowerCutPose = current;
        var hub = BladeHub;
        var from = previous.position + previous.rotation * hub;
        // On tight turns the blade hub travels around the driver. Follow that arc
        // between cut ticks, including during reversing and turning on the spot.
        int steps = Mathf.Max(1, Mathf.CeilToInt(Quaternion.Angle(previous.rotation, current.rotation) / 12f));
        int removed = 0;
        for (int i = 1; i <= steps && removed < limit; i++)
        {
            float t = i / (float)steps;
            var to = Vector3.Lerp(previous.position, current.position, t)
                + Quaternion.Slerp(previous.rotation, current.rotation, t) * hub;
            var pass = new GroundSegment(from, to);
            removed += field.Remove(pass, radius, limit - removed);
            CollectFinds(pass, radius);
            CollectGold(pass, radius);
            from = to;
        }
        return removed;
    }

    void AnimateMower(float dt,float equip)
    {
        if (toolTier != 4 && toolTier != 5) return;
        bool ride = toolTier==5;
        var player = cc.transform;
        var p = player.position;
        float distance = Vector3.Dot(p-lastMachinePosition,player.forward);
        lastMachinePosition = p;
        if (Mathf.Abs(distance)<2f) wheelTravel += distance;
        float steer = Mathf.Clamp(turnLean*2.3f + (ride ? In.Move().x*27f : 0f),-35f,35f);
        steeringAngle = Mathf.Lerp(steeringAngle,steer,1f-Mathf.Exp(-8f*dt));
        if (steering != null) steering.localRotation=Quaternion.AngleAxis(-steeringAngle*.83f,SteeringAxis);
        for(int i=0;i<mowerWheels.Length;i++)
        {
            var wheel=mowerWheels[i];
            if(wheel==null) continue;
            float radius = ride ? (i<2 ? .19f : .27f) : (i<2 ? .15f : .18f);
            wheel.localRotation = Quaternion.Euler(0,ride && i<2 ? steeringAngle*.65f : 0,0)*Quaternion.AngleAxis(wheelTravel/radius*Mathf.Rad2Deg,Vector3.right);
        }
        var f=player.forward*.75f;
        var rgt=player.right*.45f;
        var forwardSlope=(H(p.x+f.x,p.z+f.z)-H(p.x-f.x,p.z-f.z))/1.5f;
        var rightSlope=(H(p.x+rgt.x,p.z+rgt.z)-H(p.x-rgt.x,p.z-rgt.z))/.9f;
        var slope=Quaternion.Euler(-Mathf.Atan(forwardSlope)*Mathf.Rad2Deg,0,Mathf.Atan(rightSlope)*Mathf.Rad2Deg);
        bodyRoot.localRotation=Quaternion.Slerp(bodyRoot.localRotation,slope,1-Mathf.Exp(-12f*dt));
        float vibration=mowing ? .0025f : .0006f;
        bodyRoot.localPosition=new Vector3(0,H(p.x,p.z)-p.y+Mathf.Sin(Time.time*48f)*vibration-.55f*equip,0);
    }
}

