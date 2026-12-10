using System.IO;
using UnityEditor;
using UnityEngine;

// One-click Windows build: Touch Grass > Build Windows (output in Builds/TouchGrass).
// The game builds everything from code, so the build needs the one scene plus the built-in shaders
// it looks up by name at runtime. Those get a reference material each under Resources, which ships
// the shader with just the variants the game uses (always-including Standard would compile thousands).
public static class BuildGame
{
    const string Scene = "Assets/Scenes/Hill.unity";
    const string RefDir = "Assets/Resources/ShaderRefs";

    [MenuItem("Touch Grass/Build Windows")]
    public static void BuildWindows() => Debug.Log("Build: " + Build());

    public static string Build()
    {
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
        ShaderRefs();
        PlayerSettings.productName = "Touch Grass";
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.runInBackground = true;
        PlayerSettings.enableFrameTimingStats = true;   // lets BuildCheck split frame time into CPU and GPU

        Directory.CreateDirectory("Builds/TouchGrass");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { Scene },
            locationPathName = "Builds/TouchGrass/TouchGrass.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        });
        var s = report.summary;
        return s.result + ", " + (s.totalSize / (1024 * 1024)) + " MB, " + s.totalErrors + " errors, " + s.totalTime.TotalSeconds.ToString("F0") + " s";
    }

    // Browser build for GitHub Pages: Builds/Web (gzip with decompression fallback, so any static host works).
    [MenuItem("Touch Grass/Build Web")]
    public static void BuildWeb()
    {
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
        ShaderRefs();
        PlayerSettings.productName = "Network Grass";
        PlayerSettings.runInBackground = false;
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.memorySize = 512;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.None;
        if (Directory.Exists("Assets/WebGLTemplates/TikshuvGrass")) PlayerSettings.WebGL.template = "PROJECT:TikshuvGrass";

        Directory.CreateDirectory("Builds/Web");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { Scene },
            locationPathName = "Builds/Web",
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        });
        var s = report.summary;
        string msg = "WebBuild: " + s.result + ", " + (s.totalSize / (1024 * 1024)) + " MB, " + s.totalErrors + " errors, " + s.totalTime.TotalSeconds.ToString("F0") + " s";
        Debug.Log(msg);
        if (Application.isBatchMode) EditorApplication.Exit(s.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }

    static void ShaderRefs()
    {
        Directory.CreateDirectory(RefDir);
        Ref("Standard", "Standard", null);
        Ref("StandardEmissive", "Standard", "_EMISSION");
        Ref("UnlitColor", "Unlit/Color", null);
        // the grass is drawn with DrawMeshInstanced from a material made in code: without an instanced
        // material in the build, "strip unused" drops the instancing variant and no blade is drawn
        Ref("GrassInstanced", "TouchGrass/Grass", null, true);
        AssetDatabase.SaveAssets();
    }

    static void Ref(string file, string shader, string keyword, bool instancing = false)
    {
        string path = RefDir + "/" + file + ".mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
        var m = new Material(Shader.Find(shader)) { enableInstancing = instancing };
        if (keyword != null) { m.EnableKeyword(keyword); m.SetColor("_EmissionColor", Color.white * 0.3f); }
        AssetDatabase.CreateAsset(m, path);
    }
}
