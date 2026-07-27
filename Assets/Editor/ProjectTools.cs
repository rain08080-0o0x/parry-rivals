using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ParryRivals.Editor
{
    public static class ProjectTools
    {
        private const string ScenePath = "Assets/Scenes/Arena.unity";

        [MenuItem("Parry Rivals/Create Playable Scene")]
        public static void CreatePlayableScene()
        {
            Scene scene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene,
                NewSceneMode.Single);
            GameObject gameObject = new GameObject("ParryRivalsGame");
            gameObject.AddComponent<ParryGame>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            PlayerSettings.companyName = "HAL Prototype";
            PlayerSettings.productName = "Parry Rivals";
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;

            IncludeRuntimeShader();
            AssetDatabase.SaveAssets();
            Debug.Log($"[PROJECT SETUP PASS] Created playable scene at {ScenePath}");
        }

        [MenuItem("Parry Rivals/Validate Project")]
        public static void ValidateProject()
        {
            ValidateComboRules();
            ValidateMatchRules();
            ValidateScene();
            Debug.Log("[VALIDATION PASS] Combo, match, and scene checks passed.");
        }

        [MenuItem("Parry Rivals/Build Windows")]
        public static void BuildWindows()
        {
            ValidateProject();

            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string outputPath = Path.Combine(root, "Build", "ParryRivals.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Windows build failed: {report.summary.result}, " +
                    $"errors={report.summary.totalErrors}");
            }

            Debug.Log(
                $"[BUILD PASS] {outputPath} " +
                $"({report.summary.totalSize} bytes)");
        }

        private static void ValidateComboRules()
        {
            ComboTracker tracker = new ComboTracker();
            Require(!tracker.RecordHit(GameConfig.ComboWindow), "Hit counted before parry.");

            tracker.Begin(GameConfig.ComboWindow);
            Require(tracker.IsActive, "Combo did not begin.");
            Require(tracker.RecordHit(GameConfig.ComboWindow), "Active hit was not counted.");
            Require(tracker.Current == 1, "Current combo should be 1.");
            Require(tracker.Best == 1, "Best combo should be 1.");

            Require(
                !tracker.Tick(GameConfig.ComboWindow - 0.1f),
                "Combo expired before its window.");
            Require(
                tracker.Tick(0.11f),
                "Combo did not expire after its window.");
            Require(!tracker.IsActive && tracker.Current == 0, "Expired combo was not cleared.");
            Require(tracker.Best == 1, "Best combo was lost after expiry.");

            tracker.Begin(GameConfig.ComboWindow);
            tracker.RecordHit(GameConfig.ComboWindow);
            tracker.RecordHit(GameConfig.ComboWindow);
            tracker.Cancel();
            Require(!tracker.IsActive && tracker.Current == 0, "Cancel did not clear combo.");
            Require(tracker.Best == 2, "Best combo was lost after a hit cancel.");
        }

        private static void ValidateMatchRules()
        {
            Require(
                MatchRules.Decide(5, 3) == MatchOutcome.PlayerWin,
                "Player win rule failed.");
            Require(
                MatchRules.Decide(2, 7) == MatchOutcome.RivalWin,
                "Rival win rule failed.");
            Require(
                MatchRules.Decide(4, 4) == MatchOutcome.Draw,
                "Draw rule failed.");
        }

        private static void ValidateScene()
        {
            Require(File.Exists(ScenePath), $"Scene is missing: {ScenePath}");
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Require(scene.IsValid(), "Playable scene could not be opened.");
            Require(
                UnityEngine.Object.FindObjectOfType<ParryGame>() != null,
                "Playable scene has no ParryGame component.");

            bool inBuild = false;
            foreach (EditorBuildSettingsScene buildScene in EditorBuildSettings.scenes)
            {
                if (buildScene.enabled && buildScene.path == ScenePath)
                {
                    inBuild = true;
                    break;
                }
            }

            Require(inBuild, "Playable scene is not enabled in Build Settings.");
        }

        private static void IncludeRuntimeShader()
        {
            Shader standardShader = Shader.Find("Standard");
            Require(standardShader != null, "Unity Standard shader is unavailable.");

            UnityEngine.Object graphicsSettings =
                AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0];
            SerializedObject serializedSettings = new SerializedObject(graphicsSettings);
            SerializedProperty includedShaders =
                serializedSettings.FindProperty("m_AlwaysIncludedShaders");

            for (int i = 0; i < includedShaders.arraySize; i++)
            {
                SerializedProperty element = includedShaders.GetArrayElementAtIndex(i);
                if (element.objectReferenceValue == standardShader)
                {
                    return;
                }
            }

            int index = includedShaders.arraySize;
            includedShaders.InsertArrayElementAtIndex(index);
            includedShaders.GetArrayElementAtIndex(index).objectReferenceValue = standardShader;
            serializedSettings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }
    }
}
