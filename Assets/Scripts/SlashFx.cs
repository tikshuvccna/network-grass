using UnityEngine;

// Camera-space slash for the scythe: a crescent ribbon that sweeps right to left with the blade,
// burns bright at its leading edge and fades from the tail. Additive, so it reads as speed, not as an object.
public class SlashFx : MonoBehaviour
{
    const int N = 32;
    Mesh mesh;
    MeshRenderer mr;
    readonly Vector3[] v = new Vector3[(N + 1) * 2];
    readonly Color[] col = new Color[(N + 1) * 2];
    readonly Vector2[] uv = new Vector2[(N + 1) * 2];
    float t = 9f, dur = 0.3f;

    public static SlashFx Create(Transform cam)
    {
        var go = new GameObject("SlashFx");
        go.transform.SetParent(cam, false);
        return go.AddComponent<SlashFx>();
    }

    void Awake()
    {
        mesh = new Mesh { name = "Slash" };
        mesh.MarkDynamic();
        var tris = new int[N * 6];
        for (int i = 0, k = 0; i < N; i++)
        {
            int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
            tris[k++] = a; tris[k++] = c; tris[k++] = b;
            tris[k++] = b; tris[k++] = c; tris[k++] = d;
        }
        mesh.vertices = v; mesh.colors = col; mesh.uv = uv; mesh.triangles = tris;
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 10f);
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        mr = gameObject.AddComponent<MeshRenderer>();
        var m = new Material(Shader.Find("TouchGrass/Particle")) { mainTexture = EdgeTex(), renderQueue = 3100 };
        m.SetFloat("_DstBlend", 1f);
        mr.sharedMaterial = m;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.enabled = false;
    }

    public void Play(float duration) { t = 0f; dur = duration; }

    void LateUpdate()
    {
        t += Time.deltaTime;
        float k = t / dur;
        mr.enabled = k < 1f;
        if (k >= 1f) return;
        // the head races ahead, the tail follows and eats the ribbon
        float head = 1f - Mathf.Pow(1f - Mathf.Clamp01(k * 1.7f), 3f);
        float tail = Mathf.Clamp01((k - 0.2f) / 0.8f);
        tail = tail * tail * (3f - 2f * tail) * head;
        float fade = 1f - k * k;
        for (int i = 0; i <= N; i++)
        {
            float u = i / (float)N;
            float s = Mathf.Lerp(tail, head, u);           // 0 = right end of the arc, 1 = left end
            float phi = Mathf.Lerp(-0.15f, Mathf.PI + 0.2f, s);
            // a shallow crescent that faces the camera, so the band keeps its width along the whole arc
            var c = new Vector3(0.05f, -0.22f, 1.05f);
            var dir = new Vector3(Mathf.Cos(phi), -Mathf.Sin(phi) * 0.36f + Mathf.Cos(phi) * 0.07f, Mathf.Sin(phi) * 0.12f);
            float width = 0.15f * Mathf.Pow(Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI * 0.5f + 0.0001f), 0.6f);
            var outer = c + dir * 0.86f;
            v[i * 2] = outer;                                  // outer, sharp edge
            v[i * 2 + 1] = outer - dir.normalized * width;     // inner, soft edge
            float a = Mathf.Min(1f, Mathf.Pow(u, 1.3f) * 1.4f) * fade;
            var hot = Color.Lerp(new Color(0.55f, 1f, 0.25f) * 1.3f, new Color(1.2f, 1.2f, 1.05f), u);
            col[i * 2] = new Color(hot.r, hot.g, hot.b, a);
            col[i * 2 + 1] = new Color(hot.r, hot.g, hot.b, a);
            uv[i * 2] = new Vector2(u, 1f);
            uv[i * 2 + 1] = new Vector2(u, 0f);
        }
        mesh.vertices = v; mesh.colors = col; mesh.uv = uv;
    }

    // Across the ribbon: a hot thin line at the outer edge melting into a soft glow inwards.
    static Texture2D EdgeTex()
    {
        var t = new Texture2D(4, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 64; y++)
        {
            float v = y / 63f;
            float line = Mathf.Exp(-Mathf.Pow((v - 0.9f) / 0.05f, 2f));
            float glow = Mathf.Pow(v, 2.2f) * 0.55f * Mathf.Clamp01((1f - v) / 0.06f + 0.2f);
            float a = Mathf.Clamp01(line + glow);
            for (int x = 0; x < 4; x++) t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        t.Apply();
        return t;
    }
}
