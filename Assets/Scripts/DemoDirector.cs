using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Unity.Collections;

// Autopilot walkthrough of the whole game, recorded as a JPG frame sequence.
// It feeds simulated input through In.sim*, so the game's own Update logic runs;
// shop purchases go through TouchGrassGame.TryBuy instead of clicking the IMGUI buttons.
// Start it in play mode: new GameObject("Demo").AddComponent<DemoDirector>().
[DefaultExecutionOrder(-100)]
public partial class DemoDirector : MonoBehaviour
{
    public string outDir = "Recordings/frames";
    public bool done;
    public int frames;

    TouchGrassGame g;
    Transform player, camT;
    float? tgtYaw, tgtPitch;
    float move;
    float cameraTurnLimit = 6f;
    Vector2 filteredLook;
    bool fire, sprint, pUse, pBliss, pRestart, pCheat1, pCheat2, pAny, pEsc, recording;
    string caption = "";
    readonly List<string> log = new List<string>();
    RenderTexture rt;
    Texture2D small;
    GUIStyle st;
    static readonly Vector2 StallSpot = new Vector2(4f, -53.5f);
    static readonly Vector3 StallPos = new Vector3(5f, 0f, -56f);

    void Start()
    {
        DontDestroyOnLoad(gameObject);
        chapterRoot=outDir;
        Directory.CreateDirectory(outDir);
        if (!itemSeries) foreach (var f in Directory.GetFiles(outDir, "f_*.jpg")) File.Delete(f);
        // the screenshot already holds display-ready sRGB bytes: copy them through untouched
        rt = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        small = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        if (itemSeries)
        {
            Time.captureFramerate=FilmRate;In.sim=true;Bind();
            StartCoroutine(RunChapters());
            return;
        }
        Time.captureFramerate = 30;
        // offline audio render: stays in sync with the fixed capture frame rate
        AudioRenderer.Start();
        In.sim = true;
        recording = true;
        Bind();
        g.ReplayIntro();   // record the drive in from its first frame
        g.ReplayTitle();
        StartCoroutine(Capture());
        StartCoroutine(Run());
    }

    void Bind()
    {
        g = FindAnyObjectByType<TouchGrassGame>();
        player = GameObject.Find("Player").transform;
        camT = player.Find("PlayerCam");
    }

    readonly List<float> audio = new List<float>();
    static int AudioChannels => AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;

