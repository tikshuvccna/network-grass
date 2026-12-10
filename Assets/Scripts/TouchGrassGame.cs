using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

// Self-building prototype: drop this component on an empty GameObject in an empty scene and press Play.
// Loop: mow blades -> bag fills -> walk to the stall (auto-sell) -> buy upgrades -> mow faster.
// HUD and feedback live in TouchGrassGame.UI.cs.
public partial class TouchGrassGame : MonoBehaviour
{
    public class Tool
    {
        public string name, icon, sfx, stat; public long price; public int count; public float radius;
        public float cooldown; public float reach; public bool auto; public float speedMul = 1f;
        public int special;   // 0 plain, 1 drone swarm, 2 orbital laser, 3 black hole (TouchGrassGame.Endgame.cs)
    }

    public static readonly Tool[] Tools =
    {
        new Tool { name = "פינצטה",      icon = "tweezers",      sfx = "pluck",  stat = "עלה אחד בכל תלישה",   price = 0,     count = 1,     radius = 0.35f, cooldown = 0.22f, reach = 2.6f },
        new Tool { name = "מספרי ציפורניים", icon = "nail_scissors", sfx = "snip",   stat = "6 עלים בכל גזירה",   price = 40,    count = 6,     radius = 0.30f, cooldown = 0.25f, reach = 2.6f },
        new Tool { name = "מזמרה", icon = "shears",        sfx = "shears", stat = "40 עלים בכל גזירה",  price = 600,   count = 40,    radius = 0.60f, cooldown = 0.30f, reach = 2.8f },
        new Tool { name = "חרמש",        icon = "scythe",        sfx = "scythe", stat = "600 עלים בכל הנפה", price = 6000, count = 600,   radius = 1.60f, cooldown = 0.55f, reach = 3.2f },
        new Tool { name = "מכסחת דחיפה",    icon = "push_mower",    sfx = "",       stat = "מכסחת פס בזמן ההליכה", price = 60000, count = 99999, radius = 0.31f, cooldown = 0.05f, auto = true },
        // you sit on this one: it drives at its own speed (RideSpeed), shoes only help once they are faster
        new Tool { name = "מכסחת רכיבה", icon = "ride_mower",    sfx = "",       stat = "פס רחב, 36 קמ\"ש", price = 250000, count = 99999, radius = 0.46f, cooldown = 0.05f, auto = true },
        // the endgame stops pretending: you climb off the mower and let technology do it
        new Tool { name = "נחיל רחפנים",   icon = "drone",         sfx = "",       stat = "8 רחפנים מכסחים כשמחזיקים קליק", price = 2000000, count = 99999, radius = 1.1f, cooldown = 0.08f, auto = true, special = 1 },
        // past the drones the hill runs out fast: these two are tuned so a third of it is left for the hole
        new Tool { name = "לייזר מהחלל", icon = "satellite",     sfx = "",       stat = "שורף מכתש של 8 מטר מהחלל", price = 22000000, count = 9999999, radius = 8f, cooldown = 1.8f, reach = 220f, special = 2 },
        new Tool { name = "חור שחור",    icon = "black_hole",    sfx = "",       stat = "מנקה 18 מטר סביב המערבולת", price = 30000000, count = int.MaxValue, radius = 18f, cooldown = 0.5f, reach = 220f, special = 3 },
    };
    public const float RideSpeed = 10f;   // m/s on the ride-on mower
    public static readonly (string name, string icon, long price, int cap)[] Packs =
    {
        ("כיס", "icon_pocket", 0, 10), ("שקית", "icon_plastic_bag", 30, 60), ("שק", "icon_sack", 400, 400),
        ("מריצה", "icon_wheelbarrow", 4000, 3000), ("נגרר", "icon_trailer", 35000, 25000), ("משאית", "icon_truck", 180000, 250000),
        ("צפלין משא", "icon_zeppelin", 1500000, 3000000), ("מימד כיס", "icon_portal", 8000000, int.MaxValue),
    };
    public static readonly (string name, string icon, long price, int mult)[] Values =
    {
        ("דשא תלוש", "icon_grass", 0, 1), ("חבילות קש", "icon_hay", 1500, 2), ("שייק אורגני", "icon_smoothie", 25000, 4),
        ("NFT של דשא", "icon_nft", 800000, 20), ("מטבע $GRASS", "icon_memecoin", 4000000, 100),
    };
    public static readonly (string name, string icon, long price, float speed)[] Shoes =
    {
        ("נעלי ספורט", "icon_sneakers", 0, 4.5f), ("נעלי ריצה", "icon_running", 150, 6f), ("גלגיליות", "icon_skates", 3000, 8f),
        ("מגפי סילון", "icon_jetboots", 900000, 13f),
    };
    public static string CapText(int cap) => cap == int.MaxValue ? "בלי הגבלה" : Fmt(cap);
    public static string HoldsText(int cap) => cap == int.MaxValue ? "מכיל דשא בלי הגבלה" : "מכיל " + Fmt(cap) + " עלים";

    // Things buried in the grass: cheap ones near the start, valuable ones far away.
    static readonly (string model, string label, long value, int count, float size)[] FindDefs =
    {
        ("find_paperclip", "מהדק", 50, 16, 0.45f),
        ("find_floppy", "דיסקט", 250, 12, 0.45f),
        ("find_mouse", "עכבר מחשב", 1000, 10, 0.5f),
        ("find_folder", "תיקייה צהובה", 4000, 8, 0.55f),
        ("find_bin", "פח מחזור", 15000, 6, 0.7f),
        ("find_monitor", "מסך ישן", 60000, 4, 0.8f),
    };
    class Find { public string label, model; public long value; public Vector3 pos; public GameObject go; public Transform vis; public float phase; }
    readonly List<Find> finds = new List<Find>();
    public int findsTotal, findsFound;

    class GoldTuft { public Vector3 pos; public GameObject go; }
    readonly List<GoldTuft> golds = new List<GoldTuft>();
    GameObject goldRoot, findRoot;
    public int goldFound, goldTotal;

    static readonly long[] Milestones = { 50, 250, 1000, 5000, 20000, 75000, 200000, 400000, 650000, 850000 };
    public int milestoneIdx;

    public bool finished;
    float finishedT;
    DesktopFinale desktopFinale;

    // ---- state (public so it can be poked from the editor while testing)
    public GrassField field;
    public long money;
    public int carried;
    public double carriedValue;
    public long totalMowed;
    public int toolTier, packTier, valueTier, shoeTier;
    [SerializeField] int highestPurchasedToolTier;
    public int PurchasedToolTier => Mathf.Max(highestPurchasedToolTier, toolTier);
    public bool shopOpen, blissView;
    public int combo;
    float comboTimer, comboAccum, fullWarnT;

    Camera cam, blissCam;
    MeshCollider hillCol;
    CharacterController cc;
    Transform handRoot, bodyRoot, beacon;
    float yaw, pitch, vy, cooldown, toolKick, swingT = 1f, bobT, moveAmt, snipT = 9f, equipT = 1f, turnLean;
    float kickPitch, kickFov, fovBase = 70f, prevSwing = 1f;
    SlashFx slash;
    int lastStep;
    static readonly float[] Recoil = { 0.12f, 0.16f, 0.23f, 0.48f };
    bool nearStall, wasNearStall, mowing;
    Vector3 stallPos;
    static readonly Vector3 HandBase = new Vector3(0.25f, -0.22f, 0.5f);

    readonly Dictionary<Color, Material> matCache = new Dictionary<Color, Material>();
    Shader litShader, unlitShader;

