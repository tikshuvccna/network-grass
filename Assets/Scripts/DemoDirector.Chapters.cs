using System;
using System.Collections;
using System.IO;
using UnityEngine;

// Continuous item coverage. Start this director with a fresh output directory in Play Mode.
public partial class DemoDirector
{
    public bool itemSeries;
#if UNITY_EDITOR
    public string movieEncoder;
    public bool flipMovie;
    NativeChapterMovie chapterMovie;
#endif
    string chapterRoot;
    int chapter, lastProgressFrame;
    string activity="approach";
    Transform swarm;

    long cashBeforeSale;
    int initialGrass, sales;
    float walked;
    Vector3 lastPosition;
    StreamWriter trace;
    const int FilmRate = 30;
    static readonly Vector2 Approach = new Vector2(7,-43);
    // Negative entries are the already-owned starter items. All others are actual shop rows.
    static readonly int[] Rows = { -1,-1,-1,-1, 1,0,3,1,0,2,3,1,0,2,1,0,1,0,2,1,0,3,2,1,0,0 };
    static readonly string[] Slugs = { "tweezers","pocket","loose-grass","sneakers","plastic-bag","nail-scissors","running-shoes","sack","garden-shears","hay-bales","roller-skates","wheelbarrow","scythe","organic-smoothie","trailer","push-mower","truck","ride-on-mower","grass-nft","cargo-zeppelin","drone-swarm","jet-boots","grass-memecoin","pocket-dimension","orbital-laser","black-hole","last-tuft" };
    static readonly Vector2[] Plots = {
        new Vector2(-4,-44),new Vector2(12,-42),new Vector2(-12,-36),new Vector2(18,-32),
        new Vector2(8,-38),new Vector2(-15,-33),new Vector2(20,-22),new Vector2(-25,-26),
        new Vector2(-16,-14),new Vector2(22,-18),new Vector2(-34,-10),new Vector2(29,-16),
        new Vector2(-32,0),new Vector2(14,1),new Vector2(-46,5),new Vector2(25,8),
        new Vector2(-35,14),new Vector2(27,29),new Vector2(-34,34),new Vector2(12,40),
        new Vector2(-54,18),new Vector2(-18,43),new Vector2(28,20),new Vector2(-47,37),new Vector2(-8,38)
    };
    static Vector2 XZ(Vector3 p) => new Vector2(p.x,p.z);
    static Vector3 Ground(Vector2 p) => new Vector3(p.x,TouchGrassGame.H(p.x,p.y),p.y);

    void BeginTake()
    {
        outDir=Path.Combine(chapterRoot,(chapter+1).ToString("D2")+"-"+Slugs[chapter]);
        Directory.CreateDirectory(outDir);
        if (File.Exists(Path.Combine(outDir,"f_00000.jpg"))) throw new IOException("Take already exists: "+outDir);
        frames=0; audio.Clear();log.Clear();sales=0;walked=0;lastPosition=player.position;
        activity="approach";initialGrass=g.field.Remaining; lastProgressFrame=-1;
        trace=new StreamWriter(Path.Combine(outDir,"trace.tsv"));
        trace.WriteLine("frame\tx\tz\tpitch\ttool\tbag\tmoney\tremaining\tyaw\tactivity\tvisibleDrones\tshop\tfire");
#if UNITY_EDITOR
        if (!string.IsNullOrWhiteSpace(movieEncoder))
            chapterMovie=new NativeChapterMovie(outDir,movieEncoder,FilmRate,flipMovie);
#endif
        AudioRenderer.Start(); recording=true;StartCoroutine(Capture());
    }

    IEnumerator EndTake()
    {
        fire=false;move=0;sprint=false;
        recording=false;
#if UNITY_EDITOR
        chapterMovie?.Dispose();chapterMovie=null;
#endif
        yield return null;
        trace.Dispose();trace=null;AudioRenderer.Stop();
        WriteWav(Path.Combine(outDir,"sound.wav"));
        log.Add("frames="+frames+" rate="+FilmRate+" removed="+(initialGrass-g.field.Remaining)+" distance="+walked.ToString("F1",System.Globalization.CultureInfo.InvariantCulture)+" sales="+sales+" remaining="+g.field.Remaining+" finished="+g.finished);
        File.WriteAllLines(Path.Combine(outDir,"complete.txt"),log);
    }

    void TraceFrame()
    {
        if (!itemSeries || !recording || trace==null) return;
        walked+=Vector2.Distance(XZ(player.position),XZ(lastPosition));lastPosition=player.position;
        if(frames%FilmRate!=0 || frames==lastProgressFrame) return;
        lastProgressFrame=frames;
        int inView=0;
        if(g.toolTier==6)
        {
            if(swarm==null)swarm=GameObject.Find("Drones")?.transform;
            if(swarm!=null)
            {
                Camera eye=camT.GetComponent<Camera>();
                foreach(Transform drone in swarm)
                {
                    var uv=eye.WorldToViewportPoint(drone.position);
                    if(uv.z>0 && uv.x>.06f && uv.x<.94f && uv.y>.12f && uv.y<.92f)inView++;
                }
            }
        }
        trace.WriteLine(FormattableString.Invariant($"{frames}\t{player.position.x:F2}\t{player.position.z:F2}\t{camT.localEulerAngles.x:F1}\t{g.toolTier}\t{g.carried}\t{g.money}\t{g.field.Remaining}\t{player.eulerAngles.y:F1}\t{activity}\t{inView}\t{g.shopOpen}\t{fire}"));trace.Flush();
    }

