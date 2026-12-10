using System.Runtime.InteropServices;
using UnityEngine;

// Talks to the HTML layer of the web build (Assets/WebGLTemplates/TikshuvGrass: lessons, IOS console, mini-games).
// Unity -> page: the TG_* functions in Assets/Plugins/WebGL/TikshuvBridge.jslib.
// Page -> Unity: SendMessage("WebBridge", method, arg). Outside the browser every call is a no-op and
// nothing is gated, so the Windows build and the editor play like the original game.
public class WebBridge : MonoBehaviour
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void TG_Event(string name, string arg);
    public static bool Active => true;
#else
    static void TG_Event(string name, string arg) { }
    public static bool Active => false;
#endif

    public static WebBridge I;
    public static int LessonsDone;     // bit i = lesson (23 + i) passed
    public static bool OverlayOpen;    // the page shows a lesson, console or mini-game: the game holds still

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (I != null) return;
        var go = new GameObject("WebBridge");
        DontDestroyOnLoad(go);
        I = go.AddComponent<WebBridge>();
#if UNITY_WEBGL && !UNITY_EDITOR
        WebGLInput.captureAllKeyboardInput = false;   // the page's text fields get the keyboard
#endif
        Send("ready", "");
    }

    public static void Send(string name, string arg) { if (Active) TG_Event(name, arg ?? ""); }

    // lesson index (0..3 = lessons 23..26) that must be passed before this tool tier can be bought; -1 = free
    public static int LessonForTool(int tier) => tier <= 1 ? -1 : tier == 2 ? 0 : tier == 3 ? 1 : tier <= 5 ? 2 : 3;
    public static bool ToolOpen(int tier) { int l = LessonForTool(tier); return !Active || l < 0 || (LessonsDone & (1 << l)) != 0; }

    static TouchGrassGame Game => FindAnyObjectByType<TouchGrassGame>();

    // ---- called by the page
    public void SetLessons(string mask) { int.TryParse(mask, out LessonsDone); }
    public void SetOverlay(string on)
    {
        OverlayOpen = on == "1";
        var g = Game; if (g != null) g.OnOverlay(OverlayOpen);
    }
    // test hook (automated checks): same as clicking the TOOL card at the switch
    public void TestRequestTool(string _) { var g = Game; if (g != null) g.RequestToolFromPage(); }
    public void ConsoleDone(string ok) { var g = Game; if (g != null) g.OnConsoleDone(ok == "1"); }
    public void AddMoney(string amount) { var g = Game; if (g != null && long.TryParse(amount, out var m)) g.money += m; }
    // mini-game prize: a share (percent) of the next tool's price, at least $50, so it stays useful all game long
    public void Bonus(string pct)
    {
        var g = Game; if (g == null || !float.TryParse(pct, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var p)) return;
        int next = Mathf.Min(g.PurchasedToolTier + 1, TouchGrassGame.Tools.Length - 1);
        long add = (long)System.Math.Max(50, TouchGrassGame.Tools[next].price * p / 100.0);
        g.money += add;
        Send("bonus", add.ToString());
    }
}