    public Camera ActiveCam => blissView ? blissCam : cam;
    public Vector3 StallPos => stallPos;
    public Vector3 PlayerPos => cc != null ? cc.transform.position : Vector3.zero;

    // ---------------------------------------------------------------- world

    public static float H(float x, float z)
    {
        // The two hills of the field were fitted (differential evolution on the skyline) so that from the
        // title viewpoint (BlissPos) their silhouette lands on the wallpaper's: crest left of centre, then
        // a long gentle fall to the right. The front hill is a rotated gaussian with a long western tail;
        // a taller hill sits behind it on the left; a far ridge only shows through the haze.
        float ax = x - 19.90f, az = z - 19.52f;
        float au = ax * HillCos + az * HillSin, aw = -ax * HillSin + az * HillCos;
        float asu = au < 0f ? 126.15f : 54.90f;
        float a = 13.10f * Mathf.Exp(-(au * au / (2f * asu * asu) + aw * aw / (2f * 22.71f * 22.71f)));
        float bx = x + 35.30f, bz = z - 35.17f;
        float b = 17.81f * Mathf.Exp(-(bx * bx / (2f * 45f * 45f) + bz * bz / (2f * 26f * 26f)));
        float cx = x - 300f, cz = z - 420f;
        float c = 62f * Mathf.Exp(-(cx * cx / (2f * 150f * 150f) + cz * cz / (2f * 45f * 45f)))
                + 40f * Mathf.Exp(-((x - 120f) * (x - 120f) / (2f * 110f * 110f) + (z - 430f) * (z - 430f) / (2f * 40f * 40f)));
        float h = a + b + c + 0.5f * Mathf.Sin(x * 0.05f + 0.7f) * Mathf.Cos(z * 0.045f);

        // a ring of rolling hills well clear of the field, so no view ever ends on a flat plain
        float rx = x + 12f, rz = z - 14f;
        float ring = Mathf.InverseLerp(125f, 235f, Mathf.Sqrt(rx * rx + rz * rz));
        if (ring > 0f)
        {
            ring = ring * ring * (3f - 2f * ring);
            float far = 26f * G(x, z, -215f, -165f, 95f, 70f) + 30f * G(x, z, 190f, -195f, 85f, 75f)
                      + 24f * G(x, z, -265f, 70f, 75f, 95f) + 32f * G(x, z, 245f, 105f, 90f, 85f)
                      + 22f * G(x, z, -10f, -335f, 150f, 60f)
                      + 6f * (Mathf.Sin(x * 0.017f + 1.3f) * Mathf.Cos(z * 0.013f - 0.4f) + 1f);
            h += far * ring;
        }
        return h;
    }

    static readonly float HillCos = Mathf.Cos(-0.2021f), HillSin = Mathf.Sin(-0.2021f);

    static float G(float x, float z, float cx, float cz, float sx, float sz)
    {
        float dx = (x - cx) / sx, dz = (z - cz) / sz;
        return Mathf.Exp(-0.5f * (dx * dx + dz * dz));
    }

    void Awake()
    {
        // Anything the scene shipped with (default camera / light) is replaced by our own.
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            if (root == gameObject) continue;
            if (root.GetComponentInChildren<Camera>() != null || root.GetComponentInChildren<Light>() != null)
                root.SetActive(false);
        }

        QualitySettings.antiAliasing = 4;
        QualitySettings.shadowDistance = 60f;
        bool srp = GraphicsSettings.currentRenderPipeline != null;
        litShader = srp ? (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("HDRP/Lit")) : null;
        if (litShader == null) litShader = Shader.Find("Standard");
        unlitShader = srp ? (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("HDRP/Unlit")) : null;
        if (unlitShader == null) unlitShader = Shader.Find("Unlit/Color");

        Settings.Load();
        gameObject.AddComponent<Sfx>();
        gameObject.AddComponent<Fx>();

        BuildSkyAndLight();
        BuildTerrain();
        BuildLightMap();
        BuildStall();
        BuildRoad();
        BuildPlayer();
        BuildCar();

        field = gameObject.AddComponent<GrassField>();
        grassMat = new Material(Sh("TouchGrass/Grass", litShader)) { name = "Grass" };
        grassMat.mainTexture = GradientTex(new Color(0.10f, 0.34f, 0.05f), new Color(0.36f, 0.72f, 0.14f));
        grassMat.color = Color.white;
        Matte(grassMat);
        field.Build(H, grassMat, new Vector2(5f, -56f), 2.6f);
        field.cullCam = cam;

