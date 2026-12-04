#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using System.IO;

public static class BuildAutomation
{
    [MenuItem("StealMan/Build Standalone Windows")]
    public static void BuildWindowsStandalone()
    {
        var scenes = new string[]
        {
            "Assets/Scenes/Developer/Mohit/MainMenu.unity",
            "Assets/Scenes/Developer/Mohit/LevelSelect.unity",
            "Assets/Scenes/LevelBlockoutReference/L01_Integration.unity",
            "Assets/Scenes/LevelBlockoutReference/L02_Integration.unity",
            "Assets/Scenes/LevelBlockoutReference/L03_Integration.unity",
            "Assets/Scenes/LevelBlockoutReference/L04_Integration.unity",
            "Assets/Scenes/LevelBlockoutReference/L05_Integration.unity",
            "Assets/Scenes/LevelBlockoutReference/L06_Integration.unity",
            "Assets/Scenes/LevelBlockoutReference/L07_Integration.unity",
            "Assets/Scenes/LevelBlockoutReference/L08_Integration.unity",
            "Assets/Scenes/LevelBlockoutReference/L09_Integration.unity",
            "Assets/Scenes/LevelBlockoutReference/L10_Integration.unity"
        };

        string buildDir = "Builds/Windows";
        if (!Directory.Exists(buildDir))
        {
            Directory.CreateDirectory(buildDir);
        }

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(buildDir, "StealMan.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        Debug.Log("[BuildAutomation] Initiating Windows x64 build...");
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        string logResult = $"[BuildAutomation] Build finished. Result={summary.result}, Errors={summary.totalErrors}, Warnings={summary.totalWarnings}, Size={summary.totalSize} bytes, Time={summary.totalTime.TotalSeconds:F1}s";
        Debug.Log(logResult);
        File.WriteAllText("Builds/Windows/build_result.txt", logResult);
    }

    [MenuItem("StealMan/Build Android Landscape APK")]
    public static string BuildAndroidPortraitAPK()
    {
        var scenes = new string[]
        {
            "Assets/Scenes/Developer/Mohit/MainMenu.unity",
            "Assets/Scenes/Developer/Mohit/LevelSelect.unity",
            "Assets/Scenes/LevelBlockoutReference/L01_Integration.unity",
            "Assets/Scenes/LevelBlockoutReference/L02_Integration.unity",
            "Assets/Scenes/LevelBlockoutReference/L03_Integration.unity",
            "Assets/Scenes/LevelBlockoutReference/L04_Integration.unity",
            "Assets/Scenes/LevelBlockoutReference/L05_Integration.unity",
            "Assets/Scenes/LevelBlockoutReference/L06_Integration.unity",
            "Assets/Scenes/LevelBlockoutReference/L07_Integration.unity",
            "Assets/Scenes/LevelBlockoutReference/L08_Integration.unity",
            "Assets/Scenes/LevelBlockoutReference/L09_Integration.unity",
            "Assets/Scenes/LevelBlockoutReference/L10_Integration.unity"
        };

        // 1. Configure Android Player Settings for Landscape AutoRotation
        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.Android.renderOutsideSafeArea = true;

        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;

        if (string.IsNullOrEmpty(PlayerSettings.applicationIdentifier) || PlayerSettings.applicationIdentifier.Contains("com.unity.template"))
        {
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.StealMan.Espionage");
        }

        string buildDir = "Builds/Android";
        if (!Directory.Exists(buildDir))
        {
            Directory.CreateDirectory(buildDir);
        }

        string apkPath = Path.Combine(buildDir, "StealMan.apk");
        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = apkPath,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None
        };

        Debug.Log("[BuildAutomation] Initiating Android Landscape APK build (IL2CPP / ARM64 / ASTC / 60 FPS)...");
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        string logResult = $"[BuildAutomation] Android Build finished. Result={summary.result}, Errors={summary.totalErrors}, Warnings={summary.totalWarnings}, Size={summary.totalSize} bytes ({(summary.totalSize / (1024f * 1024f)):F2} MB), Time={summary.totalTime.TotalSeconds:F1}s";
        Debug.Log(logResult);
        File.WriteAllText("Builds/Android/build_result.txt", logResult);

        if (summary.result == BuildResult.Succeeded)
        {
            string gDriveDir = @"G:\My Drive\Builds";
            if (Directory.Exists(gDriveDir))
            {
                string destPath = Path.Combine(gDriveDir, "StealMan.apk");
                File.Copy(apkPath, destPath, true);
                Debug.Log($"[BuildAutomation] Successfully copied build to Google Drive: {destPath}");
            }
        }

        return logResult;
    }
}
#endif
