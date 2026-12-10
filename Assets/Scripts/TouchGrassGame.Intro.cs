using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The drive in. A little hatchback comes down a country road from the far ridge, pulls onto the verge
// below the hill, the driver steps out and looks up, and the frame settles on the wallpaper; the title
// lands on that exact view. Any key skips it. The road and the parked car stay in the world for the game.
public partial class TouchGrassGame
{
    // ---------------------------------------------------------------- the wallpaper viewpoint
    // Fitted together with the two field hills in H(): from here the hill's skyline matches the
    // wallpaper's to about 1% of the frame height, column by column.
    const float BlissX = -21.96f, BlissZ = -64.06f, BlissHeight = 3.485f;
    public static readonly float BlissFov = 46.29f;
    public static Vector3 BlissPos => new Vector3(BlissX, H(BlissX, BlissZ) + BlissHeight, BlissZ);
    public static Quaternion BlissRot => Quaternion.Euler(-17.88f, 14.67f, 0f);

    // ---------------------------------------------------------------- the wallpaper grade
    // While the wallpaper view is on screen (drive in, title) the world takes the photo's colours:
    // a deeper sky, yellow-green grass, almost no haze and a saturated grade. Matched against the
    // wallpaper at the same points (sky top/middle/horizon, mid-hill grass) to within a few RGB steps.
    // The game palette comes back on the cut to first person.
    Material grassMat;

    void WallpaperGrade(bool on)
    {
        Shader.SetGlobalColor("_TGSkyTop", (on ? new Color(0.09f, 0.22f, 0.93f) : new Color(0.10f, 0.33f, 0.86f)).linear);
        Shader.SetGlobalColor("_TGSkyHor", (on ? new Color(0.62f, 0.75f, 0.98f) : new Color(0.66f, 0.82f, 0.98f)).linear);
        Shader.SetGlobalVector("_TGFogP", new Vector4(on ? 0.0004f : 0.0016f, 0.012f, 0f, 0.92f));
        if (grassMat != null)
        {
            grassMat.SetColor("_Tip", on ? new Color(0.56f, 0.78f, 0.08f) : new Color(0.42f, 0.74f, 0.16f));
            grassMat.SetColor("_Base", on ? new Color(0.12f, 0.32f, 0.02f) : new Color(0.07f, 0.30f, 0.04f));
        }
        WallpaperDepth(on ? 1f : 0f);
        var pf = blissCam != null ? blissCam.GetComponent<PostFX>() : null;
        if (pf != null)
        {
            pf.saturation = on ? 1.3f : 1.06f;
            pf.contrast = on ? 0.4f : 0.32f;
            pf.exposure = on ? 1.08f : 1.15f;
            // a photograph, not a game camera: no dusty lens, no colour fringes
            pf.lensDirt = on ? 1f : 4f;
            pf.chromatic = on ? 0.2f : 0.9f;
        }
    }

    // The photo's depth cues, 0 off to 1 full: the ranges beyond ~200 m fade to the dark blue of its
    // distant mountains (the near hill keeps its green), and a cloud shadow darkens the near slope
    // along the bottom of the frame. Measured on the photo: the bottom rows fall from 108,146,29 to
    // 58,77,24; the mountains at the right edge are 46,64,138.
    void WallpaperDepth(float k)
    {
        Shader.SetGlobalFloat("_TGWallpaper", k);
        Shader.SetGlobalVector("_TGFogFar", new Vector4(200f, 1f / 90f, 0.9f * k, 0f));
        Shader.SetGlobalColor("_TGFogFarCol", new Color(46f / 255f, 64f / 255f, 138f / 255f).linear);
        // full shadow along the bottom row (ground ~33 m out), none by 85% down the frame (~50 m)
        Shader.SetGlobalVector("_TGShade", new Vector4(BlissX, BlissZ, 34f, 52f));
        Shader.SetGlobalFloat("_TGShadeAmt", 0.82f * k);
    }

