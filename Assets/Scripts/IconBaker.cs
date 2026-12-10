using System.Collections.Generic;
using UnityEngine;

// Renders the generated 3D models into transparent UI icons once at startup,
// so every icon in the HUD and the shop shares the game's own look.
public static class IconBaker
{
    const int Layer = 31;
    static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

    static readonly Dictionary<string, Texture2D> painted = new Dictionary<string, Texture2D>();

    // Hand-painted icons (Resources/UI/ui_*.png) win; the 3D render is only a fallback.
    public static Texture2D Get(string model)
    {
        if (string.IsNullOrEmpty(model)) return null;
        if (!painted.TryGetValue(model, out var p))
        {
            string key = model.StartsWith("icon_") ? model.Substring(5) : model.StartsWith("find_") ? model.Substring(5) : model;
            p = Resources.Load<Texture2D>("UI/ui_" + key);
            painted[model] = p;
        }
        if (p != null) return p;
        return cache.TryGetValue(model, out var t) ? t : null;
    }

    public static Texture2D Bake(string model, Vector3 euler, int size = 512)
    {
        var existing=Get(model);
        if (existing != null || cache.ContainsKey(model)) return existing;
        var prefab = Resources.Load<GameObject>("Models/" + model);
        if (prefab == null) { cache[model] = null; return null; }

        var root = new GameObject("IconRig");
        root.transform.position = new Vector3(0f, -3000f, 0f);
        var inst = Object.Instantiate(prefab, root.transform);
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.Euler(euler);
        foreach (var tr in inst.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = Layer;
        var rs = inst.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) { Object.DestroyImmediate(root); cache[model] = null; return null; }
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);

        var camGo = new GameObject("IconCam");
        camGo.transform.SetParent(root.transform, false);
        var cam = camGo.AddComponent<Camera>();
        cam.enabled = false;
        cam.orthographic = true;
        cam.cullingMask = 1 << Layer;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0, 0, 0, 0);
        cam.orthographicSize = Mathf.Max(b.extents.x, b.extents.y) * 1.06f;
        cam.transform.position = b.center - Vector3.forward * (b.extents.z + 5f);
        cam.transform.rotation = Quaternion.identity;
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = b.extents.z * 2f + 10f;
        cam.allowHDR = false;

        Light L(Vector3 e, float i, Color c)
        {
            var l = new GameObject("L").AddComponent<Light>();
            l.transform.SetParent(root.transform, false);
            l.type = LightType.Directional; l.cullingMask = 1 << Layer; l.intensity = i; l.color = c;
            l.transform.rotation = Quaternion.Euler(e);
            l.shadows = LightShadows.None;
            return l;
        }
        L(new Vector3(35f, -35f, 0f), 1.05f, new Color(1f, 0.97f, 0.92f));
        L(new Vector3(-10f, 150f, 0f), 0.55f, new Color(0.75f, 0.85f, 1f));

        var sun = RenderSettings.sun;
        int sunMask = sun != null ? sun.cullingMask : 0;
        if (sun != null) sun.cullingMask &= ~(1 << Layer);
        bool fog = RenderSettings.fog;
        RenderSettings.fog = false;

        var rt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 8);
        cam.targetTexture = rt;
        cam.Render();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, mipMapBias = -.2f };
        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
        tex.Apply(true);
        RenderTexture.active = prev;
        cam.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);

        RenderSettings.fog = fog;
        if (sun != null) sun.cullingMask = sunMask;
        Object.DestroyImmediate(root);
        cache[model] = tex;
        return tex;
    }
}
