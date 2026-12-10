using System.Collections.Generic;
using UnityEngine;

// All game audio: pooled 2D one-shots plus three loops (music, ambience, engine).
// Clips live in Assets/Resources/Audio and are generated assets; a missing clip is just silent.
// Footsteps are synthesised at start-up (band-passed noise crunches), and the world bus
// (ambience, engine, footsteps) runs through a low-pass that closes while a menu is up.
public class Sfx : MonoBehaviour
{
    public static Sfx I;
    public float master = 1f;
    public float roomMix;
    public float muffle;   // 0 = open air, 1 = world heard through a closed door (menus)

    readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    AudioSource[] pool;
    int next;
    AudioSource music, amb, engine, steps;
    AudioLowPassFilter worldLp;
    float engineTarget, enginePitch = 1f, muffleNow;
    readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
    AudioClip[] stepClips;
    int lastStepClip;

    void Awake()
    {
        I = this;
        pool = new AudioSource[16];
        for (int i = 0; i < pool.Length; i++) pool[i] = NewSource(gameObject, false);
        music = NewSource(gameObject, true); music.clip = Clip("music"); music.volume = 0.30f;

        // built inactive so the clip-less sources never try to play on awake through the filter
        var world = new GameObject("WorldBus");
        world.SetActive(false);
        world.transform.SetParent(transform, false);
        amb = NewSource(world, true); amb.clip = Clip("ambience"); amb.volume = 0.32f;
        engine = NewSource(world, true); engine.volume = 0f;
        steps = NewSource(world, false);
        worldLp = world.AddComponent<AudioLowPassFilter>();
        worldLp.cutoffFrequency = 22000f;
        worldLp.lowpassResonanceQ = 1.2f;
        world.SetActive(true);

        stepClips = new AudioClip[6];
        for (int i = 0; i < stepClips.Length; i++) stepClips[i] = MakeStep(i);
        // endgame sounds are synthesised too, and play through the same names as the generated clips
        clips["drone"] = MakeDroneBuzz();
        clips["laser_charge"] = MakeCharge();
        clips["boom"] = MakeBoom();
        clips["rumble"] = MakeRumble();
        clips["car"] = MakeCar();
        clips["door"] = MakeDoor();

        if (music.clip) music.Play();
        if (amb.clip) amb.Play();
    }

    static AudioSource NewSource(GameObject host, bool loop)
    {
        var s = host.AddComponent<AudioSource>();
        s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0f;
        return s;
    }

    AudioClip Clip(string n)
    {
        if (!clips.TryGetValue(n, out var c)) { c = Resources.Load<AudioClip>("Audio/" + n); clips[n] = c; }
        return c;
    }

    // minGap stops the same sound machine-gunning (e.g. coins arriving every frame)
    public void Play(string n, float vol = 1f, float pitch = 1f, float minGap = 0f)
    {
        var c = Clip(n);
        if (c == null) return;
        if (minGap > 0f && lastPlayed.TryGetValue(n, out var t) && Time.unscaledTime - t < minGap) return;
        lastPlayed[n] = Time.unscaledTime;
        var s = pool[next++ % pool.Length];
        s.clip = c; s.volume = vol * master; s.pitch = pitch;
        s.Play();
    }

    // A footfall in long grass: never the same clip twice in a row, with a little pitch drift.
    public void Step(float vol)
    {
        int k = Random.Range(0, stepClips.Length - 1);
        if (k >= lastStepClip) k++;
        lastStepClip = k;
        steps.pitch = Random.Range(0.9f, 1.1f);
        steps.PlayOneShot(stepClips[k], vol * master);
    }

    public void Engine(string n, float vol, float pitch)
    {
        var c = n == null ? null : Clip(n);
        if (engine.clip != c)
        {
            engine.clip = c;
            if (c != null) { engine.volume = 0f; engine.Play(); }
        }
        engineTarget = c == null ? 0f : vol;
        enginePitch = pitch;
    }

