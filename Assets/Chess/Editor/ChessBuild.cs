using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StockFishChess.Chess.Editor
{
    public static class ChessBuild
    {
        public const string Scene = "Assets/Scenes/ChessGame.unity";
        [MenuItem("Chess/Open Playable Scene")]
        public static void OpenScene()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(Scene);
        }
        [MenuItem("Chess/Select Gameplay Configuration")]
        public static void SelectConfiguration() => Selection.activeObject = Resources.Load<ChessConfiguration>("ChessConfiguration");
        [MenuItem("Chess/Build Windows Player")]
        public static void Windows() => Build(BuildTarget.StandaloneWindows64, "Build/Chess/WindowsPlayer/StockfishChess.exe");
        [MenuItem("Chess/Build Android APK")]
        public static void Android()
        {
            if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) != ScriptingImplementation.IL2CPP || PlayerSettings.Android.targetArchitectures != AndroidArchitecture.ARM64)
                throw new BuildFailedException("Chess Android builds require IL2CPP and ARM64. Configure Player Settings first.");
            Build(BuildTarget.Android, "Build/Chess/AndroidPlayer/StockfishChess.apk");
        }
        private static void Build(BuildTarget target, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            BuildReport result = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = path, target = target, options = BuildOptions.Development });
            if (result.summary.result != BuildResult.Succeeded) throw new BuildFailedException("Chess player build failed: " + result.summary.result);
            Debug.Log("CHESS_BUILD_SUCCEEDED " + target + ": " + path);
        }
    }
}