    long NextPrice(int row)
    {
        switch(row) {
            case 0:return TouchGrassGame.Tools[g.PurchasedToolTier+1].price;
            case 1:return TouchGrassGame.Packs[g.packTier+1].price;
            case 2:return TouchGrassGame.Values[g.valueTier+1].price;
            default:return TouchGrassGame.Shoes[g.shoeTier+1].price;
        }
    }

    IEnumerator Visit(bool buy)
    {
        activity=buy?"purchase":"sale";
        int load=g.carried;cashBeforeSale=g.money;
        var here=XZ(player.position);
        float returnSpeed=Mathf.Min(1f,(g.toolTier==5?5.4f:6.4f)/g.MoveSpeed);
        if(!buy && Vector2.Distance(here,StallSpot)>39f)
        {
            var axis=(StallSpot-here).normalized;
            var side=new Vector2(axis.y,-axis.x);
            var mid=Vector2.Lerp(here,StallSpot,.55f)+side*(6.5f*Mathf.Sin(chapter*1.7f+sales*.85f));
            yield return WalkTo(mid,6f,returnSpeed,false,false,2.5f,38);
        }
        yield return WalkTo(StallSpot,8,returnSpeed,false,false,1.2f,55);
        yield return Face(new Vector2(StallPos.x,StallPos.z),-5);
        if(!buy && g.carried>0)
        {
            // A tiny pocket can fill before the player has crossed the stall trigger boundary.
            // The ordinary interact input sells that load at the counter as well.
            pUse=true;yield return Hold(.7f);
            if(g.shopOpen){pUse=true;yield return Hold(.55f);}
        }
        if (load>0 && g.money>cashBeforeSale) sales++;
        if(!buy){yield return Hold(.85f);yield break;}
        yield return BuyChapterItem();
    }

    IEnumerator BuyChapterItem()
    {
        pUse=true;yield return Hold(1.35f);
        if(!g.shopOpen)throw new InvalidOperationException("Could not reach the shop in "+Slugs[chapter]);
        long before=g.money;int row=Rows[chapter];long price=NextPrice(row);
        if(!g.TryBuy(row))throw new InvalidOperationException("Purchase failed in "+Slugs[chapter]);
        log.Add("purchase="+Slugs[chapter]+" row="+row+" price="+price+" debit="+(before-g.money));
        yield return Hold(1.05f);pUse=true;yield return Hold(.75f);
    }

    IEnumerator LookAtGround(Vector3 target,float tolerance=1.1f)
    {
        for(int i=0;i<260;i++)
        {
            var d=target-camT.position;
            tgtYaw=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
            tgtPitch=Mathf.Clamp(-Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg,-83,83);
            if(Vector3.Angle(camT.forward,d)<tolerance)break;
            yield return null;
        }
    }

