using System.Collections;
using UnityEngine;

// Dev helper: turns the player through a list of views and saves a post-processed frame of each.
public class LookShots : MonoBehaviour
{
    public struct View { public string name; public float yaw, pitch; public bool bliss; public int toolPlus1; }   // toolPlus1: 0 = keep the current tool
    public View[] views;
    public string dir;
    public int width = 1280, height = 720;
    public bool done;

    IEnumerator Start()
    {
        var g = FindAnyObjectByType<TouchGrassGame>();
        var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
        var fy = typeof(TouchGrassGame).GetField("yaw", bf);
        var fp = typeof(TouchGrassGame).GetField("pitch", bf);
        var fb = typeof(TouchGrassGame).GetField("blissCam", bf);
        var setBliss = typeof(TouchGrassGame).GetMethod("SetBliss", bf);
        foreach (var v in views)
        {
            fy.SetValue(g, v.yaw); fp.SetValue(g, v.pitch);
            setBliss.Invoke(g, new object[] { v.bliss });
            if (v.toolPlus1 > 0)
            {
                typeof(TouchGrassGame).GetField("toolTier", bf).SetValue(g, v.toolPlus1 - 1);
                g.BuildToolModel();
                yield return new WaitForSeconds(1.2f);
            }
            for (int i = 0; i < 4; i++) yield return null;
            var cam = v.bliss ? (Camera)fb.GetValue(g) : Camera.main;
            yield return new WaitForEndOfFrame();
            var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4, sRGB = true });
            var prevT = cam.targetTexture;
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = prevT;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0); tex.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, v.name + ".jpg"), tex.EncodeToJPG(90));
            Destroy(tex);
        }
        setBliss.Invoke(g, new object[] { false });
        done = true;
        Destroy(this);
    }
}
