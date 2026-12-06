using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class SparksCloudBuild
{
    private static string[] GetEnabledScenes()
    {
        var scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled && !string.IsNullOrEmpty(s.path))
            .Select(s => s.path)
            .ToArray();
        if (scenes.Length == 0)
        {
            return new[] { "Assets/Scenes/RTO.unity" };
        }
        return scenes;
    }

    public static void BuildIOS()
    {
        string outputPath = Environment.GetEnvironmentVariable("BUILD_OUTPUT_PATH");
        if (string.IsNullOrEmpty(outputPath)) outputPath = "build/iOS";

        PlayerSettings.productName = "NRO SPARKS";
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, "com.sparks.rongthantieuly");
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.iOS, ScriptingImplementation.IL2CPP);
        PlayerSettings.iOS.targetOSVersionString = "12.0";
        PlayerSettings.iOS.appleEnableAutomaticSigning = false;
        PlayerSettings.iOS.allowHTTPDownload = true;

        var options = new BuildPlayerOptions
        {
            scenes = GetEnabledScenes(),
            locationPathName = outputPath,
            target = BuildTarget.iOS,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new Exception("iOS build failed: " + report.summary.result);
        }
        Debug.Log("iOS Xcode project exported to: " + Path.GetFullPath(outputPath));
    }

    public static void BuildWindowsPC()
    {
        string outputDir = Environment.GetEnvironmentVariable("BUILD_OUTPUT_PATH");
        if (string.IsNullOrEmpty(outputDir)) outputDir = "build/WindowsPC";
        Directory.CreateDirectory(outputDir);
        string exePath = Path.Combine(outputDir, "NRO_SPARKS.exe");

        PlayerSettings.productName = "NRO SPARKS";
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;

        var options = new BuildPlayerOptions
        {
            scenes = GetEnabledScenes(),
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new Exception("Windows PC build failed: " + report.summary.result);
        }
        Debug.Log("Windows PC build exported to: " + Path.GetFullPath(exePath));
    }

    public static void BuildAndroid()
    {
        string outputPath = Environment.GetEnvironmentVariable("BUILD_OUTPUT_PATH");
        if (string.IsNullOrEmpty(outputPath)) outputPath = "build/Android/NRO_SPARKS.apk";

        PlayerSettings.productName = "NRO SPARKS";
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.sparks.rongthantieuly");
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.Mono2x);
        PlayerSettings.Android.forceInternetPermission = true;
        EditorUserBuildSettings.buildAppBundle = false;

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
        var options = new BuildPlayerOptions
        {
            scenes = GetEnabledScenes(),
            locationPathName = outputPath,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new Exception("Android build failed: " + report.summary.result);
        }
        Debug.Log("Android APK built at: " + Path.GetFullPath(outputPath));
    }
}