    static Vector2 Direction(float yaw)
    {
        float a=yaw*Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(a),Mathf.Cos(a));
    }

    readonly System.Collections.Generic.List<Vector2> trail=new System.Collections.Generic.List<Vector2>();
    Vector2 TrailPoint(Vector2 start,float heading,float bend,float distance,float length)
    {
        // Integral of a heading which changes steadily along a circular arc.
        float turnRate=bend*Mathf.Deg2Rad/length;
        if(Mathf.Abs(turnRate)<.0001f)return start+Direction(heading)*distance;
        float a=heading*Mathf.Deg2Rad, b=a+distance*turnRate;
        return start+new Vector2(Mathf.Cos(a)-Mathf.Cos(b),Mathf.Sin(b)-Mathf.Sin(a))/turnRate;
    }

    void ChoosePass(Vector2 start,int leg,int tier,out float heading,out float bend,out float length)
    {
        bool wide=tier==6;
        float yaw=player.eulerAngles.y,best=float.NegativeInfinity;
        heading=yaw;bend=0;
        length=tier<3?18f:tier==3?30f:wide?39f:52f;
        float wanted=21f+Mathf.Repeat(29f*chapter+leg*52f,142f)-71f;
        for(int h=-6;h<=6;h++)
        for(int arc=-1;arc<=1;arc++)
        {
            float candidate=yaw+h*26f,curve=arc*(wide?36f:44f);
            float score=0;
            for(int step=1;step<=8;step++)
            {
                var q=TrailPoint(start,candidate,curve,length*step/8f,length);
                var forward=Direction(candidate+curve*step/8f);
                var across=new Vector2(forward.y,-forward.x);
                int samples=wide?3:1;
                float cover=0;
                for(int k=0;k<samples;k++)
                {
                    var work=q+across*((k-(samples-1)*.5f)*3.7f);
                    cover+=g.field.CountWithin(Ground(work),.85f,83)/83f;
                }
                score+=cover/samples;
                foreach(var old in trail)
                    if((old-q).sqrMagnitude<(wide?90:16)){score-=.76f;break;}
                if(Mathf.Pow((q.x-GrassField.Cx)/(GrassField.Rx-3),4)+Mathf.Pow((q.y-GrassField.Cz)/(GrassField.Rz-3),4)>.99f)score-=2f;
                if(Vector2.Distance(q,StallSpot)<6)score-=1.5f;
            }
            score-=Mathf.Abs(h*26f)*.011f;
            score-=Mathf.Abs(Mathf.DeltaAngle(candidate,wanted))*.0028f;
            score+=.29f*Mathf.Sin((leg+1)*1.9f+arc+chapter*.7f+h*.48f);
            if(score>best){best=score;heading=candidate;bend=curve;}
        }
    }

    float SightPitch(Vector2 direction,float ahead,float above)
    {
        var p=Ground(XZ(player.position)+direction*ahead);
        return Mathf.Atan2(camT.position.y-p.y-above,ahead)*Mathf.Rad2Deg;
    }

    // An arm's-length tool needs independent footwork: step round a clump while
    // keeping it in view, then start the walk away as the eyes find the next patch.
    bool tweezerFootwork;
    public bool openingTakeOnly;
    public bool plasticBagTakeOnly;
    public int singleShopChapter=-1;
    Vector2 worldStep, stepVelocity, eyeVelocity;

    void AimAtPoint(Vector3 point)
    {
        var ray=point-camT.position;
        tgtYaw=Mathf.Atan2(ray.x,ray.z)*Mathf.Rad2Deg;
        tgtPitch=-Mathf.Atan2(ray.y,new Vector2(ray.x,ray.z).magnitude)*Mathf.Rad2Deg;
    }

    void TweezerInput()
    {
        float dt=Time.deltaTime;
        float yaw=player.eulerAngles.y,pitch=Mathf.DeltaAngle(0f,camT.localEulerAngles.x);
        float dx=Mathf.DeltaAngle(yaw,tgtYaw??yaw),dy=(tgtPitch??pitch)-pitch;
        float settle=.24f+.0027f*Mathf.Abs(dx);
        float y=Mathf.SmoothDampAngle(yaw,yaw+dx,ref eyeVelocity.x,settle,Mathf.Infinity,dt);
        float p=Mathf.SmoothDamp(pitch,pitch+dy,ref eyeVelocity.y,.25f+.002f*Mathf.Abs(dy),Mathf.Infinity,dt);
        In.simLook=new Vector2(Mathf.DeltaAngle(yaw,y),pitch-p);
        var forward=Direction(y);
        var right=new Vector2(forward.y,-forward.x);
        In.simMove=new Vector2(Vector2.Dot(stepVelocity,right),Vector2.Dot(stepVelocity,forward))/g.MoveSpeed;
    }

    IEnumerator StepToPatch(Vector2 goal,float bow,int trip,Vector3? interest=null)
    {
        var start=XZ(player.position);
        var line=goal-start;
        float length=line.magnitude;
        if(length<.45f)yield break;
        var normal=new Vector2(line.y,-line.x).normalized;
        var control=(start+goal)*.5f+normal*bow;
        float progress=0;
        for(float elapsed=0;elapsed<length+9f;elapsed+=Time.deltaTime)
        {
            var pos=XZ(player.position);
            float remain=Vector2.Distance(pos,goal);
            if(remain<.52f)break;
            // Advance the guide by actual progress along the curve, independent of camera yaw.
            var tangent=Vector2.Lerp(control-start,goal-control,progress).normalized;
            var curve=Vector2.Lerp(Vector2.Lerp(start,control,progress),Vector2.Lerp(control,goal,progress),progress);
            progress=Mathf.Clamp01(progress+Mathf.Max(0,Vector2.Dot(pos-curve,tangent))/
                                  Mathf.Max(1f,2f*Vector2.Lerp(control-start,goal-control,progress).magnitude));
            float lead=Mathf.Clamp01(progress+2.7f/length);
            var waypoint=Vector2.Lerp(Vector2.Lerp(start,control,lead),Vector2.Lerp(control,goal,lead),lead);
            var walk=(waypoint-pos).normalized;
            float pace=(2.87f+.26f*Mathf.Sin(progress*4.4f+trip)) * Mathf.Lerp(.47f,1f,Mathf.SmoothStep(0,1,remain/3f));
            worldStep=walk*pace;
            stepVelocity=Vector2.MoveTowards(stepVelocity,worldStep,Time.deltaTime*5.8f);
            float glance=Mathf.Sin(progress*Mathf.PI)*Mathf.Sin(trip*1.8f+progress*3f);
            var look=Ground(pos+walk*Mathf.Min(13f,remain+3f)+normal*glance*2.15f)+Vector3.up*(.95f+.35f*glance);
            if(interest.HasValue)
            {
                float notice=1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.1f,7.5f,remain));
                look=Vector3.Lerp(look,interest.Value,notice);
            }
            AimAtPoint(look);
            yield return null;
        }
    }

    IEnumerator GatherClump(Vector2 patch,Vector2 facing,int count)
    {
        activity="harvest";
        var side=new Vector2(facing.y,-facing.x);
        var stand=patch-facing*1.24f;
        yield return StepToPatch(stand,Vector2.Distance(XZ(player.position),stand)>6f?3.3f:.55f,count,Ground(patch));
        int targetLoad=g.carried+count;
        for(int attempt=0;g.carried<targetLoad && attempt<count+12;attempt++)
        {
            var pp=XZ(player.position);
            var probe=pp+facing*(1.18f+.18f*Mathf.Cos(attempt*1.4f))+side*(.34f*Mathf.Sin(attempt*1.91f));
            var blade=Ground(probe);
            // NearestBlade searches live cells. Stay in reach if the nearest cell
            // straddles a different cluster from the clump under the reticle.
            if(g.field.NearestBlade(blade,1,0,out var real) && (XZ(real)-probe).sqrMagnitude<.22f)blade=real;
            float wait=.22f+.22f*Mathf.Abs(Mathf.Sin(attempt*1.71f+count));
            for(float t=0;t<1.8f;t+=Time.deltaTime)
            {
                stepVelocity=Vector2.MoveTowards(stepVelocity,Vector2.zero,Time.deltaTime*6.1f);
                AimAtPoint(blade);
                if(t>=wait && Vector3.Angle(camT.forward,blade-camT.position)<2.0f)break;
                yield return null;
            }
            int before=g.carried;
            fire=true;
            for(int f=0;f<9 && g.carried==before;f++)yield return null;
            fire=false;
            yield return Hold(.11f+.1f*Mathf.Abs(Mathf.Cos(attempt*1.21f)));
        }
        if(g.carried!=targetLoad)throw new InvalidOperationException("Tweezer clump out of reach");
    }

    IEnumerator OpeningTweezers()
    {
        Vector2[] sites={new Vector2(11,-38),new Vector2(-8,-42),new Vector2(19,-30),
                         new Vector2(-15,-34),new Vector2(12,-23)};
        tweezerFootwork=true;
        for(int trip=0;trip<sites.Length;trip++)
        {
            var heading=(sites[trip]-XZ(player.position)).normalized;
            var side=new Vector2(heading.y,-heading.x)*(trip%2==0?1f:-1f);
            int first=3+trip%3;
            yield return GatherClump(sites[trip],heading,first);
            var next=sites[trip]+heading*(1.8f+.4f*trip)+side*(2.9f+.6f*(trip%3));
            yield return GatherClump(next,(heading*.4f+side).normalized,10-first);
            activity="sale";
            long before=g.money;
            var counter=new Vector2(StallPos.x,StallPos.z);
            var approach=counter+new Vector2(trip%2==0?3.5f:-3.5f,1.6f);
            yield return StepToPatch(approach,trip%2==0?-4.4f:5.2f,trip,Ground(counter)+Vector3.up*1.45f);
            if(g.carried!=0 || g.money<=before)throw new InvalidOperationException("Pocket did not sell at the stand");
            sales++;
        }
        stepVelocity=Vector2.zero;
        yield return Hold(.55f);
        tweezerFootwork=false;tgtYaw=null;tgtPitch=null;filteredLook=Vector2.zero;
    }


    IEnumerator ApproachSmallToolShop(Vector2 counter,Vector3 sign)
    {
        tweezerFootwork=true;
        activity="purchase";
        yield return StepToPatch(counter+new Vector2(-2.1f,3.1f),2.9f,1,sign);
        stepVelocity=Vector2.zero;
        yield return BuyChapterItem();
    }

    IEnumerator SellSmallToolLoad(Vector2 counter,Vector3 sign,int trip)
    {
        int load=g.carried;
        activity="sale";
        long before=g.money;
        var entry=counter+new Vector2(trip==1?3.2f:-2.9f,2.0f);
        yield return StepToPatch(entry,trip==1?4.1f:-3.5f,trip+4,sign);
        if(g.carried!=0 || g.money<=before)throw new InvalidOperationException("Bag was not sold");
        sales++;
        log.Add("sold bag="+load+" frame="+frames);
    }

    IEnumerator PlasticBagTake()
    {
        var counter=new Vector2(StallPos.x,StallPos.z);
        var sign=Ground(counter)+Vector3.up*1.45f;
        yield return ApproachSmallToolShop(counter,sign);
        // Each entry is a different part of the hillside, worked in a continuous sweep.
        Vector2[][] patches={
            new[]{new Vector2(-4,-45),new Vector2(-8,-43),new Vector2(-12,-39),
                  new Vector2(-11,-35),new Vector2(-7,-33),new Vector2(-3,-34),new Vector2(0,-37)},
            new[]{new Vector2(13,-44),new Vector2(18,-41),new Vector2(23,-36),
                  new Vector2(22,-30),new Vector2(16,-28),new Vector2(12,-31),new Vector2(9,-34)},
            new[]{new Vector2(5,-44),new Vector2(3,-40),new Vector2(0,-39),new Vector2(-4,-40)}
        };
        int[][] handfuls={new[]{6,9,8,11,7,10,9},new[]{7,10,6,9,11,8,9},new[]{6,9,8,9}};
        for(int trip=0;trip<patches.Length;trip++)
        {
            for(int i=0;i<patches[trip].Length;i++)
            {
                var site=patches[trip][i];var direction=(site-XZ(player.position)).normalized;
                yield return GatherClump(site,direction,handfuls[trip][i]);
            }
            yield return SellSmallToolLoad(counter,sign,trip);
        }
        stepVelocity=Vector2.zero;
        yield return Hold(.85f);
        tweezerFootwork=false;tgtYaw=null;tgtPitch=null;filteredLook=Vector2.zero;
    }


    IEnumerator SnipPatch(Vector2 patch,int strokes,int section)
    {
        activity="harvest";
        var facing=(patch-XZ(player.position)).normalized;
        var side=new Vector2(facing.y,-facing.x);
        bool shears=g.toolTier==2;
        float workingDistance=shears?1.64f:1.42f;
        float stepTime=shears?.88f:.61f;
        var stand=patch-facing*(workingDistance+.02f);
        yield return StepToPatch(stand,Vector2.Distance(XZ(player.position),stand)>8f?2.7f:.6f,section,Ground(patch));
        int cap=TouchGrassGame.Packs[g.packTier].cap;
        for(int i=0;i<strokes && g.carried<cap;i++)
        {
            // Take a short step across the clump between snips. The following
            // cut falls on standing blades beside the previous opening.
            var near=XZ(player.position)+facing*workingDistance;
            float handSide=(section%2==0?1f:-1f);
            var blade=Ground(near+side*(.24f*handSide));
            if(g.field.NearestBlade(blade,1,0,out var actual) && Vector2.Distance(XZ(actual),XZ(blade))<.38f)
                blade=actual;
            for(float t=0;t<2.2f;t+=Time.deltaTime)
            {
                stepVelocity=Vector2.MoveTowards(stepVelocity,Vector2.zero,Time.deltaTime*8.5f);
                AimAtPoint(blade);
                if(t>.22f && Vector3.Angle(camT.forward,blade-camT.position)<1.2f)break;
                yield return null;
            }
            int before=g.carried;
            fire=true;
            for(int tick=0;tick<6 && g.carried==before;tick++)yield return null;
            fire=false;
            if(g.carried>before)log.Add("snip frame="+frames+" blades="+(g.carried-before));
            yield return Hold((shears && section==0 && i==0?.65f:.2f)+.12f*Mathf.Abs(Mathf.Sin(section+i*1.3f)));
            if(i+1<strokes && g.carried<cap)
            {
                var wish=(side*handSide+facing*(.28f+.13f*Mathf.Sin(i))).normalized;
                for(float t=0;t<stepTime;t+=Time.deltaTime)
                {
                    stepVelocity=Vector2.MoveTowards(stepVelocity,wish*(shears?1.55f:1.25f),Time.deltaTime*5f);
                    AimAtPoint(Ground(XZ(player.position)+facing*(workingDistance+.06f)+wish*.29f));
                    yield return null;
                }
            }
        }
    }

    IEnumerator HandScissorsTake(bool garden)
    {
        var counter=new Vector2(StallPos.x,StallPos.z);
        var sign=Ground(counter)+Vector3.up*1.45f;
        yield return ApproachSmallToolShop(counter,sign);
        Vector2[][] rows=garden?new[]{
            new[]{new Vector2(-22,-31),new Vector2(-27,-24),new Vector2(-21,-18)},
            new[]{new Vector2(22,-39),new Vector2(31,-31),new Vector2(34,-22)},
            new[]{new Vector2(1,-25),new Vector2(-5,-14),new Vector2(4,-8)}
        }:new[]{
            new[]{new Vector2(20,-32),new Vector2(22,-28),new Vector2(16,-26)},
            new[]{new Vector2(-6,-44),new Vector2(-16,-39),new Vector2(-18,-34)},
            new[]{new Vector2(12,-34),new Vector2(20,-25),new Vector2(22,-20)},
            new[]{new Vector2(-5,-40),new Vector2(-9,-30),new Vector2(-4,-26)}
        };
        for(int trip=0;trip<rows.Length;trip++)
        {
            int cap=TouchGrassGame.Packs[g.packTier].cap;
            for(int j=0;j<rows[trip].Length;j++)
                yield return SnipPatch(rows[trip][j],j==2?10:3+((trip+j)%2),trip*3+j);
            for(int j=0;g.carried<cap;j++)
            {
                if(j==5)throw new InvalidOperationException("Could not fill bag with scissors");
                var next=rows[trip][2]+new Vector2(2.8f*(j+1),2.7f);
                yield return SnipPatch(next,6,trip+j);
            }
            yield return SellSmallToolLoad(counter,sign,trip);
        }
        stepVelocity=Vector2.zero;
        yield return Hold(.85f);
        tweezerFootwork=false;tgtYaw=null;tgtPitch=null;filteredLook=Vector2.zero;
    }


    IEnumerator SackTake()
    {
        var counter=new Vector2(StallPos.x,StallPos.z);
        var sign=Ground(counter)+Vector3.up*1.45f;
        yield return ApproachSmallToolShop(counter,sign);
        // Work across the western slope in one outing, so the HUD shows the
        // additional capacity all the way from the old limit to a full sack.
        Vector2[] hillside={
            new Vector2(-12,-35),new Vector2(-19,-30),new Vector2(-26,-24),
            new Vector2(-32,-18),new Vector2(-34,-11),new Vector2(-26,-6),
            new Vector2(-19,-9),new Vector2(-16,-17),new Vector2(-9,-22),
            new Vector2(-3,-26),new Vector2(3,-31),new Vector2(7,-36)
        };
        int[] strokes={5,6,4,7,5,6,5,7,4,6,7,7};
        int cap=TouchGrassGame.Packs[g.packTier].cap;
        for(int i=0;i<hillside.Length && g.carried<cap;i++)
            yield return SnipPatch(hillside[i],strokes[i],i);
        for(int i=0;g.carried<cap;i++)
        {
            if(i==6)throw new InvalidOperationException("Sack did not reach capacity");
            yield return SnipPatch(hillside[hillside.Length-1]+new Vector2(3*(i+1),2),6,i);
        }
        yield return SellSmallToolLoad(counter,sign,1);
        stepVelocity=Vector2.zero;
        yield return Hold(.95f);
        tweezerFootwork=false;tgtYaw=null;tgtPitch=null;filteredLook=Vector2.zero;
    }

    IEnumerator ScytheSwath(Vector2 start,float heading,float bend,int strokes,int section)
    {
        activity="harvest";
        var initial=Direction(heading);
        yield return StepToPatch(start,section%2==0?3.9f:-3f,section,Ground(start+initial*1.95f));
        int cap=TouchGrassGame.Packs[g.packTier].cap;
        for(int i=0;i<strokes && g.carried<cap;i++)
        {
            var along=Direction(heading+bend*i/Mathf.Max(1,strokes-1));
            var across=new Vector2(along.y,-along.x);
            var here=XZ(player.position);
            var cut=Ground(here+along*1.98f);
            int blades=g.field.CountWithin(cut,1.35f);
            for(int side=-1;side<=1;side+=2)
            {
                var alt=Ground(here+along*1.86f+across*(side*.83f));
                int fresh=g.field.CountWithin(alt,1.35f);
                if(fresh>blades+15){cut=alt;blades=fresh;}
            }
            for(float t=0;t<2.5f;t+=Time.deltaTime)
            {
                stepVelocity=Vector2.MoveTowards(stepVelocity,Vector2.zero,7.4f*Time.deltaTime);
                AimAtPoint(cut);
                if(t>.17f && Vector3.Angle(camT.forward,cut-camT.position)<1.45f)break;
                yield return null;
            }
            if(blades>0)
            {
                int before=g.carried;fire=true;
                for(int tick=0;tick<8 && g.carried==before;tick++)yield return null;
                fire=false;
                if(g.carried>before)log.Add("swing frame="+frames+" blades="+(g.carried-before));
                yield return Hold(i==0 && section==0?.82f:.38f+.15f*Mathf.Abs(Mathf.Sin(i+section)));
            }
            if(g.carried>=cap || i+1==strokes)break;
            float stride=1.55f+.16f*Mathf.Sin(i*1.4f+section);
            for(float t=0;t<stride;t+=Time.deltaTime)
            {
                float phase=t/stride;
                var step=Direction(heading+bend*(i+phase)/Mathf.Max(1,strokes-1));
                stepVelocity=Vector2.MoveTowards(stepVelocity,step*1.75f,5.5f*Time.deltaTime);
                float lift=Mathf.Sin(phase*Mathf.PI);
                var sight=Ground(XZ(player.position)+step*(2.1f+3.5f*lift)+across*(.38f*lift));
                AimAtPoint(sight+Vector3.up*(.30f*lift));
                yield return null;
            }
        }
    }

    IEnumerator ScytheTake()
    {
        var counter=new Vector2(StallPos.x,StallPos.z);
        var sign=Ground(counter)+Vector3.up*1.45f;
        yield return ApproachSmallToolShop(counter,sign);
        Vector2[] entry={new Vector2(-25,-28),new Vector2(29,-25)};
        Vector2[] crest={new Vector2(-19,3),new Vector2(36,8)};
        for(int trip=0;trip<2;trip++)
        {
            yield return ScytheSwath(entry[trip],trip==0?-25f:38f,trip==0?62f:-54f,5+trip,trip*2);
            yield return ScytheSwath(crest[trip],trip==0?97f:-85f,trip==0?28f:-36f,13,trip*2+1);
            for(int n=0;g.carried<TouchGrassGame.Packs[g.packTier].cap;n++)
            {
                if(n==5)throw new InvalidOperationException("Scythe did not fill wheelbarrow");
                yield return ScytheSwath(XZ(player.position)+new Vector2(1.8f,4.4f),trip==0?58f:-110f,28f,5,n+3);
            }
            yield return SellSmallToolLoad(counter,sign,trip);
        }
        stepVelocity=Vector2.zero;
        yield return Hold(.9f);
        tweezerFootwork=false;tgtYaw=null;tgtPitch=null;filteredLook=Vector2.zero;
    }


    IEnumerator Harvest(float budget)
    {
        if(g.toolTier==7){yield return LaserWalk(budget);yield break;}
        trail.Clear();
        float end=Time.time+budget;
        int tier=g.toolTier,leg=0;
        bool hand=tier<=3,drone=tier==6;
        // Angular steps are bounded even when the newly purchased machine faces the shop.
        cameraTurnLimit=tier==5?.72f:.99f;
        if(drone && Rows[chapter]==0)
        {
            tgtYaw=YawTo(player.position,Plots[chapter]);tgtPitch=-11;
            yield return Hold(2.25f);
        }
        while(Time.time<end)
        {
            if(g.carried>=TouchGrassGame.Packs[g.packTier].cap)
            {
                cameraTurnLimit=1.03f;yield return Visit(false);cameraTurnLimit=tier==5?.72f:.99f;
            }
            activity="harvest";
            var start=XZ(player.position);
            ChoosePass(start,leg,tier,out float heading,out float bend,out float length);
            float progress=0,clock=0;Vector2 previous=start;
            bool inspecting=false,hasGrass=false;
            int patch=0;float sampleAt=0,changeAt=.7f+1.5f*Mathf.Abs(Mathf.Sin(leg*1.8f+chapter));
            float stepStart=Time.time;
            while(progress<length-1.1f && Time.time<end && Time.time-stepStart<length*2.3f+10f)
            {
                var here=XZ(player.position);
                if(trail.Count==0 || (trail[trail.Count-1]-here).sqrMagnitude>16)trail.Add(here);
                // Only advance the point on the curve after reaching it. Turning on a headland
                // cannot skip half the first strip or send the driver back to its beginning.
                float ahead=tier==5?6.3f:drone?4.8f:2.5f;
                var guide=TrailPoint(start,heading,bend,Mathf.Min(length,progress+ahead),length);
                var delta=guide-here;
                if(delta.magnitude<1.25f && progress+ahead>=length)break;
                var tangent=Direction(heading+bend*progress/length);
                progress+=Mathf.Max(0,Vector2.Dot(here-previous,tangent));previous=here;
                tgtYaw=YawTo(player.position,guide);
                float off=Mathf.Abs(Mathf.DeltaAngle(player.eulerAngles.y,tgtYaw.Value));
                var gaze=Direction(player.eulerAngles.y);
                if(hand && clock>=sampleAt)
                {
                    sampleAt=clock+.29f;
                    hasGrass=g.field.CountWithin(Ground(here+gaze*(tier==3?1.8f:1.23f)),TouchGrassGame.Tools[tier].radius,2)>0;
                    if(inspecting && !hasGrass){inspecting=false;changeAt=clock+1.05f;}
                    if(clock>=changeAt && off<25)
                    {
                        if(!inspecting && hasGrass)
                        {
                            inspecting=true;patch++;
                            changeAt=clock+4.7f+3.6f*Mathf.Abs(Mathf.Sin(leg*.63f+patch*2.38f+chapter));
                        }
                        else if(inspecting)
                        {
                            inspecting=false;
                            changeAt=clock+1.7f+2.2f*Mathf.Abs(Mathf.Cos(leg*1.83f+patch*.94f));
                        }
                    }
                }
                bool clearOfStall=(here-new Vector2(StallPos.x,StallPos.z)).sqrMagnitude>65f;
                bool closeWork=hand && inspecting && clearOfStall && off<28;
                float view=SightPitch(gaze,drone?9f:13f,drone?.85f:0f);
                float groundPitch=SightPitch(gaze,tier==3?1.8f:1.23f,-.035f);
                tgtPitch=closeWork?groundPitch:Mathf.Clamp(view+(tier==4||tier==5?8.2f:2.3f)+2f*Mathf.Sin(clock*.47f),-15f,drone?16f:24f);
                float moving=hand?(closeWork?(tier<2?.59f:tier==2?.86f:1.0f):1.66f):drone?1.62f+.21f*Mathf.Sin(clock*.37f):tier==5?2.85f+.30f*Mathf.Sin(clock*.28f):1.74f+.19f*Mathf.Sin(clock*.31f);
                if(Rows[chapter]==3 && !closeWork && !drone)moving*=1.08f;
                float alignment=Mathf.Clamp01((100f-off)/65f);
                move=moving/g.MoveSpeed*alignment;
                fire=closeWork?Mathf.Abs(Mathf.DeltaAngle(camT.localEulerAngles.x,groundPitch))<6:
                               !hand && clearOfStall && off<58f;
                if(g.carried>=TouchGrassGame.Packs[g.packTier].cap)break;
                clock+=Time.deltaTime*alignment;
                yield return null;
            }
            leg++;
        }
        fire=false;move=0;sprint=false;cameraTurnLimit=1.03f;
    }

    IEnumerator LaserWalk(float budget)
    {
        float end=Time.time+budget;int leg=0;trail.Clear();cameraTurnLimit=1.16f;
        while(Time.time<end)
        {
            if(g.carried>=TouchGrassGame.Packs[g.packTier].cap)yield return Visit(false);
            activity="laser";
            var here=XZ(player.position);
            ChoosePass(here,leg,4,out float heading,out float bend,out float length);
            var next=TrailPoint(here,heading,bend,9f+3f*Mathf.Sin(leg*1.4f),length);
            trail.Add(here);
            yield return WalkTo(next,6f,2.8f/g.MoveSpeed,false,false,1.2f,9);
            if(FindLaserTarget(leg,out var target))
            {
                yield return LookAtGround(target,.45f);
                fire=true;yield return Hold(.25f);fire=false;
                yield return Hold(2.1f);
            }
            leg++;
        }
        cameraTurnLimit=1.03f;
    }

    bool FindLaserTarget(int leg,out Vector3 target)
    {
        var origin=camT.position;
        float best=0;
        target=origin;
        // Pick a visible, standing patch outside the launcher’s minimum strike distance.
        for(int ring=0;ring<3;ring++)
        for(int j=0;j<22;j++)
        {
            float a=(j*360f/22f+leg*41f+ring*7f)*Mathf.Deg2Rad;
            var xz=XZ(player.position)+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(33f+ring*11f);
            var p=Ground(xz);
            var ray=p-origin;
            if(!Physics.Raycast(origin,ray.normalized,out var hit,ray.magnitude+2f,~0,QueryTriggerInteraction.Ignore)) continue;
            if(Vector2.Distance(XZ(hit.point),xz)>2f)continue;
            int blades=g.field.CountWithin(hit.point,TouchGrassGame.Tools[7].radius);
            float turn=Mathf.Abs(Mathf.DeltaAngle(player.eulerAngles.y,YawTo(player.position,xz)));
            float score=blades*(1f-.43f*turn/180f);
            if(score<=best)continue;
            best=score;target=hit.point;
        }
        return best>0;
    }

    bool ClearSight(Vector3 point)
    {
        var ray=point-camT.position;
        return Physics.Raycast(camT.position,ray.normalized,out var hit,ray.magnitude+2f,~0,QueryTriggerInteraction.Ignore)
               && Vector2.Distance(XZ(hit.point),XZ(point))<1.6f;
    }

    bool PickVisibleIsland(int cast,out Vector3 point)
    {
        float best=0;point=player.position;
        var tuft=g.LastTuftPosition;
        for(int ring=0;ring<4;ring++)
        for(int j=0;j<24;j++)
        {
            float angle=player.eulerAngles.y+j*15f+ring*4f+Mathf.Sin(cast*.92f)*6f;
            var q=Ground(XZ(player.position)+Direction(angle)*(15+ring*11));
            if(!ClearSight(q))continue;
            int n=g.field.CountWithin(q,15.6f);
            if(tuft.HasValue && Vector2.Distance(XZ(q),XZ(tuft.Value))<16.5f)
                n-=g.field.CountWithin(tuft.Value,.78f);
            if(n<=0)continue;
            float pan=Mathf.Abs(Mathf.DeltaAngle(player.eulerAngles.y,angle));
            float score=n*(1f-.56f*pan/180f)*(1f+.08f*ring);
            if(score<=best)continue;
            best=score;point=q;
        }
        return best>0;
    }

    IEnumerator ClearWithVortices()
    {
        activity="vortex";cameraTurnLimit=.87f;
        int misses=0,castsFromHere=0;
        for(int i=0;g.toolTier==8 && !g.finished && i<240;i++)
        {
            int before=g.field.Remaining;
            bool visible=PickVisibleIsland(i,out var aim);
            // Stay on an overlook for neighbouring patches. Relocate along the contour
            // when the next island is behind the crest or this viewpoint is exhausted.
            if(!visible || misses>0)
            {
                Vector3 island;
                if(!g.field.NearestOutside(player.position,g.LastTuftPosition,.78f,out island))break;
                aim=Ground(XZ(island));
                var offset=XZ(player.position)-XZ(aim);
                if(offset.magnitude>47f || !ClearSight(aim) || misses>0)
                {
                    var dir=offset.sqrMagnitude>.01f?offset.normalized:Vector2.down;
                    var side=new Vector2(dir.y,-dir.x);
                    var stand=XZ(aim)+dir*(misses>0?6f:14f)+side*(misses>0?4.3f:7.1f);
                    yield return WalkTo(stand,7f,1.85f/g.MoveSpeed,false,false,.85f,80);
                    castsFromHere=0;
                    if(misses==0 && PickVisibleIsland(i,out var nowVisible))aim=nowVisible;
                }
            }
            else if(castsFromHere>=3+i%3 && Vector2.Distance(XZ(aim),XZ(player.position))>24)
            {
                var delta=(XZ(aim)-XZ(player.position)).normalized;
                var side=new Vector2(delta.y,-delta.x);
                var viewpoint=XZ(player.position)+delta*(8f+3f*Mathf.Sin(i))+
                              side*(5f*Mathf.Cos(i*.77f));
                yield return WalkTo(viewpoint,6.5f,1.65f/g.MoveSpeed,false,false,1.35f,16);
                castsFromHere=0;
                if(PickVisibleIsland(i,out var next))aim=next;
            }
            yield return LookAtGround(aim,.26f);
            yield return Hold(.22f+.30f*(.5f+.5f*Mathf.Sin(i*2.1f)));
            fire=true;yield return Hold(.18f);fire=false;
            if(g.holeActive)
            {
                tgtYaw=null;tgtPitch=null;
                yield return Hold(1.32f);
                // Let the eye stay on the disk, then take in the scar as the glow recedes.
                var sight=aim+Vector3.up*(8f+2.1f*Mathf.Sin(i*.91f));
                yield return LookAtGround(sight,1.9f);
                while(g.holeActive)yield return null;
                if(i%3==1)yield return LookAtGround(aim+Vector3.up*2.4f,2f);
                yield return Hold(.45f+.6f*(.5f+.5f*Mathf.Cos(i*1.65f)));
            }
            misses=g.field.Remaining==before?misses+1:0;castsFromHere++;
            log.Add("vortex frame="+frames+" "+before+" -> "+g.field.Remaining);
            if(misses>7)throw new InvalidOperationException("No grass reached after changing viewpoints at "+aim);
        }
        cameraTurnLimit=1.03f;
        if(g.toolTier!=0 || g.finished)throw new InvalidOperationException("Last tuft was not left for the tweezers");
    }

    IEnumerator PluckFinalTuft()
    {
        activity="pluck";int misses=0;
        while(!g.finished && g.field.NearestBlade(player.position,1,0,out var blade))
        {
            Vector2 target=XZ(blade),p=XZ(player.position);
            var back=(p-target).normalized;
            if(back.sqrMagnitude<.5f)back=Vector2.down;
            float distance=Vector2.Distance(p,target);
            if(distance>1.32f || distance<.38f || misses>=2)
            {
                if(misses>=2){float angle=misses*1.51f;back=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));}
                if(distance>5f)yield return WalkTo(target+back*2.3f,7f,1.75f/g.MoveSpeed,false,false,.6f,65);
                yield return WalkTo(target+back*.94f,36f,.78f/g.MoveSpeed,false,false,.18f,32);
            }
            yield return LookAtGround(blade,.65f);
            int before=g.field.Remaining;
            fire=true;yield return null;fire=false;
            yield return Hold(.36f+.24f*Mathf.Abs(Mathf.Sin(before*2.2f)));
            misses=g.field.Remaining<before?0:misses+1;
            if(misses>9)throw new InvalidOperationException("Last pluck out of reach");
        }
        activity="finale";yield return Hold(13f);
        if(!g.finished)throw new InvalidOperationException("Finale missing");
    }

    IEnumerator RunChapters()
    {
        cameraTurnLimit=1.03f;
        while(g.onIntro || g.onTitle){pAny=true;yield return null;}
        yield return Hold(1.3f);
        for(chapter=singleShopChapter>=0?singleShopChapter:plasticBagTakeOnly?4:0;chapter<Rows.Length;chapter++)
        {
            int row=Rows[chapter];
            yield return WalkTo(Approach+new Vector2(Mathf.Sin(chapter)*3,0),14,.85f,false,false,1.2f,50);
            long staged=0;
            if(row>=0){staged=Math.Max(0,NextPrice(row)-g.money);g.money+=staged;}
            BeginTake();
            log.Add("opening balance supplement="+staged);
            if(chapter==0)yield return OpeningTweezers();
            else if(chapter==4)yield return PlasticBagTake();
            else if(chapter==5 || chapter==8)yield return HandScissorsTake(chapter==8);
            else if(chapter==7)yield return SackTake();
            else if(chapter==12)yield return ScytheTake();
            else
            {
                if(row>=0)yield return Visit(true);
                else {yield return Visit(false);yield return Face(Plots[chapter],16);}
                if(g.toolTier==8)yield return ClearWithVortices();
                else
                {
                    yield return Harvest(122);
                    if(g.carried>0)yield return Visit(false);
                }
            }
            yield return EndTake();
            if((openingTakeOnly && chapter==0) || plasticBagTakeOnly || singleShopChapter==chapter){In.sim=false;Time.captureFramerate=0;done=true;yield break;}
        }
        BeginTake();
        log.Add("starting tuft="+g.field.Remaining);
        yield return PluckFinalTuft();
        yield return EndTake();
        In.sim=false;Time.captureFramerate=0;done=true;
        File.WriteAllText(Path.Combine(chapterRoot,"done.txt"),"All items and finale recorded");
    }
}

