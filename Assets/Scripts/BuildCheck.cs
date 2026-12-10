using System.Collections;
using System.IO;
using UnityEngine;

// Dev hook for checking a standalone build with nobody at the keyboard:
// TouchGrass.exe -autoshot <folder> saves a frame of the drive in, of the title card and of the game,
// writes the average frame rate of the drive in and of the game to fps.txt, then quits.
// Without the flag it never creates anything.
public class BuildCheck : MonoBehaviour
{
    string dir;
    bool checkFinale;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] != "-autoshot" && args[i] != "-autoshot-finale") continue;
            var go = new GameObject("BuildCheck");
            DontDestroyOnLoad(go);
            var check = go.AddComponent<BuildCheck>();
            check.dir = args[i + 1];
            check.checkFinale = args[i] == "-autoshot-finale";
            return;
        }
    }

    IEnumerator Press()
    {
        // "any key" through the game's own simulated input
        In.sim = true;
        In.simAny = true;
        yield return null;
        yield return null;
        In.simAny = false;
    }

    // average frames per second over a stretch of real time, plus where the frame time goes
    float fps; double cpuMs, gpuMs;
    IEnumerator Measure(float seconds)
    {
        int frames = 0, timed = 0; float t = 0f; cpuMs = gpuMs = 0;
        var ft = new FrameTiming[1];
        while (t < seconds)
        {
            yield return null; t += Time.unscaledDeltaTime; frames++;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, ft) > 0) { cpuMs += ft[0].cpuMainThreadFrameTime; gpuMs += ft[0].gpuFrameTime; timed++; }
        }
        fps = frames / Mathf.Max(0.001f, t);
        if (timed > 0) { cpuMs /= timed; gpuMs /= timed; }
    }

    string Line(string what) => what + ": " + fps.ToString("F0") + " fps, main thread " + cpuMs.ToString("F1") + " ms, gpu " + gpuMs.ToString("F1") + " ms\n";

    // ScreenCapture relies on the window swap chain. Also render the scene camera
    // directly so a hidden recording check can inspect the actual player shaders.
    void CaptureWorld(string filename, Camera camera = null)
    {
        if (camera == null) camera = FaceCamera.Target;
        if (camera == null) return;
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(dir, filename), image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(target);
            Destroy(image);
        }
    }

    IEnumerator Start()
    {
        Directory.CreateDirectory(dir);
        string report = Screen.width + "x" + Screen.height + "\n";
        yield return new WaitForSecondsRealtime(2f);
        var game = FindAnyObjectByType<TouchGrassGame>();
        yield return new WaitUntil(() => game.onTitle);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "title.png"));
        CaptureWorld("hill-camera.png", game.ActiveCam);
        File.Copy(Path.Combine(dir, "hill-camera.png"), Path.Combine(dir, "bliss.png"), true);
        yield return Press();
        yield return new WaitUntil(() => game.onIntro);
        yield return Measure(4.5f);
        report += Line("drive in");
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "intro.png"));
        CaptureWorld("drive-camera.png", game.ActiveCam);
        yield return new WaitForSecondsRealtime(TouchGrassGame.IntroLength - 4.8f);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "bliss.png"));
        yield return new WaitUntil(() => !game.onIntro);
        yield return new WaitForSecondsRealtime(2f);
        yield return Measure(3f);
        report += Line("game");
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "game.png"));
        CaptureWorld("player-camera.png");
        File.WriteAllText(Path.Combine(dir, "fps.txt"), report);
        yield return new WaitForSecondsRealtime(1f);
        if (checkFinale)
        {
            game.field.RemoveAllExcept(Vector3.zero,-1f);
            yield return new WaitUntil(() => FindAnyObjectByType<DesktopFinale>() != null);
            var room = FindAnyObjectByType<DesktopFinale>().GetComponentInChildren<Camera>();
            yield return new WaitForSeconds(5.37f - DesktopFinale.RevealTime);
            CaptureWorld("glass-wipe.png",room);
            yield return new WaitForSeconds(2.0f);
            CaptureWorld("power-switch.png",room);
            yield return new WaitForSeconds(2.55f);
            CaptureWorld("power-off.png",room);
        }
        Application.Quit();
    }
}
