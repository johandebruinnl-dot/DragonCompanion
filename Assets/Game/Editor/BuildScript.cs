using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DragonCompanion.EditorTools
{
    /// <summary>Batch-mode build entry points (also available from the Dragon Companion menu).</summary>
    public static class BuildScript
    {
        public const string WindowsPath = "Builds/Windows/DragonCompanion.exe";
        public const string AndroidPath = "Builds/Android/DragonCompanion.apk";

        [MenuItem("Dragon Companion/Build Windows")]
        public static void BuildWindows()
        {
            ProjectSetup.Run();
            Build(new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.ScenePath },
                locationPathName = WindowsPath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None
            });
        }

        [MenuItem("Dragon Companion/Build Android (APK)")]
        public static void BuildAndroid()
        {
            ProjectSetup.Run();
            EditorUserBuildSettings.buildAppBundle = false;
            Build(new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.ScenePath },
                locationPathName = AndroidPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            });
        }

        static void Build(BuildPlayerOptions options)
        {
            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            Debug.Log($"[BuildScript] Result={s.result} Target={s.platform} Path={s.outputPath} Size={s.totalSize / (1024 * 1024)}MB Errors={s.totalErrors} Warnings={s.totalWarnings} Time={s.totalTime}");
            if (Application.isBatchMode) EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
