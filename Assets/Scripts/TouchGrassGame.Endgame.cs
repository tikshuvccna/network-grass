using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The absurd endgame: past the ride-on mower the player gets off and escalates.
//   Drone swarm   - eight mowing drones fly in formation around you and cut while LMB is held.
//   Orbital laser - LMB calls a strike from space where you look: a 12 m crater per shot.
//   Black hole    - a short-lived vortex that cuts a circular patch below the target.
public partial class TouchGrassGame
{
    // ---------------------------------------------------------------- shared
    static Material glowBase;
    static Texture2D ringTex, diskTex;

    static Material Glow(Color c, Texture tex = null, float soft = 0f, float spin = 0f)
    {
        if (glowBase == null) glowBase = new Material(Shader.Find("TouchGrass/Glow"));
        var m = new Material(glowBase);
        m.SetColor("_Color", c);
        if (tex != null) m.mainTexture = tex;
        m.SetFloat("_Soft", soft);
        m.SetFloat("_Spin", spin);
        return m;
    }

    static GameObject Quad(string name, Material m)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
        g.name = name;
        Object.Destroy(g.GetComponent<Collider>());
        var r = g.GetComponent<Renderer>();
        r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        return g;
    }

    static Texture2D RingTex()
    {
        if (ringTex != null) return ringTex;
        const int n = 256;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f, r = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Exp(-Mathf.Pow((r - 0.86f) / 0.05f, 2f)) + 0.35f * Mathf.Exp(-Mathf.Pow((r - 0.6f) / 0.02f, 2f))
                    + 0.18f * Mathf.Clamp01(1f - r) * Mathf.Clamp01((r - 0.05f) * 4f);
            px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
        }
        t.SetPixels(px); t.Apply(true);
        return ringTex = t;
    }

    // Accretion disk: hot orange inside to magenta outside, streaked into spiral arms.
    static Texture2D DiskTex()
    {
        if (diskTex != null) return diskTex;
        const int n = 256;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f, r = Mathf.Sqrt(dx * dx + dy * dy);
            float ang = Mathf.Atan2(dy, dx);
            float band = Mathf.SmoothStep(0.26f, 0.34f, r) * (1f - Mathf.SmoothStep(0.72f, 1f, r));
            float arms = 0.55f + 0.45f * Mathf.Sin(ang * 5f + r * 22f);
            var c = Color.Lerp(new Color(1f, 0.75f, 0.3f), new Color(0.9f, 0.2f, 0.85f), Mathf.InverseLerp(0.3f, 0.9f, r));
            px[y * n + x] = new Color(c.r, c.g, c.b, Mathf.Clamp01(band * arms));
        }
        t.SetPixels(px); t.Apply(true);
        return diskTex = t;
    }

    // Banks a batch of blades exactly like a mowing tick (bag, combo, value, milestones).
    void Credit(Vector3 p, int got, float comboSeconds, bool pop)
    {
        if (got <= 0) return;
        mowing = true;
        comboAccum += comboSeconds;
        while (comboAccum >= 0.3f) { comboAccum -= 0.3f; combo++; }
        comboTimer = 0f;
        carried += got;
        carriedValue += got * Values[valueTier].mult * (double)ComboMult;
        totalMowed += got;
        if (pop) OnMowed(p, got);
        CheckMilestones();
    }

    bool BagFull(out int room)
    {
        room = Packs[packTier].cap - carried;
        if (room > 0) return false;
        combo = 0;
        if (fullWarnT <= 0f) { fullWarnT = 3f; Sfx.I.Play("full", 0.7f); OnBagFull(); }
        return true;
    }

    bool AimGround(float reach, out Vector3 p)
    {
        if (hillCol.Raycast(new Ray(cam.transform.position, cam.transform.forward), out var hit, reach)) { p = hit.point; return true; }
        // looking at the sky: strike the hill 60 m ahead instead
        var f = cam.transform.forward; f.y = 0f; f = f.sqrMagnitude > 1e-4f ? f.normalized : cc.transform.forward;
        p = cc.transform.position + f * 60f; p.y = H(p.x, p.z);
        return true;
    }

    // Called from Mow for special tools, after the plain cooldown tick.
    void FireSpecial(Tool t)
    {
        if (!In.Fire()) return;
        if (toolTier == 6 && drones.Count > 0 && droneTick <= 0f) DronesCut();
        if (cooldown > 0f) return;
        if (t.special == 2)
        {
            if (BagFull(out _)) { cooldown = 0.6f; return; }
            cooldown = t.cooldown;
            AimGround(t.reach, out var p);
            // never call orbital fire on your own feet: keep the strike at least 28 m out
            var flat = p - cc.transform.position; flat.y = 0f;
            if (flat.magnitude < 28f)
            {
                var dir = flat.sqrMagnitude > 1e-3f ? flat.normalized : cc.transform.forward;
                p = cc.transform.position + dir * 28f; p.y = H(p.x, p.z);
            }
            CallStrike(p);
        }
        else if (t.special == 3 && !holeActive)
        {
            cooldown = t.cooldown;
            if (!hillCol.Raycast(new Ray(cam.transform.position, cam.transform.forward), out var hit, t.reach)) return;
            var p = hit.point;
            OpenHole(p);
        }
    }

    void UpdateEndgame(float dt)
    {
        droneTick -= dt;
        UpdateDrones(dt);
        UpdateStrikes(dt);
        UpdateHole(dt);
    }

    // ---------------------------------------------------------------- drones
    public const int DroneCount = 8;
    readonly List<Transform> drones = new List<Transform>();
    readonly Vector3[] droneVel = new Vector3[DroneCount];
    Transform droneRoot;
    Material droneDiscMaterial;

    void DespawnDrones()
    {
        if (droneRoot == null) return;
        droneRoot.gameObject.SetActive(false);
        Destroy(droneRoot.gameObject);
        Destroy(droneDiscMaterial);
        droneRoot = null;
        droneDiscMaterial = null;
        drones.Clear();
        System.Array.Clear(droneVel, 0, droneVel.Length);
        droneTick = 0f;
    }

    void OnDestroy()
    {
        if (droneDiscMaterial != null) Destroy(droneDiscMaterial);
    }

    float droneTick;
    public static Vector3 DroneModelEuler = Vector3.zero;   // the generated model's own facing
    public static float DroneSize = 0.9f;

    void EnsureDrones()
    {
        if (toolTier != 6 || droneRoot != null || cc == null) return;
        droneRoot = new GameObject("Drones").transform;
        droneRoot.SetParent(transform, true);
        droneDiscMaterial = Glow(new Color(0.55f, 1f, 0.25f) * 0.35f, RingTex(), 0f, 3f);
        var pp = cc.transform.position;
        for (int i = 0; i < DroneCount; i++)
        {
            var d = new GameObject("Drone" + i).transform;
            d.SetParent(droneRoot, false);
            d.position = pp + new Vector3(Random.Range(-6f, 6f), 14f + i, Random.Range(-6f, 6f));   // they drop in from the sky
            var m = SpawnModel("drone", d, Vector3.zero, Quaternion.Euler(DroneModelEuler), DroneSize);
            if (m == null) Prim(PrimitiveType.Sphere, d, Vector3.zero, Vector3.zero, Vector3.one * 0.5f, Mat(new Color(0.92f, 0.95f, 0.9f)));
            // a faint spinning cut-disc under each drone so its job reads at a glance
            var disc = Quad("CutDisc", droneDiscMaterial);
            disc.transform.SetParent(d, false);
            disc.transform.localPosition = new Vector3(0f, -0.45f, 0f);
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            disc.transform.localScale = Vector3.one * 2.4f;
            drones.Add(d);
        }
        Sfx.I.Play("whoosh", 0.8f, 0.8f);
    }

    void UpdateDrones(float dt)
    {
        if (drones.Count == 0 || cc == null) return;
        var pp = cc.transform.position;
        var rot = Quaternion.Euler(0f, yaw, 0f);
        bool cutting = toolTier == 6 && In.Fire() && !shopOpen && !paused && !blissView;
        float t = Time.time;
        for (int i = 0; i < drones.Count; i++)
        {
            var d = drones[i];
            // a wide arc ahead of the player, alternating rows; lower and wider while cutting
            float a = Mathf.Lerp(-80f, 80f, i / (float)(DroneCount - 1)) * Mathf.Deg2Rad;
            float rad = (cutting ? 4.2f : 3.4f) + (i % 2) * 2.2f;
            var off = rot * new Vector3(Mathf.Sin(a) * rad, 0f, Mathf.Cos(a) * rad);
            var target = pp + off;
            target.y = H(target.x, target.z) + (cutting ? 0.95f : 1.7f) + Mathf.Sin(t * 2.3f + i * 1.7f) * 0.18f;
            var v = droneVel[i];
            v = Vector3.Lerp(v, (target - d.position) * 3.2f, 1f - Mathf.Exp(-5f * dt));
            droneVel[i] = v;
            d.position += v * dt;
            // bank into the motion like a real quad
            var local = Quaternion.Inverse(rot) * v;
            d.rotation = rot * Quaternion.Euler(Mathf.Clamp(local.z * 2.5f, -25f, 25f), Mathf.Sin(t * 0.7f + i) * 10f, Mathf.Clamp(-local.x * 2.5f, -25f, 25f));
        }
    }

    void DronesCut()
    {
        droneTick = 0.08f;
        if (BagFull(out int room)) return;
        int got = 0;
        float r = Tools[6].radius;
        Vector3 sum = Vector3.zero;
        foreach (var d in drones)
        {
            var g = d.position; g.y = H(g.x, g.z);
            if (d.position.y - g.y > 2.2f) continue;   // still flying in
            int n = field.Remove(g, r, room - got);
            CollectFinds(g, r);
            CollectGold(g, r);
            if (n > 0) { Fx.I.Clippings(g, 4, 0.07f, r, 3.4f); sum += g; }
            got += n;
            if (got >= room) break;
        }
        if (got > 0) Credit(sum / Mathf.Max(1, drones.Count), got, 0.08f, true);
    }

    // ---------------------------------------------------------------- orbital laser
    class Strike { public Vector3 p; public float t; public bool hit; public Transform mark, beam, halo, wave, flash; public Material markM, beamM, haloM, waveM, flashM; }
    static Texture2D dotTex;
    static Texture2D DotTex()
    {
        if (dotTex != null) return dotTex;
        const int n = 128;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f, r2 = dx * dx + dy * dy;
            px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Exp(-r2 * 5f) * Mathf.Clamp01(1f - Mathf.Sqrt(r2)));
        }
        t.SetPixels(px); t.Apply(true);
        return dotTex = t;
    }

    static Transform Column(string name, Material m)
    {
        var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        c.name = name;
        Object.Destroy(c.GetComponent<Collider>());
        var r = c.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
        return c.transform;
    }
    readonly List<Strike> strikes = new List<Strike>();
    const float StrikeDelay = 0.38f;

    void CallStrike(Vector3 p)
    {
        var s = new Strike { p = p };
        // the lock-on reticle on the ground, closing in
        s.markM = Glow(new Color(1f, 0.2f, 0.15f) * 0.9f, RingTex(), 0f, -0.8f);
        var mark = Quad("StrikeMark", s.markM);
        mark.transform.position = p + Vector3.up * 0.4f;
        mark.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        s.mark = mark.transform;
        strikes.Add(s);
        toolKick = 1f;
        kickPitch += 1.2f;
        Sfx.I.Play("laser_charge", 0.7f, Random.Range(0.95f, 1.05f));
    }

    void UpdateStrikes(float dt)
    {
        for (int i = strikes.Count - 1; i >= 0; i--)
        {
            var s = strikes[i];
            s.t += dt;
            if (s.mark != null)
            {
                float k = Mathf.Clamp01(s.t / StrikeDelay);
                s.mark.localScale = Vector3.one * Mathf.Lerp(28f, 6f, k * k);
                if (s.t > StrikeDelay + 0.05f) { Destroy(s.mark.gameObject); s.mark = null; }
            }
            if (!s.hit && s.t >= StrikeDelay) { s.hit = true; Impact(s); }
            if (s.hit)
            {
                float e = s.t - StrikeDelay;
                float fade = Mathf.Clamp01(1f - e / 0.7f);
                if (s.beam != null)
                {
                    float w = Mathf.Lerp(5f, 0.4f, Mathf.Clamp01(e / 0.6f));
                    s.beam.localScale = new Vector3(w, 260f, w);
                    s.beamM.SetColor("_Color", new Color(0.85f, 1f, 1f) * 12f * fade);
                }
                if (s.halo != null)
                {
                    float w = Mathf.Lerp(15f, 3f, Mathf.Clamp01(e / 0.6f));
                    s.halo.localScale = new Vector3(w, 260f, w);
                    s.haloM.SetColor("_Color", new Color(0.3f, 0.75f, 1f) * 2.6f * fade * fade);
                }
                if (s.flash != null)
                {
                    // a short, tight burst: strikes come every second or so, and a wide slow flash
                    // kept the middle of the screen white between them
                    float fk = Mathf.Clamp01(e / 0.3f);
                    s.flash.localScale = Vector3.one * Mathf.Lerp(16f, 38f, fk);
                    s.flashM.SetColor("_Color", new Color(0.8f, 1f, 1f) * 2.2f * (1f - fk) * (1f - fk));
                }
                if (s.wave != null)
                {
                    s.wave.localScale = Vector3.one * Mathf.Lerp(6f, 140f, 1f - Mathf.Pow(1f - Mathf.Clamp01(e / 0.9f), 3f));
                    s.waveM.SetColor("_Color", new Color(0.7f, 1f, 1f) * 3f * Mathf.Clamp01(1f - e / 0.9f));
                }
                if (e > 1.2f)
                {
                    foreach (var tr in new[] { s.beam, s.halo, s.flash, s.wave }) if (tr != null) Destroy(tr.gameObject);
                    strikes.RemoveAt(i);
                }
            }
        }
    }

    void Impact(Strike s)
    {
        var p = s.p;
        // the beam: a white-hot core inside a wide soft cyan column, straight down from orbit
        s.beamM = Glow(new Color(0.85f, 1f, 1f) * 12f, null, 1.5f);
        s.beam = Column("Beam", s.beamM);
        s.beam.position = p + Vector3.up * 260f;
        s.haloM = Glow(new Color(0.3f, 0.75f, 1f) * 3f, null, 3f);
        s.halo = Column("BeamHalo", s.haloM);
        s.halo.position = p + Vector3.up * 260f;
        // a blinding ball of light where it lands
        s.flashM = Glow(new Color(0.8f, 1f, 1f) * 5f, DotTex());
        var flash = Quad("ImpactFlash", s.flashM);
        flash.transform.position = p + Vector3.up * 4f;
        flash.AddComponent<FaceCamera>();
        s.flash = flash.transform;
        // the shockwave ring racing out across the grass
        s.waveM = Glow(new Color(0.7f, 1f, 1f) * 3f, RingTex());
        var wave = Quad("Shockwave", s.waveM);
        wave.transform.position = p + Vector3.up * 0.6f;
        wave.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        s.wave = wave.transform;

        int room = Packs[packTier].cap - carried;
        int got = room > 0 ? field.Remove(p, Tools[7].radius, room) : 0;
        CollectFinds(p, Tools[7].radius);
        CollectGold(p, Tools[7].radius);
        Credit(p + Vector3.up, got, 3f, true);   // each strike is worth ten combo steps

        float near = Mathf.Clamp01(1f - Vector3.Distance(p, PlayerPos) / 90f);
        Fx.I.Shake(0.45f + 0.5f * near);
        kickFov += 6f + 6f * near;
        Flash(new Color(0.75f, 1f, 1f), 0.12f + 0.2f * near);
        Fx.I.Clippings(p, 90, 0.16f, 11f, 10f);
        Fx.I.Puff(p, 36, 3f, 11f);
        Fx.I.Sparkle(p + Vector3.up * 2f, 70, 0.9f, 12f, new Color(0.7f, 1f, 1f));
        Sfx.I.Play("boom", 0.7f, Random.Range(0.92f, 1.04f));
    }

    // ---------------------------------------------------------------- black hole
    public bool holeActive;
    const float HoleFeedTime = 3.25f, HoleLifetime = 4.6f, LastPatchRadius = .78f;
    Vector3? lastPatch;
    internal Vector3? LastTuftPosition => lastPatch;
    bool lastPatchByHand;
    float holeT, holeTick;
    Vector3 holeCenter, holeGround;
    Transform holeRoot, holeSphere, holeDisk, holeDisk2, holeHalo;

    void OpenHole(Vector3 p)
    {
        holeActive = true; holeT = 0f; holeTick = 0f;
        holeGround = p;
        float radius = Tools[8].radius;
        if (!lastPatch.HasValue && (field.Remaining < 15000 || field.CountWithin(p,radius) == field.Remaining)
            && field.DensestBlock(p,0f,400f,0,out var block) && field.NearestBlade(block,1,0f,out var blade))
            lastPatch = blade;
        holeCenter = p + Vector3.up * 16f;
        holeRoot = new GameObject("BlackHole").transform;
        holeRoot.position = holeCenter;
        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(sphere.GetComponent<Collider>());
        // opaque and early, so the glows depth-test against it: the far side of the disk hides behind it
        var sm = new Material(Shader.Find("Unlit/Color")) { color = Color.black, renderQueue = 2000 };
        sphere.GetComponent<Renderer>().sharedMaterial = sm;
        sphere.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        sphere.transform.SetParent(holeRoot, false);
        holeSphere = sphere.transform;
        // a thin accretion disk seen almost edge-on, cutting across the front of the sphere
        var view = Quaternion.LookRotation(holeCenter - cam.transform.position, Vector3.up);
        // kept just above the bloom threshold: any brighter and the glow floods the black sphere
        var disk = Quad("Accretion", Glow(new Color(1.5f, 0.8f, 0.4f), DiskTex(), 0f, 0.35f));
        disk.transform.SetParent(holeRoot, false);
        disk.transform.rotation = view * Quaternion.Euler(76f, 0f, 12f);
        holeDisk = disk.transform;
        // the photon ring: a crisp white-hot circle hugging the sphere, always facing the eye
        var ring = Quad("PhotonRing", Glow(new Color(1.9f, 1.25f, 0.8f), RingTex()));
        ring.transform.SetParent(holeRoot, false);
        ring.AddComponent<FaceCamera>();
        holeDisk2 = ring.transform;
        // and a wide violet glow so it reads against the sky from far away
        var halo = Quad("Halo", Glow(new Color(0.6f, 0.2f, 1f) * 0.35f, DotTex()));
        halo.transform.SetParent(holeRoot, false);
        halo.AddComponent<FaceCamera>();
        holeHalo = halo.transform;
        toolKick = 1f;
        Fx.I.Shake(0.6f);
        Flash(new Color(0.6f, 0.2f, 1f), 0.5f);
        Sfx.I.Play("boom", 1f, 0.6f);

    }

    void UpdateHole(float dt)
    {
        if (!holeActive) return;
        holeT += dt;
        if (finished || holeT >= HoleLifetime)
        {
            holeActive = false;
            foreach (var renderer in holeRoot.GetComponentsInChildren<Renderer>()) Destroy(renderer.sharedMaterial);
            Destroy(holeRoot.gameObject);
            Sfx.I.Play("boom", .55f, .72f);
            if (!finished && lastPatch.HasValue && field.Remaining > 0 &&
                field.Remaining == field.CountWithin(lastPatch.Value, LastPatchRadius))
            {
                lastPatchByHand = true;
                toolTier = 0;
                BuildToolModel();
                Hint("One tuft left. Finish it with your tweezers", 7f);
            }
            return;
        }
        float r = Tools[8].radius * Mathf.SmoothStep(.08f,1f,holeT/HoleFeedTime);
        float shrink = 1f - Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(HoleFeedTime,HoleLifetime,holeT));
        float size = Mathf.Min(1f,holeT/.55f) * (4f + Mathf.Sqrt(r)*1.5f) * shrink;
        holeSphere.localScale = Vector3.one * size;
        holeDisk.localScale = Vector3.one * size * 3.6f;
        holeDisk2.localScale = Vector3.one * size * 1.3f;   // ring texture peaks at 0.86 of the half-size: just outside the sphere
        holeHalo.localScale = Vector3.one * size * 3.2f;
        holeRoot.position = holeCenter + Vector3.up * Mathf.Sin(holeT * 3f) * 0.3f;

        // it pulls the view towards it and keeps the camera rattling
        Fx.I.Shake(dt * (0.6f + holeT * 0.15f));
        kickFov = Mathf.Max(kickFov, Mathf.Min(10f, holeT * 1.2f));
        if (holeT < 1.15f && cc != null && !paused && !shopOpen)
        {
            var to = holeCenter - cam.transform.position;
            float ty = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float tp = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg - 2f;
            float k = 1f - Mathf.Exp(-1.6f * dt);
            yaw = Mathf.LerpAngle(yaw, ty, k);
            pitch = Mathf.Lerp(pitch, tp, k);
        }

        holeTick -= dt;
        if (holeTick > 0f) return;
        holeTick = 0.1f;
        // straight into the void, no bag needed: everything it eats is sold on the spot
        int got = field.Remove(new GroundSegment(holeGround,holeGround), r, int.MaxValue, lastPatch, LastPatchRadius);
        CollectFinds(holeGround, r);
        CollectGold(holeGround, r);
        if (got > 0)
        {
            long gain = (long)got * Values[valueTier].mult;
            money += gain;
            totalMowed += got;
            // the tally pops on the edge where it is eating, not over the hole itself
            float a = Random.Range(0f, Mathf.PI * 2f);
            var edge = holeGround + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r * 0.8f;
            edge.y = H(edge.x, edge.z) + 1f;
            OnMowed(edge, got);
            CheckMilestones();
            Fx.I.Suck(holeCenter, holeGround, r, 70);
        }
    }
}

// Turns a quad to face whichever camera is rendering, fully (flashes and glows, not upright sprites).
public class FaceCamera : MonoBehaviour
{
    public static Camera Target;
    void LateUpdate()
    {
        var cam = Target != null ? Target : Camera.main;
        if (cam != null) transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position, cam.transform.up);
    }
}
