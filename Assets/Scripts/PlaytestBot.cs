using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

// Dev tool: plays the whole game without cheats, roughly like a decent human, and logs when every
// purchase happens. Input goes through In.sim* so the game's own rules apply; the shop is opened and
// closed with the real key and purchases go through TryBuy (cheapest affordable first, like clicking
// the cards). Runs sped up; all times in the log are game time.
// Start in play mode: new GameObject("Bot").AddComponent<PlaytestBot>().
[DefaultExecutionOrder(-100)]
public class PlaytestBot : MonoBehaviour
{
    public static string LogPath = "Recordings/playtest.log";
    public static float SpeedUp = 3f;
    public static float GiveUpMinutes = 80f;
    public static float TurnRate = 420f;          // degrees per second, a brisk mouse hand
    public static float ShopSeconds = 2.5f;       // reading the shop before the first click
    public static float ClickSeconds = 0.8f;      // per purchase
    public static float MowPitch = 10f;           // where a mower driver looks

    TouchGrassGame g;
    Transform player, camT;
    FieldInfo fYaw, fPitch;
    enum Mode { Mow, Return, Shop, Hole, Done }
    Mode mode;
    float clock, retarget, shopT, clickT, statusT, stuckT, jiggleT, jiggleDir, yawErr, fps = 60f, tierT;
    int trips;
    Vector3 target, lastPos;
    bool hasTarget;
    long prevMoney, spentFrame, sold, direct, spent;
    int prevCarried; double prevCarriedValue;
    readonly float[] tierTime = new float[16];

    // what this frame feeds the game
    Vector2 move, look;
    bool fire, sprint, use;

