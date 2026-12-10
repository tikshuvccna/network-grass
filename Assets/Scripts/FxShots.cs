using System.Collections;
using System.Reflection;
using UnityEngine;

// Dev helper: captures the feel features (HUD boot, lens dirt, scythe slash, pause) with the UI included.
public class FxShots : MonoBehaviour
{
    public string dir;
    public bool done;
    TouchGrassGame g;
    const BindingFlags BF = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

    object Call(string m, params object[] a) => typeof(TouchGrassGame).GetMethod(m, BF).Invoke(g, a);
    void Set(string f, object v) => typeof(TouchGrassGame).GetField(f, BF).SetValue(g, v);
    float Get(string f) => (float)typeof(TouchGrassGame).GetField(f, BF).GetValue(g);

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
        if (g.onTitle) Call("StartGame");
        Set("yaw", 0f); Set("pitch", 20f);
        yield return Wait(0.62f);
        yield return Shot("f_boot");

        yield return Wait(1.6f);
        Set("yaw", 244f); Set("pitch", -28f);
        yield return Wait(0.5f);
        yield return Shot("f_sun");

        g.toolTier = 3; g.BuildToolModel();
        Set("yaw", 20f); Set("pitch", 28f);
        yield return Wait(1.3f);
        Set("swingT", 0f);
        Fx.I.Puff(g.PlayerPos + Quaternion.Euler(0, 20f, 0) * new Vector3(0, 0, 2.4f), 9, 0.6f, 1.6f);
        while (Get("swingT") < 0.27f) yield return null;
        yield return Shot("f_slash");

        Call("Pause");
        yield return Wait(0.6f);
        yield return Shot("f_pause");
        g.PauseAction(0);
        done = true;
    }
}
