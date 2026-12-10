using UnityEngine;

// Post stack for the built-in pipeline: HDR bloom, sun shafts, ACES tone mapping, a warm/teal grade,
// edge chromatic aberration, sharpening, vignette and fine film grain.
[RequireComponent(typeof(Camera))]
public class PostFX : MonoBehaviour
{
    public float exposure = 1.15f;
    public float threshold = 1.3f, knee = 0.7f, intensity = 0.3f;
    public float saturation = 1.06f, contrast = 0.32f, vignette = 0.28f;
    public float chromatic = 0.9f, sharpen = 0.35f, grain = 0.018f;
    public float shafts = 0.55f;
    public Color tint = new Color(1.03f, 1.0f, 0.96f);
    public Color lift = new Color(0.00f, 0.012f, 0.03f);
    public Color gain = new Color(1.03f, 1.0f, 0.97f);
    public Color shaftColor = new Color(1f, 0.92f, 0.72f);

    public float lensDirt = 10f;

    // 0..1, set by the game while a full-screen menu is up: blurs the world behind it
    public static float menuBlur;
    public static bool Lite;   // medium quality (web): no sun shafts
    static Texture2D dirtTex;

    // Smudges, specks and a few bokeh rings on the front element. Invisible until bloom or the
    // sun shafts light them up, which is exactly how a real lens gives itself away.
    static Texture2D MakeDirt()
    {
        const int w = 384, h = 216;
        var acc = new float[w * h];
        var rng = new System.Random(7);
        float R() => (float)rng.NextDouble();
        void Blob(float cx, float cy, float r, float k, bool ring)
        {
            int x0 = Mathf.Max(0, (int)(cx - r * 2)), x1 = Mathf.Min(w - 1, (int)(cx + r * 2));
            int y0 = Mathf.Max(0, (int)(cy - r * 2)), y1 = Mathf.Min(h - 1, (int)(cy + r * 2));
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r;
                float v = ring ? Mathf.Exp(-Mathf.Pow((d - 1f) / 0.12f, 2f)) + 0.25f * Mathf.Clamp01(1f - d) : Mathf.Exp(-d * d * 2.2f);
                acc[y * w + x] += v * k;
            }
        }
        for (int i = 0; i < 40; i++) Blob(R() * w, R() * h, 6f + R() * 26f, 0.12f + R() * 0.3f, false);   // greasy smudges
        for (int i = 0; i < 420; i++) Blob(R() * w, R() * h, 0.6f + R() * 1.6f, 0.3f + R() * 0.7f, false);  // dust specks
        for (int i = 0; i < 14; i++) Blob(R() * w, R() * h, 7f + R() * 12f, 0.18f + R() * 0.2f, true);     // bokeh rings
        var px = new Color[w * h];
        for (int i = 0; i < px.Length; i++) { float v = Mathf.Clamp01(acc[i]); px[i] = new Color(v, v * 0.97f, v * 0.9f, 1f); }
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        t.SetPixels(px); t.Apply();
        return t;
    }

    Material mat;
    Camera cam;
    const int Levels = 6;
    readonly RenderTexture[] chain = new RenderTexture[Levels];
    readonly RenderTexture[] blur = new RenderTexture[4];

    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (mat == null)
        {
            var sh = Shader.Find("TouchGrass/Post");
            if (sh == null || !sh.isSupported) { Graphics.Blit(src, dst); return; }
            mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            cam = GetComponent<Camera>();
            if (dirtTex == null) dirtTex = MakeDirt();
        }
        mat.SetTexture("_DirtTex", dirtTex);
        mat.SetFloat("_Dirt", lensDirt);
        mat.SetFloat("_Threshold", threshold);
        mat.SetFloat("_Knee", knee);
        mat.SetFloat("_Intensity", intensity);
        mat.SetFloat("_Saturation", saturation);
        mat.SetFloat("_Contrast", contrast);
        mat.SetFloat("_Vignette", vignette);
        mat.SetFloat("_Exposure", exposure);
        mat.SetFloat("_CA", chromatic * 0.012f);
        mat.SetFloat("_Sharpen", sharpen);
        mat.SetFloat("_Grain", grain);
        mat.SetColor("_Tint", tint);
        mat.SetColor("_Lift", lift);
        mat.SetColor("_Gain", gain);
        mat.SetColor("_ShaftCol", shaftColor.linear);

        var fmt = src.format;

        // bloom chain
        int w = src.width / 2, h = src.height / 2;
        RenderTexture cur = src;
        int n = 0;
        for (; n < Levels && w >= 8 && h >= 8; n++, w /= 2, h /= 2)
        {
            chain[n] = RenderTexture.GetTemporary(w, h, 0, fmt);
            Graphics.Blit(cur, chain[n], mat, n == 0 ? 0 : 1);
            cur = chain[n];
        }
        for (int i = n - 2; i >= 0; i--)
        {
            Graphics.Blit(cur, chain[i], mat, 2);
            cur = chain[i];
        }
        mat.SetTexture("_BloomTex", cur);

        // sun shafts, only while the sun is in front of the camera
        RenderTexture sa = null, sb = null;
        float shaftAmt = 0f;
        var sun = RenderSettings.sun;
        if (!Lite && shafts > 0f && sun != null && cam != null)
        {
            var toSun = -sun.transform.forward;
            float facing = Vector3.Dot(cam.transform.forward, toSun);
            var vp = cam.WorldToViewportPoint(cam.transform.position + toSun * 1000f);
            if (facing > 0.05f && vp.z > 0f)
            {
                float edge = Mathf.Clamp01(1.4f - Mathf.Max(Mathf.Abs(vp.x - 0.5f), Mathf.Abs(vp.y - 0.5f)) * 1.6f);
                shaftAmt = shafts * Mathf.SmoothStep(0f, 1f, (facing - 0.05f) / 0.45f) * edge;
                if (shaftAmt > 0.001f)
                {
                    mat.SetVector("_SunUV", new Vector4(vp.x, vp.y, 0.55f, 0));
                    int sw = src.width / 4, shh = src.height / 4;
                    sa = RenderTexture.GetTemporary(sw, shh, 0, fmt);
                    sb = RenderTexture.GetTemporary(sw, shh, 0, fmt);
                    Graphics.Blit(src, sa, mat, 4);
                    Graphics.Blit(sa, sb, mat, 5);
                    mat.SetVector("_SunUV", new Vector4(vp.x, vp.y, 0.3f, 0));
                    Graphics.Blit(sb, sa, mat, 5);
                    mat.SetVector("_SunUV", new Vector4(vp.x, vp.y, 0.12f, 0));
                    Graphics.Blit(sa, sb, mat, 5);
                }
            }
        }
        mat.SetTexture("_ShaftTex", sb != null ? sb : Texture2D.blackTexture);
        mat.SetFloat("_ShaftAmt", shaftAmt);

        // menu blur: down to 1/16 and back up to 1/4, sampled bilinearly in the composite
        float mb = Mathf.Clamp01(menuBlur);
        RenderTexture blurOut = null;
        if (mb > 0.001f)
        {
            RenderTexture bc = src;
            int bw = src.width, bh = src.height;
            for (int i = 0; i < blur.Length; i++)
            {
                bw = Mathf.Max(1, bw / 2); bh = Mathf.Max(1, bh / 2);
                blur[i] = RenderTexture.GetTemporary(bw, bh, 0, fmt);
                Graphics.Blit(bc, blur[i], mat, 1);
                bc = blur[i];
            }
            for (int i = blur.Length - 2; i >= 1; i--)
            {
                Graphics.Blit(bc, blur[i], mat, 6);
                bc = blur[i];
            }
            blurOut = bc;
        }
        mat.SetTexture("_BlurTex", blurOut != null ? (Texture)blurOut : Texture2D.blackTexture);
        mat.SetFloat("_MenuBlur", blurOut != null ? mb : 0f);

        Graphics.Blit(src, dst, mat, 3);
        for (int i = 0; i < blur.Length; i++) if (blur[i] != null) { RenderTexture.ReleaseTemporary(blur[i]); blur[i] = null; }
        for (int i = 0; i < n; i++) { RenderTexture.ReleaseTemporary(chain[i]); chain[i] = null; }
        if (sa != null) RenderTexture.ReleaseTemporary(sa);
        if (sb != null) RenderTexture.ReleaseTemporary(sb);
    }
}