        BuildFinds();
        BuildGold();
        BakeIcons();
        BuildToolModel();
        ApplyQuality();
        LockCursor(skipTitle);
        PostFX.menuBlur = 0f;
        blissBasePos = blissCam.transform.position;
        blissBaseRot = blissCam.transform.rotation;
        // a fresh launch opens on the title card; regrowing the hill drops straight back in
        Time.timeScale = 1f;
        if (skipTitle) { skipTitle = false; introT = 0f; Hint("החזיקו <b>קליק</b> כדי לתלוש דשא", 7f); }
        else
        {
            // Wait on the landscape until the player starts the drive.
            SetBliss(true);
            ShowPickups(false);
            WallpaperGrade(true);
            onTitle = true;
        }
    }

    // golden tufts and buried finds stay hidden while the wallpaper view is on screen
    void ShowPickups(bool on)
    {
        if (goldRoot != null) goldRoot.SetActive(on);
        if (findRoot != null) findRoot.SetActive(on);
    }

    // ---------------------------------------------------------------- title
    public static bool skipTitle;
    public bool onTitle;
    float titleT, introT = 9f;
    Vector3 blissBasePos;
    Quaternion blissBaseRot;

    void UpdateTitle(float dt)
    {
        float before = titleT;
        titleT += Mathf.Min(dt, 0.05f);
        // the logo lands with a low rush of air
        if (before < 0.3f && titleT >= 0.3f) Sfx.I.Play("whoosh", 0.55f, 0.72f);
        // Gentle drift keeps the landscape alive while the menu waits.
        float k = titleT;
        blissCam.transform.position = blissBasePos + blissBaseRot * new Vector3(Mathf.Sin(k * 0.21f) * 0.25f, Mathf.Sin(k * 0.13f) * 0.12f, 0f);
        blissCam.transform.rotation = blissBaseRot * Quaternion.Euler(Mathf.Sin(k * 0.17f) * 0.15f, Mathf.Sin(k * 0.11f) * 0.25f, 0f);
        if (In.Confirm()) BeginFromMenu();
    }

    // DemoDirector: restart the logo animation when recording begins on the title card
    public void ReplayTitle() { if (onTitle) titleT = 0f; }

    void BeginFromMenu()
    {
        if (!onTitle) return;
        onTitle = false;
        LockCursor(true);
        Sfx.I.Play("click", .6f);
        StartIntro();
    }

    void StartGame()
    {
        onTitle = false;
        LockCursor(true);
        WebBridge.Send("start", "");
        blissCam.transform.SetPositionAndRotation(blissBasePos, blissBaseRot);
        SetBliss(false);
        ShowPickups(true);
        WallpaperGrade(false);   // the game palette returns under the cut to black
        introT = 0f;
        equipT = 0f;
        Sfx.I.Play("whoosh", 0.7f);
        Hint("החזיקו <b>קליק</b> כדי לתלוש דשא", 7f);
    }

    void BakeIcons()
    {
        var front = new Vector3(0f, 0f, 0f);
        var tq = new Vector3(-12f, -32f, 0f);
        IconBaker.Bake("tweezers", new Vector3(0f, 0f, -35f));
        IconBaker.Bake("nail_scissors", front);
        IconBaker.Bake("shears", new Vector3(0f, 0f, -40f));
        IconBaker.Bake("scythe", front);
        IconBaker.Bake("push_mower", new Vector3(-8f, 25f, 0f));
        IconBaker.Bake("ride_mower", new Vector3(-10f, 145f, 0f));
        IconBaker.Bake("drone", tq);
        IconBaker.Bake("satellite", tq);
        IconBaker.Bake("black_hole", new Vector3(-20f, 0f, 0f));
        // flat things face the camera rather than the usual three-quarter turn
        IconBaker.Bake("icon_nft", new Vector3(0f, -70f, 0f));
        IconBaker.Bake("icon_memecoin", new Vector3(0f, -65f, 0f));
        IconBaker.Bake("stall", front);
        foreach (var p in Packs) IconBaker.Bake(p.icon, tq);
        foreach (var v in Values) IconBaker.Bake(v.icon, tq);
        foreach (var s in Shoes) IconBaker.Bake(s.icon, tq);
        foreach (var f in FindDefs) IconBaker.Bake(f.model, tq);
        IconBaker.Bake("icon_coin", new Vector3(0f, 90f, 0f));
    }

    void BuildFinds()
    {
        var rng = new System.Random(42);
        var start = new Vector2(0f, -50f);
        int total = 0;
        foreach (var d in FindDefs) total += d.count;
        var pts = new List<Vector2>();
        while (pts.Count < total)
        {
            var p = new Vector2(GrassField.Cx + ((float)rng.NextDouble() * 2f - 1f) * GrassField.Rx,
                                GrassField.Cz + ((float)rng.NextDouble() * 2f - 1f) * GrassField.Rz);
            if (GrassField.Edge(p.x, p.y) > 0.8f || (p - start).magnitude < 3f) continue;
            bool tooClose = false;
            foreach (var q in pts) if ((q - p).magnitude < 4f) { tooClose = true; break; }
            if (!tooClose) pts.Add(p);
        }
        pts.Sort((a, b) => (a - start).sqrMagnitude.CompareTo((b - start).sqrMagnitude));

        var root = new GameObject("Finds").transform;
        findRoot = root.gameObject;
        int idx = 0;
        foreach (var d in FindDefs)
        for (int i = 0; i < d.count; i++, idx++)
        {
            var p = pts[idx];
            var pos = new Vector3(p.x, H(p.x, p.y), p.y);
            var holder = new GameObject(d.model).transform;
            holder.SetParent(root, false);
            holder.position = pos;
            holder.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
            var vis = SpawnModel(d.model, holder, new Vector3(0, d.size * 0.4f, 0), Quaternion.identity, d.size);
            if (vis == null)
                vis = Prim(PrimitiveType.Cube, holder, new Vector3(0, d.size * 0.25f, 0), Vector3.zero, Vector3.one * d.size * 0.5f, Mat(new Color(1f, 0.8f, 0.1f)));
            finds.Add(new Find { label = d.label, model = d.model, value = d.value, pos = pos, go = holder.gameObject, vis = vis.transform, phase = (float)rng.NextDouble() * 6f });
        }
        findsTotal = finds.Count;
    }

    // Shiny golden tufts sprinkled over both hills: instant cash and a sparkle when mowed.
    void BuildGold()
    {
        var blade = GrassField.MakeBlade();
        var parts = new List<CombineInstance>();
        for (int i = 0; i < 9; i++)
        {
            float a = i / 9f * 360f, r = i == 0 ? 0f : 0.06f;
            var m = Matrix4x4.TRS(Quaternion.Euler(0, a, 0) * new Vector3(r, 0, 0), Quaternion.Euler(-12f + i * 3f, a + 180f, 0), new Vector3(1.3f, 0.55f + (i % 3) * 0.1f, 1.3f));
            parts.Add(new CombineInstance { mesh = blade, transform = m });
        }
        var tuft = new Mesh { name = "GoldTuft" };
        tuft.CombineMeshes(parts.ToArray(), true, true);
        tuft.RecalculateNormals();
        var mat = new Material(litShader) { name = "Gold" };
        mat.color = new Color(1f, 0.74f, 0.16f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.55f);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.75f);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", new Color(1f, 0.62f, 0.12f) * 0.3f);

        var root = new GameObject("GoldTufts").transform;
        goldRoot = root.gameObject;
        var rng = new System.Random(77);
        var start = new Vector2(0f, -50f);
        // three guaranteed early ones so the player meets the mechanic in the first minute
        var seeds = new List<Vector2> { new Vector2(-1.5f, -47f), new Vector2(2.2f, -45.5f), new Vector2(-3.5f, -43f) };
        while (seeds.Count < 130)
        {
            var p = new Vector2(GrassField.Cx + ((float)rng.NextDouble() * 2f - 1f) * GrassField.Rx,
                                GrassField.Cz + ((float)rng.NextDouble() * 2f - 1f) * GrassField.Rz);
            if (GrassField.Edge(p.x, p.y) > 0.85f || (p - start).magnitude < 2.5f || (p - new Vector2(5f, -56f)).magnitude < 3f) continue;
            seeds.Add(p);
        }
        foreach (var p in seeds)
        {
            var go = new GameObject("Gold");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(p.x, H(p.x, p.y), p.y);
            go.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
            go.AddComponent<MeshFilter>().sharedMesh = tuft;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            golds.Add(new GoldTuft { pos = go.transform.position, go = go });
        }
        goldTotal = golds.Count;
    }

    long GoldValue => 5L * (PurchasedToolTier + 1) * (PurchasedToolTier + 1) * Values[valueTier].mult;

    void CollectFinds(Vector3 p, float r) => CollectFinds(new GroundSegment(p, p), r);

    void CollectFinds(GroundSegment pass, float r)
    {
        for (int i = finds.Count - 1; i >= 0; i--)
        {
            var f = finds[i];
            if (pass.DistanceSquared(f.pos.x, f.pos.z) > r * r) continue;
            finds.RemoveAt(i);
            Destroy(f.go);
            findsFound++;
            money += f.value;
            Fx.I.Sparkle(f.pos + Vector3.up * 0.4f, 40, 0.35f, 2.2f, new Color(1f, 0.9f, 0.5f));
            Fx.I.Shake(0.25f);
            kickFov = Mathf.Min(kickFov + 5f, 8f);   // the lens breathes out on a big find
            Sfx.I.Play("find", 0.9f, 1f, 0.15f);
            OnFind(f.label, f.model, f.value, f.pos);
        }
    }

    void CollectGold(Vector3 p, float r) => CollectGold(new GroundSegment(p, p), r);

    void CollectGold(GroundSegment pass, float r)
    {
        for (int i = golds.Count - 1; i >= 0; i--)
        {
            var g = golds[i];
            if (pass.DistanceSquared(g.pos.x, g.pos.z) > r * r) continue;
            golds.RemoveAt(i);
            Destroy(g.go);
            goldFound++;
            long v = GoldValue;
            money += v;
            Fx.I.Sparkle(g.pos + Vector3.up * 0.5f, 22, 0.25f, 1.6f, new Color(1f, 0.82f, 0.3f));
            Sfx.I.Play("gold", 0.75f, UnityEngine.Random.Range(0.95f, 1.08f), 0.05f);
            OnGold(v, g.pos);
        }
    }

    void CheckMilestones()
    {
        while (milestoneIdx < Milestones.Length && totalMowed >= Milestones[milestoneIdx])
        {
            long m = Milestones[milestoneIdx++];
            long bonus = MilestoneBonus(m);
            money += bonus;
            Sfx.I.Play("milestone", 0.85f, 1f, 0.4f);
            OnMilestone(m, bonus);
        }
    }

    // Bakes sun-on-terrain brightness around the grass field so blades shade like the hill under them.
    void BuildLightMap()
    {
        const int res = 256; const float ox = -100f, oz = -64f, size = 180f;
        var sunDir = Quaternion.Euler(40f, 70f, 0f) * Vector3.forward;
        var tex = new Texture2D(res, res, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[res * res];
        for (int y = 0; y < res; y++)
        for (int x = 0; x < res; x++)
        {
            float wx = ox + size * (x + 0.5f) / res, wz = oz + size * (y + 0.5f) / res;
            var nrm = new Vector3(H(wx - 0.5f, wz) - H(wx + 0.5f, wz), 1f, H(wx, wz - 0.5f) - H(wx, wz + 0.5f)).normalized;
            float nl = Mathf.Clamp01(Vector3.Dot(nrm, -sunDir));
            px[y * res + x] = new Color(nl, nl, nl, 1f);
        }
        tex.SetPixels(px); tex.Apply();
        Shader.SetGlobalTexture("_TGLight", tex);
        Shader.SetGlobalVector("_TGLightRect", new Vector4(ox, oz, 1f / size, 0f));
    }

    static Shader Sh(string name, Shader fallback)
    {
        var s = Shader.Find(name);
        return s != null ? s : fallback;
    }

    static void Matte(Material m)
    {
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0f);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
    }

    Material Mat(Color c, bool unlit = false)
    {
        var key = unlit ? new Color(c.r, c.g, c.b, 0.5f) : c;
        if (matCache.TryGetValue(key, out var m)) return m;
        m = new Material(unlit ? unlitShader : litShader);
        m.color = c;
        Matte(m);
        matCache[key] = m;
        return m;
    }

    static Texture2D GradientTex(Color bottom, Color top)
    {
        var t = new Texture2D(2, 16, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 16; y++)
        {
            var c = Color.Lerp(bottom, top, y / 15f);
            t.SetPixel(0, y, c); t.SetPixel(1, y, c);
        }
        t.Apply();
        return t;
    }

    void BuildSkyAndLight()
    {
        var lg = new GameObject("Sun");
        var light = lg.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.55f;
        light.color = new Color(1f, 0.93f, 0.80f);
        light.shadows = LightShadows.Soft;
        light.shadowStrength = 0.75f;
        light.shadowBias = 0.03f; light.shadowNormalBias = 0.25f;
        lg.transform.rotation = Quaternion.Euler(40f, 70f, 0f);
        RenderSettings.sun = light;

        // shared lighting for the custom shaders (TGCommon.cginc)
        var skyTop = new Color(0.10f, 0.33f, 0.86f);
        var skyHor = new Color(0.66f, 0.82f, 0.98f);
        Shader.SetGlobalVector("_TGSunDir", -lg.transform.forward);
        Shader.SetGlobalColor("_TGSunCol", (light.color * light.intensity).linear);
        Shader.SetGlobalColor("_TGSkyTop", skyTop.linear);
        Shader.SetGlobalColor("_TGSkyHor", skyHor.linear);
        Shader.SetGlobalColor("_TGGroundAmb", new Color(0.30f, 0.42f, 0.16f).linear);
        Shader.SetGlobalVector("_TGFogP", new Vector4(0.0016f, 0.012f, 0f, 0.92f));
        var wind = new Vector2(0.8f, 0.6f).normalized;
        Shader.SetGlobalVector("_TGWind", new Vector4(wind.x, wind.y, 0.10f, 0.9f));
        Shader.SetGlobalVector("_TGPlayer", new Vector4(0f, -999f, 0f, 0.9f));

        var customSky = Shader.Find("TouchGrass/Sky");
        if (customSky != null)
        {
            RenderSettings.skybox = new Material(customSky);
            Clouds.Apply(RenderSettings.skybox);
        }
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.50f, 0.64f, 0.88f);
        RenderSettings.ambientEquatorColor = new Color(0.50f, 0.60f, 0.50f);
        RenderSettings.ambientGroundColor = new Color(0.22f, 0.34f, 0.12f);
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.fog = false;   // the custom shaders do their own height haze

        // a sky-only reflection probe so metal and glossy plastic pick up the blue sky and green lawn
        var probe = new GameObject("SkyProbe").AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        probe.cullingMask = 0;
        probe.clearFlags = ReflectionProbeClearFlags.Skybox;
        probe.size = new Vector3(4000f, 4000f, 4000f);
        probe.resolution = 128;
        probe.hdr = true;
        probe.RenderProbe();
    }

    void BuildTerrain()
    {
        const int res = 240; const float size = 900f;
        var v = new Vector3[(res + 1) * (res + 1)];
        var uv = new Vector2[v.Length];
        var tris = new int[res * res * 6];
        for (int z = 0, i = 0; z <= res; z++)
        for (int x = 0; x <= res; x++, i++)
        {
            float px = -size / 2f + size * x / res, pz = -size / 2f + size * z / res;
            v[i] = new Vector3(px, H(px, pz), pz);
            uv[i] = new Vector2((float)x / res, (float)z / res);
        }
        for (int z = 0, t = 0; z < res; z++)
        for (int x = 0; x < res; x++)
        {
            int a = z * (res + 1) + x, b = a + res + 1;
            tris[t++] = a; tris[t++] = b; tris[t++] = a + 1;
            tris[t++] = a + 1; tris[t++] = b; tris[t++] = b + 1;
        }
        var mesh = new Mesh { name = "Hill", vertices = v, uv = uv, triangles = tris };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var go = new GameObject("Hill");
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var m = new Material(Sh("TouchGrass/Ground", litShader)) { name = "Ground" };
        m.SetVector("_Region", new Vector4(GrassField.Cx, GrassField.Cz, 1f / GrassField.Rx, 1f / GrassField.Rz));
        Matte(m);
        go.AddComponent<MeshRenderer>().sharedMaterial = m;
        hillCol = go.AddComponent<MeshCollider>();
        hillCol.sharedMesh = mesh;
    }

    void BuildStall()
    {
        stallPos = new Vector3(5f, H(5f, -56f), -56f);
        var root = new GameObject("Stall").transform;
        root.position = stallPos;
        root.rotation = Quaternion.Euler(0f, -12f, 0f);
        if (SpawnModel("stall", root, new Vector3(0, 1.5f, 0), Quaternion.Euler(0, 180f, 0), 3f) != null)
        {
            var block = new GameObject("StallCollider");
            block.transform.SetParent(root, false);
            var bc = block.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, 1.5f, 0); bc.size = new Vector3(2.2f, 3f, 2.8f);
        }
        else
        {
            var wood = Mat(new Color(0.55f, 0.36f, 0.18f));
            Prim(PrimitiveType.Cube, root, new Vector3(0, 0.5f, 0), Vector3.zero, new Vector3(3f, 1f, 1f), wood, true);
            Prim(PrimitiveType.Cube, root, new Vector3(0, 2.55f, 0), new Vector3(-8f, 0, 0), new Vector3(3.6f, 0.15f, 2f), Mat(new Color(0.85f, 0.15f, 0.12f)));
        }

        // a small painted board on the counter instead of a billboard-sized banner
        var board = Prim(PrimitiveType.Cube, root, new Vector3(0, 1.32f, -1.02f), new Vector3(-8f, 0, 0), new Vector3(1.25f, 0.42f, 0.05f), Mat(new Color(0.16f, 0.42f, 0.88f)));
        board.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        try
        {
            var tg = new GameObject("SignText");
            tg.transform.SetParent(root, false);
            tg.transform.localPosition = new Vector3(0, 1.32f, -1.05f);
            tg.transform.localRotation = Quaternion.Euler(-8f, 0f, 0f);
            var tm = tg.AddComponent<TextMesh>();
            tm.text = Heb.Visual("מתג");
            tm.fontSize = 96; tm.characterSize = 0.028f;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
            var f = Resources.Load<Font>("Fonts/SecularOne-Regular") ?? Font.CreateDynamicFontFromOSFont(new[] { "Arial Rounded MT Bold", "Segoe UI Black", "Arial" }, 96);
            tm.font = f;
            var sm = new Material(Shader.Find("TouchGrass/Sprite")) { mainTexture = f.material.mainTexture };
            sm.SetFloat("_AlphaOnly", 1f);
            tg.GetComponent<MeshRenderer>().sharedMaterial = sm;
            Font.textureRebuilt += font => { if (font == f) sm.mainTexture = f.material.mainTexture; };
        }
        catch (Exception e) { Debug.LogWarning("Sign text skipped: " + e.Message); }

        // a big spinning coin above the stall: wayfinding from anywhere on the hill
        beacon = new GameObject("Beacon").transform;
        beacon.position = stallPos + Vector3.up * 4.4f;
        if (SpawnModel("icon_coin", beacon, Vector3.zero, Quaternion.identity, 1.1f) == null)
            Prim(PrimitiveType.Cylinder, beacon, Vector3.zero, new Vector3(90f, 0, 0), new Vector3(0.9f, 0.08f, 0.9f), Mat(new Color(1f, 0.8f, 0.2f)));
        foreach (var r in beacon.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
    }

    void BuildPlayer()
    {
        var pg = new GameObject("Player");
        pg.transform.position = new Vector3(0f, H(0f, -50f) + 0.2f, -50f);
        cc = pg.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.9f, 0);
        cc.slopeLimit = 60f; cc.stepOffset = 0.4f;

        var cg = new GameObject("PlayerCam") { tag = "MainCamera" };
        cg.transform.SetParent(pg.transform, false);
        cg.transform.localPosition = new Vector3(0, 1.65f, 0);
        cam = cg.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f; cam.farClipPlane = 1500f; cam.fieldOfView = 70f;
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.allowHDR = true; cam.allowMSAA = true;
        cg.AddComponent<PostFX>();
        cg.AddComponent<AudioListener>();
        slash = SlashFx.Create(cg.transform);

        handRoot = new GameObject("Hand").transform;
        handRoot.SetParent(cg.transform, false);
        handRoot.localPosition = HandBase;
        bodyRoot = new GameObject("Vehicle").transform;
        bodyRoot.SetParent(pg.transform, false);

        // Fixed "wallpaper" camera to show overall progress (Tab).
        var bg = new GameObject("BlissCam");
        bg.transform.SetPositionAndRotation(BlissPos, BlissRot);
        blissCam = bg.AddComponent<Camera>();
        blissCam.fieldOfView = BlissFov; blissCam.farClipPlane = 1500f;
        blissCam.clearFlags = CameraClearFlags.Skybox;
        blissCam.allowHDR = true; blissCam.allowMSAA = true;
        bg.AddComponent<PostFX>().lensDirt = 4f;   // the wallpaper view stays clean: less dust on the lens
        blissCam.enabled = false;
        FaceCamera.Target = cam;
    }

    GameObject Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material m, bool keepCollider = false)
    {
        var g = GameObject.CreatePrimitive(type);
        if (!keepCollider)
        {
            var col = g.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);
        }
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(euler);
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    // Generated GLB models live in Assets/Resources/Models. They come normalised to a unit cube
    // with arbitrary orientation, so each one gets its own rotation and scale here.
    GameObject SpawnModel(string name, Transform parent, Vector3 pos, Quaternion rot, float scale)
    {
        var prefab = Resources.Load<GameObject>("Models/" + name);
        if (prefab == null) return null;
        var g = Instantiate(prefab, parent);
        g.transform.localPosition = pos;
        g.transform.localRotation = rot;
        g.transform.localScale = Vector3.one * scale;
        foreach (var c in g.GetComponentsInChildren<Collider>()) Destroy(c);
        ApplyPropLook(g);
        return g;
    }

    static Shader propShader;
    static readonly Dictionary<Material, Material> propMats = new Dictionary<Material, Material>();

    // Swaps the importer's flat material for the game's PBR prop shader (sky reflections, metal, haze).
    static void ApplyPropLook(GameObject g)
    {
        if (propShader == null) propShader = Shader.Find("TouchGrass/Prop");
        if (propShader == null) return;
        foreach (var r in g.GetComponentsInChildren<Renderer>())
        {
            var src = r.sharedMaterials;
            for (int i = 0; i < src.Length; i++)
            {
                var s = src[i];
                if (s == null) continue;
                if (!propMats.TryGetValue(s, out var m))
                {
                    m = new Material(propShader) { name = s.name + "_prop" };
                    Texture t = s.HasProperty("baseColorTexture") ? s.GetTexture("baseColorTexture") : s.HasProperty("_MainTex") ? s.GetTexture("_MainTex") : null;
                    if (t != null) m.SetTexture("_MainTex", t);
                    if (s.HasProperty("baseColorFactor")) m.SetColor("_Color", s.GetColor("baseColorFactor"));
                    propMats[s] = m;
                }
                src[i] = m;
            }
            r.sharedMaterials = src;
        }
    }

    public void BuildToolModel()
    {
        for (int i = handRoot.childCount - 1; i >= 0; i--) Destroy(handRoot.GetChild(i).gameObject);
        for (int i = bodyRoot.childCount - 1; i >= 0; i--) Destroy(bodyRoot.GetChild(i).gameObject);
        lastMowerInputFrame = -2;
        cam.transform.localPosition = EyePosition;
        equipT = 0f;
        highestPurchasedToolTier = PurchasedToolTier;
        toolKick = 0f;
        swingT = prevSwing = 1f;
        snipT = 9f;
        if (toolTier == 6) EnsureDrones();
        else DespawnDrones();
        if (SpawnToolModel()) return;
        // fallback stand-in when a generated model is missing
        Prim(PrimitiveType.Cube, toolTier >= 4 ? bodyRoot : handRoot, new Vector3(0, 0, 0.3f), Vector3.zero, new Vector3(0.05f, 0.05f, 0.3f), Mat(new Color(0.78f, 0.80f, 0.84f)));
    }

    // ---------------------------------------------------------------- loop

    void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
        WebBridge.Send("play", locked ? "1" : "0");   // the page shows its touch controls only while playing
    }

    float ComboMult => combo >= 100 ? 3f : combo >= 50 ? 2.5f : combo >= 25 ? 2f : combo >= 10 ? 1.5f : 1f;
    // slow tools (the laser recharges for 1.8 s) get the grace they need to keep a streak alive
    float ComboWindow => Mathf.Max(1.1f, Tools[toolTier].cooldown + 0.6f);
    public float MoveSpeed => toolTier == 5 ? Mathf.Max(RideSpeed, Shoes[shoeTier].speed) : Shoes[shoeTier].speed * Tools[toolTier].speedMul;
    static long MilestoneBonus(long m) => m / 2;   // flat: multiplying it by the product tier made late milestones out-earn mowing

    void Update()
    {
        float dt = Time.deltaTime;
        if (cc != null)
        {
            bool vehicle = toolTier == 4 || toolTier == 5;
            var pp = vehicle ? bodyRoot.TransformPoint(BladeHub) : cc.transform.position;
            float pr = vehicle ? Tools[toolTier].radius : toolTier > 5 ? 1.8f : 0.85f;
            Shader.SetGlobalVector("_TGPlayer", new Vector4(pp.x, pp.y, pp.z, pr));
        }
        UpdateHud(Time.unscaledDeltaTime);
        AnimateWorld(dt);
        UpdateEndgame(dt);
        introT += Time.unscaledDeltaTime;

        // menus blur the world behind them and close the world's audio down
        bool menu = (shopOpen || unlockNow != null || paused) && !finished && !onTitle && !onIntro;
        PostFX.menuBlur = Mathf.MoveTowards(PostFX.menuBlur, menu ? 1f : 0f, Time.unscaledDeltaTime * 4f);
        Sfx.I.muffle = menu ? 1f : 0f;

        if (onIntro) { UpdateIntro(Time.unscaledDeltaTime); return; }
        if (onTitle) { Sfx.I.Engine(null, 0f, 1f); UpdateTitle(Time.unscaledDeltaTime); return; }

        // finale: the whole hill is bald
        if (finished)
        {
            WebFinale();
            finishedT += dt;
            if (finishedT >= DesktopFinale.RevealTime)
            {
                if (desktopFinale == null)
                {
                    desktopFinale = new GameObject("Desktop finale").AddComponent<DesktopFinale>();
                    desktopFinale.Begin(blissCam);
                }
                desktopFinale.SetTime(finishedT);
            }
            Sfx.I.Engine(null, 0f, 1f);
            if (In.Restart())
            {
                skipTitle = true;
                UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
            }
            return;
        }
        if (field.Remaining == 0)
        {
            finished = true;
            shopOpen = false;
            Sell();
            foreach (var g in golds) Destroy(g.go);
            golds.Clear();
            SetBliss(true);
            WallpaperGrade(true);   // the wallpaper again, in its own colours, without a single blade
            Sfx.I.Play("milestone", 0.9f);
            return;
        }

        // test cheats: F1 = money, F2 = mow almost everything
        if (In.Cheat1()) { money += 10000; }
        if (In.Cheat2()) field.RemoveAllExcept(cc.transform.position + cc.transform.forward * 4f, 1.6f);

        if (In.Bliss() && !shopOpen) { SetBliss(!blissView); Sfx.I.Play("whoosh", 0.5f); }
        if (blissView) { Sfx.I.Engine(null, 0f, 1f); return; }

        if (WebBridge.OverlayOpen) { Sfx.I.Engine(null, 0f, 1f); return; }
        if (paused)
        {
            pauseT += Time.unscaledDeltaTime;
            Sfx.I.Engine(null, 0f, 1f);
            if (In.Esc() && pauseT > 0.1f) PauseAction(0);
            return;
        }
        if (shopOpen)
        {
            Sfx.I.Engine(null, 0f, 1f);
            if (In.Use() || In.Esc()) CloseShop();
            return;
        }
        if (In.Esc()) { Pause(); return; }
        if (!lastPatchByHand)
        {
            int selected = In.ToolSelection(toolTier, PurchasedToolTier);
            if (selected != toolTier)
            {
                toolTier = selected;
                BuildToolModel();
            }
        }
        hillT += dt;
        if (In.FireDown()) LockCursor(true);

        // look + move
        var look = Settings.Look();
        var mv = In.Move();
        // phones: the joystick's sideways push turns the player (as well as a small side step),
        // so one thumb walks in every direction; dragging the screen still looks around
        if (WebBridge.TouchDevice && toolTier != 5 && !In.sim && Mathf.Abs(In.touchMove.x) > 0.05f)
        {
            yaw += In.touchMove.x * 100f * dt;
            mv.x -= In.touchMove.x * 0.65f;
        }
        if (toolTier == 5)
        {
            float target = mv.y * MoveSpeed * (mv.y < 0 ? .45f : 1f);
            rideVelocity = Mathf.MoveTowards(rideVelocity,target,dt*(Mathf.Abs(target)>Mathf.Abs(rideVelocity) ? 12f : 20f));
            yaw += mv.x * Mathf.Clamp(rideVelocity/2f,-1f,1f) * 65f * dt;
        }
        yaw += look.x;
        pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);
        cc.transform.rotation = Quaternion.Euler(0, yaw, 0);
        var v = cc.transform.right * mv.x + cc.transform.forward * mv.y;
        if (v.sqrMagnitude > 1f) v.Normalize();
        float speed = MoveSpeed * (In.Sprint() ? 1.5f : 1f);
        v = toolTier == 5 ? cc.transform.forward * rideVelocity : v * speed;
        moveAmt = Mathf.MoveTowards(moveAmt, mv.sqrMagnitude > 0.01f ? 1f : 0f, dt * 5f);
        vy = cc.isGrounded ? -2f : vy - 20f * dt;
        v.y = vy;
        cc.Move(v * dt);

        // Pace the walking cycle from actual ground motion, including analog input and collisions.
        var measured=cc.velocity;
        float groundSpeed=new Vector2(measured.x,measured.z).magnitude;
        float walking=toolTier==5?0f:Mathf.Clamp01(groundSpeed/1.8f);
        bobT+=dt*Mathf.Min(groundSpeed,3.9f)*2.05f;
        var sh=Fx.I.ShakeOffset()*.18f;
        kickPitch=Mathf.Lerp(kickPitch,0f,1f-Mathf.Exp(-9f*dt));
        kickFov=Mathf.Lerp(kickFov,0f,1f-Mathf.Exp(-7f*dt));
        cam.transform.localRotation=Quaternion.Euler(pitch-kickPitch+sh.x,sh.y,sh.z);
        var eye=EyePosition;
        float baseY=eye.y+(1f-EaseOut(introT/1.1f))*1.4f;
        float lift=walking*Mathf.Sin(bobT*2f)*.006f;
        cam.transform.localPosition=new Vector3(0f,baseY+lift,eye.z);
        fovBase=Mathf.Lerp(fovBase,In.Sprint() && groundSpeed>4f?71.5f:70f,1f-Mathf.Exp(-2f*dt));
        cam.fieldOfView=fovBase+kickFov*.35f;

        // footsteps in the grass, one per head-bob dip (none on the ride-on)
        int step = Mathf.FloorToInt(bobT / Mathf.PI);
        if (step != lastStep)
        {
            lastStep = step;
            if (moveAmt > 0.3f && cc.isGrounded && toolTier < 5)
                Sfx.I.Step(In.Sprint() ? 0.42f : 0.32f);
        }

        // stall: walking in sells automatically, E opens the shop
        var toStall = cc.transform.position - stallPos; toStall.y = 0;
        nearStall = toStall.magnitude < 5f;
        if (nearStall && !wasNearStall) SellAtStall();
        if (nearStall != wasNearStall) WebBridge.Send("stall", nearStall ? "1" : "0");
        wasNearStall = nearStall;
        if (nearStall && In.Use()) { SellAtStall(); OpenShop(); return; }

        comboTimer += dt;
        if (comboTimer > ComboWindow && combo > 0) combo = 0;
        fullWarnT -= dt;
        Mow(dt);

        // engines
        var tool = Tools[toolTier];
        if (holeActive) Sfx.I.Engine("rumble", 0.45f + 0.45f * Mathf.Clamp01(holeT / 6f), 0.85f + 0.1f * Mathf.Clamp01(holeT / 8f));
        else if (drones.Count > 0) { bool work = In.Fire() && toolTier == 6; Sfx.I.Engine("drone", work ? 0.36f : 0.2f, work ? 1.12f : 1f); }
        else if (tool.auto)
        {
            float load = mowing ? 1f : 0f;
            Sfx.I.Engine(toolTier == 5 ? "rider" : "mower", 0.32f + 0.22f * Mathf.Max(load, moveAmt), 0.92f + 0.12f * moveAmt + 0.06f * load);
        }
        else Sfx.I.Engine(null, 0f, 1f);
    }

    void AnimateWorld(float dt)
    {
        float t = Time.time;
        // tool: swing / chop / vibration per tier
        toolKick = Mathf.MoveTowards(toolKick, 0f, dt * 6f);
        swingT = Mathf.Min(1f, swingT + dt * 1.9f);
        snipT += dt;
        equipT = Mathf.Min(1f, equipT + dt * 2.5f);
        float yawRate = Mathf.Clamp(Settings.Look().x * 4f, -12f, 12f);
        turnLean = Mathf.Lerp(turnLean, yawRate, 1f - Mathf.Exp(-6f * dt));
        // idle breathing + walk bob + lagging sway when turning
        var hp = HandBase + new Vector3(Mathf.Sin(bobT) * 0.012f * moveAmt - turnLean * 0.002f,
                                        -Mathf.Abs(Mathf.Sin(bobT)) * 0.015f * moveAmt + Mathf.Sin(t * 1.6f) * 0.004f, 0);
        var hr = Quaternion.Euler(Mathf.Sin(t * 1.3f) * 0.8f, -turnLean * 0.4f, turnLean * 0.6f);
        // equip: the new tool rises in from below with a little overshoot
        float eq = equipT < 1f ? 1f - EaseOutBack(equipT) : 0f;
        hp += new Vector3(0, -0.35f * eq, 0);
        hr *= Quaternion.Euler(40f * eq, 0, 0);

        // snip / pinch curve: fast close, short hold, springy open
        float close = snipT < 0.06f ? snipT / 0.06f : snipT < 0.1f ? 1f : Mathf.Max(0f, 1f - (snipT - 0.1f) / 0.16f);
        float spring = snipT > 0.1f && snipT < 0.5f ? Mathf.Sin((snipT - 0.1f) * 30f) * Mathf.Exp(-(snipT - 0.1f) * 9f) * 0.25f : 0f;
        ActuateEquipment(dt, close - spring);
        switch (toolTier)
        {
            case 0: case 1:
                hp += new Vector3(-.012f,.006f,.029f)*toolKick;
                hr *= Quaternion.Euler(-1.6f*toolKick,-1.5f*toolKick,-.8f*toolKick);
                break;
            case 2:
                // Bring the tips toward the patch being cut while the fingers close.
                hp += new Vector3(-.065f,.024f,.122f)*toolKick;
                hr *= Quaternion.Euler(-5f*toolKick,-7f*toolKick,-4f*toolKick);
                break;
            case 7: case 8:
                hp += new Vector3(.01f,.012f,-.028f)*toolKick;
                hr *= Quaternion.Euler(-5f*toolKick,0,2f*toolKick);
                break;
            case 3:
            {
                // wind-up, fast slice, slow recovery
                float s = swingT, arc, lift;
                if (s < 0.18f) { float k = s / 0.18f; arc = Mathf.Lerp(0f, 34f, Mathf.SmoothStep(0, 1, k)); lift = 0.04f * k; }
                else if (s < 0.45f) { float k = (s - 0.18f) / 0.27f; k = k * k * (3f - 2f * k); arc = Mathf.Lerp(34f, -25f, k); lift = Mathf.Lerp(0.04f, -0.06f, k); }
                else { float k = (s - 0.45f) / 0.55f; k = 1f - (1f - k) * (1f - k); arc = Mathf.Lerp(-25f, 0f, k); lift = Mathf.Lerp(-0.06f, 0f, k); }
                hr *= Quaternion.Euler(12f * Mathf.Sin(Mathf.Clamp01(s / 0.45f) * Mathf.PI), arc, -arc * 0.15f);
                hp += new Vector3(arc * 0.0028f, lift * 0.65f, Mathf.Min(0f, arc) * 0.003f);
                // the fast slice leaves a burning arc behind the blade
                if (prevSwing < 0.18f && s >= 0.18f && slash != null) slash.Play(0.3f);
                break;
            }
        }
        prevSwing = swingT;
        handRoot.localPosition = hp;
        handRoot.localRotation = hr;
        AnimateMower(dt, eq);

        if (beacon != null)
        {
            beacon.rotation = Quaternion.Euler(0, t * 90f, 0);
            beacon.position = stallPos + Vector3.up * (4.4f + Mathf.Sin(t * 2f) * 0.15f);
        }

        // finds bob gently; nearby finds and golden tufts glint so they can be spotted in the grass
        foreach (var f in finds)
        {
            if (f.vis == null) continue;
            f.vis.localRotation = Quaternion.Euler(0, Mathf.Sin(t * 0.8f + f.phase) * 20f, 0);
        }
        if (cc != null && Fx.I != null && !blissView)
        {
            var pp = cc.transform.position;
            if (UnityEngine.Random.value < dt * 26f && golds.Count > 0)
            {
                var g = golds[UnityEngine.Random.Range(0, golds.Count)];
                if ((g.pos - pp).sqrMagnitude < 45f * 45f)
                    Fx.I.Sparkle(g.pos + Vector3.up * UnityEngine.Random.Range(0.3f, 0.6f), 1, 0.22f, 0.15f, new Color(1f, 0.85f, 0.4f));
            }
            if (UnityEngine.Random.value < dt * 6f && finds.Count > 0)
            {
                var f = finds[UnityEngine.Random.Range(0, finds.Count)];
                if ((f.pos - pp).sqrMagnitude < 30f * 30f)
                    Fx.I.Sparkle(f.pos + Vector3.up * 0.5f, 1, 0.4f, 0.1f, new Color(0.85f, 0.95f, 1f));
            }
            if (UnityEngine.Random.value < dt * 10f)
                Fx.I.Mote(pp + new Vector3(UnityEngine.Random.Range(-8f, 8f), UnityEngine.Random.Range(0.3f, 2.5f), UnityEngine.Random.Range(-8f, 8f)), new Color(1f, 0.95f, 0.7f, 0.5f));
        }
    }

    void Mow(float dt)
    {
        cooldown -= dt;
        var t = Tools[toolTier];
        mowing = false;
        if (t.special != 0) { FireSpecial(t); return; }
        bool held = In.Fire();
        if (held && t.auto && carried < Packs[packTier].cap)
        {
            // Never bridge an input release, a menu, or a change of equipment.
            if (lastMowerInputFrame != Time.frameCount - 1)
                lastMowerCutPose = new Pose(bodyRoot.position, bodyRoot.rotation);
            lastMowerInputFrame = Time.frameCount;
        }
        if (!held || cooldown > 0f) { if (cooldown < 0f) cooldown = 0f; return; }
        int room = Packs[packTier].cap - carried;
        // carry the leftover so the cut rate (and the mower's combo) does not depend on the frame rate
        cooldown += t.cooldown;
        if (room <= 0)
        {
            lastMowerInputFrame = -2;
            cooldown = 0.6f;
            combo = 0;
            if (fullWarnT <= 0f)
            {
                fullWarnT = 3f;
                Sfx.I.Play("full", 0.7f);
                OnBagFull();
            }
            return;
        }
        Vector3 p;
        if (t.auto) p = bodyRoot.TransformPoint(BladeHub);
        else
        {
            // aim against the terrain only, so the ray cannot stop on the player or props
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            bool aimed = hillCol.Raycast(ray, out var hit, t.reach);
            // phones: dragging the view down is awkward, so a level aim still reaches the grass at the feet
            if (!aimed && WebBridge.TouchDevice)
                for (int k = 1; k <= 3 && !aimed; k++)
                    aimed = hillCol.Raycast(new Ray(ray.origin, Quaternion.AngleAxis(18f * k, cam.transform.right) * ray.direction), out hit, t.reach + 0.6f);
            if (!aimed)
            {
                // nothing in reach: still swing, so the press always shows
                toolKick = 1f; swingT = 0f; snipT = 0f;
                Sfx.I.Play(t.sfx, 0.35f, UnityEngine.Random.Range(0.94f, 1.06f));
                return;
            }
            p = hit.point;
        }
        float cp = 1f + Mathf.Min(combo, 100) * 0.0025f;
        if (!t.auto)
        {
            toolKick = 1f;
            swingT = 0f;
            snipT = 0f;
            Sfx.I.Play(t.sfx, toolTier == 3 ? 0.75f : 0.85f, UnityEngine.Random.Range(0.94f, 1.06f) * cp);
            if (toolTier == 3) Fx.I.Shake(0.22f);
            // recoil: the view nods into each cut and the lens punches in a hair
            kickPitch += Recoil[Mathf.Min(toolTier, 3)];
            kickFov -= toolTier == 3 ? 3.2f : 0.9f + toolTier * 0.3f;
        }
        int limit = Mathf.Min(t.count, room);
        int got;
        if (t.auto)
        {
            got = CutUnderDeck(t.radius, limit);
            p.y = H(p.x, p.z);
        }
        else
        {
            got = field.Remove(p, t.radius, limit);
            CollectFinds(p, Mathf.Max(t.radius, 1.2f));
            CollectGold(p, Mathf.Max(t.radius, 0.9f));
        }
        if (got <= 0) return;
        mowing = true;

        if (t.auto) { comboAccum += t.cooldown; while (comboAccum >= 0.3f) { comboAccum -= 0.3f; combo++; }  }
        else combo++;
        comboTimer = 0f;
        float mult = ComboMult;
        carried += got;
        carriedValue += got * Values[valueTier].mult * (double)mult;
        totalMowed += got;
        OnMowed(p, got);

        float size = toolTier switch { 0 => 0.05f, 1 => 0.06f, 2 => 0.08f, 3 => 0.1f, _ => 0.09f };
        int n = t.auto ? 5 : Mathf.Clamp(got / 2 + 3, 3, 26);
        float spread = Mathf.Max(0.3f, t.radius);
        Fx.I.Clippings(p, n, size, spread, t.auto ? 3.2f : 2.4f);
        if (!t.auto) Fx.I.Puff(p, toolTier == 3 ? 9 : 1 + toolTier, 0.18f + 0.14f * toolTier, spread);
        else if (UnityEngine.Random.value < 0.35f) Fx.I.Puff(p, 1, toolTier == 5 ? 0.9f : 0.6f, spread);
        CheckMilestones();
    }

    // ---------------------------------------------------------------- pause
    public bool paused;
    float pauseT, hillT;
    int pauseSel;

    void Pause()
    {
        paused = true; pauseT = 0f; pauseSel = 0;
        Time.timeScale = 0f;
        LockCursor(false);
        Sfx.I.Play("whoosh", 0.5f);
    }

    // 0 resume, 1 regrow the hill, 2 back to the title card, 3 quit the game (builds only; web: settings)
    public void PauseAction(int i)
    {
        // web: the browser cannot be quit, so the last item opens the page's quality / display settings (game stays paused)
        if (i == 3 && WebBridge.Active) { WebBridge.Send("settings", ""); return; }
        Time.timeScale = 1f;
        if (i == 3) { Application.Quit(); return; }
        if (i == 0)
        {
            paused = false;
            LockCursor(true);
            Sfx.I.Play("click", 0.6f);
            return;
        }
        skipTitle = i == 1;
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
    }

    void OpenShop()
    {
        shopOpen = true;
        LockCursor(false);
        Sfx.I.Play("whoosh", 0.6f);
    }

    void CloseShop()
    {
        shopOpen = false;
        LockCursor(true);
        Sfx.I.Play("click", 0.6f);
    }

    // Buys the next tier in a shop row (0 tool, 1 bag, 2 product, 3 shoes). Used by the shop UI and DemoDirector.
    public bool TryBuy(int row)
    {
        switch (row)
        {
            case 0:
                int next = PurchasedToolTier + 1;
                if (next >= Tools.Length || money < Tools[next].price) return false;
                money -= Tools[next].price;
                toolTier = next;
                BuildToolModel();
                WebBridge.Send("bought", toolTier.ToString());
                OnUnlock("כלי חדש", Tools[toolTier].name, Tools[toolTier].stat, Tools[toolTier].icon);
                if (Tools[toolTier].special == 1) Hint("החזיקו <b>קליק</b>: הנחיל מכסח בשבילכם", 6f);
                if (Tools[toolTier].special == 2) Hint("<b>קליק</b> מזמין פגיעה מהחלל לאן שמסתכלים", 6f);
                if (Tools[toolTier].special == 3) Hint("כוונו לחלקה ולחצו <b>קליק</b> כדי לנקות אותה", 8f);
                break;
            case 1:
                if (packTier + 1 >= Packs.Length || money < Packs[packTier + 1].price) return false;
                money -= Packs[++packTier].price;
                OnUnlock("תיק גדול יותר", Packs[packTier].name, HoldsText(Packs[packTier].cap), Packs[packTier].icon);
                break;
            case 2:
                if (valueTier + 1 >= Values.Length || money < Values[valueTier + 1].price) return false;
                money -= Values[++valueTier].price;
                OnUnlock("מוצר משופר", Values[valueTier].name, "כל עלה נמכר ב-$" + Values[valueTier].mult, Values[valueTier].icon);
                break;
            case 3:
                if (shoeTier + 1 >= Shoes.Length || money < Shoes[shoeTier + 1].price) return false;
                money -= Shoes[++shoeTier].price;
                OnUnlock("נעליים חדשות", Shoes[shoeTier].name, "הליכה מהירה ב-" + Mathf.RoundToInt((Shoes[shoeTier].speed / Shoes[0].speed - 1f) * 100f) + "%", Shoes[shoeTier].icon);
                break;
            default: return false;
        }
        Sfx.I.Play("upgrade", 0.85f);
        return true;
    }

    void SellAtStall()
    {
        if (carried <= 0) return;
        long gain = (long)Math.Round(carriedValue);
        money += gain;
        carried = 0;
        carriedValue = 0;
        Sfx.I.Play("sell", 0.9f);
        Fx.I.Sparkle(stallPos + Vector3.up * 2.5f, 30, 0.3f, 2f, new Color(1f, 0.85f, 0.35f));
        OnSold(gain);
    }

    public void Sell() => SellAtStall();

    void SetBliss(bool on)
    {
        blissView = on;
        blissCam.enabled = on;
        cam.enabled = !on;
        field.cullCam = on ? blissCam : cam;
        FaceCamera.Target = on ? blissCam : cam;
    }

    static string Fmt(long n) => n.ToString("N0", CultureInfo.InvariantCulture).Replace(',', ' ');
    // exact below 100k; past that 250K / 3.0M, so big numbers still fit a small panel
    static string Compact(long n) => n < 100000 ? Fmt(n) : n < 1000000 ? (n / 1000) + "K" : (n / 1e6).ToString("0.0", CultureInfo.InvariantCulture) + "M";
}