    // ---------------------------------------------------------------- road
    // From the far south-west ridge, curving north-east, then east along the foot of the hill past the stall.
    static readonly Vector2[] RoadCtrl =
    {
        new Vector2(-215f, -410f), new Vector2(-180f, -310f), new Vector2(-142f, -220f), new Vector2(-102f, -142f),
        new Vector2(-62f, -96f), new Vector2(-28f, -77f), new Vector2(10f, -72f), new Vector2(60f, -80f),
        new Vector2(130f, -105f), new Vector2(230f, -150f), new Vector2(330f, -190f),
    };
    const float RoadHalf = 3.6f;      // 5.6 m of asphalt plus a gravel shoulder on each side
    const float RoadStep = 1f;        // road samples are a metre apart, so a sample index is a distance
    readonly List<Vector3> road = new List<Vector3>();
    readonly List<Vector3> roadRight = new List<Vector3>();
    float roadStop;                    // where the car pulls over (metres along the road)

    float GroundY(float x, float z)
    {
        if (hillCol != null && hillCol.Raycast(new Ray(new Vector3(x, 400f, z), Vector3.down), out var h, 800f)) return h.point.y;
        return H(x, z);
    }

    static Vector2 CatRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
    }

    // the centre line, resampled to equal steps
    static List<Vector2> SampleRoad(float step)
    {
        var fine = new List<Vector2>();
        int n = RoadCtrl.Length;
        for (int i = 0; i < n - 1; i++)
        {
            var p0 = RoadCtrl[Mathf.Max(0, i - 1)]; var p1 = RoadCtrl[i]; var p2 = RoadCtrl[i + 1]; var p3 = RoadCtrl[Mathf.Min(n - 1, i + 2)];
            for (int k = 0; k < 120; k++) fine.Add(CatRom(p0, p1, p2, p3, k / 120f));
        }
        fine.Add(RoadCtrl[n - 1]);
        var outp = new List<Vector2> { fine[0] };
        float dist = 0f, next = step;
        for (int i = 1; i < fine.Count; i++)
        {
            var a = fine[i - 1]; var b = fine[i];
            float seg = (b - a).magnitude;
            while (seg > 1e-5f && dist + seg >= next) { outp.Add(Vector2.Lerp(a, b, (next - dist) / seg)); next += step; }
            dist += seg;
        }
        return outp;
    }

    void BuildRoad()
    {
        var xz = SampleRoad(RoadStep);
        road.Clear(); roadRight.Clear();
        for (int i = 0; i < xz.Count; i++)
        {
            var a = xz[Mathf.Max(0, i - 1)]; var b = xz[Mathf.Min(xz.Count - 1, i + 1)];
            var t = (b - a).normalized;
            road.Add(new Vector3(xz[i].x, GroundY(xz[i].x, xz[i].y), xz[i].y));
            roadRight.Add(new Vector3(t.y, 0f, -t.x));
        }

        // the car stops a few metres short of the viewpoint, so it is behind the camera in the wallpaper shot
        int best = 0; float bd = float.MaxValue;
        for (int i = 0; i < xz.Count; i++)
        {
            float d = (xz[i] - new Vector2(BlissX, BlissZ)).sqrMagnitude;
            if (d < bd) { bd = d; best = i; }
        }
        roadStop = Mathf.Max(0, best - 4) * RoadStep;

        // keep the decorative lawn round the field off the asphalt
        const float ox = -140f, oz = -140f; const int mw = 280, mh = 280;
        var mask = new bool[mw * mh];
        // a wide berth: the short lawn's dark tufts read as litter in the drive-in close-ups
        int r = Mathf.CeilToInt(RoadHalf + 6f);
        foreach (var p in xz)
        {
            int cx = Mathf.FloorToInt(p.x - ox), cz = Mathf.FloorToInt(p.y - oz);
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                int x = cx + dx, z = cz + dz;
                if (x < 0 || z < 0 || x >= mw || z >= mh || dx * dx + dz * dz > r * r) continue;
                mask[z * mw + x] = true;
            }
        }
        GrassField.FringeSkip = (x, z) =>
        {
            int ix = Mathf.FloorToInt(x - ox), iz = Mathf.FloorToInt(z - oz);
            return ix >= 0 && iz >= 0 && ix < mw && iz < mh && mask[iz * mw + ix];
        };

        BuildRoadMesh();
        BuildFence();
    }

    const float RoadSurfaceOffset = .07f;

    void BuildRoadMesh()
    {
        float[] across = { -1f, -0.5f, 0f, 0.5f, 1f };
        int n = road.Count, w = across.Length;
        var v = new Vector3[n * w]; var uv = new Vector2[n * w];
        var tris = new List<int>((n - 1) * (w - 1) * 6);
        for (int i = 0; i < n; i++)
        for (int j = 0; j < w; j++)
        {
            var p = road[i] + roadRight[i] * (across[j] * RoadHalf);
            p.y = GroundY(p.x, p.z) + RoadSurfaceOffset;
            v[i * w + j] = p;
            uv[i * w + j] = new Vector2(j / (w - 1f), i * RoadStep / 9f);
        }
        for (int i = 0; i < n - 1; i++)
        for (int j = 0; j < w - 1; j++)
        {
            int a = i * w + j, b = a + w;
            tris.Add(a); tris.Add(b); tris.Add(a + 1);
            tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
        }
        var mesh = new Mesh { name = "Road", indexFormat = IndexFormat.UInt32, vertices = v, uv = uv };
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        var go = new GameObject("Road");
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        var m = new Material(Shader.Find("TouchGrass/Prop")) { name = "Asphalt", mainTexture = RoadTex() };
        m.SetFloat("_Metal", 0f); m.SetFloat("_PlasticGloss", 0.1f); m.SetFloat("_Rim", 0f);
        mr.sharedMaterial = m;
        mr.shadowCastingMode = ShadowCastingMode.Off;
    }

    // Asphalt across u (gravel shoulders, white edge lines, a dashed yellow centre line), 9 m along v.
    static Texture2D RoadTex()
    {
        const int w = 128, h = 512;
        var px = new Color32[w * h];
        var rng = new System.Random(4);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
            float n = (float)rng.NextDouble();
            float blot = Mathf.PerlinNoise(u * 3f + 7f, v * 12f) * 0.06f;
            Color c;
            bool shoulder = u < 0.13f || u > 0.87f;
            if (shoulder) c = Color.Lerp(new Color(0.42f, 0.39f, 0.33f), new Color(0.58f, 0.55f, 0.47f), n);
            else
            {
                float g = 0.20f + n * 0.07f + blot;
                c = new Color(g, g * 1.01f, g * 1.04f);
                if ((u > 0.145f && u < 0.168f) || (u > 0.832f && u < 0.855f)) c = Color.Lerp(c, new Color(0.86f, 0.86f, 0.82f), 0.85f);
                if (u > 0.488f && u < 0.512f && v < 0.36f) c = Color.Lerp(c, new Color(0.92f, 0.72f, 0.16f), 0.85f);
            }
            px[y * w + x] = c;
        }
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapModeU = TextureWrapMode.Clamp, wrapModeV = TextureWrapMode.Repeat, anisoLevel = 8 };
        t.SetPixels32(px);
        t.Apply(true);
        return t;
    }

    // A ranch fence along the downhill side: a post every 4 m and a rail between them.
    void BuildFence()
    {
        var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        var parts = new List<CombineInstance>();
        Vector3? prev = null;
        for (int i = 0; i < road.Count; i += 4)
        {
            var b = road[i] + roadRight[i] * (RoadHalf + 1.4f);
            b.y = GroundY(b.x, b.z);
            var fwd = road[Mathf.Min(road.Count - 1, i + 1)] - road[Mathf.Max(0, i - 1)]; fwd.y = 0f;
            var rot = Quaternion.LookRotation(fwd.sqrMagnitude > 1e-4f ? fwd : Vector3.forward);
            parts.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(b + Vector3.up * 0.55f, rot, new Vector3(0.12f, 1.1f, 0.12f)) });
            var top = b + Vector3.up * 0.9f;
            if (prev.HasValue)
            {
                var d = top - prev.Value;
                parts.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS((top + prev.Value) * 0.5f, Quaternion.LookRotation(d), new Vector3(0.05f, 0.09f, d.magnitude)) });
            }
            prev = top;
        }
        var mesh = new Mesh { name = "Fence", indexFormat = IndexFormat.UInt32 };
        mesh.CombineMeshes(parts.ToArray(), true, true);
        var go = new GameObject("Fence");
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var m = new Material(Shader.Find("TouchGrass/Prop")) { name = "FenceWood" };
        m.SetColor("_Color", new Color(0.42f, 0.31f, 0.21f));
        m.SetFloat("_Metal", 0f); m.SetFloat("_PlasticGloss", 0.08f); m.SetFloat("_Rim", 0.1f);
        go.AddComponent<MeshRenderer>().sharedMaterial = m;
    }

    // ---------------------------------------------------------------- car
    const float CarScale = 3.7f;           // the generated model is a unit-ish box, nose along its -X
    const float LaneOffset = 1.4f, VergeOffset = 2.5f;
    Transform car, carBody;

    void BuildCar()
    {
        car = new GameObject("Car").transform;
        carBody = new GameObject("Body").transform;
        carBody.SetParent(car, false);
        var model = SpawnModel("car", carBody, new Vector3(0f, 0.279f * CarScale, 0f), Quaternion.Euler(0f, 90f, 0f), CarScale);
        if (model == null)
            Prim(PrimitiveType.Cube, carBody, new Vector3(0f, 0.9f, 0f), Vector3.zero, new Vector3(1.9f, 1.5f, 3.6f), Mat(new Color(0.45f, 0.72f, 0.66f)));
        else MountWheels(model.transform);
        var bc = car.gameObject.AddComponent<BoxCollider>();   // the player walks round it, not through it
        bc.center = new Vector3(0f, 1.0f, 0f); bc.size = new Vector3(2.0f, 2.0f, 3.6f);
        PlaceCar(roadStop, VergeOffset, 0f, 0f);
    }

    const float WheelRadius = .114f; // tyre outer radius in the car asset, before CarScale
    readonly List<Transform> wheels = new List<Transform>(4);
    float wheelSpin, wheelLastS = float.NaN;

    void MountWheels(Transform model)
    {
        foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
        {
            var material = renderer.sharedMaterial;
            if (material.name == "Sidewall_prop" || material.name == "Wheel recess_prop" || material.name == "Wheel well_prop")
            {
                material.SetFloat("_Metal", 0f);
                material.SetFloat("_PlasticGloss", .08f);
                material.SetFloat("_Rim", .012f);
            }
            else if (material.name == "Wheel silver_prop")
            {
                material.SetFloat("_Metal", .55f);
                material.SetFloat("_MetalGloss", .38f);
                material.SetFloat("_Rim", .04f);
            }
        }

        // The axles travel with the chassis while the sprung body leans under braking.
        var axles = new GameObject("Axles").transform;
        axles.SetParent(car, false);
        axles.SetLocalPositionAndRotation(model.localPosition, model.localRotation);
        axles.localScale = model.localScale;
        foreach (var node in model.GetComponentsInChildren<Transform>())
        {
            if (node.name != "WheelFrontLeft" && node.name != "WheelFrontRight" &&
                node.name != "WheelRearLeft" && node.name != "WheelRearRight") continue;
            node.SetParent(axles, true);
            wheels.Add(node);
        }
    }

    void SpinWheels(float s)
    {
        if (!float.IsNaN(wheelLastS))
            wheelSpin = Mathf.Repeat(wheelSpin + (s - wheelLastS) * Mathf.Rad2Deg / (WheelRadius * CarScale), 360f);
        wheelLastS = s;
        foreach (var wheel in wheels) wheel.localRotation = Quaternion.AngleAxis(wheelSpin, Vector3.forward);
    }

    Vector3 RoadPoint(float s, float lateral)
    {
        s = Mathf.Clamp(s, 0f, (road.Count - 1.001f) * RoadStep) / RoadStep;
        int i = Mathf.FloorToInt(s); float f = s - i;
        var c = Vector3.Lerp(road[i], road[i + 1], f);
        var r = Vector3.Lerp(roadRight[i], roadRight[i + 1], f).normalized;
        var p = c + r * lateral;
        p.y = GroundY(p.x, p.z);
        return p;
    }

    // sits the car on the ground at s: pitched by the road ahead and behind, rolled by the camber;
    // dive leans the nose down under braking, bob is a little suspension shimmy
    void PlaceCar(float s, float lateral, float dive, float bob)
    {
        var front = RoadPoint(s + 1.25f, lateral); var rear = RoadPoint(s - 1.25f, lateral);
        var fwd = (front - rear).normalized;
        var l = RoadPoint(s, lateral - 0.9f); var r = RoadPoint(s, lateral + 0.9f);
        var up = Vector3.Cross(fwd, (r - l).normalized).normalized;
        car.SetPositionAndRotation((front + rear) * 0.5f + Vector3.up * RoadSurfaceOffset, Quaternion.LookRotation(fwd, up));
        carBody.localPosition = new Vector3(0f, bob, 0f);
        carBody.localRotation = Quaternion.Euler(dive * 2.6f, 0f, bob * 25f);
        SpinWheels(s);
    }

    // ---------------------------------------------------------------- the drive in
    public bool onIntro;
    float introClock;
    bool doorShut;
    Vector3 shotDPos, shotEPos;
    Quaternion shotERot;
    public const float IntroLength = 20.5f;
    const float Cruise = 20f, BrakeStart = 12.4f, BrakeEnd = 15.4f, ShotB = 5f, ShotC = 9f, ShotE = 15.6f;

    void StartIntro()
    {
        onIntro = true;
        introClock = 0f;
        wheelLastS = float.NaN;
        doorShut = false;
        // the camera for the arrival waits ahead of the stop, low on the empty oncoming lane
        // (on the verge the long grass at the field's edge filled the foreground)
        var stop = RoadPoint(roadStop, 0f);
        var f = RoadPoint(roadStop + 2f, 0f) - RoadPoint(roadStop - 2f, 0f); f.y = 0f; f.Normalize();
        var right = new Vector3(f.z, 0f, -f.x);
        shotDPos = stop + f * 13f - right * 1.3f;
        shotDPos.y = GroundY(shotDPos.x, shotDPos.z) + 0.9f;
    }

    float CarS(float t)
    {
        float brakeDist = Cruise * (BrakeEnd - BrakeStart) * 0.5f;
        if (t < BrakeStart) return roadStop - brakeDist - Cruise * (BrakeStart - t);
        if (t < BrakeEnd)
        {
            float tau = t - BrakeStart, tb = BrakeEnd - BrakeStart;
            return roadStop - brakeDist + Cruise * tau - Cruise / (2f * tb) * tau * tau;
        }
        return roadStop;
    }

    public static float IntroClockRate = 1f;   // dev: 0 freezes the drive in on a frame for screenshots

    void UpdateIntro(float dt)
    {
        // the first frame after the scene builds itself can report seconds of unscaled time: never let
        // a hitch eat the opening of the drive
        dt = Mathf.Min(dt, 0.05f);
        introClock += dt * IntroClockRate;
        float t = introClock;
        if (t > 0.6f && In.AnyKey()) { SkipIntro(); return; }

        // the car
        float s = CarS(t);
        float brakeK = Mathf.Clamp01((t - BrakeStart) / (BrakeEnd - BrakeStart));
        float lateral = Mathf.Lerp(LaneOffset, VergeOffset, brakeK * brakeK * (3f - 2f * brakeK));
        float dive = t < BrakeStart ? 0f : t < BrakeEnd ? Mathf.Sin(Mathf.Min(1f, (t - BrakeStart) * 1.5f) * Mathf.PI * 0.5f)
                   : Mathf.Exp(-(t - BrakeEnd) * 5f) * Mathf.Cos((t - BrakeEnd) * 11f);
        float moving = t < BrakeEnd ? 1f - brakeK * 0.8f : 0f;
        float bob = (Mathf.Sin(t * 13f) * 0.012f + Mathf.Sin(t * 7.3f) * 0.008f) * moving;
        PlaceCar(s, lateral, dive, bob);

        var cp = car.position;
        var F = car.forward; F.y = 0f; F.Normalize();
        var R = new Vector3(F.z, 0f, -F.x);
        var U = Vector3.up;
        var cam = blissCam.transform;
        float speed = t < BrakeStart ? Cruise : t < BrakeEnd ? Cruise * (1f - brakeK) : 0f;
        if (t < ShotE) WallpaperDepth(0f);   // the drive itself keeps plain green hills

        if (t < ShotB)
        {
            // high behind: the car small on the road, the green hills waiting on the horizon
            float k = t / ShotB;
            cam.position = cp - F * 30f + U * (15f - 3f * k) + R * 8f;
            cam.rotation = Quaternion.LookRotation(cp + F * 32f + U * 2f - cam.position);
            Sfx.I.Engine("car", 0.22f, 0.95f);
        }
        else if (t < ShotC)
        {
            // low alongside: fence posts whip through the foreground
            float k = (t - ShotB) / (ShotC - ShotB);
            cam.position = cp + R * 7.6f + U * 1.1f - F * (2.2f - 2.6f * k);
            cam.rotation = Quaternion.LookRotation(cp + U * 0.9f + F * 0.6f - cam.position);
            Sfx.I.Engine("car", 0.6f, 1.06f);
        }
        else if (t < BrakeStart)
        {
            // chasing: the hill grows over the bonnet
            cam.position = cp - F * 7.5f + U * 2.4f + R * 0.6f;
            cam.rotation = Quaternion.LookRotation(cp + F * 30f + U * 2.2f - cam.position);
            Sfx.I.Engine("car", 0.45f, 1.0f);
        }
        else if (t < ShotE)
        {
            // waiting on the verge: it comes in, dives on the brakes and stops
            cam.position = shotDPos;
            var want = Quaternion.LookRotation(cp + U * 1.0f - cam.position);
            cam.rotation = t - BrakeStart < dt * 1.5f ? want : Quaternion.Slerp(cam.rotation, want, 1f - Mathf.Exp(-6f * dt));
            Sfx.I.Engine("car", Mathf.Lerp(0.5f, 0.28f, brakeK), Mathf.Lerp(1.0f, 0.62f, brakeK));
            if (t > BrakeEnd - 0.4f && t - dt <= BrakeEnd - 0.4f) Fx.I.Puff(RoadPoint(s - 1.4f, lateral) + U * 0.2f, 6, 0.6f, 1.2f);
            shotEPos = cp - R * 1.5f + U * 1.45f + F * 0.3f;
            shotERot = Quaternion.LookRotation(F * 0.9f - R * 0.45f + U * 0.05f);
        }
        else
        {
            // stepping out and looking up: the crane settles exactly on the wallpaper framing
            float k = Mathf.Clamp01((t - ShotE) / (IntroLength - ShotE));
            float e = k * k * k * (k * (6f * k - 15f) + 10f);
            cam.position = Vector3.Lerp(shotEPos, BlissPos, e) + U * Mathf.Sin(e * Mathf.PI) * 0.7f;
            cam.rotation = Quaternion.Slerp(shotERot, BlissRot, e);
            WallpaperDepth(e);   // the far blue and the foreground shadow arrive with the framing
            Sfx.I.Engine(null, 0f, 1f);
            if (!doorShut && t > ShotE + 0.35f) { doorShut = true; Sfx.I.Play("door", 0.8f); }
        }

        if (t >= IntroLength) EndIntro();
    }

    // DemoDirector: restart the drive from its first frame when recording begins
    public void ReplayIntro() { if (onIntro) { IntroClockRate = 1f; wheelLastS = float.NaN; StartIntro(); } }

    void SkipIntro()
    {
        PlaceCar(roadStop, VergeOffset, 0f, 0f);
        Sfx.I.Engine(null, 0f, 1f);
        Sfx.I.Play("whoosh", 0.5f);
        EndIntro();
    }

    void EndIntro()
    {
        onIntro = false;
        WallpaperDepth(1f);
        StartGame();
    }
}
