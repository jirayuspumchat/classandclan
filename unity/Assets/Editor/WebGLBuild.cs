using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Headless WebGL build for itch.io.
// Unity.exe -batchmode -quit -projectPath unity -executeMethod WebGLBuild.BuildForItch -logFile <log>
public static class WebGLBuild
{
    const string OutputDir = "Builds/WebGL";

    [MenuItem("Tools/Build WebGL (itch.io)")]
    public static void BuildForItch()
    {
        // itch.io does not send Content-Encoding headers, so Brotli files fail to load.
        // Gzip + decompression fallback works on any static host. Restore settings afterwards.
        var prevCompression = PlayerSettings.WebGL.compressionFormat;
        var prevFallback = PlayerSettings.WebGL.decompressionFallback;
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        // Portrait canvas matching the UI reference resolution (Assets/UI/PanelSettings.asset).
        // The default 960x600 landscape canvas squashes the menu and overlaps the title.
        PlayerSettings.defaultWebScreenWidth = 390;
        PlayerSettings.defaultWebScreenHeight = 844;
        // Content-hashed file names: a new build never reuses a URL, so the browser's
        // IndexedDB data cache and itch's CDN can't serve an old .data file to a new loader
        // ("Invalid binary data file size!").
        PlayerSettings.WebGL.nameFilesAsHashes = true;

        try
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"[WebGLBuild] {summary.result} size={summary.totalSize / (1024 * 1024)}MB time={summary.totalTime} errors={summary.totalErrors}");
            if (Application.isBatchMode && summary.result != BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }
        finally
        {
            PlayerSettings.WebGL.compressionFormat = prevCompression;
            PlayerSettings.WebGL.decompressionFallback = prevFallback;
        }
    }
}
