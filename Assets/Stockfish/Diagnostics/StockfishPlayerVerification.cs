using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace StockFishChess.Stockfish.Diagnostics
{
    public sealed class StockfishPlayerVerification : MonoBehaviour
    {
        private IEnumerator Start()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-stockfishSelfTest") < 0) yield break;
            Task test = VerifyAsync();
            while (!test.IsCompleted) yield return null;
            if (test.IsFaulted)
            {
                Debug.LogException(test.Exception);
                Debug.LogError("STOCKFISH_PLAYER_TEST_FAILED");
                Application.Quit(1);
            }
            else
            {
                Debug.Log("STOCKFISH_PLAYER_TEST_PASSED");
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-stockfishScreenshot") >= 0)
                {
                    string path = Path.Combine(Application.persistentDataPath, "stockfish-debug.png");
                    yield return null;
                    bool captured = false;
                    try { CaptureConsole(path); captured = true; }
                    catch (Exception ex) { Debug.LogException(ex); }
                    if (!captured) { Application.Quit(1); yield break; }
                    Debug.Log("STOCKFISH_SCREENSHOT " + path);
                }
                Application.Quit(0);
            }
        }

        private static void CaptureConsole(string path)
        {
            var camera = Camera.main;
            var canvas = FindAnyObjectByType<Canvas>();
            if (camera == null || canvas == null) throw new InvalidOperationException("Diagnostic camera or canvas missing.");
            var target = new RenderTexture(1000, 1600, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(1000, 1600, TextureFormat.RGBA32, false);
            RenderTexture previousActive = RenderTexture.active, previousTarget = camera.targetTexture;
            RenderMode previousMode = canvas.renderMode;
            Camera previousCamera = canvas.worldCamera;
            float previousDistance = canvas.planeDistance, previousAspect = camera.aspect;
            try
            {
                target.Create();
                camera.targetTexture = target;
                camera.aspect = 1000f / 1600f;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1;
                Canvas.ForceUpdateCanvases();
                if (GraphicsSettings.currentRenderPipeline != null)
                    RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
                else camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1000, 1600), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                camera.aspect = previousAspect;
                canvas.renderMode = previousMode;
                canvas.worldCamera = previousCamera;
                canvas.planeDistance = previousDistance;
                RenderTexture.active = previousActive;
                target.Release();
                Destroy(target);
                Destroy(pixels);
            }
        }

        private static async Task VerifyAsync()
        {
            var console = FindAnyObjectByType<StockfishDebugConsole>();
            using (var engine = console != null ? console.Engine : new StockfishEngine())
            {
                await engine.InitializeAsync();
                await engine.SetThreadsAsync(2);
                await engine.SetHashAsync(32);
                await engine.SetStartingPositionAsync(new[] { "e2e4", "e7e5" });
                var result = await engine.GetBestMoveAsync(100);
                if (!result.HasLegalMove || result.Analysis == null) throw new InvalidOperationException("No calculated best move.");
                Debug.Log($"STOCKFISH_PLAYER_BESTMOVE {result.BestMove} depth {result.Analysis.Depth} nodes {result.Analysis.Nodes}");
                var simulator = new StockfishSimulator(engine);
                var summary = await simulator.RunAsync(new SimulationSettings { Depth = 3, MaxHalfMoves = 20 });
                if (summary.TotalHalfMoves != 20) throw new InvalidOperationException("Self-play did not reach 20 half-moves.");
                await engine.ShutdownAsync();
                await engine.InitializeAsync();
                await engine.SetPositionAsync("7k/6Q1/6K1/8/8/8/8/8 b - - 0 1");
                if ((await engine.SearchDepthAsync(2)).HasLegalMove) throw new InvalidOperationException("Terminal position returned a move.");
            }
        }
    }
}
