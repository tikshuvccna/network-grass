using UnityEngine;

// World-space particles (grass clippings, sparkles) and camera trauma.
public class Fx : MonoBehaviour
{
    public static Fx I;
    public float trauma;

    ParticleSystem clips, sparks, motes, puffs, suck;
    static readonly Color[] Greens =
    {
        new Color(0.28f, 0.62f, 0.12f), new Color(0.40f, 0.74f, 0.16f), new Color(0.20f, 0.50f, 0.08f), new Color(0.52f, 0.80f, 0.22f),
    };

    void Awake()
    {
        I = this;
        clips = Make("Clippings", BladeTex(), false, 2.2f, 3000);
        sparks = Make("Sparkles", StarTex(), true, -0.08f, 1500);
        motes = Make("Motes", DotTex(), true, -0.02f, 400);
        // pollen and dust kicked up by a cut: soft, alpha-blended, swelling as it drifts
        puffs = Make("Puffs", DotTex(), false, -0.01f, 600);
        var sz = puffs.sizeOverLifetime;
        sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.35f), new Keyframe(0.4f, 1f), new Keyframe(1, 1.5f)));
        var col = puffs.colorOverLifetime;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var lv = puffs.limitVelocityOverLifetime;
        lv.enabled = true; lv.drag = 2.5f; lv.multiplyDragByParticleSize = false;
        puffs.GetComponent<ParticleSystemRenderer>().maxParticleSize = 1.5f;
        // blades torn out of the ground and spiralling into the black hole (no gravity, they only fall in)
        suck = Make("Suck", BladeTex(), false, 0f, 6000);
        suck.GetComponent<ParticleSystemRenderer>().maxParticleSize = 1.2f;
    }

    // Emits n blades on a ring of radius r around the hole's ground point, flying up and in on a spiral.
    public void Suck(Vector3 hole, Vector3 ground, float r, int n)
    {
        var e = new ParticleSystem.EmitParams();
        for (int i = 0; i < n; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f), rr = r * Random.Range(0.55f, 1f);
            var p = ground + new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr);
            p.y = TouchGrassGame.H(p.x, p.z) + 0.2f;
            var toHole = hole - p;
            float life = Random.Range(0.9f, 1.6f);
            var swirl = Vector3.Cross(Vector3.up, toHole.normalized) * toHole.magnitude * 0.35f;
            e.position = p;
            e.velocity = toHole / life + swirl;
            e.startSize = Random.Range(0.25f, 0.6f) * Mathf.Clamp(r / 20f, 0.6f, 3f);
            e.startLifetime = life;
            e.startColor = Greens[Random.Range(0, Greens.Length)];
            e.rotation = Random.Range(0f, 360f);
            e.angularVelocity = Random.Range(-900f, 900f);
            suck.Emit(e, 1);
        }
    }

    public void Puff(Vector3 p, int n, float size, float spread)
    {
        var e = new ParticleSystem.EmitParams();
        for (int i = 0; i < n; i++)
        {
            var d = Random.insideUnitCircle * spread;
            e.position = p + new Vector3(d.x * 0.5f, Random.Range(0.08f, 0.3f), d.y * 0.5f);
            e.velocity = new Vector3(d.x * 1.2f, Random.Range(0.4f, 0.9f), d.y * 1.2f);
            e.startSize = size * Random.Range(0.7f, 1.3f);
            e.startLifetime = Random.Range(0.7f, 1.3f);
            e.startColor = new Color(0.86f, 0.92f, 0.62f, Random.Range(0.18f, 0.32f));
            e.rotation = Random.Range(0f, 360f);
            puffs.Emit(e, 1);
        }
    }

    ParticleSystem Make(string name, Texture2D tex, bool additive, float gravity, int max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = gravity;
        main.maxParticles = max;
        main.startSpeed = 0f;
        main.playOnAwake = false;
        main.loop = true;
        var em = ps.emission; em.enabled = false;
        var sh = ps.shape; sh.enabled = false;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sz = ps.sizeOverLifetime; sz.enabled = true;
        sz.size = additive
            ? new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.2f), new Keyframe(0.25f, 1f), new Keyframe(1, 0f)))
            : new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0.7f)));
        var r = go.GetComponent<ParticleSystemRenderer>();
        var shader = Shader.Find("TouchGrass/Particle");
        var m = new Material(shader) { mainTexture = tex };
        m.SetFloat("_DstBlend", additive ? 1f : 10f);
        r.sharedMaterial = m;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.minParticleSize = 0f; r.maxParticleSize = 0.5f;
        ps.Play();
        return ps;
    }

    public void Clippings(Vector3 p, int n, float size, float spread, float up)
    {
        var e = new ParticleSystem.EmitParams();
        for (int i = 0; i < n; i++)
        {
            var d = Random.insideUnitCircle * spread;
            e.position = p + new Vector3(d.x * 0.4f, 0.15f, d.y * 0.4f);
            e.velocity = new Vector3(d.x * 2.2f, up * Random.Range(0.6f, 1.3f), d.y * 2.2f);
            e.startSize = size * Random.Range(0.6f, 1.3f);
            e.startLifetime = Random.Range(0.55f, 1.0f);
            e.startColor = Greens[Random.Range(0, Greens.Length)];
            e.rotation = Random.Range(0f, 360f);
            e.angularVelocity = Random.Range(-720f, 720f);
            clips.Emit(e, 1);
        }
    }

    public void Sparkle(Vector3 p, int n, float size, float speed, Color c)
    {
        var e = new ParticleSystem.EmitParams();
        for (int i = 0; i < n; i++)
        {
            e.position = p + Random.insideUnitSphere * 0.15f;
            e.velocity = Random.insideUnitSphere * speed + Vector3.up * speed * 0.6f;
            e.startSize = size * Random.Range(0.6f, 1.2f);
            e.startLifetime = Random.Range(0.5f, 1.1f);
            e.startColor = c;
            e.rotation = Random.Range(0f, 90f);
            e.angularVelocity = Random.Range(-90f, 90f);
            sparks.Emit(e, 1);
        }
    }

    public void Mote(Vector3 p, Color c)
    {
        var e = new ParticleSystem.EmitParams
        {
            position = p, velocity = new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.1f, 0.35f), Random.Range(-0.2f, 0.2f)),
            startSize = Random.Range(0.03f, 0.07f), startLifetime = Random.Range(2f, 4f), startColor = c,
        };
        motes.Emit(e, 1);
    }

    public void Shake(float amount) { trauma = Mathf.Min(1f, trauma + amount); }

    // Returns a small rotation offset to apply on top of the camera's look rotation.
    public Vector3 ShakeOffset()
    {
        float t = Time.time * 22f, k = trauma * trauma;
        return new Vector3((Mathf.PerlinNoise(t, 0.3f) - 0.5f) * 5f * k,
                           (Mathf.PerlinNoise(1.7f, t) - 0.5f) * 5f * k,
                           (Mathf.PerlinNoise(t, 4.1f) - 0.5f) * 3f * k);
    }

    void Update() { trauma = Mathf.MoveTowards(trauma, 0f, Time.deltaTime * 1.6f); }

    // ---- procedural particle textures
    static Texture2D NewTex(int w, int h)
        => new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

    static Texture2D BladeTex()
    {
        var t = NewTex(32, 64);
        for (int y = 0; y < 64; y++)
        for (int x = 0; x < 32; x++)
        {
            float v = y / 63f, half = 0.42f * Mathf.Sin(Mathf.PI * Mathf.Pow(v, 0.8f));
            float d = Mathf.Abs(x / 31f - 0.5f) - half * 0.5f;
            float a = Mathf.Clamp01(0.5f - d * 40f);
            float shade = Mathf.Lerp(0.75f, 1.1f, v);
            t.SetPixel(x, y, new Color(shade, shade, shade, a));
        }
        t.Apply();
        return t;
    }

    static Texture2D StarTex()
    {
        var t = NewTex(64, 64);
        for (int y = 0; y < 64; y++)
        for (int x = 0; x < 64; x++)
        {
            float dx = (x - 31.5f) / 32f, dy = (y - 31.5f) / 32f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float cross = Mathf.Max(Mathf.Exp(-Mathf.Abs(dx) * 22f) * Mathf.Clamp01(1 - Mathf.Abs(dy)),
                                    Mathf.Exp(-Mathf.Abs(dy) * 22f) * Mathf.Clamp01(1 - Mathf.Abs(dx)));
            float a = Mathf.Clamp01(cross + Mathf.Exp(-r * r * 30f) * 0.9f);
            t.SetPixel(x, y, new Color(1, 1, 1, a));
        }
        t.Apply();
        return t;
    }

    static Texture2D DotTex()
    {
        var t = NewTex(32, 32);
        for (int y = 0; y < 32; y++)
        for (int x = 0; x < 32; x++)
        {
            float dx = (x - 15.5f) / 16f, dy = (y - 15.5f) / 16f;
            t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Exp(-(dx * dx + dy * dy) * 6f)));
        }
        t.Apply();
        return t;
    }
}
