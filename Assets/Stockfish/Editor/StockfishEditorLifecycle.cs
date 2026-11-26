using UnityEditor;

namespace StockFishChess.Stockfish.Editor
{
    [InitializeOnLoad]
    internal static class StockfishEditorLifecycle
    {
        static StockfishEditorLifecycle()
        {
            AssemblyReloadEvents.beforeAssemblyReload += StockfishEngine.ShutdownActiveEngine;
            EditorApplication.quitting += StockfishEngine.ShutdownActiveEngine;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingPlayMode) StockfishEngine.ShutdownActiveEngine();
            };
        }
    }
}