    public void MusicVolume(float v) { if (music) music.volume = v * master; }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        engine.volume = Mathf.MoveTowards(engine.volume, engineTarget * master, dt * 1.5f);
        engine.pitch = Mathf.Lerp(engine.pitch, enginePitch, 1f - Mathf.Exp(-6f * dt));
        muffleNow = Mathf.MoveTowards(muffleNow, Mathf.Clamp01(muffle), dt * 3f);
        // exponential sweep sounds even: 22 kHz open down to ~700 Hz closed
        worldLp.cutoffFrequency = 22000f * Mathf.Pow(700f / 22000f, muffleNow);
        if (music) music.volume = 0.30f * master * (1f - 0.35f * muffleNow) * (1f - .90f * roomMix);
        if (amb) amb.volume = .32f * master * (1f - roomMix);
    }

    static AudioClip Make(string name, float[] data)
    {
        float peak = 1e-4f;
        foreach (var s in data) peak = Mathf.Max(peak, Mathf.Abs(s));
        for (int i = 0; i < data.Length; i++) data[i] = data[i] / peak * 0.85f;
        var c = AudioClip.Create(name, data.Length, 1, 44100, false);
        c.SetData(data, 0);
        return c;
    }

    // Eight tiny props: detuned buzzing partials, every frequency a whole number of cycles in 2 s so
    // the loop is seamless, with a slow wobble as the swarm trims its thrust.
    static AudioClip MakeDroneBuzz()
    {
        const int sr = 44100; int n = sr * 2;
        var d = new float[n];
        float[] f = { 196f, 208.5f, 221f, 233.5f, 247f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr, s = 0f;
            for (int k = 0; k < f.Length; k++)
            {
                float ph = t * f[k];
                // a buzzy, saw-like tone made of its first harmonics
                for (int h = 1; h <= 6; h++) s += Mathf.Sin(ph * h * Mathf.PI * 2f) / h * (k % 2 == 0 ? 1f : 0.8f);
            }
            s *= 0.8f + 0.2f * Mathf.Sin(t * Mathf.PI * 2f * 3f);
            d[i] = s;
        }
        return Make("drone", d);
    }

    // Orbital lock-on: a rising whine with a fast tremolo.
    static AudioClip MakeCharge()
    {
        const int sr = 44100; int n = (int)(sr * 0.45f);
        var d = new float[n]; float ph = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float f = Mathf.Lerp(300f, 2200f, t * t);
            ph += f / sr;
            float env = Mathf.Min(1f, t * 8f) * (0.6f + 0.4f * Mathf.Sin(t * 120f));
            d[i] = (Mathf.Sin(ph * Mathf.PI * 2f) + 0.35f * Mathf.Sin(ph * Mathf.PI * 4f)) * env;
        }
        return Make("laser_charge", d);
    }

    // Impact from orbit: a sub drop, a crack, and a long rolling roar of low noise.
    static AudioClip MakeBoom()
    {
        const int sr = 44100; int n = (int)(sr * 2.2f);
        var d = new float[n];
        var rng = new System.Random(77);
        float ph = 0f, lp = 0f, lp2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float f = Mathf.Lerp(95f, 32f, Mathf.Clamp01(t / 0.9f));
            ph += f / sr;
            float sub = Mathf.Sin(ph * Mathf.PI * 2f) * Mathf.Exp(-t * 2.2f);
            float w = (float)rng.NextDouble() * 2f - 1f;
            lp += (w - lp) * 0.08f; lp2 += (lp - lp2) * 0.08f;
            float roar = lp2 * 6f * Mathf.Exp(-t * 1.6f);
            float crack = w * Mathf.Exp(-t * 40f) * 0.9f;
            d[i] = sub * 1.2f + roar + crack;
        }
        return Make("boom", d);
    }

    // The black hole's drone: brown noise, cross-faded end into start so it loops without a seam.
    static AudioClip MakeRumble()
    {
        const int sr = 44100; int n = sr * 4, x = sr / 2;
        var raw = new float[n + x];
        var rng = new System.Random(5);
        float b = 0f, lp = 0f;
        for (int i = 0; i < raw.Length; i++)
        {
            b = Mathf.Clamp(b + ((float)rng.NextDouble() * 2f - 1f) * 0.02f, -1f, 1f);
            lp += (b - lp) * 0.05f;
            float t = i / (float)sr;
            raw[i] = lp * (0.8f + 0.2f * Mathf.Sin(t * Mathf.PI * 2f * 0.5f)) + 0.15f * Mathf.Sin(t * Mathf.PI * 2f * 41f);
        }
        var d = new float[n];
        for (int i = 0; i < n; i++) d[i] = raw[i];
        for (int i = 0; i < x; i++) { float k = i / (float)x; d[i] = raw[i] * k + raw[n + i] * (1f - k); }
        return Make("rumble", d);
    }

    // A small four-cylinder at an easy cruise: the firing pulse and its harmonics with a little
    // cylinder-to-cylinder roughness, over tyre and wind roar. Pitch it up and down for speed.
    // Every partial is a whole number of cycles in 2 s and the roar is cross-faded, so it loops clean.
    static AudioClip MakeCar()
    {
        const int sr = 44100; int n = sr * 2, x = sr / 4;
        var raw = new float[n + x];
        var rng = new System.Random(31);
        float lp = 0f, lp2 = 0f;
        for (int i = 0; i < raw.Length; i++)
        {
            float t = i / (float)sr;
            float f0 = 52f;
            float s = 0f;
            for (int h = 1; h <= 7; h++) s += Mathf.Sin(t * f0 * h * Mathf.PI * 2f + h * 0.7f) / (h * 0.8f);
            s *= 0.8f + 0.2f * Mathf.Sin(t * f0 * 0.5f * Mathf.PI * 2f);   // uneven firing
            float w = (float)rng.NextDouble() * 2f - 1f;
            lp += (w - lp) * 0.06f; lp2 += (lp - lp2) * 0.06f;
            raw[i] = s * 0.55f + lp2 * 3.2f;
        }
        var d = new float[n];
        for (int i = 0; i < n; i++) d[i] = raw[i];
        for (int i = 0; i < x; i++) { float k = i / (float)x; d[i] = raw[i] * k + raw[n + i] * (1f - k); }
        return Make("car", d);
    }

    // A car door shutting: a dull body thump with a short latch click on top.
    static AudioClip MakeDoor()
    {
        const int sr = 44100; int n = (int)(sr * 0.5f);
        var d = new float[n];
        var rng = new System.Random(3);
        float ph = 0f, lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            ph += Mathf.Lerp(120f, 55f, Mathf.Clamp01(t / 0.12f)) / sr;
            float thump = Mathf.Sin(ph * Mathf.PI * 2f) * Mathf.Exp(-t * 18f);
            float w = (float)rng.NextDouble() * 2f - 1f;
            lp += (w - lp) * 0.25f;
            float click = (t > 0.012f ? lp * Mathf.Exp(-(t - 0.012f) * 90f) : 0f) * 0.6f;
            d[i] = thump + click + lp * 0.15f * Mathf.Exp(-t * 25f);
        }
        return Make("door", d);
    }

    // Grass footstep: a soft thud of the sole plus a spray of dry crackles from crushed blades,
    // all band-passed so it sits under the music instead of hissing over it.
    static AudioClip MakeStep(int seed)
    {
        const int sr = 44100;
        int n = (int)(sr * 0.26f);
        var data = new float[n];
        var rng = new System.Random(1000 + seed * 7919);
        float R() => (float)rng.NextDouble();
        float lpA = 0f, lpB = 0f, thud = 0f, crackle = 0f;
        float t1 = 0.035f + R() * 0.03f;   // the heel, then the toe
        float bright = 0.28f + R() * 0.12f;
        float peak = 1e-4f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Min(1f, t / 0.006f) * Mathf.Exp(-t * 26f)
                      + (t > t1 ? 0.7f * Mathf.Min(1f, (t - t1) / 0.006f) * Mathf.Exp(-(t - t1) * 20f) : 0f);
            float white = R() * 2f - 1f;
            lpA += (white - lpA) * bright;   // ~3 kHz
            lpB += (white - lpB) * 0.035f;   // ~250 Hz
            float band = lpA - lpB;
            // crushed blades: sparse clicks, densest right after each footfall
            if (R() < env * 0.012f) crackle = (R() * 2f - 1f) * 1.4f;
            crackle *= 0.86f;
            thud += ((R() * 2f - 1f) - thud) * 0.01f;
            float s = band * env * 0.9f + crackle * env + thud * env * 2.2f;
            data[i] = s;
            peak = Mathf.Max(peak, Mathf.Abs(s));
        }
        for (int i = 0; i < n; i++) data[i] = data[i] / peak * 0.8f;
        var clip = AudioClip.Create("step" + seed, n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }
}
