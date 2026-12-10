using System.Collections;
using System.Reflection;
using UnityEngine;

// Dev helper: drives the HUD through its main states and saves a full-screen capture (UI included) of each.
public class UiShots : MonoBehaviour
{
    public string dir;
    public bool done;
    TouchGrassGame g;
    const BindingFlags BF = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

    object Call(string m, params object[] a) => typeof(TouchGrassGame).GetMethod(m, BF).Invoke(g, a);
    void Set(string f, object v) => typeof(TouchGrassGame).GetField(f, BF).SetValue(g, v);

    IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        var tex = ScreenCapture.CaptureScreenshotAsTexture();
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".jpg"), tex.EncodeToJPG(90));
        Destroy(tex);
    }

    IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.unscaledDeltaTime) yield return null; }

    IEnumerator Start()
    {
        g = FindAnyObjectByType<TouchGrassGame>();
        var ahead = g.PlayerPos + new Vector3(0.3f, 0.2f, 2.2f);

        // A: mowing with a combo going, a sale and a find in the feed
        Set("pitch", 32f); Set("yaw", 0f);
        g.money = 18; g.packTier = 1; g.carried = 41; g.carriedValue = 41;
        for (int i = 0; i < 14; i++) { Call("OnMowed", ahead + Random.insideUnitSphere * 0.5f, 6); yield return null; }
        Call("OnSold", 120L);
        yield return Wait(0.2f);
        Call("OnFind", "Floppy disk", "find_floppy", 250L, ahead);
        g.combo = 34; Set("comboTimer", 0.2f);
        Call("Hint", "Hold <b>LMB</b> to pluck grass", 4f);
        yield return Wait(0.45f);
        Call("OnMowed", ahead, 6); g.combo = 34; Set("comboTimer", 0.3f);
        yield return Wait(0.06f);
        yield return Shot("ui_a_combat");

        // B: bag full, objective ready, waypoint to the shop
        g.combo = 0; g.carried = 60; g.money = 40; g.carriedValue = 60;
        Set("yaw", 140f); Set("pitch", 6f);
        yield return Wait(0.6f);
        yield return Shot("ui_b_full");

        // C: milestone banner
        g.carried = 20; Set("yaw", 20f); Set("pitch", 10f);
        Call("OnMilestone", 1000L, 600L);
        yield return Wait(0.75f);
        yield return Shot("ui_c_banner");

        // D: unlock reveal
        yield return Wait(2.2f);
        g.toolTier = 2; g.BuildToolModel();
        Call("OnUnlock", "NEW TOOL", "Garden shears", "40 blades per snip", "shears");
        yield return Wait(1.0f);
        yield return Shot("ui_d_unlock");

        // E: shop
        yield return Wait(2.0f);
        g.money = 2400;
        g.shopOpen = true;
        yield return Wait(0.5f);
        yield return Shot("ui_e_shop");
        g.shopOpen = false;

        // F: finale and the blue screen
        g.finished = true; Set("finishedT", 1.2f);
        yield return Wait(0.05f); Set("finishedT", 1.2f);
        yield return Shot("ui_f_finale");
        Set("finishedT", 6f);
        yield return Wait(0.05f);
        yield return Shot("ui_g_bsod");
        done = true;
    }
}
