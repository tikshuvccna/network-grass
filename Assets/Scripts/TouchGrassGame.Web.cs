using UnityEngine;

// Networks edition (web build): tools are bought by typing an IOS command in the page's console, and the
// bigger tools wait for lessons 23-26. See WebBridge.cs and Assets/WebGLTemplates/TikshuvGrass.
public partial class TouchGrassGame
{
    bool consolePending;
    bool finaleSent;

    // shop card "TOOL" was clicked
    void RequestTool()
    {
        int next = PurchasedToolTier + 1;
        if (next >= Tools.Length) return;
        int lesson = WebBridge.LessonForTool(next);
        if (!WebBridge.ToolOpen(next)) { WebBridge.Send("lesson", lesson.ToString()); return; }
        if (money < Tools[next].price) return;
        consolePending = true;
        WebBridge.Send("console", next.ToString());
    }

    public void RequestToolFromPage() => RequestTool();
    public int ToolTierNow => toolTier;

    public void OnConsoleDone(bool ok)
    {
        if (ok && consolePending) TryBuy(0);
        consolePending = false;
    }

    public void OnOverlay(bool open)
    {
        if (open) { LockCursor(false); Time.timeScale = 0f; return; }
        Time.timeScale = paused ? 0f : 1f;
        if (!shopOpen && !paused && !onTitle) LockCursor(true);
    }

    // graphics quality chosen on the page (WebBridge.Quality): 0 low, 1 medium, 2 high
    public void ApplyQuality()
    {
        int q = WebBridge.Quality;
        QualitySettings.antiAliasing = q == 2 ? 4 : q == 1 ? 2 : 0;
        QualitySettings.shadows = q == 0 ? ShadowQuality.Disable : ShadowQuality.All;
        QualitySettings.shadowDistance = q == 2 ? 60f : 35f;
        GrassField.Quality = q;
        PostFX.Lite = q < 2;
        foreach (var p in FindObjectsByType<PostFX>(FindObjectsSortMode.None)) p.enabled = q > 0;
    }

    void WebFinale()
    {
        if (finaleSent) return;
        finaleSent = true;
        WebBridge.Send("finished", "");
    }
}
