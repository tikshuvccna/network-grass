using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;

// Action-game HUD: slanted dark-glass panels with a toxic-lime accent, condensed italic numerals,
// segmented meters, a weapon slot, an objective tracker, hit markers and damage numbers, a kill-feed,
// cinematic banners and an armory-style shop. Immediate-mode GUI on a 1080 px tall virtual canvas;
// every texture is generated at runtime and the italic lean comes from a shear on GUI.matrix.
public partial class TouchGrassGame
{
    // ---------------------------------------------------------------- palette
    static readonly Color Acc = new Color(0.68f, 1f, 0.22f);       // signature lime
    static readonly Color Cash = new Color(1f, 0.79f, 0.20f);
    static readonly Color Hot = new Color(1f, 0.25f, 0.33f);
    static readonly Color Cyan = new Color(0.32f, 0.86f, 1f);
    static readonly Color Purple = new Color(0.74f, 0.45f, 1f);
    static readonly Color Glass = new Color(0.027f, 0.046f, 0.064f, 0.93f);
    static readonly Color Dim = new Color(0.82f, 0.87f, 0.89f);
    static readonly Color Ink = new Color(0.02f, 0.03f, 0.05f);
    const string AccHex = "#B0FF38", CashHex = "#FFC933";
    const float Slant = 0.12f;
    float activeShear;


    // ---------------------------------------------------------------- feedback state
    class Toast { public string title, main; public Texture2D icon; public Color accent; public float t, life = 3.4f; }
    class Coin { public Vector2 a, b, c; public float t, delay, dur; public double value; }
    class Pop { public Vector3 pos; public long amount; public bool cash; public float t, punch, drift; }
    class Confetto { public Vector2 p, v; public float rot, vr, life, size; public Color c; }
    class Unlock { public string title, name, stat, icon, rarityName; public Color rarity; }
    class CashLine { public long amount; public float t; }

    readonly List<Toast> toasts = new List<Toast>();
    readonly List<Coin> coins = new List<Coin>();
    readonly List<Pop> pops = new List<Pop>();
    readonly List<Confetto> confetti = new List<Confetto>();
    readonly List<CashLine> cashLines = new List<CashLine>();
    readonly Queue<Unlock> unlockQueue = new Queue<Unlock>();
    Unlock unlockNow; float unlockT;
    string bannerTitle, bannerSub; float bannerT = 99f;
    string hintMsg = ""; float hintT, hintLife = 1f;
    double pendingMoney, hudMoney;
    float moneyPunch, bagPunch, comboPunch, heroPunch, toolPunch, playT, hintsFade = 1f;
    float hitT, spread, flashT = 9f; Color flashCol;
    string streakWord; float streakT = 9f; Color streakCol;
    int coinChain; float coinChainT;
    int lastComboTier;
    bool firstSale, pluckHinted;
    float uiScale = 1f, uiW = 1920f;
    // virtual screen height of the HUD; phones use a smaller one so the play HUD draws about 1.25x larger
    float UiH = 1080f;

    // ---------------------------------------------------------------- events from the game
    void Hint(string msg, float time) { hintMsg = msg; hintT = time; hintLife = time; }