    void Start()
    {
        g = FindAnyObjectByType<TouchGrassGame>();
        player = GameObject.Find("Player").transform;
        camT = player.Find("PlayerCam");
        fYaw = typeof(TouchGrassGame).GetField("yaw", BindingFlags.NonPublic | BindingFlags.Instance);
        fPitch = typeof(TouchGrassGame).GetField("pitch", BindingFlags.NonPublic | BindingFlags.Instance);
        In.sim = true;
        var dir = Path.GetDirectoryName(Path.GetFullPath(LogPath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(LogPath, "");
        Log("start: " + g.field.Total + " blades, x" + SpeedUp + " speed");
        lastPos = player.position;
    }

    void OnDestroy() { In.sim = false; Time.timeScale = 1f; }

    void Update()
    {
        move = look = Vector2.zero; fire = sprint = use = false;
        if (g != null) Tick();
        In.simMove = move; In.simLook = look; In.simFire = fire; In.simSprint = sprint; In.simUse = use;
        In.simFireDown = In.simEsc = In.simBliss = In.simRestart = In.simCheat1 = In.simCheat2 = false;
        In.simAny = g != null && (g.onTitle || g.onIntro);   // skips the drive in, then starts
    }

    void Tick()
    {
        if (g.onTitle || mode == Mode.Done) return;
        Time.timeScale = SpeedUp;
        float dt = Time.deltaTime;
        clock += dt;
        tierT += dt;
        tierTime[g.toolTier] += dt;
        fps = Mathf.Lerp(fps, 1f / Mathf.Max(1e-4f, Time.unscaledDeltaTime), 0.05f);
        Account();
        if (g.finished) { Finish(); return; }
        if (clock > GiveUpMinutes * 60f) { Log("GAVE UP: no black hole after " + GiveUpMinutes + " min"); Finish(); return; }
        if ((statusT -= dt) <= 0f) { statusT = 60f; Status(); }

        switch (mode)
        {
            case Mode.Mow: Mow(dt); break;
            case Mode.Return: Return(); break;
            case Mode.Shop: Shop(dt); break;
            case Mode.Hole: Hole(); break;
        }
        Unstick(dt);
    }

    // ---------------------------------------------------------------- bookkeeping

    void Account()
    {
        long income = g.money - prevMoney + spentFrame;
        if (prevCarried > 0 && g.carried < prevCarried)
        {
            long s = (long)System.Math.Round(prevCarriedValue);
            sold += s; income -= s;
        }
        if (income > 0) direct += income;   // milestones, gold, finds, the black hole's own sales
        prevMoney = g.money; prevCarried = g.carried; prevCarriedValue = g.carriedValue; spentFrame = 0;
    }

    string Clock(float t) => ((int)(t / 60f)).ToString("D2") + ":" + ((int)(t % 60f)).ToString("D2");
    float MowedPct => 100f * (1f - g.field.Remaining / (float)g.field.Total);

    void Log(string s)
    {
        var line = Clock(clock) + "  " + s;
        File.AppendAllText(LogPath, line + "\n");
    }

    void Status()
    {
        Log($"status  ${g.money:N0}  bag {g.carried:N0}/{TouchGrassGame.CapText(TouchGrassGame.Packs[g.packTier].cap)}" +
            $"  mowed {MowedPct:F1}%  tiers {g.toolTier}/{g.packTier}/{g.valueTier}/{g.shoeTier}  trips {trips}" +
            $"  sold ${sold:N0} direct ${direct:N0}  fps {fps:F0}");
    }

    void Finish()
    {
        Status();
        Log($"DONE in {clock / 60f:F1} min, {trips} trips, sold ${sold:N0}, direct ${direct:N0}, spent ${spent:N0}");
        for (int i = 0; i < TouchGrassGame.Tools.Length; i++)
            if (tierTime[i] > 0f) Log($"  time with {TouchGrassGame.Tools[i].name}: {tierTime[i] / 60f:F1} min");
        mode = Mode.Done;
        Time.timeScale = 1f;
    }

    // ---------------------------------------------------------------- steering

    void Steer(Vector3 at, float? fixedPitch)
    {
        float yaw = (float)fYaw.GetValue(g), pitch = (float)fPitch.GetValue(g);
        var f = at - camT.position;
        float wantYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        float wantPitch = fixedPitch ?? Mathf.Atan2(-f.y, new Vector2(f.x, f.z).magnitude) * Mathf.Rad2Deg;
        float max = TurnRate * Time.deltaTime;
        float dy = Mathf.DeltaAngle(yaw, wantYaw);
        yawErr = Mathf.Abs(dy);
        look = new Vector2(Mathf.Clamp(dy, -max, max), -Mathf.Clamp(wantPitch - pitch, -max, max));
    }

    float Flat(Vector3 a) { var d = a - player.position; d.y = 0f; return d.magnitude; }

    // a human walks round whatever they bump into: back off and sidestep when not getting anywhere
    void Unstick(float dt)
    {
        if (jiggleT > 0f) { jiggleT -= dt; move = new Vector2(jiggleDir, -0.4f); hasTarget = false; return; }
        if (move.sqrMagnitude < 0.01f) { stuckT = 0f; lastPos = player.position; return; }
        stuckT += dt;
        if (stuckT < 1.5f) return;
        if (Flat(lastPos) < 0.4f) { jiggleT = 0.7f; jiggleDir = Random.value < 0.5f ? -1f : 1f; }
        stuckT = 0f; lastPos = player.position;
    }

    // ---------------------------------------------------------------- modes

    long CheapestNext()
    {
        long best = 0;
        void Try(long p) { if (best == 0 || p < best) best = p; }
        if (g.PurchasedToolTier + 1 < TouchGrassGame.Tools.Length) Try(TouchGrassGame.Tools[g.PurchasedToolTier + 1].price);
        if (g.packTier + 1 < TouchGrassGame.Packs.Length) Try(TouchGrassGame.Packs[g.packTier + 1].price);
        if (g.valueTier + 1 < TouchGrassGame.Values.Length) Try(TouchGrassGame.Values[g.valueTier + 1].price);
        if (g.shoeTier + 1 < TouchGrassGame.Shoes.Length) Try(TouchGrassGame.Shoes[g.shoeTier + 1].price);
        return best;
    }

    bool ShouldReturn()
    {
        if (g.carried <= 0) return false;
        if (TouchGrassGame.Packs[g.packTier].cap - g.carried <= 0) return true;
        long next = CheapestNext();
        return next > 0 && g.money + (long)g.carriedValue >= next;
    }

    void Mow(float dt)
    {
        var t = TouchGrassGame.Tools[g.toolTier];
        if (t.special == 3) { mode = Mode.Hole; return; }
        if (ShouldReturn()) { mode = Mode.Return; trips++; return; }
        var pp = player.position;

        if (t.special == 2)
        {
            // orbital laser: paint the thickest green on the hill, keep it 30 to 70 m away
            if ((retarget -= dt) <= 0f || !hasTarget)
            {
                retarget = 1f;
                hasTarget = g.field.DensestBlock(pp, 0f, 400f, 2, out target) || g.field.NearestBlade(pp, 1, 0f, out target);
            }
            if (!hasTarget) return;
            target.y = TouchGrassGame.H(target.x, target.z);
            Steer(target, null);
            float d = Flat(target);
            fire = yawErr < 6f;
            // a person walks up until the patch is in plain view: a crest in between eats the strike
            bool seen = Physics.Raycast(camT.position, camT.forward, out var hit, 230f) && (hit.point - target).magnitude < 12f;
            move = new Vector2(0f, d < 30f ? -1f : (d > 45f || !seen) ? 1f : 0f);
            sprint = d > 60f;
            return;
        }

        bool hand = !t.auto;
        if ((retarget -= dt) <= 0f || !hasTarget)
        {
            retarget = hand ? 0.1f : 0.25f;
            float minDist = t.special == 1 ? 5f : 0f;   // the swarm cuts an arc 3 to 8 m ahead
            hasTarget = g.field.NearestBlade(pp, 20, minDist, out target) || g.field.NearestBlade(pp, 1, 0f, out target);
        }
        if (!hasTarget) return;
        float dist = Flat(target);
        if (hand)
        {
            float reach = t.reach * 0.62f;   // flat reach of the aim ray from eye height
            Steer(target, null);
            move = new Vector2(0f, dist > reach * 0.75f && yawErr < 40f ? 1f : 0f);
            sprint = dist > 6f;
            fire = dist < reach && yawErr < 12f;
        }
        else
        {
            // mow in lanes like a person behind a mower: keep going straight while there is grass
            // ahead, and only turn for the nearest patch once the lane runs out
            bool drone = t.special == 1;
            var probe = pp + player.forward * (drone ? 5.5f : 2.6f);
            bool lane = jiggleT <= 0f && g.field.CountWithin(probe, drone ? 3f : 1f, 8) >= 8;
            fire = true;
            if (lane)
            {
                float pitch = (float)fPitch.GetValue(g);
                look = new Vector2(0f, -Mathf.Clamp(MowPitch - pitch, -TurnRate * dt, TurnRate * dt));
                move = new Vector2(0f, 1f);
                retarget = 0f;   // fresh target the moment the lane ends
                return;
            }
            Steer(target, MowPitch);
            move = new Vector2(0f, yawErr < 50f ? 1f : 0.25f);
            sprint = dist > 10f;
        }
    }

    void Return()
    {
        var spot = new Vector3(4f, 0f, -53.5f); spot.y = TouchGrassGame.H(spot.x, spot.z) + 1f;
        Steer(spot, 8f);
        move = new Vector2(0f, yawErr < 45f ? 1f : 0f);
        sprint = true;
        var s = g.StallPos; s.y = player.position.y;
        if ((player.position - s).magnitude < 4.6f) { mode = Mode.Shop; shopT = 0f; clickT = ShopSeconds; }
    }

    void Shop(float dt)
    {
        shopT += dt;
        if (!g.shopOpen)
        {
            if (shopT < 0.5f) { use = shopT <= dt * 1.01f; return; }
            // closed again: back to work
            if (shopT > 0.6f) { mode = Mode.Mow; hasTarget = false; return; }
            return;
        }
        if ((clickT -= dt) > 0f) return;
        clickT = ClickSeconds;
        int row = -1; long best = long.MaxValue;
        void Try(int r, long p) { if (p <= g.money && p < best) { best = p; row = r; } }
        if (g.PurchasedToolTier + 1 < TouchGrassGame.Tools.Length) Try(0, TouchGrassGame.Tools[g.PurchasedToolTier + 1].price);
        if (g.packTier + 1 < TouchGrassGame.Packs.Length) Try(1, TouchGrassGame.Packs[g.packTier + 1].price);
        if (g.valueTier + 1 < TouchGrassGame.Values.Length) Try(2, TouchGrassGame.Values[g.valueTier + 1].price);
        if (g.shoeTier + 1 < TouchGrassGame.Shoes.Length) Try(3, TouchGrassGame.Shoes[g.shoeTier + 1].price);
        if (row < 0) { use = true; shopT = 0.5f; return; }   // nothing left to afford: close
        long before = g.money;
        if (!g.TryBuy(row)) return;
        spentFrame += before - g.money; spent += before - g.money;
        string what = row switch
        {
            0 => "TOOL   " + TouchGrassGame.Tools[g.toolTier].name,
            1 => "BAG    " + TouchGrassGame.Packs[g.packTier].name,
            2 => "VALUE  " + TouchGrassGame.Values[g.valueTier].name,
            _ => "SHOES  " + TouchGrassGame.Shoes[g.shoeTier].name,
        };
        Log($"BUY {what} (${before - g.money:N0})  mowed {MowedPct:F1}%  trip {trips}");
    }

    void Hole()
    {
        if (g.toolTier == 0) { hasTarget = false; mode = Mode.Mow; return; }
        if (g.holeActive) return;
        var c = new Vector3(GrassField.Cx, 0f, GrassField.Cz);
        if (g.field.DensestBlock(player.position, 0f, 400f, 3, out var d)) c = d;
        c.y = TouchGrassGame.H(c.x, c.z);
        Steer(c, null);
        float distance = Flat(c);
        move = new Vector2(0f, distance > 16f && yawErr < 40f ? 1f : 0f);
        fire = yawErr < 4f && distance <= 20f;
    }
}
