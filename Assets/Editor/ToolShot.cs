using UnityEngine;

// Editor-only helper: renders a GameObject from a given direction into a PNG for inspection.
public static class ToolShot
{
    // Renders a game camera (with its post effects) into a PNG.
    public static void CamShot(Camera cam, string path, int w = 1280, int h = 720)
    {
        var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(w, h, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4, sRGB = true });
        var prevT = cam.targetTexture;
        cam.targetTexture = rt; cam.Render(); cam.targetTexture = prevT;
        var prev = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
        System.IO.File.WriteAllBytes(path, tex.EncodeToJPG(90));
        Object.DestroyImmediate(tex);
    }

    public static void Render(GameObject go, Vector3 viewDir, Vector3 up, string path, int size = 640)
    {
        const int layer = 30;
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        var rs = go.GetComponentsInChildren<Renderer>();
        Bounds b = new Bounds(go.transform.position, Vector3.zero); bool first = true;
        foreach (var r in rs) { if (!r.enabled) continue; if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
        var camGo = new GameObject("ShotCam");
        var cam = camGo.AddComponent<Camera>();
        cam.enabled = false; cam.orthographic = true; cam.cullingMask = 1 << layer;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.6f, 0.68f, 1);
        float ext = b.extents.magnitude;
        cam.orthographicSize = ext * 1.05f;
        cam.transform.position = b.center - viewDir.normalized * (ext + 5f);
        cam.transform.rotation = Quaternion.LookRotation(viewDir, up);
        cam.nearClipPlane = 0.01f; cam.farClipPlane = ext * 2f + 10f;
        var l = new GameObject("ShotLight").AddComponent<Light>();
        l.type = LightType.Directional; l.cullingMask = 1 << layer; l.intensity = 1.2f;
        l.transform.rotation = Quaternion.LookRotation(viewDir + up * 0.6f + Vector3.Cross(up, viewDir) * 0.4f);
        var rt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 8);
        cam.targetTexture = rt; cam.Render();
        var prev = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0); tex.Apply();
        RenderTexture.active = prev; cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt);
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex); Object.DestroyImmediate(camGo); Object.DestroyImmediate(l.gameObject);
    }
}
