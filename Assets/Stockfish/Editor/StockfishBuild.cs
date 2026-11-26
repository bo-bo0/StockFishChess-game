using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StockFishChess.Stockfish.Editor
{
    public static class StockfishBuild
    {
        public const string DebugScene = "Assets/Scenes/StockfishDebug.unity";

        [MenuItem("Stockfish/Open Debug Scene")]
        public static void OpenDebugScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(DebugScene);
        }

        [MenuItem("Stockfish/Build Windows Diagnostic Player")]
        public static void Windows()
        {
            Build(BuildTarget.StandaloneWindows64, "Build/Stockfish/WindowsPlayer/StockfishDiagnostics.exe");
        }

        [MenuItem("Stockfish/Build Android Diagnostic APK")]
        public static void Android()
        {
            if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) != ScriptingImplementation.IL2CPP
                || PlayerSettings.Android.targetArchitectures != AndroidArchitecture.ARM64)
                throw new BuildFailedException("Stockfish diagnostics require Android IL2CPP and ARM64. Configure Player Settings first.");
            Build(BuildTarget.Android, "Build/Stockfish/AndroidPlayer/StockfishDiagnostics.apk");
        }

        private static void Build(BuildTarget target, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { DebugScene }, locationPathName = path, target = target,
                options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Stockfish player build failed: {report.summary.result}, {report.summary.totalErrors} errors.");
            Debug.Log($"STOCKFISH_BUILD_SUCCEEDED {target}: {path}");
        }

        [MenuItem("Stockfish/Verify Native Plugin Imports")]
        public static void VerifyPlugins()
        {
            var windows = AssetImporter.GetAtPath("Assets/Plugins/Stockfish/Windows/x86_64/stockfish_bridge.dll") as PluginImporter;
            var android = AssetImporter.GetAtPath("Assets/Plugins/Stockfish/Android/arm64-v8a/libstockfish_bridge.so") as PluginImporter;
            if (windows == null || android == null)
                throw new BuildFailedException($"Stockfish plugin importers missing: Windows={windows != null}, Android={android != null}.");
            if (windows.GetCompatibleWithAnyPlatform() || android.GetCompatibleWithAnyPlatform()
                || !windows.GetCompatibleWithEditor() || !windows.GetCompatibleWithPlatform(BuildTarget.StandaloneWindows64)
                || windows.GetCompatibleWithPlatform(BuildTarget.Android) || android.GetCompatibleWithEditor()
                || !android.GetCompatibleWithPlatform(BuildTarget.Android))
                throw new BuildFailedException($"Stockfish plugin settings incompatible: Win Any={windows.GetCompatibleWithAnyPlatform()}, Editor={windows.GetCompatibleWithEditor()}, Win64={windows.GetCompatibleWithPlatform(BuildTarget.StandaloneWindows64)}, Android={windows.GetCompatibleWithPlatform(BuildTarget.Android)}; ARM Any={android.GetCompatibleWithAnyPlatform()}, Editor={android.GetCompatibleWithEditor()}, Android={android.GetCompatibleWithPlatform(BuildTarget.Android)}.");
            Debug.Log("STOCKFISH_PLUGIN_IMPORTS_VERIFIED");
        }

        [MenuItem("Stockfish/Configure Native Plugin Imports")]
        public static void ConfigurePlugins()
        {
            var windows = (PluginImporter)AssetImporter.GetAtPath("Assets/Plugins/Stockfish/Windows/x86_64/stockfish_bridge.dll");
            windows.SetCompatibleWithAnyPlatform(false);
            windows.SetCompatibleWithEditor(true);
            windows.SetEditorData("CPU", "x86_64");
            windows.SetEditorData("OS", "Windows");
            windows.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows64, true);
            windows.SetCompatibleWithPlatform(BuildTarget.Android, false);
            windows.SetPlatformData(BuildTarget.StandaloneWindows64, "CPU", "x86_64");
            windows.isPreloaded = true;
            windows.SaveAndReimport();
            var android = (PluginImporter)AssetImporter.GetAtPath("Assets/Plugins/Stockfish/Android/arm64-v8a/libstockfish_bridge.so");
            android.SetCompatibleWithAnyPlatform(false);
            android.SetCompatibleWithEditor(false);
            android.SetCompatibleWithPlatform(BuildTarget.Android, true);
            android.SetPlatformData(BuildTarget.Android, "CPU", "ARM64");
            android.SaveAndReimport();
            VerifyPlugins();
        }

    }
}
