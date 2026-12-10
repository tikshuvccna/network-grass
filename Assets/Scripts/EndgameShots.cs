using System.Collections;
using System.Reflection;
using UnityEngine;

// Dev helper: captures the endgame effects on cue (a laser strike at impact, the black hole as it grows).
public class EndgameShots : MonoBehaviour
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
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".jpg"), tex.EncodeToJPG(88));
        Destroy(tex);
    }

    IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.deltaTime) yield return null; }

    IEnumerator Start()
    {
        g = FindAnyObjectByType<TouchGrassGame>();
        if (g.onTitle) Call("StartGame");
        Set("introT", 9f);
        g.packTier = 7; g.valueTier = 4; g.shoeTier = 3;
        g.toolTier = 8; g.BuildToolModel();
        Set("yaw", -10f); Set("pitch", 3f);
        yield return Wait(1.2f);
        var q = g.PlayerPos + Quaternion.Euler(0f, -10f, 0f) * new Vector3(0f, 0f, 70f); q.y = TouchGrassGame.H(q.x, q.z);
        Call("OpenHole", q);
        yield return Wait(1.5f);
        yield return Shot("eg_hole_1");
        yield return Wait(2.5f);
        yield return Shot("eg_hole_2");
        yield return Wait(3f);
        yield return Shot("eg_hole_3");
        done = true;
    }
}