    void WriteWav(string path)
    {
        int ch = AudioChannels, sr = AudioSettings.outputSampleRate;
        using (var w = new BinaryWriter(File.Create(path)))
        {
            int bytes = audio.Count * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)ch);
            w.Write(sr); w.Write(sr * ch * 2); w.Write((short)(ch * 2)); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (var f in audio) w.Write((short)(Mathf.Clamp(f, -1f, 1f) * 32767f));
        }
        log.Add("audio samples=" + audio.Count + " rate=" + sr + " ch=" + ch);
    }

    void OnDestroy()
    {
        In.sim = false;
        Time.captureFramerate = 0;
        if (recording) AudioRenderer.Stop();
#if UNITY_EDITOR
        chapterMovie?.Dispose();chapterMovie=null;
#endif
        trace?.Dispose();
        if (rt != null) { rt.Release(); Destroy(rt); }
        if (small != null) Destroy(small);
    }

    void Update()
    {
        In.simUse = pUse; In.simBliss = pBliss; In.simRestart = pRestart; In.simCheat1 = pCheat1; In.simCheat2 = pCheat2; In.simAny = pAny;
        In.simEsc = pEsc;
        pUse = pBliss = pRestart = pCheat1 = pCheat2 = pAny = pEsc = false;
        In.simFire = fire; In.simSprint = sprint; In.simFireDown = false;
        In.simMove = new Vector2(0, move);
        var look = Vector2.zero;
        if (player != null && camT != null)
        {
            if (tgtYaw.HasValue)
                look.x = Mathf.Clamp(Mathf.DeltaAngle(player.eulerAngles.y, tgtYaw.Value) * 0.25f, -cameraTurnLimit, cameraTurnLimit);
            if (tgtPitch.HasValue)
                look.y = -Mathf.Clamp(Mathf.DeltaAngle(camT.localEulerAngles.x, tgtPitch.Value) * 0.25f, -5f, 5f);
        }
        if(tweezerFootwork)TweezerInput();
        else if(itemSeries)
        {
            // Ease into a head turn, including the change between a close-up and the horizon.
            look.y=Mathf.Clamp(look.y,-1.12f,1.12f);
            filteredLook=Vector2.Lerp(filteredLook,look,1f-Mathf.Exp(-8.5f*Time.deltaTime));
            In.simLook=filteredLook;
        }
        else In.simLook=look;
        TraceFrame();
    }

    IEnumerator Capture()
    {
        var eof = new WaitForEndOfFrame();
        while (recording)
        {
            yield return eof;
            if (!recording) yield break;
#if UNITY_EDITOR
            if (chapterMovie!=null) chapterMovie.Capture();
            else
#endif
            {
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                if (tex.width == small.width && tex.height == small.height)
                    File.WriteAllBytes(Path.Combine(outDir, "f_" + frames.ToString("D5") + ".jpg"), tex.EncodeToJPG(85));
                else
                {
                    Graphics.Blit(tex, rt);
                    var prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    small.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                    RenderTexture.active = prev;
                    File.WriteAllBytes(Path.Combine(outDir, "f_" + frames.ToString("D5") + ".jpg"), small.EncodeToJPG(88));
                }
                Destroy(tex);
            }
            frames++;
            int ns = AudioRenderer.GetSampleCountForCaptureFrame();
            if (ns > 0)
            {
                var buf = new NativeArray<float>(ns * AudioChannels, Allocator.Temp);
                AudioRenderer.Render(buf);
                for (int k = 0; k < buf.Length; k++) audio.Add(buf[k]);
                buf.Dispose();
            }
        }
    }

    // ---------------------------------------------------------------- helpers

    IEnumerator Hold(float sec)
    {
        for (float t = 0; t < sec; t += Time.deltaTime) yield return null;
    }

    static float YawTo(Vector3 from, Vector2 to) => Mathf.Atan2(to.x - from.x, to.y - from.z) * Mathf.Rad2Deg;

    IEnumerator Face(Vector2 xz, float pitch, float timeout = 2f)
    {
        if(itemSeries)timeout=Mathf.Max(timeout,8f);
        tgtYaw = YawTo(player.position, xz); tgtPitch = pitch;
        for (float t = 0; t < timeout; t += Time.deltaTime)
        {
            if (Mathf.Abs(Mathf.DeltaAngle(player.eulerAngles.y, tgtYaw.Value)) < 2f &&
                Mathf.Abs(Mathf.DeltaAngle(camT.localEulerAngles.x, pitch)) < 2f) break;
            yield return null;
        }
    }

    IEnumerator WalkTo(Vector2 xz, float pitch, float speed = 1f, bool mow = false, bool run = false, float stop = 0.9f, float timeout = 25f)
    {
        fire = mow; sprint = run && !itemSeries; tgtPitch = pitch;
        if(itemSeries)
        {
            speed=Mathf.Min(speed,(g.toolTier==5?3.25f:1.95f)/g.MoveSpeed);
            timeout=Mathf.Max(timeout,Vector2.Distance(XZ(player.position),xz)/Mathf.Max(.15f,speed*g.MoveSpeed)*1.35f+12);
        }
        for (float t = 0; t < timeout; t += Time.deltaTime)
        {
            var p = player.position;
            float dist = new Vector2(xz.x - p.x, xz.y - p.z).magnitude;
            if (dist < stop) break;
            tgtYaw = YawTo(p, xz);
            float off = Mathf.Abs(Mathf.DeltaAngle(player.eulerAngles.y, tgtYaw.Value));
            move = off < 25f ? speed * Mathf.Clamp(dist / 3f, 0.25f, 1f) : 0f;
            yield return null;
        }
        move = 0; fire = false; sprint = false;
    }

    IEnumerator Shop(int cheats, params int[] rows)
    {
        yield return WalkTo(StallSpot, 5f, 1f, false, true);
        yield return Face(new Vector2(StallPos.x, StallPos.z), -8f);
        pUse = true;
        yield return Hold(1.2f);
        for (int i = 0; i < cheats; i++) { pCheat1 = true; yield return null; yield return null; }
        yield return Hold(0.5f);
        foreach (int r in rows)
        {
            bool ok = g.TryBuy(r);
            log.Add("buy row " + r + " -> " + ok + " money=" + g.money);
            yield return Hold(0.6f);
        }
        yield return Hold(0.8f);
        pUse = true;
        yield return Hold(0.4f);
    }

    // Like Shop, but tops the wallet up directly: the endgame prices are past what F1 can sensibly reach.
    IEnumerator ShopGive(long give, params int[] rows)
    {
        yield return WalkTo(StallSpot, 5f, 1f, false, true);
        yield return Face(new Vector2(StallPos.x, StallPos.z), -8f);
        pUse = true;
        yield return Hold(1.2f);
        g.money += give;
        yield return Hold(0.5f);
        foreach (int r in rows)
        {
            bool ok = g.TryBuy(r);
            log.Add("buy row " + r + " -> " + ok + " money=" + g.money);
            yield return Hold(0.6f);
        }
        yield return Hold(0.8f);
        pUse = true;
        yield return Hold(0.4f);
    }

    Vector2? NearestFind()
    {
        var root = GameObject.Find("Finds");
        if (root == null) return null;
        Transform best = null; float bd = float.MaxValue;
        foreach (Transform c in root.transform)
        {
            float d = (c.position - player.position).sqrMagnitude;
            if (d < bd) { bd = d; best = c; }
        }
        return best == null ? (Vector2?)null : new Vector2(best.position.x, best.position.z);
    }

    // ---------------------------------------------------------------- script

    IEnumerator Run()
    {
        if (g.onTitle)
        {
            yield return Hold(3.6f);
            pAny = true;
            while (g.onTitle) yield return null;
        }
        while (g.onIntro) yield return null;
        yield return Hold(1.3f);

        caption = "Старт: пинцет, 1 травинка за клик";
        tgtYaw = 0; tgtPitch = 50;
        yield return Hold(1f);
        fire = true; yield return Hold(4f); fire = false;
        log.Add("tweezers: carried=" + g.carried + " remaining=" + g.field.Remaining);

        caption = "Карман полон: идём к ларьку, E продаёт и открывает магазин";
        yield return Shop(0);
        log.Add("first sale: money=" + g.money);

        caption = "Деньги выданы читом F1. Покупаем пакет, маникюрные ножницы, кроссовки";
        yield return Shop(1, 1, 0, 3);

        caption = "Маникюрные ножницы: до 6 травинок за клик";
        yield return WalkTo(new Vector2(2f, -49.5f), 50f);
        yield return WalkTo(new Vector2(2f, -46f), 50f, 0.12f, true, false, 0.5f, 5f);
        log.Add("scissors: carried=" + g.carried);

        caption = "Садовые ножницы, мешок, сено (цена травы x2)";
        yield return Shop(1, 0, 1, 2);
        caption = "Садовые ножницы: до 40 травинок. Находка под травой";
        var nf = NearestFind();
        if (nf.HasValue)
        {
            yield return WalkTo(nf.Value, 50f, 0.5f, true, false, 1.6f, 12f);
            yield return Face(nf.Value, 48f);
            fire = true; yield return Hold(2f); fire = false;
        }
        log.Add("shears: finds=" + g.findsFound + " carried=" + g.carried);
        yield return Hold(1.5f);

        caption = "Коса и тачка";
        yield return Shop(1, 0, 1);
        caption = "Коса: до 600 травинок за взмах";
        yield return WalkTo(new Vector2(-3f, -48f), 45f, 1f);
        yield return WalkTo(new Vector2(-6f, -40f), 45f, 0.2f, true, false, 0.6f, 5f);
        log.Add("scythe: carried=" + g.carried);

        // pause freezes game time, so hold it by frame count
        caption = "Esc: пауза";
        pEsc = true;
        for (int i = 0; i < 54; i++) yield return null;
        log.Add("pause: paused=" + g.paused);
        pEsc = true;
        for (int i = 0; i < 12; i++) yield return null;

        caption = "Газонокосилка, прицеп, ролики, смузи (цена травы x4)";
        yield return Shop(13, 0, 1, 3, 2);
        caption = "Газонокосилка: косит полосу, пока зажата ЛКМ";
        yield return WalkTo(new Vector2(0f, -48f), 30f, 1f);
        yield return WalkTo(new Vector2(0f, -35f), 30f, 0.6f, true);
        yield return WalkTo(new Vector2(-10f, -29f), 30f, 0.6f, true);
        log.Add("push mower: carried=" + g.carried + " finds=" + g.findsFound);

        caption = "Райдер и грузовик";
        yield return Shop(45, 0, 1);
        caption = "Райдер: широкая полоса и скорость";
        foreach (var w in new[] { new Vector2(0f, -45f), new Vector2(0f, -27f), new Vector2(16f, -15f), new Vector2(0f, -1f), new Vector2(-16f, -15f), new Vector2(-4f, -29f) })
            yield return WalkTo(w, 28f, 1f, true, false, 2f, 12f);
        log.Add("ride-on: carried=" + g.carried + " finds=" + g.findsFound + " remaining=" + g.field.Remaining);

        caption = "Tab: общий вид, видно выкошенные полосы";
        pBliss = true; yield return Hold(3.5f);
        pBliss = true; yield return Hold(0.6f);

        // ---- the absurd endgame
        caption = "Дальше абсурд: рой дронов, дирижабль, NFT травы, реактивные ботинки";
        yield return ShopGive(5500000, 0, 1, 2, 3);
        caption = "Рой дронов косит, пока зажата ЛКМ";
        yield return WalkTo(new Vector2(6f, -44f), 22f, 1f);
        yield return WalkTo(new Vector2(10f, -30f), 22f, 0.55f, true, false, 1.2f, 7f);
        yield return WalkTo(new Vector2(-4f, -22f), 22f, 0.55f, true, false, 1.2f, 6f);
        log.Add("drones: carried=" + g.carried + " remaining=" + g.field.Remaining);

        caption = "Орбитальный лазер, карманное измерение, мемкоин $GRASS";
        yield return ShopGive(40000000, 0, 1, 2);
        caption = "Орбитальный лазер: удар с орбиты туда, куда смотришь";
        foreach (var target in new[] { new Vector2(-30f, 20f), new Vector2(0f, 35f), new Vector2(30f, 15f), new Vector2(-10f, 55f) })
        {
            yield return Face(target, 2.5f, 1.2f);
            fire = true; yield return Hold(1.25f); fire = false;
            yield return Hold(0.35f);
        }
        log.Add("laser: remaining=" + g.field.Remaining + " money=" + g.money);

        caption = "Последняя покупка: чёрная дыра";
        yield return ShopGive(41000000, 0);
        caption = "Не нажимай кнопку";
        yield return Face(new Vector2(-12f, 20f), 2f, 1.5f);
        yield return Hold(0.6f);
        fire = true; yield return Hold(0.3f); fire = false;
        tgtYaw = null; tgtPitch = null;
        while(g.holeActive) yield return null;
        caption="";
        yield return ClearWithVortices();
        yield return PluckFinalTuft();
        log.Add("black hole and tweezers: finished="+g.finished+" remaining="+g.field.Remaining);
        log.Add("finale: finished=" + g.finished + " money=" + g.money + " finds=" + g.findsFound + "/" + g.findsTotal);

        pRestart = true;
        yield return Hold(0.5f);
        Bind();
        tgtYaw = null; tgtPitch = null;
        caption = "R: холм вырос заново";
        yield return Hold(3f);
        log.Add("after restart: remaining=" + g.field.Remaining + " finished=" + g.finished + " money=" + g.money);

        recording = false;
        yield return null;
        log.Add("frames=" + frames);
        AudioRenderer.Stop();
        WriteWav(Path.Combine(outDir, "..", "demo_audio.wav"));
        File.WriteAllLines(Path.Combine(outDir, "..", "demo_log.txt"), log);
        In.sim = false;
        Time.captureFramerate = 0;
        done = true;
    }

    void OnGUI()
    {
        if (string.IsNullOrEmpty(caption)) return;
        if (st == null)
        {
            st = new GUIStyle(GUI.skin.label) { fontSize = 21, alignment = TextAnchor.MiddleLeft };
            st.font = Font.CreateDynamicFontFromOSFont(new[] { "Franklin Gothic Demi Cond", "Bahnschrift", "Arial" }, 21);
            st.normal.textColor = Color.white;
        }
        float s = Screen.height / 1080f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        float W = Screen.width / s;
        // review caption for the demo video only: a slim slanted tag in the HUD's style, top right
        string text = caption.ToUpperInvariant();
        float w = st.CalcSize(new GUIContent(text)).x + 44f;
        var r = new Rect(W - 40 - w, 30, w, 40);
        var m = GUI.matrix;
        var sh = Matrix4x4.identity; sh.m01 = -0.21f;
        var c = new Vector3(r.center.x, r.center.y, 0f);
        GUI.matrix = m * Matrix4x4.Translate(c) * sh * Matrix4x4.Translate(-c);
        var old = GUI.color;
        GUI.color = new Color(0.02f, 0.035f, 0.06f, 0.82f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = new Color(0.68f, 1f, 0.22f);
        GUI.DrawTexture(new Rect(r.x, r.y, 5, r.height), Texture2D.whiteTexture);
        GUI.color = old;
        GUI.Label(new Rect(r.x + 22, r.y, r.width, r.height), text, st);
        GUI.matrix = m;
    }
}
