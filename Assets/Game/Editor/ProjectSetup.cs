using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DragonCompanion.EditorTools
{
    /// <summary>
    /// One-click (or batch-mode) project configuration: bootstrap scene, build settings and PC/Android player
    /// settings. Safe to run repeatedly.
    /// </summary>
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/Game/Scenes/Main.unity";

        [MenuItem("Dragon Companion/Setup Project")]
        public static void Run()
        {
            EnsureScene();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            PlayerSettings.companyName = "DragonCompanion";
            PlayerSettings.productName = "Dragon Companion - The Lost Isles";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.SplashScreen.show = false;

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.dragoncompanion.lostisles");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.dragoncompanion.lostisles");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            KeepPostProcessingShaders();

            AssetDatabase.SaveAssets();
            Debug.Log("[ProjectSetup] Project configured.");
        }

        /// <summary>
        /// The post-processing volume is created in code (EnvironmentBuilder), so URP's "strip unused
        /// post-processing" pass sees no profile using Bloom/DOF/etc. and strips those shaders from the player.
        /// Keep them in the build.
        /// </summary>
        static void KeepPostProcessingShaders()
        {
            if (!GraphicsSettings.TryGetRenderPipelineSettings<URPShaderStrippingSetting>(out var strip)) return;
            if (!strip.stripUnusedPostProcessingVariants) return;
            strip.stripUnusedPostProcessingVariants = false;
            var global = GraphicsSettings.GetSettingsForRenderPipeline<UniversalRenderPipeline>();
            if (global != null) EditorUtility.SetDirty(global);
            Debug.Log("[ProjectSetup] Disabled stripping of unused post-processing shaders.");
        }

        static void EnsureScene()
        {
            Directory.CreateDirectory("Assets/Game/Scenes");
            if (File.Exists(ScenePath))
            {
                var existing = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                if (Object.FindAnyObjectByType<GameBootstrap>() != null) return;
                new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
                EditorSceneManager.SaveScene(existing);
                return;
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
        }
    }
}
