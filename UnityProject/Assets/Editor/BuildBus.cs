using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace DprBus
{
    public static class BuildBus
    {
        private const string ScenePath = "Assets/Scenes/TrainingRoute.unity";

        [MenuItem("DPR Bus/Open training route")]
        public static void OpenTraining()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("DPR Bus/Validate project references")]
        public static void ValidateProject()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
                throw new InvalidOperationException("Training scene is missing.");
            if (!File.ReadAllText(ScenePath).Contains("5cd8e9ae72084fbf9c0c06b0fabc1124"))
                throw new InvalidOperationException("Training scene loses its BusGame entry point.");
            var bootstrap = AssetDatabase.LoadAssetAtPath<MonoScript>("Assets/Scripts/BusGame.cs");
            if (bootstrap == null || bootstrap.GetClass() != typeof(BusGame))
                throw new InvalidOperationException("BusGame.cs did not import as an executable scene component.");
            if (Shader.Find("Debaltsevo/Matte") == null || Shader.Find("DprBus/Glass") == null)
                throw new InvalidOperationException("Runtime materials are missing.");
            Debug.Log("DPR_BUS_REFERENCES_OK");
        }

        [MenuItem("DPR Bus/Build Windows x64")]
        public static void Windows()
        {
            ValidateProject();
            BuildTarget target = BuildTarget.StandaloneWindows64;
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
                throw new InvalidOperationException("Install Windows Build Support (Mono) in Unity Hub.");
            PlayerSettings.productName = "DPR Bus Simulator";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.companyName = "DPR Bus Simulator";
            PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
            PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11 });
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Windows"));
            Directory.CreateDirectory(folder);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(folder, "DprBusSimulator.exe"),
                target = target,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Windows build: " + report.summary.result);
            Debug.Log("DPR_BUS_WINDOWS_BUILT " + folder);
        }
    }
}
