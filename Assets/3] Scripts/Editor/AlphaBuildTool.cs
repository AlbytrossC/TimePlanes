using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Builds the Time Planes Alpha release sequentially for Linux (x86_64) and Windows (x86_64) outside the Git repository
public static class AlphaBuildTool
{
    private const string AlphaVersion = "0.1-alpha";
    private const string OutputRoot = "/home/deck/Documents/Workspaces/TimePlanes/Builds/Alpha-0.1";

    /// <summary>Builds Linux first, then Windows, outputting both Alpha builds into the dedicated workspace Builds folder.</summary>
    [MenuItem("TimePlanes/Build Alpha (Linux + Windows)")]
    public static void BuildLinuxThenWindows()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("AlphaBuildTool: Stop Play Mode before building.");
            return;
        }

        BuildTarget originalTarget = EditorUserBuildSettings.activeBuildTarget;
        BuildTargetGroup originalGroup = BuildPipeline.GetBuildTargetGroup(originalTarget);

        PlayerSettings.bundleVersion = AlphaVersion;
        AssetDatabase.SaveAssets();

        bool linuxOk = BuildTargetPlatform(
            BuildTarget.StandaloneLinux64,
            Path.Combine(OutputRoot, "Linux", "TimePlanes.x86_64"),
            "Linux (x86_64)");

        bool windowsOk = false;
        if (linuxOk)
        {
            windowsOk = BuildTargetPlatform(
                BuildTarget.StandaloneWindows64,
                Path.Combine(OutputRoot, "Windows", "TimePlanes.exe"),
                "Windows (x86_64)");
        }

        // Restore the original active build target in the Editor
        if (EditorUserBuildSettings.activeBuildTarget != originalTarget)
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(originalGroup, originalTarget);
        }

        if (linuxOk && windowsOk)
        {
            Debug.Log($"AlphaBuildTool: Alpha {AlphaVersion} Linux + Windows builds succeeded!\n" +
                      $"  Linux:   {Path.Combine(OutputRoot, "Linux")}\n" +
                      $"  Windows: {Path.Combine(OutputRoot, "Windows")}");
        }
    }

    /// <summary>Builds only the Linux (x86_64) Alpha release.</summary>
    [MenuItem("TimePlanes/Build Alpha (Linux Only)")]
    public static void BuildLinuxOnly()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("AlphaBuildTool: Stop Play Mode before building.");
            return;
        }

        PlayerSettings.bundleVersion = AlphaVersion;
        BuildTargetPlatform(
            BuildTarget.StandaloneLinux64,
            Path.Combine(OutputRoot, "Linux", "TimePlanes.x86_64"),
            "Linux (x86_64)");
    }

    /// <summary>Builds only the Windows (x86_64) Alpha release.</summary>
    [MenuItem("TimePlanes/Build Alpha (Windows Only)")]
    public static void BuildWindowsOnly()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("AlphaBuildTool: Stop Play Mode before building.");
            return;
        }

        PlayerSettings.bundleVersion = AlphaVersion;
        BuildTargetPlatform(
            BuildTarget.StandaloneWindows64,
            Path.Combine(OutputRoot, "Windows", "TimePlanes.exe"),
            "Windows (x86_64)");
    }

    /// <summary>Runs a single-platform build using all enabled scenes in EditorBuildSettings.</summary>
    private static bool BuildTargetPlatform(BuildTarget target, string outputExecutablePath, string label)
    {
        string[] scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled)
            .Select(s => s.path)
            .ToArray();

        if (scenes.Length == 0)
        {
            Debug.LogError("AlphaBuildTool: No enabled scenes found in EditorBuildSettings.");
            return false;
        }

        string dir = Path.GetDirectoryName(outputExecutablePath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outputExecutablePath,
            target = target,
            options = BuildOptions.None
        };

        Debug.Log($"AlphaBuildTool: Starting {label} build ({scenes.Length} scenes) -> {outputExecutablePath}");
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            double mb = summary.totalSize / (1024.0 * 1024.0);
            Debug.Log($"AlphaBuildTool: {label} build SUCCEEDED ({mb:F1} MB in {summary.totalTime.TotalSeconds:F1}s) -> {outputExecutablePath}");
            return true;
        }

        Debug.LogError($"AlphaBuildTool: {label} build FAILED ({summary.result}) with {summary.totalErrors} error(s).");
        return false;
    }
}