    int ComboTier => combo >= 100 ? 4 : combo >= 50 ? 3 : combo >= 25 ? 2 : combo >= 10 ? 1 : 0;
    static readonly string[] StreakWords = { "", "יפה", "מעולה", "פראי", "אין עצירה" };
    static Color ComboCol(int tier) => tier >= 4 ? Hot : tier == 3 ? new Color(1f, 0.55f, 0.15f) : tier == 2 ? Cash : tier == 1 ? Acc : Color.white;
    static readonly string[] Romans = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };
    static string Roman(int n) => n >= 1 && n <= Romans.Length ? Romans[n - 1] : n.ToString();

    void Flash(Color c, float a) { flashCol = new Color(c.r, c.g, c.b, a); flashT = 0f; }

    void AddCash(long v)
    {
        cashLines.Insert(0, new CashLine { amount = v });
        if (cashLines.Count > 4) cashLines.RemoveAt(cashLines.Count - 1);
    }

    void OnMowed(Vector3 p, int got)
    {
        heroPunch = Mathf.Min(1f, heroPunch + (got >= 30 ? 0.6f : 0.3f));
        bagPunch = Mathf.Min(1f, bagPunch + 0.35f);
        hitT = 1f;
        spread = Mathf.Min(1f, spread + (got >= 30 ? 0.7f : 0.4f));
        var top = p + Vector3.up * 0.35f;
        var last = pops.Count > 0 ? pops[pops.Count - 1] : null;
        if (last != null && !last.cash && last.t < 0.45f && (last.pos - top).sqrMagnitude < 4f)
        {
            last.amount += got; last.punch = 1f; last.t = Mathf.Min(last.t, 0.12f);
        }
        else pops.Add(new Pop { pos = top, amount = got, punch = 1f, drift = Random.Range(-1f, 1f) });
        if (pops.Count > 24) pops.RemoveAt(0);

        int tier = ComboTier;
        if (tier > lastComboTier)
        {
            comboPunch = 1f;
            streakWord = StreakWords[tier]; streakCol = ComboCol(tier); streakT = 0f;
            Sfx.I.Play("coin", 0.55f, 1.2f + tier * 0.12f);
            if (tier >= 3) Flash(ComboCol(tier), 0.16f);
        }
        lastComboTier = tier;

        if (!pluckHinted && totalMowed >= 6) { pluckHinted = true; Hint("מלאו את התיק ולכו אל ה<b>מתג</b> כדי למכור", 6f); }
    }

    void OnSold(long gain)
    {
        var from = ScreenPt(stallPos + Vector3.up * 2.6f, out bool on);
        if (!on) from = new Vector2(uiW / 2f, UiH * 0.55f);
        FlyCoins(from, gain, Mathf.Clamp(4 + (int)Mathf.Log(gain + 1, 1.6f), 5, 26));
        Toasty("התיק נמכר", "+$" + Fmt(gain), IconBaker.Get("icon_coin"), Cash);
        AddCash(gain);
        bagPunch = 1f;
        if (!firstSale) { firstSale = true; Hint("לחצו <b>E</b> ליד המתג כדי לפתוח את ה<b>קונסול</b>", 6f); }
    }

    void OnGold(long v, Vector3 pos)
    {
        var from = ScreenPt(pos + Vector3.up * 0.4f, out bool on);
        if (!on) from = new Vector2(uiW / 2f, UiH / 2f);
        FlyCoins(from, v, 3);
        // a sweep that grabs a dozen tufts at once shows one growing total, not a dozen tags
        var top = pos + Vector3.up * 0.7f;
        foreach (var p in pops)
            if (p.cash && p.t < 0.6f && (p.pos - top).sqrMagnitude < 400f)
            {
                p.amount += v; p.punch = 1f; p.t = Mathf.Min(p.t, 0.15f);
                MergeCash(v);
                return;
            }
        AddCash(v);
        pops.Add(new Pop { pos = top, amount = v, cash = true, punch = 1f, drift = Random.Range(-1f, 1f) });
    }

    // Adds to the newest cash line if it is still fresh, so bursts of income read as one climbing number.
    void MergeCash(long v)
    {
        if (cashLines.Count > 0 && cashLines[0].t < 0.6f) { cashLines[0].amount += v; cashLines[0].t = Mathf.Min(cashLines[0].t, 0.2f); }
        else AddCash(v);
    }

    void OnFind(string label, string model, long value, Vector3 pos)
    {
        var from = ScreenPt(pos + Vector3.up * 0.4f, out bool on);
        if (!on) from = new Vector2(uiW / 2f, UiH / 2f);
        FlyCoins(from, value, Mathf.Clamp(6 + (int)Mathf.Log(value, 2f), 6, 22));
        Toasty("נמצא פריט  " + findsFound + "/" + findsTotal + "   <color=" + CashHex + ">+$" + Fmt(value) + "</color>", label.ToUpperInvariant(), IconBaker.Get(model), Cyan);
        MergeCash(value);
        Flash(Cyan, 0.10f);
    }

    void OnMilestone(long blades, long bonus)
    {
        bannerTitle = Fmt(blades) + " עלים";
        bannerSub = "בונוס +$" + Fmt(bonus);
        bannerT = 0f;
        Flash(Acc, 0.2f);
        Burst(new Vector2(uiW / 2f, 330f), 70);
        FlyCoins(new Vector2(uiW / 2f, 400f), bonus, 14);
        AddCash(bonus);
    }

    void OnBagFull()
    {
        Hint(Packs[packTier].name + " מלא! לכו אל ה<b>מתג</b> כדי למכור", 3.2f);
        bagPunch = 1f;
        Flash(Hot, 0.10f);
    }

    void OnUnlock(string title, string name, string stat, string icon)
    {
        Color rc; string rn;
        if (title == "כלי חדש")
        {
            rc = toolTier >= 4 ? Cash : toolTier >= 2 ? Purple : Cyan;
            rn = toolTier >= 4 ? "אגדי" : toolTier >= 2 ? "אפי" : "נדיר";
            toolPunch = 1f;
        }
        else if (title == "מוצר משופר") { rc = Purple; rn = "אפי"; }
        else { rc = Acc; rn = "מיוחד"; }
        // past the ride-on mower the rarity ladder gives up too
        switch (name)
        {
            case "נחיל רחפנים": rc = Hot; rn = "מיתולוגי"; break;
            case "לייזר מהחלל": rc = Cyan; rn = "מסלולי"; break;
            case "חור שחור": rc = Purple; rn = "אסור"; break;
            case "צפלין משא": rc = Cash; rn = "ענק"; break;
            case "מימד כיס": rc = Purple; rn = "בלתי אפשרי"; break;
            case "NFT של דשא": rc = Cyan; rn = "רמת עוקץ"; break;
            case "מטבע $GRASS": rc = Cash; rn = "עד הירח"; break;
            case "מגפי סילון": rc = Hot; rn = "לא חוקי"; break;
        }
        unlockQueue.Enqueue(new Unlock { title = title, name = name, stat = stat, icon = icon, rarity = rc, rarityName = rn });
    }

    void Toasty(string title, string main, Texture2D icon, Color accent)
    {
        toasts.Insert(0, new Toast { title = title, main = main, icon = icon, accent = accent });
        if (toasts.Count > 5) toasts.RemoveAt(toasts.Count - 1);
    }

    // where flying coins land: the HUD wallet, or the shop's cash panel while the shop is open
    Vector2 WalletPos => shopOpen ? new Vector2(uiW - Mathf.Max(40f, uiW / 2f - 860f) - 320f, 122f) : new Vector2(72f, 66f);

    void FlyCoins(Vector2 from, double value, int n)
    {
        if (value <= 0) return;
        // past ~90 coins in the air more of them is just noise; the wallet simply counts the value in
        if (coins.Count > 90) return;
        n = Mathf.Max(1, n);
        pendingMoney += value;
        var to = WalletPos;
        for (int i = 0; i < n; i++)
        {
            var a = from + Random.insideUnitCircle * 26f;
            var mid = Vector2.Lerp(a, to, 0.45f) + new Vector2(Random.Range(-160f, 160f), Random.Range(-220f, -40f));
            coins.Add(new Coin { a = a, b = mid, c = to, delay = i * 0.04f, dur = Random.Range(0.55f, 0.8f), value = value / n });
        }
    }

    void Burst(Vector2 at, int n)
    {
        var cols = new[] { Acc, Cash, Color.white, Cyan, Acc };
        n = Mathf.Min(n, Mathf.Max(0, 260 - confetti.Count));   // stacked milestones should not snow the screen
        for (int i = 0; i < n; i++)
        {
            float ang = Random.Range(-Mathf.PI * 0.95f, -Mathf.PI * 0.05f);
            float sp = Random.Range(400f, 1150f);
            confetti.Add(new Confetto
            {
                p = at, v = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * sp, rot = Random.Range(0f, 360f),
                vr = Random.Range(-720f, 720f), life = Random.Range(1.2f, 2.2f), size = Random.Range(10f, 22f), c = cols[Random.Range(0, cols.Length)],
            });
        }
    }

    Vector2 ScreenPt(Vector3 w, out bool onScreen)
    {
        var c = ActiveCam;
        if (c == null) { onScreen = false; return Vector2.zero; }
        var sp = c.WorldToScreenPoint(w);
        float s = Screen.height / UiH;
        var v = new Vector2(sp.x / s, (Screen.height - sp.y) / s);
        onScreen = sp.z > 0f && sp.x >= 0 && sp.x <= Screen.width && sp.y >= 0 && sp.y <= Screen.height;
        if (sp.z < 0f) v = new Vector2(uiW - v.x, UiH * 2f - v.y);
        return v;
    }

    // ---------------------------------------------------------------- per-frame animation
    void UpdateHud(float dt)
    {
        playT += dt;
        moneyPunch = Mathf.MoveTowards(moneyPunch, 0f, dt * 3.5f);
        bagPunch = Mathf.MoveTowards(bagPunch, 0f, dt * 4f);
        comboPunch = Mathf.MoveTowards(comboPunch, 0f, dt * 3f);
        heroPunch = Mathf.MoveTowards(heroPunch, 0f, dt * 5f);
        toolPunch = Mathf.MoveTowards(toolPunch, 0f, dt * 1.5f);
        hitT = Mathf.MoveTowards(hitT, 0f, dt * 5f);
        spread = Mathf.MoveTowards(spread, 0f, dt * 4f);
        flashT += dt; streakT += dt;
        hintT -= dt;
        bannerT += dt;
        coinChainT -= dt;
        if (coinChainT <= 0f) coinChain = 0;
        if (firstSale && playT > 20f) hintsFade = Mathf.MoveTowards(hintsFade, 0f, dt * 0.5f);

        for (int i = toasts.Count - 1; i >= 0; i--) { toasts[i].t += dt; if (toasts[i].t > toasts[i].life) toasts.RemoveAt(i); }
        for (int i = cashLines.Count - 1; i >= 0; i--) { cashLines[i].t += dt; if (cashLines[i].t > 2.2f) cashLines.RemoveAt(i); }
        for (int i = pops.Count - 1; i >= 0; i--) { var p = pops[i]; p.t += dt; p.punch = Mathf.MoveTowards(p.punch, 0f, dt * 6f); if (p.t > 1.1f) pops.RemoveAt(i); }
        for (int i = coins.Count - 1; i >= 0; i--)
        {
            var c = coins[i];
            if (c.delay > 0f) { c.delay -= dt; continue; }
            // follow the wallet if it moved mid-flight (the shop opened or closed)
            var w = WalletPos;
            if ((w - c.c).sqrMagnitude > 1f) { c.b += (w - c.c) * 0.45f; c.c = w; }
            c.t += dt / c.dur;
            if (c.t >= 1f)
            {
                pendingMoney = System.Math.Max(0, pendingMoney - c.value);
                moneyPunch = 1f;
                coinChain++; coinChainT = 0.35f;
                Sfx.I.Play("coin", 0.42f, Mathf.Min(1.9f, 0.95f + coinChain * 0.035f), 0.03f);
                coins.RemoveAt(i);
            }
        }
        if (coins.Count == 0) pendingMoney = 0;
        for (int i = confetti.Count - 1; i >= 0; i--)
        {
            var c = confetti[i];
            c.v.y += 1500f * dt; c.v *= 1f - 1.2f * dt;
            c.p += c.v * dt; c.rot += c.vr * dt; c.life -= dt;
            if (c.life <= 0f || c.p.y > UiH + 40f) confetti.RemoveAt(i);
        }
        if (unlockNow == null && unlockQueue.Count > 0)
        {
            unlockNow = unlockQueue.Dequeue(); unlockT = 0f;
            Burst(new Vector2(uiW / 2f, UiH * 0.40f), 90);
            Flash(unlockNow.rarity, 0.25f);
            Fx.I.Shake(0.15f);
        }
        // a shopping spree queues several reveals: hurry each one along while others are waiting
        if (unlockNow != null) { unlockT += dt * (unlockQueue.Count > 0 ? 1.9f : 1f); if (unlockT > 2.6f) unlockNow = null; }

        double target = money - pendingMoney;
        hudMoney = System.Math.Abs(hudMoney - target) < 1 ? target : hudMoney + (target - hudMoney) * (1 - Mathf.Exp(-12f * dt));
    }

    // ---------------------------------------------------------------- textures, fonts & styles
    Texture2D tPanel, tSoft, tCircle, tRays, tArrow, tFadeR, tFadeL, tGradV, tGradU, tVig, tGlow;
    Font fDisp, fLab;
    readonly Dictionary<long, GUIStyle> styles = new Dictionary<long, GUIStyle>();
    GUIStyle sPanel, sSoft, sEdge;

    static Texture2D Shape(int size, float radius, float feather, float inset)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false)
        { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
        var px = new Color32[size * size];
        float h = size / 2f, ext = h - inset - radius;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float fx = Mathf.Abs(x + 0.5f - h), fy = Mathf.Abs(y + 0.5f - h);
            float dx = Mathf.Max(fx - ext, 0f), dy = Mathf.Max(fy - ext, 0f);
            float d = Mathf.Sqrt(dx * dx + dy * dy) - radius;
            float a = Mathf.Clamp01(0.5f - d / feather);
            a = a * a * (3f - 2f * a);
            px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    static Texture2D Grad(int w, int h, System.Func<float, float, float> alpha)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
            px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(u, v)) * 255f));
        }
        t.SetPixels32(px); t.Apply();
        return t;
    }

    static Texture2D RaysTex()
    {
        return Grad(512, 512, (u, v) =>
        {
            float dx = u * 2f - 1f, dy = v * 2f - 1f;
            float r = Mathf.Sqrt(dx * dx + dy * dy), ang = Mathf.Atan2(dy, dx);
            float ray = Mathf.SmoothStep(0.6f, 0.97f, Mathf.Cos(ang * 14f) * 0.5f + 0.5f);
            return ray * Mathf.Clamp01(1f - r) * Mathf.Clamp01(r * 3f);
        });
    }

    void InitUi()
    {
        if (tPanel != null) return;
        tPanel = Shape(64, 5f, 1.45f, 1.25f);
        tSoft = Shape(96, 14f, 34f, 24f);
        tCircle = Shape(192, 94.5f, 1.6f, 1f);
        tRays = RaysTex();
        tArrow = Grad(64, 64, (u, v) => Mathf.Clamp01(Mathf.Min(v * 0.5f - Mathf.Abs(u - 0.5f), Mathf.Min(v - 0.08f, 0.92f - v)) * 51f));
        tFadeR = Grad(128, 1, (u, v) => Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.35f, 1f, u)));
        tFadeL = Grad(128, 1, (u, v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.65f, u)));
        tGradV = Grad(1, 64, (u, v) => v);        // opaque at the top of the rect
        tGradU = Grad(1, 64, (u, v) => 1f - v);   // opaque at the bottom
        tVig = Grad(512, 512, (u, v) => { float dx = u * 2f - 1f, dy = v * 2f - 1f; return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.25f, Mathf.Sqrt(dx * dx + dy * dy))); });
        tGlow = Grad(256, 256, (u, v) => { float dx = u * 2f - 1f, dy = v * 2f - 1f; float r = Mathf.Sqrt(dx * dx + dy * dy); return Mathf.Exp(-r * r * 4f) * Mathf.Clamp01(1f - r); });
        sPanel = new GUIStyle { border = new RectOffset(9, 9, 9, 9) }; sPanel.normal.background = tPanel;
        sEdge = new GUIStyle { border = new RectOffset(2,2,2,2) };
        sEdge.normal.background = Shape(8, 1f, 1.4f, 1f);
        sSoft = new GUIStyle { border = new RectOffset(44, 44, 44, 44) }; sSoft.normal.background = tSoft;
        // bundled fonts first: a browser build has no OS fonts (Fira, SIL OFL, Resources/Fonts/OFL.txt)
        Font Res(string path) => Resources.Load<Font>(path);
        Font Os(int size, params string[] names) { try { return Font.CreateDynamicFontFromOSFont(names, size); } catch { return null; } }
        fDisp = Res("Fonts/SecularOne-Regular") ?? Os(64, "Tw Cen MT Condensed Extra Bold", "Franklin Gothic Heavy", "Impact", "Arial");
        fLab = Res("Fonts/Alef-Bold") ?? Os(48, "Franklin Gothic Medium", "Segoe UI", "Arial");
    }

    GUIStyle S(int size, TextAnchor a = TextAnchor.MiddleLeft, Font f = null)
    {
        if (f == null) f = fLab;
        long fid = f == fDisp ? 1 : 0;
        long key = (fid << 24) ^ (size * 16 + (int)a);
        if (!styles.TryGetValue(key, out var s))
        {
            s = new GUIStyle(GUI.skin.label)
            {
                fontSize = size, alignment = a, wordWrap = false, richText = true,
                clipping = TextClipping.Overflow, padding = new RectOffset(0, 0, 0, 0), fontStyle = FontStyle.Normal,
            };
            if (f != null) s.font = f;
            s.normal.textColor = Color.white;
            styles[key] = s;
        }
        return s;
    }

    // ---------------------------------------------------------------- drawing helpers
    bool Repaint => Event.current.type == EventType.Repaint;
    const TextAnchor ML = TextAnchor.MiddleLeft, MC = TextAnchor.MiddleCenter, MR = TextAnchor.MiddleRight;

    void Draw(GUIStyle st, Rect r, Color c)
    {
        if (!Repaint) return;
        var old = GUI.color; GUI.color = c;
        st.Draw(r, false, false, false, false);
        GUI.color = old;
    }

    void Fill(Rect r, Color c)
    {
        if (r.width <= 0f || r.height <= 0f) return;
        Draw(sEdge, Grow(r, .85f), c);
    }

    void Stretch(Rect r, Texture2D t, Color c)
    {
        if (t == null || !Repaint) return;
        var old = GUI.color; GUI.color = c;
        GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true);
        GUI.color = old;
    }

    void Tex(Rect r, Texture2D t, Color c)
    {
        if (t == null || !Repaint) return;
        var old = GUI.color; GUI.color = c;
        GUI.DrawTexture(r, t, ScaleMode.ScaleToFit, true);
        GUI.color = old;
    }

    void Icon(Rect r, Texture2D t, float alpha = 1f)
    {
        if (t == null) return;
        var oldMatrix = GUI.matrix;
        var centre = new Vector3(r.center.x,r.center.y,0);
        var upright = Matrix4x4.identity; upright.m01=activeShear;
        GUI.matrix=oldMatrix*Matrix4x4.Translate(centre)*upright*Matrix4x4.Translate(-centre);
        Tex(new Rect(r.x, r.y + 1.7f, r.width, r.height), t, new Color(0f,0f,0f,.26f*alpha));
        Tex(r, t, new Color(1,1,1,alpha));
        GUI.matrix=oldMatrix;
    }

    // Draw high resolution glyphs around the original layout centre. Keep captions upright
    // inside angled panels; large display lettering retains a restrained forward lean.
    void Glyph(Rect r, string value, GUIStyle style)
    {
        if (!Repaint || string.IsNullOrEmpty(value)) return;
        value = Heb.Visual(value);   // Hebrew: right-to-left order for IMGUI
        // Hebrew fonts have big glyph boxes: keep the oversampled size small so the
        // dynamic font atlas never overflows (an overflow drops letters as blanks).
        int factor=Mathf.Clamp(Mathf.CeilToInt(1.25f*uiScale),1,2);
        factor=Mathf.Min(factor,Mathf.Max(1,160/Mathf.Max(style.fontSize,1)));
        if(style.font!=null) style.font.RequestCharactersInTexture(StripTags(value),style.fontSize*factor,style.fontStyle);
        var original=GUI.matrix;
        var upright=Matrix4x4.identity;
        upright.m01=activeShear*(style.font==fDisp && style.fontSize>=32 ? .45f : 1f);
        GUI.matrix=original*Matrix4x4.Translate(new Vector3(r.center.x,r.center.y,0))*upright
            *Matrix4x4.Scale(new Vector3(1f/factor,1f/factor,1));
        var local=new Rect(-r.width*factor*.5f,-r.height*factor*.5f,r.width*factor,r.height*factor);
        GUI.Label(local,value,S(style.fontSize*factor,style.alignment,style.font));
        GUI.matrix=original;
    }

    void Text(Rect r, string s, int size, TextAnchor a, Color c, Font f = null)
    {
        var old=GUI.color; GUI.color=c;
        Glyph(r,s,S(size,a,f));
        GUI.color=old;
    }

    int FitLabel(string value,float available,int size,Font font)
    {
        float width=S(size,MC,font).CalcSize(new GUIContent(value)).x;
        return width<=available ? size : Mathf.Max(14,Mathf.FloorToInt(size*available/width));
    }

    void OText(Rect r, string s, int size, TextAnchor a, Color c, float o, Font f = null)
    {
        var st=S(size,a,f);
        var old=GUI.color;
        string plain=StripTags(s);
        float weight=Mathf.Min(o,size>=48 ? 1.25f : .65f);
        GUI.color=new Color(.012f,.020f,.026f,.80f*c.a);
        Glyph(new Rect(r.x,r.y+weight*1.85f,r.width,r.height),plain,st);
        if(size>=40)
        {
            GUI.color=new Color(.012f,.020f,.026f,.60f*c.a);
            Glyph(new Rect(r.x-weight,r.y,r.width,r.height),plain,st);
            Glyph(new Rect(r.x+weight,r.y,r.width,r.height),plain,st);
            Glyph(new Rect(r.x,r.y-weight,r.width,r.height),plain,st);
        }
        GUI.color=c;Glyph(r,s,st);GUI.color=old;
    }

    // Soft coloured glow behind a line of text.
    void Glow(Rect r, string s, int size, TextAnchor a, Color c, float radius, Font f = null)
    {
        var st = S(size, a, f);
        string plain = StripTags(s);
        var old = GUI.color;
        for (int ring = 1; ring <= 2; ring++)
        {
            GUI.color = new Color(c.r, c.g, c.b, c.a * 0.10f);
            float rr = radius * ring;
            for (int i = 0; i < 8; i++)
            {
                float ang = i * Mathf.PI / 4f + ring * 0.3f;
                Glyph(new Rect(r.x + Mathf.Cos(ang) * rr, r.y + Mathf.Sin(ang) * rr, r.width, r.height), plain, st);
            }
        }
        GUI.color = old;
    }

    // Chromatic split on punchy numbers.
    void Split(Rect r, string s, int size, TextAnchor a, float amount, float alpha, Font f = null)
    {
        if (amount < 0.05f) return;
        float o = amount * 2.5f;
        Text(new Rect(r.x - o, r.y, r.width, r.height), StripTags(s), size, a, new Color(1f, 0.15f, 0.35f, 0.6f * amount * alpha), f);
        Text(new Rect(r.x + o, r.y, r.width, r.height), StripTags(s), size, a, new Color(0.2f, 0.9f, 1f, 0.6f * amount * alpha), f);
    }

    // Leans everything drawn inside to the right around the rect centre (the HUD's italic).
    void Skew(Rect r, float k, System.Action draw)
    {
        var m = GUI.matrix;
        var sh = Matrix4x4.identity; sh.m01 = -k;
        var c = new Vector3(r.center.x, r.center.y, 0f);
        GUI.matrix = m * Matrix4x4.Translate(c) * sh * Matrix4x4.Translate(-c);
        activeShear += k;
        draw();
        activeShear -= k;
        GUI.matrix = m;
    }

    void Rot(Vector2 pivot, float deg, System.Action draw)
    {
        var m = GUI.matrix;
        var p = new Vector3(pivot.x,pivot.y,0);
        GUI.matrix=m*Matrix4x4.Translate(p)*Matrix4x4.Rotate(Quaternion.Euler(0,0,deg))*Matrix4x4.Translate(-p);
        draw();
        GUI.matrix = m;
    }

    void Scaled(Vector2 pivot, float s, System.Action draw)
    {
        var m = GUI.matrix;
        var p = new Vector3(pivot.x,pivot.y,0);
        GUI.matrix=m*Matrix4x4.Translate(p)*Matrix4x4.Scale(new Vector3(s,s,1))*Matrix4x4.Translate(-p);
        draw();
        GUI.matrix = m;
    }

    static Rect Grow(Rect r, float d) => new Rect(r.x - d, r.y - d, r.width + d * 2f, r.height + d * 2f);

    void Panel(Rect r, Color fill, Color accent, float k = Slant, float shadow = 0.5f)
    {
        Skew(r, k, () =>
        {
            if (shadow > 0f) Draw(sSoft, new Rect(r.x - 22, r.y - 12, r.width + 44, r.height + 40), new Color(0f, 0f, 0f, shadow * fill.a));
            Draw(sPanel, r, fill);
            Stretch(new Rect(r.x+4,r.y+2,r.width-8,r.height*.55f),tGradV,new Color(.48f,.62f,.69f,.05f*fill.a));
            Fill(new Rect(r.x + 2, r.y, r.width - 4, 1.5f), new Color(1f, 1f, 1f, 0.14f * fill.a));
            if (accent.a > 0f) Fill(new Rect(r.x, r.y, 5f, r.height), accent);
        });
    }

    void Brackets(Rect r, Color c, float len = 14f, float th = 2f)
    {
        Fill(new Rect(r.x, r.y, len, th), c); Fill(new Rect(r.x, r.y, th, len), c);
        Fill(new Rect(r.xMax - len, r.y, len, th), c); Fill(new Rect(r.xMax - th, r.y, th, len), c);
        Fill(new Rect(r.x, r.yMax - th, len, th), c); Fill(new Rect(r.x, r.yMax - len, th, len), c);
        Fill(new Rect(r.xMax - len, r.yMax - th, len, th), c); Fill(new Rect(r.xMax - th, r.yMax - len, th, len), c);
    }

    // Segmented meter, like shield cells.
    void Segments(Rect r, int n, float t, Color on, Color off, float gap = 3f, float k = Slant)
    {
        float fraction = Mathf.Clamp01(t);
        int ticks = n > 12 ? 10 : n;
        Skew(r, k, () =>
        {
            Fill(r,off);
            Fill(new Rect(r.x,r.y,r.width*fraction,r.height),on);
            for(int i=1;i<ticks;i++)
            {
                float x=r.x+r.width*i/ticks;
                float mark=Mathf.Min(2f,gap*.55f);
                Fill(new Rect(x-mark*.5f,r.y,mark,r.height),new Color(.035f,.055f,.07f,.72f));
            }
        });
    }

    float KeyCap(float x, float y, string k, float a, float h = 34f)
    {
        float w = Mathf.Max(h, S(17, MC).CalcSize(new GUIContent(k)).x + 20f);
        var r = new Rect(x, y, w, h);
        Skew(r, Slant, () =>
        {
            Draw(sPanel, new Rect(r.x, r.y + 3, r.width, r.height), new Color(0f, 0f, 0f, 0.45f * a));
            Draw(sPanel, r, new Color(0.92f, 0.96f, 1f, 0.95f * a));
            Text(r, k, 17, MC, new Color(Ink.r, Ink.g, Ink.b, a));
        });
        return w;
    }

    void DrawCoin(Rect r)
    {
        var ic = IconBaker.Get("icon_coin");
        if (ic != null) { Icon(r, ic); return; }
        Tex(r, tCircle, Cash);
        Text(r, "$", Mathf.RoundToInt(r.height * 0.55f), MC, Ink, fDisp);
    }

    static float EaseOutBack(float t) { t = Mathf.Clamp01(t); const float c1 = 1.70158f, c3 = c1 + 1f; return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f); }
    static float EaseOut(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t) * (1f - t); }
    static float EaseIn(float t) { t = Mathf.Clamp01(t); return t * t * (1.6f - 0.6f * t); }
    static string StripTags(string s) => Regex.Replace(s, "<.*?>", "");
    static string UpperKeepTags(string s) => Regex.Replace(s, "(<[^>]*>)|([^<]+)", m => m.Groups[1].Success ? m.Value : m.Value.ToUpperInvariant());

    bool NextGoal(out string name, out string icon, out long price, out int row)
    {
        name = icon = null; price = 0; row = -1;
        if (PurchasedToolTier + 1 < Tools.Length) { var t = Tools[PurchasedToolTier + 1]; name = t.name; icon = t.icon; price = t.price; row = 0; return true; }
        long best = long.MaxValue;
        if (packTier + 1 < Packs.Length && Packs[packTier + 1].price < best) { best = Packs[packTier + 1].price; name = Packs[packTier + 1].name; icon = Packs[packTier + 1].icon; row = 1; }
        if (valueTier + 1 < Values.Length && Values[valueTier + 1].price < best) { best = Values[valueTier + 1].price; name = Values[valueTier + 1].name; icon = Values[valueTier + 1].icon; row = 2; }
        if (shoeTier + 1 < Shoes.Length && Shoes[shoeTier + 1].price < best) { best = Shoes[shoeTier + 1].price; name = Shoes[shoeTier + 1].name; icon = Shoes[shoeTier + 1].icon; row = 3; }
        price = best;
        return row >= 0;
    }

    // ---------------------------------------------------------------- OnGUI
    void OnGUI()
    {
        if (field == null) return;
        InitUi();
        activeShear = 0f;
        UiH = WebBridge.TouchDevice && !onIntro && !onTitle && !finished && !paused && !shopOpen ? 880f : 1080f;
        uiScale = Screen.height / UiH;
        GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
        uiW = Screen.width / uiScale;
        float W = uiW, Hh = UiH;

        if (onIntro) { DrawIntro(W, Hh); return; }
        if (onTitle) { DrawTitle(W, Hh); return; }
        if (finished) { DrawFinale(W, Hh); return; }
        try { DrawGame(W, Hh); }
        finally
        {
            // coming in from the title: cut to black, then open on the first-person view
            if (introT < 0.9f) Fill(new Rect(0, 0, W, Hh), new Color(0f, 0f, 0f, 1f - EaseOut(introT / 0.9f)));
        }
    }

    // HUD boot-up after the title: each block slams in from its own screen edge, staggered.
    void Slide(float delay, float dx, float dy, System.Action draw)
    {
        float k = (introT - 0.35f - delay) / 0.45f;
        if (k >= 1f) { draw(); return; }
        if (k <= 0f) return;
        float e = EaseOutBack(k);
        var m = GUI.matrix;
        GUI.matrix = m * Matrix4x4.Translate(new Vector3(dx * (1f - e), dy * (1f - e), 0f));
        draw();
        GUI.matrix = m;
    }

    void DrawGame(float W, float Hh)
    {
        if (paused) { DrawPause(W,Hh); return; }
        if (shopOpen)
        {
            DrawShop(W,Hh);
            DrawUnlock(W,Hh);
            DrawCoinsAndConfetti();
            return;
        }
        DrawScreenFx(W,Hh);
        Slide(0f,0f,-220f,()=>DrawHero(W));
        if (blissView)
        {
            DrawBlissHud(W,Hh);
            DrawCoinsAndConfetti();
            return;
        }
        DrawWorldPops();
        DrawWaypoint(W,Hh);
        Slide(.3f,0f,0f,()=>DrawCrosshair(W,Hh));
        Slide(.1f,-560f,0f,DrawPlayerCard);
        Slide(.2f,-560f,0f,DrawObjective);
        Slide(.25f,0f,260f,()=>DrawWeapon(W,Hh));
        DrawFeed(W);
        DrawPrompt(W,Hh);
        DrawBanner(W);
        if(hintsFade>.01f) Slide(.4f,0f,140f,()=>DrawKeyHints(W,Hh,hintsFade));
        DrawUnlock(W,Hh);
        DrawCoinsAndConfetti();
    }

    // ---------------------------------------------------------------- pause
    // A slanted segment slider: click or drag anywhere on the track. Returns the (possibly new) value.
    int dragSlider = -1;
    float SettingSlider(Rect r, string label, float value, float min, float max, float a, System.Func<float, string> fmt)
    {
        int id = Mathf.RoundToInt(r.y);
        var track = new Rect(r.x, r.y + 30, r.width, 10);
        float k = Mathf.InverseLerp(min, max, value);
        Skew(r, Slant, () =>
        {
            Text(new Rect(r.x, r.y, 300, 26), label, 20, ML, new Color(Dim.r, Dim.g, Dim.b, a));
            Text(new Rect(r.x, r.y, r.width, 26), fmt(value), 24, MR, new Color(1f, 1f, 1f, a), fDisp);
            Fill(track, new Color(1f, 1f, 1f, 0.12f * a));
            Fill(new Rect(track.x, track.y, track.width * k, track.height), new Color(Acc.r, Acc.g, Acc.b, a));
            Fill(new Rect(track.x + track.width * k - 4, track.y - 5, 8, 20), new Color(1f, 1f, 1f, a));
        });
        var ev = Event.current;
        var mp = ev.mousePosition; mp.x += (mp.y - r.center.y) * Slant;
        var hit = new Rect(track.x - 10, track.y - 14, track.width + 20, track.height + 28);
        if (ev.type == EventType.MouseDown && hit.Contains(mp)) dragSlider = id;
        if (ev.type == EventType.MouseUp) dragSlider = -1;
        if (dragSlider == id && (ev.type == EventType.MouseDown || ev.type == EventType.MouseDrag))
        {
            value = Mathf.Lerp(min, max, Mathf.Clamp01((mp.x - track.x) / track.width));
            ev.Use();
        }
        return value;
    }

    void DrawPause(float W, float Hh)
    {
        float t = Mathf.Clamp01(pauseT / 0.25f), e = EaseOut(t);
        Fill(new Rect(0, 0, W, Hh), new Color(0.01f, 0.02f, 0.04f, 0.55f * e));
        Stretch(new Rect(0, 0, W * 0.55f, Hh), tFadeR, new Color(0.01f, 0.02f, 0.04f, 0.7f * e));
        float x = 120f - (1f - e) * 300f;
        var title = new Rect(x, 250, 900, 130);
        Skew(title, Slant, () =>
        {
            OText(title, "עצירה", 120, ML, new Color(1f, 1f, 1f, e), 4f, fDisp);
            Fill(new Rect(title.x + 4, title.yMax + 2, 300 * e, 5), Acc);
        });
        // a standalone build also needs a way out without Alt+F4
        string[] items = Application.isEditor ? new[] { "המשך", "לגדל מחדש את הגבעה", "למסך הפתיחה" }
                                              : new[] { "המשך", "לגדל מחדש את הגבעה", "למסך הפתיחה", WebBridge.Active ? "איכות ותצוגה" : "יציאה" };
        for (int i = 0; i < items.Length; i++)
        {
            float ie = EaseOutBack(Mathf.Clamp01((pauseT - 0.08f - i * 0.06f) / 0.3f));
            var r = new Rect(x + 6 - (1f - ie) * 120f, 440 + i * 84, 520, 66);
            Vector2 mp = Event.current.mousePosition;
            // the shear moves the drawn button, so test the hover against the sheared rect
            mp.x += (mp.y - r.center.y) * Slant;
            bool hover = r.Contains(mp) || pauseSel == i;
            if (r.Contains(mp) && Event.current.type == EventType.MouseMove) pauseSel = i;
            Panel(r, hover ? new Color(Acc.r, Acc.g, Acc.b, 0.95f * ie) : new Color(Glass.r, Glass.g, Glass.b, 0.85f * ie), hover ? Color.white : new Color(Acc.r, Acc.g, Acc.b, ie));
            Skew(r, Slant, () => Text(new Rect(r.x + 30, r.y, r.width, r.height), items[i], 34, ML, hover ? new Color(Ink.r, Ink.g, Ink.b, ie) : new Color(1f, 1f, 1f, ie), fDisp));
            if (Event.current.type == EventType.MouseDown && r.Contains(mp)) { PauseAction(i); Event.current.Use(); }
        }
        // session stats on the right, like a mission debrief
        var sr = new Rect(W - 620, 300, 500, 260);
        float sa = Mathf.Clamp01((pauseT - 0.2f) / 0.3f);
        Panel(sr, new Color(Glass.r, Glass.g, Glass.b, 0.85f * sa), new Color(Cash.r, Cash.g, Cash.b, sa));
        Skew(sr, Slant, () =>
        {
            Text(new Rect(sr.x + 30, sr.y + 18, 400, 30), "הסשן", 22, ML, new Color(Cash.r, Cash.g, Cash.b, sa));
            string[] k = { "עלים שנתלשו", "כסף", "מציאות", "זמן על הגבעה" };
            string[] v = { Fmt(totalMowed), "$" + Fmt(System.Math.Max(0, money)), findsFound + " / " + findsTotal, Mathf.FloorToInt(hillT / 60f) + ":" + Mathf.FloorToInt(hillT % 60f).ToString("00") };
            for (int i = 0; i < k.Length; i++)
            {
                Text(new Rect(sr.x + 30, sr.y + 62 + i * 46, 300, 40), k[i], 22, ML, new Color(Dim.r, Dim.g, Dim.b, sa));
                Text(new Rect(sr.x + 30, sr.y + 62 + i * 46, 440, 40), v[i], 34, MR, new Color(1f, 1f, 1f, sa), fDisp);
            }
        });

        // settings, saved between runs
        var st = new Rect(W - 620, 590, 500, 236);
        float ta = Mathf.Clamp01((pauseT - 0.28f) / 0.3f);
        Panel(st, new Color(Glass.r, Glass.g, Glass.b, 0.85f * ta), new Color(Cyan.r, Cyan.g, Cyan.b, ta));
        Skew(st, Slant, () => Text(new Rect(st.x + 30, st.y + 16, 400, 30), "הגדרות", 22, ML, new Color(Cyan.r, Cyan.g, Cyan.b, ta)));
        float ns = SettingSlider(new Rect(st.x + 30, st.y + 58, 440, 44), "רגישות עכבר", Settings.Sensitivity, 0.2f, 3f, ta, v => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "x");
        float nv = SettingSlider(new Rect(st.x + 30, st.y + 112, 440, 44), "עוצמת קול", Settings.Volume, 0f, 1f, ta, v => Mathf.RoundToInt(v * 100f) + "%");
        var inv = new Rect(st.x + 30, st.y + 170, 440, 44);
        Skew(inv, Slant, () =>
        {
            Text(new Rect(inv.x, inv.y, 300, 40), "היפוך מבט", 22, ML, new Color(Dim.r, Dim.g, Dim.b, ta));
            var box = new Rect(inv.xMax - 92, inv.y + 6, 92, 32);
            Fill(box, Settings.InvertY ? new Color(Acc.r, Acc.g, Acc.b, ta) : new Color(1f, 1f, 1f, 0.12f * ta));
            Text(box, Settings.InvertY ? "פועל" : "כבוי", 22, MC, Settings.InvertY ? new Color(Ink.r, Ink.g, Ink.b, ta) : new Color(1f, 1f, 1f, ta), fDisp);
        });
        var ev = Event.current;
        if (ev.type == EventType.MouseDown)
        {
            var mp = ev.mousePosition; mp.x += (mp.y - inv.center.y) * Slant;
            if (new Rect(inv.xMax - 92, inv.y + 6, 92, 32).Contains(mp)) { Settings.InvertY = !Settings.InvertY; Settings.Save(); Sfx.I.Play("click", 0.6f); ev.Use(); }
        }
        if (ns != Settings.Sensitivity || nv != Settings.Volume) { Settings.Sensitivity = ns; Settings.Volume = nv; Settings.Apply(); Settings.Save(); }

        float hx = 120f;
        hx += KeyCap(hx, Hh - 110f, "ESC", e) + 12f;
        var hr = new Rect(hx, Hh - 110f, 300, 34);
        Skew(hr, Slant, () => OText(hr, "המשך", 20, ML, new Color(1f, 1f, 1f, e), 1.5f));
    }

    void DrawScreenFx(float W, float Hh)
    {
        int tier = combo >= 3 ? ComboTier : 0;
        if (tier >= 2 && !shopOpen)
        {
            // flares when a new tier lands, then settles to a faint edge: a mower holds x3 for minutes,
            // and a permanent red frame round the screen reads as damage, not as a streak
            var c = ComboCol(tier);
            float a = ((tier - 1) * 0.025f + comboPunch * 0.22f) * (0.75f + 0.25f * Mathf.Sin(Time.time * 9f));
            Stretch(new Rect(0, 0, W, Hh), tVig, new Color(c.r, c.g, c.b, a));
        }
        if (carried >= Packs[packTier].cap && !shopOpen)
            Stretch(new Rect(0, 0, W, Hh), tVig, new Color(Hot.r, Hot.g, Hot.b, 0.10f + 0.08f * Mathf.Sin(Time.time * 7f)));
        if (flashT < 0.35f)
            Fill(new Rect(0, 0, W, Hh), new Color(flashCol.r, flashCol.g, flashCol.b, flashCol.a * (1f - flashT / 0.35f)));
    }

    // ---------------------------------------------------------------- top centre: the big counter
    void DrawHero(float W)
    {
        float cx = W / 2f;
        var plate = new Rect(cx-302,9,604,182);
        Draw(sSoft,Grow(plate,12f),new Color(.015f,.025f,.035f,.38f));
        Draw(sPanel,plate,new Color(.025f,.045f,.065f,.79f));
        const string label = "עלי רעש שנשארו";
        bool big = WebBridge.TouchDevice;   // phones: larger, brighter small print
        int ls = big ? 25 : 21, rs = big ? 22 : 19;
        float lw = S(ls, MC).CalcSize(new GUIContent(label)).x;
        OText(new Rect(cx - 300, 12, 600, 28), label, ls, MC, Color.white, big ? 2f : 1f);
        Skew(new Rect(cx - 200, 14, 400, 26), Slant, () =>
        {
            Fill(new Rect(cx - lw / 2f - 56, 26, 40, 3), Acc);
            Fill(new Rect(cx + lw / 2f + 16, 26, 40, 3), Acc);
        });

        string num = Fmt(field.Remaining);
        var nr = new Rect(cx - 420, 34, 840, 104);
        float p = 1f + heroPunch * 0.07f;
        Scaled(new Vector2(cx, 86), p, () => Skew(nr, Slant, () =>
        {
            Split(nr, num, 100, MC, heroPunch, 1f, fDisp);
            OText(nr, num, 100, MC, Color.white, 3f, fDisp);
        }));

        // progress to the next bonus, in cells
        long next = milestoneIdx < Milestones.Length ? Milestones[milestoneIdx] : 0;
        long prev = milestoneIdx > 0 ? Milestones[milestoneIdx - 1] : 0;
        float t = next > 0 ? Mathf.Clamp01((totalMowed - prev) / (float)(next - prev)) : 1f;
        var bar = new Rect(cx - 280, 144, 560, 12);
        Skew(bar, Slant, () => Fill(Grow(bar, 3f), new Color(0f, 0f, 0f, 0.45f)));
        Segments(bar, 40, t, Acc, new Color(1f, 1f, 1f, 0.12f), 3f);
        double pct = field.Total > 0 ? 100.0 * (field.Total - field.Remaining) / field.Total : 0;
        var row = new Rect(bar.x, 160, bar.width, 24);
        Skew(row, Slant, () =>
        {
            OText(row, pct.ToString("F4",CultureInfo.InvariantCulture) + "% נוקה", rs, ML, big ? Color.white : Dim, big ? 2f : 1f);
            if (next > 0)
            {
                long bonus = MilestoneBonus(next);
                OText(row, "בונוס ב-" + Fmt(next) + "   <color=" + CashHex + ">+$" + Fmt(bonus) + "</color>", rs, MR, Color.white, big ? 2f : 1.5f);
            }
        });
    }

    // ---------------------------------------------------------------- top left: cash, bag, finds
    void DrawPlayerCard()
    {
        var mr = new Rect(36, 28, 372, 76);
        Scaled(mr.center, 1f + moneyPunch * 0.06f, () =>
        {
            Panel(mr, Glass, Cash);
            Skew(mr, Slant, () =>
            {
                Text(new Rect(mr.x + 86, mr.y + 6, 200, 20), "כסף", 19, ML, Dim);
                var col = Color.Lerp(Color.white, Cash, 0.3f + 0.7f * moneyPunch);
                string s = "$" + Fmt(System.Math.Max(0L, (long)System.Math.Round(hudMoney)));
                var tr = new Rect(mr.x + 84, mr.y + 22, mr.width - 100, 54);
                if (moneyPunch > 0.05f) Glow(tr, s, 50, ML, Cash, 3f * moneyPunch, fDisp);
                OText(tr, s, 50, ML, col, 2f, fDisp);
            });
        });
        DrawCoin(new Rect(mr.x + 6, mr.y + 6, 64, 64));
        float ly = 30f;
        foreach (var c in cashLines)
        {
            float a = c.t < 1.6f ? 1f : 1f - (c.t - 1.6f) / 0.6f;
            float sx = (1f - EaseOut(c.t / 0.25f)) * -40f;
            var r = new Rect(mr.xMax + 26 + sx, ly, 280, 30);
            Skew(r, Slant, () => OText(r, "+$" + Fmt(c.amount), 28, ML, new Color(Cash.r, Cash.g, Cash.b, a), 2f, fDisp));
            ly += 30f;
        }

        int cap = Packs[packTier].cap;
        bool full = carried >= cap;
        float fillT = cap > 0 ? carried / (float)cap : 0f;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
        var bagCol = full ? Hot : fillT >= 0.8f ? Cash : Acc;
        var br = new Rect(36, 114, 372, 74);
        Scaled(br.center, 1f + bagPunch * 0.04f, () =>
        {
            Panel(br, full ? Color.Lerp(Glass, new Color(0.38f, 0.02f, 0.06f, 0.88f), pulse) : Glass, bagCol);
            Skew(br, Slant, () =>
            {
                // big bags get compact numbers, and the count shrinks rather than run over the bag's name
                string bagName = Packs[packTier].name.ToUpperInvariant();
                string count = Compact(carried) + " / " + (cap == int.MaxValue ? "∞" : Compact(cap));
                float room = br.width - 104 - S(19, ML).CalcSize(new GUIContent(bagName)).x - 14f;
                float cw = S(28, MR, fDisp).CalcSize(new GUIContent(count)).x;
                int size = cw > room ? Mathf.Max(18, Mathf.FloorToInt(28f * room / cw)) : 28;
                Text(new Rect(br.x + 86, br.y + 8, 200, 22), bagName, 19, ML, Dim);
                OText(new Rect(br.x + 86, br.y + 4 + (28 - size) * 0.5f, br.width - 104, 32), count, size, MR, full ? Hot : Color.white, 1.5f, fDisp);
            });
            Segments(new Rect(br.x + 86, br.y + 46, br.width - 104, 14), 20, fillT, bagCol, new Color(1f, 1f, 1f, 0.10f), 3f);
        });
        Icon(new Rect(br.x + 4, br.y + 4, 66, 66), IconBaker.Get(Packs[packTier].icon));
        if (full)
        {
            var wr = new Rect(br.xMax + 18, br.y + 18, 196, 40);
            Skew(wr, Slant, () =>
            {
                Fill(wr, new Color(Hot.r, Hot.g, Hot.b, 0.8f + 0.2f * pulse));
                Text(wr, "התיק מלא: למכירה", 20, MC, Color.white);
            });
        }

        var fr = new Rect(36, 198, 372, 40);
        Panel(fr, new Color(0.025f, 0.04f, 0.07f, 0.88f), Cyan, Slant, 0.3f);
        Skew(fr, Slant, () =>
        {
            Text(new Rect(fr.x + 18, fr.y, 180, fr.height), "מציאות  <color=#FFFFFF>" + findsFound + "/" + findsTotal + "</color>", 18, ML, Cyan);
            Text(new Rect(fr.x + 160, fr.y, fr.width - 176, fr.height), "שווי התיק  <color=" + CashHex + ">$" + Fmt((long)carriedValue) + "</color>", 18, MR, Dim);
        });
    }

    // ---------------------------------------------------------------- left: objective tracker
    void DrawObjective()
    {
        if (!NextGoal(out var name, out var icon, out var price, out var row)) return;
        bool ready = money >= price;
        bool afterSale = !ready && money + (long)carriedValue >= price;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
        var r = new Rect(36, 262, 440, 126);
        Skew(r, Slant, () =>
        {
            Draw(sPanel,r,new Color(.025f,.045f,.065f,.91f));
            Fill(new Rect(r.x+2,r.y+5,3,r.height-10),Acc);
            var dia = new Vector2(r.x + 20, r.y + 19);
            Rot(dia, 45f, () => Fill(new Rect(dia.x - 6, dia.y - 6, 12, 12), ready ? Color.Lerp(Acc, Color.white, pulse) : Acc));
            Text(new Rect(r.x + 36, r.y + 6, 200, 26), "משימה", 20, ML, Acc);
            Fill(new Rect(r.x + 150, r.y + 19, 148, 1.5f), new Color(Acc.r, Acc.g, Acc.b, 0.45f));
            Icon(new Rect(r.x + 8, r.y + 34, 76, 76), IconBaker.Get(icon));
            string verb = row == 0 ? "לפתוח: " : "לשדרג: ";
            OText(new Rect(r.x + 92, r.y + 32, r.width - 100, 38), verb + name.ToUpperInvariant(), 32, ML, Color.white, 1.5f, fDisp);
            var bar = new Rect(r.x + 94, r.y + 76, 174, 8);
            Fill(bar, new Color(1f, 1f, 1f, 0.14f));
            float prog = price > 0 ? money / (float)price : 1f;
            float prog2 = price > 0 ? (money + (float)carriedValue) / price : 1f;
            if (prog2 > prog) Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(prog2), bar.height), new Color(Cash.r, Cash.g, Cash.b, 0.35f));
            Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(prog), bar.height), ready ? Acc : Cash);
            Text(new Rect(bar.xMax + 10, r.y + 67, r.xMax-bar.xMax-24, 24), "$" + Compact(System.Math.Min(money, price)) + " / $" + Compact(price), 18, ML, Color.white);
            string status; Color sc;
            int dist = Mathf.RoundToInt(Vector3.Distance(PlayerPos, stallPos));
            if (row == 0 && !WebBridge.ToolOpen(PurchasedToolTier + 1)) { status = "צריך את שיעור " + (23 + WebBridge.LessonForTool(PurchasedToolTier + 1)) + (WebBridge.TouchDevice ? "  (כפתור שיעורים)" : "  (מקש L)"); sc = Cyan; }
            else if (ready) { status = "מוכן! חזרו למתג, " + dist + " מטר"; sc = Color.Lerp(Acc, Color.white, pulse * 0.6f); }
            else if (afterSale) { status = "מכרו את התיק כדי שיהיה מספיק"; sc = Cash; }
            else { status = "חסרים עוד $" + Fmt(price - money); sc = Dim; }
            Text(new Rect(r.x + 94, r.y + 90, 360, 24), status, 19, ML, sc);
            if (ready) Brackets(Grow(r, 4f), new Color(Acc.r, Acc.g, Acc.b, 0.4f + 0.5f * pulse), 16f, 2f);
        });
    }

    // ---------------------------------------------------------------- bottom left: weapon slot
    void DrawWeapon(float W, float Hh)
    {
        var t = Tools[toolTier];
        // phones: the joystick owns the bottom-left corner, so the slot moves to the middle
        // phones: the slot sits in the free gap between the joystick and the right-hand buttons (the page
        // reports the gap as fractions of the width) and shrinks to fit it
        float fit = 1f; var pivot = Vector2.zero;
        Rect r;
        if (WebBridge.TouchDevice)
        {
            float gl = WebBridge.GapL * W, gr = WebBridge.GapR * W, gcx = (gl + gr) / 2f;
            fit = Mathf.Clamp((gr - gl - 12f) / 480f, 0.55f, 1f);
            // raised clear of the bottom edge: the tool icon pokes out below the card
            r = new Rect(gcx - 240f, Hh - 214, 480, 144);
            pivot = new Vector2(gcx, Hh - 60f);
        }
        else r = new Rect(36, Hh - 180, 480, 144);
        float p = 1f + toolPunch * 0.1f * Mathf.Abs(Mathf.Sin(toolPunch * 10f));
        if (fit < 1f) { var m0 = GUI.matrix; GUI.matrix = m0 * Matrix4x4.TRS(new Vector3(pivot.x, pivot.y, 0f), Quaternion.identity, new Vector3(fit, fit, 1f)) * Matrix4x4.Translate(new Vector3(-pivot.x, -pivot.y, 0f)); DrawWeaponBody(W, Hh, t, r, p); GUI.matrix = m0; }
        else DrawWeaponBody(W, Hh, t, r, p);
    }

    void DrawWeaponBody(float W, float Hh, Tool t, Rect r, float p)
    {
        Scaled(r.center, p, () =>
        {
            Skew(r, Slant, () =>
            {
                Stretch(r, tFadeR, new Color(0.02f, 0.035f, 0.06f, 0.86f));
                Fill(new Rect(r.x, r.y, 5, r.height), Acc);
                Fill(new Rect(r.x + 5, r.y, r.width - 120, 1.5f), new Color(1f, 1f, 1f, 0.16f));
                float tx = r.x + 196;
                var tag = new Rect(tx, r.y + 12, 74, 26);
                Fill(tag, Acc);
                Text(tag, "דגם " + (toolTier + 1), 18, MC, Ink);
                for (int i = 0; i < Tools.Length; i++)
                    Fill(new Rect(tag.xMax + 14 + i * 15, r.y + 22, 11, 6), i <= toolTier ? Acc : new Color(1f, 1f, 1f, 0.18f));
                OText(new Rect(tx, r.y + 40, r.width - 200, 44), t.name.ToUpperInvariant(), 40, ML, Color.white, 2f, fDisp);
                string big = t.special == 1 ? "x" + DroneCount : t.special == 2 ? Mathf.RoundToInt(t.radius) + " מ'" : t.special == 3 ? "1" : t.auto ? "אוטו'" : Fmt(t.count);
                string unit = t.special == 1 ? "סיוע אווירי" : t.special == 2 ? "רדיוס פגיעה" : t.special == 3 ? (holeActive ? "בפעולה" : "כפתור. לא ללחוץ") :
                    t.auto ? (toolTier == 5 ? "פס רחב" : "מכסחת פס") : toolTier == 0 ? "עלה בתלישה" : toolTier == 3 ? "עלים בהנפה" : "עלים בגזירה";
                float bw = S(52, ML, fDisp).CalcSize(new GUIContent(big)).x;
                OText(new Rect(tx, r.y + 82, bw + 10, 50), big, 52, ML, Acc, 2f, fDisp);
                Text(new Rect(tx + bw + 12, r.y + 100, 220, 26), unit, 17, ML, Dim);
                float rdy = t.auto || t.cooldown <= 0f ? 1f : Mathf.Clamp01(1f - cooldown / t.cooldown);
                var rb = new Rect(tx, r.yMax - 9, r.width - 230, 4);
                Fill(rb, new Color(1f, 1f, 1f, 0.12f));
                Fill(new Rect(rb.x, rb.y, rb.width * rdy, rb.height), rdy >= 1f ? Acc : Color.white);
            });
        });
        var ic = new Rect(r.x + 6, r.y - 42, 190, 190);
        Stretch(Grow(ic, -10f), tGlow, new Color(Acc.r, Acc.g, Acc.b, 0.22f + toolPunch * 0.5f));
        Rot(ic.center, -12f, () => Icon(ic, IconBaker.Get(t.icon)));
    }

    static readonly string[] BasicKeys = { "WASD", "הליכה", "SHIFT", "ריצה", "קליק", "תלישה", "TAB", "מבט על", "L", "שיעורים" };
    static readonly string[] ToolKeys = { "WASD", "הליכה", "SHIFT", "ריצה", "קליק", "תלישה", "1-9", "כלים", "TAB", "מבט על", "L", "שיעורים" };

    void DrawKeyHints(float W, float Hh, float a)
    {
        if (WebBridge.TouchDevice) return;   // phones: the page draws its own touch buttons
        var p = PurchasedToolTier > 0 && !lastPatchByHand ? ToolKeys : BasicKeys;
        float total = 0f;
        for (int i = 0; i < p.Length; i += 2)
            total += Mathf.Max(34f, S(17, MC).CalcSize(new GUIContent(p[i])).x + 20f) + 10f + S(18).CalcSize(new GUIContent(p[i + 1])).x + 26f;
        float x = W / 2f - (total - 26f) / 2f, y = Hh - 60f;
        // right to left: the first pair sits on the right, each label to the left of its key
        for (int i = p.Length - 2; i >= 0; i -= 2)
        {
            float lw = S(18).CalcSize(new GUIContent(p[i + 1])).x;
            var r = new Rect(x, y, lw + 4, 34);
            string lab = p[i + 1];
            Skew(r, Slant, () => OText(r, lab, 18, ML, new Color(1f, 1f, 1f, a), 1.5f));
            x += lw + 10f;
            x += KeyCap(x, y, p[i], a) + 26f;
        }
    }

    // ---------------------------------------------------------------- centre: crosshair, hit marker, combo
    void DrawCrosshair(float W, float Hh)
    {
        var c = new Vector2(W / 2f, Hh / 2f);
        float gap = 8f + spread * 12f;
        var sh = new Color(0f, 0f, 0f, 0.55f);
        void Tick(Rect r, Color col) { Fill(Grow(r, 1f), sh); Fill(r, col); }
        Tick(new Rect(c.x - 1.5f, c.y - gap - 10f, 3f, 10f), Color.white);
        Tick(new Rect(c.x - 1.5f, c.y + gap, 3f, 10f), Color.white);
        Tick(new Rect(c.x - gap - 10f, c.y - 1.5f, 10f, 3f), Color.white);
        Tick(new Rect(c.x + gap, c.y - 1.5f, 10f, 3f), Color.white);
        Tick(new Rect(c.x - 1.5f, c.y - 1.5f, 3f, 3f), Color.white);
        if (hitT > 0.01f)
        {
            float g2 = 12f + (1f - hitT) * 10f;
            var hc = new Color(Acc.r, Acc.g, Acc.b, hitT);
            Rot(c, 45f, () =>
            {
                Tick(new Rect(c.x - 1.5f, c.y - g2 - 12f, 3f, 12f), hc);
                Tick(new Rect(c.x - 1.5f, c.y + g2, 3f, 12f), hc);
                Tick(new Rect(c.x - g2 - 12f, c.y - 1.5f, 12f, 3f), hc);
                Tick(new Rect(c.x + g2, c.y - 1.5f, 12f, 3f), hc);
            });
        }

        if (combo < 3) return;
        int tier = ComboTier;
        var col = ComboCol(tier);
        float p = 1f + comboPunch * 0.45f;
        var j = tier >= 3 ? new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * (tier - 2) * 1.3f : Vector2.zero;
        var mr = new Rect(c.x + 70 + j.x, c.y - 76 + j.y, 280, 72);
        string m = "x" + ComboMult.ToString("0.0", CultureInfo.InvariantCulture);
        Scaled(new Vector2(mr.x + 50, mr.center.y), p, () => Skew(mr, Slant, () =>
        {
            if (tier >= 1) Glow(mr, m, 68, ML, col, 4f, fDisp);
            Split(mr, m, 68, ML, comboPunch, 1f, fDisp);
            OText(mr, m, 68, ML, col, 2.5f, fDisp);
        }));
        var lr = new Rect(c.x + 74, c.y + 2, 260, 24);
        Skew(lr, Slant, () =>
        {
            OText(lr, "רצף  " + combo, 18, ML, Color.white, 1.5f);
            var bar = new Rect(lr.x, lr.yMax + 4, 160, 5);
            Fill(Grow(bar, 1f), new Color(0f, 0f, 0f, 0.55f));
            float left = Mathf.Clamp01(1f - comboTimer / ComboWindow);
            Fill(new Rect(bar.x, bar.y, bar.width * left, bar.height), col);
        });
        if (streakT < 1.3f && !string.IsNullOrEmpty(streakWord))
        {
            float a = streakT < 1f ? 1f : 1f - (streakT - 1f) / 0.3f;
            float s = Mathf.Lerp(1.7f, 1f, EaseOut(streakT / 0.18f));
            var wr = new Rect(c.x + 74, c.y - 118, 420, 40);
            Scaled(new Vector2(wr.x + 60, wr.center.y), s, () => Skew(wr, Slant, () =>
            {
                Glow(wr, streakWord, 38, ML, streakCol, 3f, fDisp);
                OText(wr, streakWord, 38, ML, new Color(streakCol.r, streakCol.g, streakCol.b, a), 2f, fDisp);
            }));
        }
    }

    void DrawWorldPops()
    {
        foreach (var p in pops)
        {
            var sp = ScreenPt(p.pos + Vector3.up * (p.t * 0.8f), out bool on);
            if (!on) continue;
            sp.x += p.drift * EaseOut(p.t) * 46f;
            float a = p.t < 0.7f ? 1f : 1f - (p.t - 0.7f) / 0.4f;
            float s = (1f + p.punch * 0.7f) * (p.cash ? 1.15f : 1f);
            int size = p.cash ? 42 : Mathf.Clamp(30 + (int)(Mathf.Log10(p.amount + 1) * 10f), 30, 64);
            var col = p.cash ? new Color(Cash.r, Cash.g, Cash.b, a) : new Color(1f, 1f, 1f, a);
            string txt = p.cash ? "+$" + Fmt(p.amount) : Fmt(p.amount);
            var r = new Rect(sp.x - 200, sp.y - 34, 400, 68);
            Scaled(sp, s, () => Skew(r, Slant, () => OText(r, txt, size, MC, col, 2.5f, fDisp)));
        }
    }

    // ---------------------------------------------------------------- world waypoint to the shop
    void DrawWaypoint(float W, float Hh)
    {
        int cap = Packs[packTier].cap;
        bool full = carried >= cap;
        bool goal = NextGoal(out _, out _, out var price, out _) && money + (long)carriedValue >= price;
        bool tuft = lastPatchByHand && lastPatch.HasValue && !full;
        if (!tuft && (nearStall || !(full || goal || (carried > 0 && carried >= cap * 0.8f)))) return;
        var destination = tuft ? lastPatch.Value : stallPos;
        int dist = Mathf.RoundToInt(Vector3.Distance(PlayerPos, destination));
        if (tuft && dist <= 3) return;
        var col = full ? Hot : goal ? Acc : Color.white;
        var sp = ScreenPt(destination + Vector3.up * (tuft ? .7f : 3.8f), out bool on);
        float pulse = Mathf.Repeat(Time.time * 1.2f, 1f);
        // safe frame: below the counter, above the prompt, clear of the side panels
        const float top = 240f, bottom = 250f, side = 170f;
        Vector2 at = sp, dir = Vector2.zero;
        bool clamped = !on || sp.y < top || sp.y > Hh - bottom || sp.x < side || sp.x > W - side;
        if (clamped)
        {
            var c = new Vector2(W / 2f, (top + Hh - bottom) / 2f);
            dir = (sp - c).normalized;
            float hx = W / 2f - side, hy = (Hh - bottom - top) / 2f;
            float k = Mathf.Min(hx / Mathf.Max(0.001f, Mathf.Abs(dir.x)), hy / Mathf.Max(0.001f, Mathf.Abs(dir.y)));
            if (on) k = Mathf.Min(k, (sp - c).magnitude);
            at = c + dir * k;
        }
        Rot(at, 45f, () =>
        {
            float rr = 16f + pulse * 22f;
            var ring = new Rect(at.x - rr, at.y - rr, rr * 2f, rr * 2f);
            float ra = (1f - pulse) * 0.8f;
            Fill(new Rect(ring.x, ring.y, ring.width, 2f), new Color(col.r, col.g, col.b, ra));
            Fill(new Rect(ring.x, ring.yMax - 2f, ring.width, 2f), new Color(col.r, col.g, col.b, ra));
            Fill(new Rect(ring.x, ring.y, 2f, ring.height), new Color(col.r, col.g, col.b, ra));
            Fill(new Rect(ring.xMax - 2f, ring.y, 2f, ring.height), new Color(col.r, col.g, col.b, ra));
            Fill(new Rect(at.x - 17, at.y - 17, 34, 34), new Color(0f, 0f, 0f, 0.55f));
            Fill(new Rect(at.x - 14, at.y - 14, 28, 28), col);
            Fill(new Rect(at.x - 9, at.y - 9, 18, 18), new Color(0.03f, 0.05f, 0.08f, 0.9f));
        });
        Text(new Rect(at.x - 20, at.y - 20, 40, 40), tuft ? "!" : "$", 22, MC, col, fDisp);
        var lr = new Rect(at.x - 120, at.y + 24, 240, 26);
        Skew(lr, Slant, () => OText(lr, (tuft ? "גוש אחרון  " : full ? "מכירה  " : "המתג  ") + "<color=#DDE6F0>" + dist + " מ'</color>", 20, MC, col, 1.5f));
        if (!on)
        {
            var ap = at + dir * 44f;
            Rot(ap, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f, () => Tex(new Rect(ap.x - 12, ap.y - 9, 24, 18), tArrow, col));
        }
    }

    // ---------------------------------------------------------------- right: kill-feed
    void DrawFeed(float W)
    {
        float y = 112f;
        foreach (var t in toasts)
        {
            float slide = 1f - EaseOutBack(t.t / 0.32f);
            float a = t.t > t.life - 0.4f ? (t.life - t.t) / 0.4f : 1f;
            var r = new Rect(W - 40 - 460 + slide * 520f, y, 460, 64);
            Skew(r, Slant, () =>
            {
                Stretch(r, tFadeL, new Color(0.02f, 0.035f, 0.06f, 0.86f * a));
                Fill(new Rect(r.xMax - 5, r.y, 5, r.height), new Color(t.accent.r, t.accent.g, t.accent.b, a));
                if (t.t < 0.15f) Fill(r, new Color(1f, 1f, 1f, 0.35f * (1f - t.t / 0.15f)));
                Text(new Rect(r.x + 20, r.y + 6, r.width - 104, 22), t.title, 16, MR, new Color(t.accent.r, t.accent.g, t.accent.b, a));
                OText(new Rect(r.x + 20, r.y + 24, r.width - 104, 36), t.main, 32, MR, new Color(1f, 1f, 1f, a), 1.5f, fDisp);
            });
            if (t.icon != null) Icon(new Rect(r.xMax - 82, r.y + 2, 60, 60), t.icon, a);
            y += 72f * Mathf.Clamp01(t.t / 0.15f);
        }
    }

    // ---------------------------------------------------------------- bottom centre: prompt
    void DrawPrompt(float W, float Hh)
    {
        if (hintT <= 0f || string.IsNullOrEmpty(hintMsg)) return;
        float age = hintLife - hintT;
        float a = Mathf.Clamp01(hintT / 0.4f) * Mathf.Clamp01(age / 0.2f);
        float rise = (1f - EaseOut(age / 0.3f)) * 24f;
        string msg = UpperKeepTags(hintMsg).Replace("<b>", "<color=" + AccHex + ">").Replace("</b>", "</color>");
        float w = S(25, MC).CalcSize(new GUIContent(StripTags(msg))).x + 100f;
        // phones: the tool slot sits at the bottom middle, so hints float above it
        var r = new Rect(W / 2f - w / 2f, Hh - (WebBridge.TouchDevice ? 330 : 156) + rise, w, 52);
        Skew(r, Slant, () =>
        {
            Draw(sSoft, new Rect(r.x - 22, r.y - 12, r.width + 44, r.height + 40), new Color(0f, 0f, 0f, 0.5f * a));
            Draw(sPanel, r, new Color(0.02f, 0.035f, 0.06f, 0.88f * a));
            Fill(new Rect(r.x, r.y, 5, r.height), new Color(Acc.r, Acc.g, Acc.b, a));
            Fill(new Rect(r.xMax - 5, r.y, 5, r.height), new Color(Acc.r, Acc.g, Acc.b, a));
            Text(r, msg, 25, MC, new Color(1f, 1f, 1f, a));
        });
    }

    // ---------------------------------------------------------------- milestone banner
    void DrawBanner(float W)
    {
        if (bannerT > 2.6f || bannerTitle == null || unlockNow != null) return;
        float t = bannerT;
        float a = t > 2.2f ? 1f - (t - 2.2f) / 0.4f : 1f;
        float cx = W / 2f, y0 = 236f;
        float wipe = EaseOut(t / 0.22f);
        var band = new Rect(cx - 330, y0, 660, 44);
        Skew(band, Slant, () =>
        {
            Fill(new Rect(band.x, band.y, band.width * wipe, band.height), new Color(Acc.r, Acc.g, Acc.b, a));
            Fill(new Rect(band.x + band.width * wipe - 8, band.y, 8, band.height), new Color(1f, 1f, 1f, a * (1f - wipe)));
            Text(band, "אבן דרך!", 24, MC, new Color(Ink.r, Ink.g, Ink.b, a * wipe));
        });
        float slam = EaseOut(Mathf.Clamp01((t - 0.06f) / 0.22f));
        float ta = a * Mathf.Clamp01((t - 0.06f) / 0.1f);
        var tr = new Rect(cx - 640, y0 + 44, 1280, 128);
        Scaled(new Vector2(cx, tr.center.y), Mathf.Lerp(1.8f, 1f, slam), () => Skew(tr, Slant, () =>
        {
            Glow(tr, bannerTitle, 120, MC, Acc, 5f, fDisp);
            Split(tr, bannerTitle, 120, MC, 1f - slam, ta, fDisp);
            OText(tr, bannerTitle, 120, MC, new Color(1f, 1f, 1f, ta), 3.5f, fDisp);
        }));
        var sr = new Rect(cx - 600, y0 + 170, 1200, 50);
        Skew(sr, Slant, () => OText(sr, bannerSub, 42, MC, new Color(Cash.r, Cash.g, Cash.b, ta), 2.5f, fDisp));
    }

    void DrawCoinsAndConfetti()
    {
        foreach (var c in coins)
        {
            if (c.delay > 0f) continue;
            for (int g = 2; g >= 0; g--)
            {
                float t = EaseIn(Mathf.Max(0f, c.t - g * 0.05f));
                var p = (1 - t) * (1 - t) * c.a + 2 * (1 - t) * t * c.b + t * t * c.c;
                float s = Mathf.Lerp(50f, 32f, t) * (c.t < 0.15f ? EaseOutBack(c.t / 0.15f) : 1f);
                if (g == 0) DrawCoin(new Rect(p.x - s / 2, p.y - s / 2, s, s));
                else Stretch(new Rect(p.x - s * 0.6f, p.y - s * 0.6f, s * 1.2f, s * 1.2f), tGlow, new Color(Cash.r, Cash.g, Cash.b, 0.35f / g));
            }
        }
        if (!Repaint) return;
        foreach (var c in confetti)
        {
            var strip=new Rect(c.p.x-c.size*.5f,c.p.y-2f,c.size,4f+c.size*.2f*Mathf.Abs(Mathf.Cos(c.rot*.05f)));
            Rot(c.p,c.rot,()=>Fill(strip,new Color(c.c.r,c.c.g,c.c.b,Mathf.Clamp01(c.life*2f))));
        }
    }

    // ---------------------------------------------------------------- unlock: cinematic reveal
    void DrawUnlock(float W, float Hh)
    {
        if (unlockNow == null) return;
        float t = unlockT;
        float a = t < 0.18f ? t / 0.18f : t > 2.3f ? 1f - (t - 2.3f) / 0.3f : 1f;
        var col = unlockNow.rarity;
        Fill(new Rect(0, 0, W, Hh), new Color(0.005f, 0.01f, 0.02f, 0.74f * a));
        float lb = 92f * EaseOut(t / 0.3f) * (t > 2.3f ? a : 1f);
        Fill(new Rect(0, 0, W, lb), Color.black);
        Fill(new Rect(0, Hh - lb, W, lb), Color.black);
        var c = new Vector2(W / 2f, Hh * 0.40f);
        Stretch(new Rect(c.x - 420, c.y - 420, 840, 840), tGlow, new Color(col.r, col.g, col.b, 0.45f * a));
        Rot(c, t * 22f, () => Stretch(new Rect(c.x - 380, c.y - 380, 760, 760), tRays, new Color(col.r, col.g, col.b, 0.4f * a)));
        float pop = EaseOutBack(t / 0.45f);
        Scaled(c, pop, () => Rot(c, (1f - EaseOut(t / 0.6f)) * -25f, () => Icon(new Rect(c.x - 160, c.y - 160, 320, 320), IconBaker.Get(unlockNow.icon), a)));

        float yy = c.y + 168f;
        string head = unlockNow.title + "  נפתח";
        float hw = S(26, MC).CalcSize(new GUIContent(head)).x;
        var hr = new Rect(c.x - 400, yy, 800, 32);
        Skew(hr, Slant, () =>
        {
            OText(hr, head, 26, MC, new Color(Acc.r, Acc.g, Acc.b, a), 1.5f);
            Fill(new Rect(c.x - hw / 2f - 90, yy + 15, 70, 2), new Color(Acc.r, Acc.g, Acc.b, a));
            Fill(new Rect(c.x + hw / 2f + 20, yy + 15, 70, 2), new Color(Acc.r, Acc.g, Acc.b, a));
        });
        var tag = new Rect(c.x - 80, yy + 40, 160, 30);
        Skew(tag, Slant, () => { Fill(tag, new Color(col.r, col.g, col.b, a)); Text(tag, unlockNow.rarityName, 18, MC, new Color(Ink.r, Ink.g, Ink.b, a)); });
        float s2 = Mathf.Lerp(1.6f, 1f, EaseOut((t - 0.1f) / 0.25f));
        var nr = new Rect(c.x - 700, yy + 72, 1400, 120);
        string nm = unlockNow.name.ToUpperInvariant();
        Scaled(new Vector2(c.x, nr.center.y), s2, () => Skew(nr, Slant, () =>
        {
            Glow(nr, nm, 112, MC, col, 5f, fDisp);
            OText(nr, nm, 112, MC, new Color(1f, 1f, 1f, a), 3.5f, fDisp);
        }));
        var sr = new Rect(c.x - 600, yy + 192, 1200, 40);
        Skew(sr, Slant, () => OText(sr, unlockNow.stat.ToUpperInvariant(), 28, MC, new Color(0.88f, 0.94f, 1f, a), 1.5f));
    }

    // ---------------------------------------------------------------- shop: armory
    void DrawShop(float W, float Hh)
    {
        Fill(new Rect(0, 0, W, Hh), new Color(0.006f, 0.012f, 0.024f, 0.88f));
        Stretch(new Rect(0, 0, W, Hh * 0.6f), tGradV, new Color(Acc.r, Acc.g, Acc.b, 0.07f));
        float left = Mathf.Max(40f, W / 2f - 860f);
        var hr = new Rect(left, 64, 760, 110);
        Skew(hr, Slant, () =>
        {
            OText(new Rect(hr.x, hr.y, 760, 104), "Hill#", 112, ML, Color.white, 3f, fDisp);
            Fill(new Rect(hr.x + 6, hr.y + 106, 120, 4), Acc);
            Text(new Rect(hr.x + 140, hr.y + 96, 640, 24), "קונסול המתג  //  כלי חדש = פקודת IOS", 20, ML, Dim);
        });

        var wr = new Rect(W - left - 360, 84, 360, 76);
        Panel(wr, Glass, Cash);
        DrawCoin(new Rect(wr.x + 8, wr.y + 6, 64, 64));
        Skew(wr, Slant, () =>
        {
            Text(new Rect(wr.x + 86, wr.y + 6, 200, 20), "כסף", 19, ML, Dim);
            OText(new Rect(wr.x + 84, wr.y + 22, wr.width - 100, 54), "$" + Fmt(System.Math.Max(0L, (long)System.Math.Round(hudMoney))), 50, ML, Color.white, 2f, fDisp);
        });

        const int n = 4; const float gap = 28f;
        float cw = Mathf.Min(400f, (W - 2f * left - gap * (n - 1)) / n), ch = 600f;
        float x0 = W / 2f - (cw * n + gap * (n - 1)) / 2f, y0 = 228f;
        float X(int i) => x0 + i * (cw + gap);

        var t1 = PurchasedToolTier + 1 < Tools.Length ? Tools[PurchasedToolTier + 1] : null;
        ShopCard(new Rect(X(0), y0, cw, ch), 0, "כלי", Acc, PurchasedToolTier, Tools.Length, Tools[PurchasedToolTier].name, t1?.name,
            t1?.icon ?? Tools[PurchasedToolTier].icon, t1?.stat, Tools[PurchasedToolTier].stat, t1?.price ?? 0);
        bool p1 = packTier + 1 < Packs.Length;
        ShopCard(new Rect(X(1), y0, cw, ch), 1, "תיק", Cash, packTier, Packs.Length, Packs[packTier].name, p1 ? Packs[packTier + 1].name : null,
            p1 ? Packs[packTier + 1].icon : Packs[packTier].icon, p1 ? HoldsText(Packs[packTier + 1].cap) : null,
            HoldsText(Packs[packTier].cap), p1 ? Packs[packTier + 1].price : 0);
        bool v1 = valueTier + 1 < Values.Length;
        ShopCard(new Rect(X(2), y0, cw, ch), 2, "מוצר", Purple, valueTier, Values.Length, Values[valueTier].name, v1 ? Values[valueTier + 1].name : null,
            v1 ? Values[valueTier + 1].icon : Values[valueTier].icon, v1 ? "$" + Values[valueTier + 1].mult + " לעלה" : null,
            "$" + Values[valueTier].mult + " לעלה", v1 ? Values[valueTier + 1].price : 0);
        bool s1 = shoeTier + 1 < Shoes.Length;
        ShopCard(new Rect(X(3), y0, cw, ch), 3, "נעליים", Cyan, shoeTier, Shoes.Length, Shoes[shoeTier].name, s1 ? Shoes[shoeTier + 1].name : null,
            s1 ? Shoes[shoeTier + 1].icon : Shoes[shoeTier].icon,
            s1 ? "הליכה מהירה ב-" + Mathf.RoundToInt((Shoes[shoeTier + 1].speed / Shoes[shoeTier].speed - 1f) * 100f) + "%" : null,
            Shoes[shoeTier].name, s1 ? Shoes[shoeTier + 1].price : 0);

        float kx = W / 2f - 70f;
        kx += KeyCap(kx, y0 + ch + 36f, "E", 1f) + 12f;
        var cr = new Rect(kx, y0 + ch + 36f, 200, 34);
        Skew(cr, Slant, () => OText(cr, "סגירה", 20, ML, Color.white, 1.5f));
        // tappable on phones (no E key there)
        if (GUI.Button(new Rect(W / 2f - 90f, y0 + ch + 26f, 300f, 56f), GUIContent.none, GUIStyle.none)) CloseShop();
    }

    void ShopCard(Rect r, int row, string cat, Color cc, int tier, int tiers, string current, string next, string icon, string stat, string now, long price)
    {
        const float k = 0.08f;
        bool max = next == null;
        bool gated = row == 0 && !max && !WebBridge.ToolOpen(tier + 1);
        bool afford = !max && !gated && money >= price;
        var mouse = Event.current.mousePosition;
        bool hover = r.Contains(mouse);
        var rr = new Rect(r.x, r.y + (hover ? -8f : 0f), r.width, r.height);
        var btn = new Rect(rr.x + 24, rr.yMax - 96, rr.width - 48, 70);
        var hit = new Rect(btn.x - k * (btn.center.y - rr.center.y), btn.y, btn.width, btn.height);
        bool hovBtn = afford && hit.Contains(mouse);
        float bob = Mathf.Sin(Time.time * 1.7f + row) * 2f;
        Skew(rr, k, () =>
        {
            Draw(sSoft, new Rect(rr.x - 24, rr.y - 12, rr.width + 48, rr.height + 44), new Color(0f, 0f, 0f, 0.6f));
            Draw(sPanel, rr, new Color(0.045f, 0.065f, 0.10f, 0.97f));
            Stretch(new Rect(rr.x, rr.y, rr.width, rr.height * 0.55f), tGradV, new Color(cc.r, cc.g, cc.b, hover ? 0.24f : 0.14f));
            Fill(new Rect(rr.x, rr.y, rr.width, 5f), cc);
            if (hover) Brackets(Grow(rr, 6f), cc, 24f, 3f);
            Text(new Rect(rr.x + 24, rr.y + 18, 200, 26), cat, 21, ML, cc);
            Text(new Rect(rr.x + 24, rr.y + 18, rr.width - 48, 26), max ? "דרגה " + (tier + 1) : "דרגה " + (tier + 1) + "  ←  <color=#FFFFFF>" + (tier + 2) + "</color>", 18, MR, Dim);
            var ic = new Rect(rr.center.x - 120, rr.y + 56 + bob, 240, 240);
            Stretch(Grow(ic, 12f), tGlow, new Color(cc.r, cc.g, cc.b, 0.18f));
            Icon(ic, IconBaker.Get(icon));
            string title=(max ? current : next).ToUpperInvariant();
            OText(new Rect(rr.x + 16, rr.y + 300, rr.width - 32, 56),title,FitLabel(title,rr.width-40,46,fDisp),MC,Color.white,2f,fDisp);
            Segments(new Rect(rr.center.x - 100, rr.y + 364, 200, 8), tiers, (tier + 1f) / tiers, cc, new Color(1f, 1f, 1f, 0.12f), 5f, 0f);
            string description=max ? "שודרג עד הסוף" : stat.ToUpperInvariant();
            Text(new Rect(rr.x+16,rr.y+388,rr.width-32,30),description,FitLabel(description,rr.width-44,23,fLab),MC,Color.white);
            if (!max) Text(new Rect(rr.x + 16, rr.y + 418, rr.width - 32, 24), "עכשיו: " + now.ToUpperInvariant(), 17, MC, Dim);
            if (max)
            {
                Draw(sPanel, btn, new Color(Cash.r, Cash.g, Cash.b, 0.14f));
                Brackets(btn, Cash, 14f, 2f);
                Text(btn, "מקסימום", 32, MC, Cash, fDisp);
            }
            else if (gated)
            {
                Draw(sPanel, btn, hover ? Color.white : Cyan);
                Text(new Rect(btn.x, btn.y + 2, btn.width, 40), "קודם שיעור " + (23 + WebBridge.LessonForTool(tier + 1)), 32, MC, Ink, fDisp);
                Text(new Rect(btn.x, btn.y + 40, btn.width, 22), "לחצו כדי לפתוח את השיעור", 16, MC, Ink);
            }
            else if (afford)
            {
                float g = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
                Stretch(Grow(btn, 22f), tGlow, new Color(cc.r, cc.g, cc.b, 0.25f + 0.2f * g));
                Draw(sPanel, btn, hovBtn ? Color.white : Acc);
                Text(btn, (row == 0 && WebBridge.Active ? "לקונסול  $" : "קנייה  $") + Fmt(price), 36, MC, Ink, fDisp);
            }
            else
            {
                Draw(sPanel, btn, new Color(1f, 1f, 1f, 0.07f));
                Text(new Rect(btn.x, btn.y + 4, btn.width, 38), "$" + Fmt(price), 34, MC, new Color(1f, 1f, 1f, 0.45f), fDisp);
                Text(new Rect(btn.x, btn.y + 40, btn.width, 22), "חסרים עוד $" + Fmt(price - money), 16, MC, Hot);
            }
        });
        if ((afford || gated) && GUI.Button(hit, GUIContent.none, GUIStyle.none))
        {
            if (row == 0 && WebBridge.Active) RequestTool(); else TryBuy(row);
        }
    }

    // ---------------------------------------------------------------- overview (Tab)
    void DrawBlissHud(float W, float Hh)
    {
        var r = new Rect(40, 36, 420, 40);
        Skew(r, Slant, () =>
        {
            Brackets(Grow(r, 6f), new Color(Acc.r, Acc.g, Acc.b, 0.8f), 14f, 2f);
            OText(r, "מבט על", 26, ML, Acc, 1.5f);
        });
        float x = W / 2f - 120f;
        x += KeyCap(x, Hh - 76f, "TAB", 1f) + 12f;
        var lr = new Rect(x, Hh - 76f, 260, 34);
        Skew(lr, Slant, () => OText(lr, "חזרה לדשא", 20, ML, Color.white, 1.5f));
    }

    // ---------------------------------------------------------------- the drive in
    // Scope bars, a location card in the corner and a skip hint; the bars draw back as the camera
    // settles on the wallpaper, so the last frame of the drive is the first frame of the title.
    void DrawIntro(float W, float Hh)
    {
        float t = introClock;
        float bars = 1f - EaseOut(Mathf.Clamp01((t - (IntroLength - 2.2f)) / 2.2f));
        float bh = (Hh - W / 2.35f) * 0.5f * bars;
        if (bh > 0.5f)
        {
            Fill(new Rect(0, 0, W, bh), Color.black);
            Fill(new Rect(0, Hh - bh, W, bh), Color.black);
        }
        float ca = Mathf.Clamp01((t - 1.1f) / 0.6f) * (1f - Mathf.Clamp01((t - 4.4f) / 0.5f));
        if (ca > 0.01f)
        {
            float y = Hh - bh - 132f;
            var r1 = new Rect(110, y, 900, 44);
            var r2 = new Rect(112, y + 46, 900, 30);
            Fill(new Rect(110, y - 10, 70 * ca, 3), new Color(Acc.r, Acc.g, Acc.b, ca));
            OText(r1, "מחוז סונומה, קליפורניה", 34, ML, new Color(1f, 1f, 1f, ca), 1.5f, fDisp);
            OText(r2, "ינואר 1996", 22, ML, new Color(Dim.r, Dim.g, Dim.b, ca), 1.2f);
        }
        float sa = Mathf.Clamp01((t - 1.2f) / 0.5f) * bars * 0.8f;
        if (sa > 0.01f)
        {
            float x = W - 250f, y = Hh - Mathf.Max(bh, 60f) + Mathf.Max(0f, (bh - 34f) * 0.5f);
            x += KeyCap(x, y, "כל מקש", sa, 30f) + 10f;
            var lr = new Rect(x, y, 120, 30);
            Skew(lr, Slant, () => Text(lr, "דילוג", 18, ML, new Color(1f, 1f, 1f, sa)));
        }
        if (t < 1.0f) Fill(new Rect(0, 0, W, Hh), new Color(0f, 0f, 0f, 1f - EaseOut(t / 1.0f)));
    }

    // ---------------------------------------------------------------- title card
    void DrawTitle(float W, float Hh)
    {
        float t = titleT, cx = W / 2f;
        // a light hand on the shading: the hill should read as the bright wallpaper green under the logo
        var shade = new Color(0.01f, 0.02f, 0.04f, 1f);
        float sh = Mathf.Clamp01((t - 0.2f) / 0.8f);
        Stretch(new Rect(0, Hh * 0.45f, W, Hh * 0.55f), tGradU, new Color(shade.r, shade.g, shade.b, 0.42f * sh));
        Stretch(new Rect(0, 0, W, Hh * 0.22f), tGradV, new Color(shade.r, shade.g, shade.b, 0.15f * sh));

        // phones: everything sits higher, clear of the browser's "exit full screen" notice at the bottom
        var titleM = GUI.matrix;
        if (WebBridge.TouchDevice) GUI.matrix = titleM * Matrix4x4.Translate(new Vector3(0f, -250f, 0f));
        // the logo slams in, chromatic split settling as it lands, then breathes
        float slam = EaseOut(Mathf.Clamp01((t - 0.3f) / 0.32f));
        float a = Mathf.Clamp01((t - 0.25f) / 0.12f);
        float breathe = 1f + Mathf.Sin(t * 1.3f) * 0.006f;
        var l1 = new Rect(cx - 700, 470, 1400, 120);
        var l2 = new Rect(cx - 900, 560, 1800, 250);
        Scaled(new Vector2(cx, 640), Mathf.Lerp(1.7f, 1f, slam) * breathe, () =>
        {
            Skew(l1, Slant, () =>
            {
                Split(l1, "NETWORK GRASS", 120, MC, 1f - slam, a, fDisp);
                OText(l1, "NETWORK GRASS", 120, MC, new Color(1f, 1f, 1f, a), 4f, fDisp);
            });
            Skew(l2, Slant, () =>
            {
                Glow(l2, "דשא ברשת", 250, MC, new Color(Acc.r, Acc.g, Acc.b, a), 9f, fDisp);
                Split(l2, "דשא ברשת", 250, MC, 1f - slam, a, fDisp);
                OText(l2, "דשא ברשת", 250, MC, new Color(Acc.r, Acc.g, Acc.b, a), 6f, fDisp);
            });
        });
        // a light sweep across the lettering every few seconds
        float sweep = Mathf.Repeat(t - 1.2f, 4.5f) / 0.9f;
        if (t > 1.2f && sweep < 1f)
            Skew(l2, 0.6f, () => Stretch(new Rect(cx - 520 + sweep * 1040f - 60f, l2.y + 30, 120, l2.height - 60), tGlow, new Color(1f, 1f, 1f, 0.35f * Mathf.Sin(sweep * Mathf.PI))));

        // underline wipe and the tagline
        float wipe = EaseOut(Mathf.Clamp01((t - 0.65f) / 0.4f));
        var bar = new Rect(cx - 330, 812, 660, 6);
        Skew(bar, Slant, () =>
        {
            Fill(new Rect(cx - 330 * wipe, bar.y, 660 * wipe, bar.height), Acc);
            Stretch(new Rect(cx - 360 * wipe, bar.y - 18, 720 * wipe, 42), tGlow, new Color(Acc.r, Acc.g, Acc.b, 0.35f));
        });
        float ta = Mathf.Clamp01((t - 0.9f) / 0.4f);
        var tag = new Rect(cx - 700, 832, 1400, 44);
        Skew(tag, Slant, () => OText(tag, "גבעה אחת.   921 167 עלי רעש.   <color=" + AccHex + ">קונסול אחד.</color>", 30, MC, new Color(1f, 1f, 1f, ta), 1.5f));

        var start = new Rect(cx - 162f, 916f, 324f, 72f);
        bool hover = start.Contains(Event.current.mousePosition);
        Panel(start, hover ? Color.white : Acc, new Color(1f, 1f, 1f, .85f));
        Text(start, "התחלה", 40, MC, Ink, fDisp);
        if (GUI.Button(start, GUIContent.none, GUIStyle.none)) BeginFromMenu();
        GUI.matrix = titleM;

        // edition corner tags
        var bl = new Rect(40, Hh - 54, 600, 28);
        Skew(bl, Slant, () => Text(bl, "תקשוב · יחידה 7 · ציוד סיסקו ו-IOS", 18, ML, new Color(Dim.r, Dim.g, Dim.b, 0.7f * a)));
        var br = new Rect(W - 640, Hh - 54, 600, 28);
        Skew(br, Slant, () => Text(br, "Hill> enable", 18, MR, new Color(Dim.r, Dim.g, Dim.b, 0.7f * a)));

        if (t < 0.6f) Fill(new Rect(0, 0, W, Hh), new Color(0f, 0f, 0f, 1f - EaseOut(t / 0.6f)));
    }

    // ---------------------------------------------------------------- finale
    void DrawFinale(float W, float Hh)
    {
        float t = finishedT;
        if (t >= DesktopFinale.RevealTime)
        {
            if (t > 10.2f)
            {
                float fade = Mathf.Clamp01((t - 10.2f) * 2f);
                var r = new Rect(40, Hh - 64, 270, 37);
                Fill(r, new Color(.035f,.045f,.04f,.68f*fade));
                Text(r, "R   לגדל מחדש את הגבעה", 19, MC, new Color(1,1,1,.88f*fade));
            }
            return;
        }
        float a = Mathf.Clamp01(t / .26f) * (1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.12f,DesktopFinale.RevealTime,t)));
        Fill(new Rect(0,0,W,Hh),new Color(0,0,0,.40f*a));
        float lb = 75f * a;
        Fill(new Rect(0,0,W,lb),Color.black);
        Fill(new Rect(0,Hh-lb,W,lb),Color.black);
        float cx = W*.5f;
        var band = new Rect(cx - 360, 330, 720, 50);
        float wipe = EaseOut(t / 0.3f);
        Skew(band, Slant, () =>
        {
            Fill(new Rect(band.x, band.y, band.width * wipe, band.height), new Color(Acc.r, Acc.g, Acc.b, a));
            Text(band, "המשימה הושלמה", 28, MC, new Color(Ink.r, Ink.g, Ink.b, a * wipe));
        });
        float slam = EaseOut(Mathf.Clamp01((t - 0.15f) / 0.3f));
        var tr = new Rect(cx - 800, 390, 1600, 180);
        Scaled(new Vector2(cx, tr.center.y), Mathf.Lerp(2f, 1f, slam), () => Skew(tr, Slant, () =>
        {
            Glow(tr, "הגבעה נקייה", 170, MC, Acc, 6f, fDisp);
            Split(tr, "הגבעה נקייה", 170, MC, 1f - slam, a, fDisp);
            OText(tr, "הגבעה נקייה", 170, MC, new Color(1f, 1f, 1f, a * slam), 4f, fDisp);
        }));
        var sr = new Rect(cx - 800, 580, 1600, 40);
        string stats = Fmt(field.Total) + " עלים   //   <color=" + CashHex + ">$" + Fmt(money) + "</color>   //   " + goldFound + " גושי זהב   //   " + findsFound + "/" + findsTotal + " מציאות";
        Skew(sr, Slant, () => OText(sr, stats, 28, MC, new Color(1f, 1f, 1f, a * slam), 1.5f));
    }
}
