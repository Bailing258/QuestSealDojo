using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class QuestApkBuild
{
    [MenuItem("Build/Quest 3 APK")]
    public static void Build()
    {
        string[] scenes = EditorBuildSettings.scenes
            .Where(scene => scene.enabled)
            .Select(scene => scene.path)
            .ToArray();

        if (scenes.Length == 0)
            throw new BuildFailedException("Enable a scene in Build Profiles before building.");

        string output = System.Environment.GetEnvironmentVariable("DOJO_APK_OUTPUT") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Builds", "QuestSealDojo.apk"));
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        bool previousBundleSetting = EditorUserBuildSettings.buildAppBundle;
        try
        {
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
            PlayerSettings.Android.bundleVersionCode = 26;
            PlayerSettings.bundleVersion = "0.5.21";
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                target = BuildTarget.Android,
                locationPathName = output,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Android build {report.summary.result} with {report.summary.totalErrors} errors.");
            Debug.Log($"Quest APK built at {output}");
        }
        finally
        {
            EditorUserBuildSettings.buildAppBundle = previousBundleSetting;
        }
    }
}
