using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace StockFishChess.Chess
{
    public sealed class ChessPlayerVerification : MonoBehaviour
    {
        private IEnumerator Start()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-chessSelfTest") < 0) yield break;
            var app = GetComponent<ChessApplication>();
            bool screenshot = Array.IndexOf(args, "-chessScreenshot") >= 0;
            string directory = Path.Combine(Application.persistentDataPath, "ChessVerification");
            int directoryIndex = Array.IndexOf(args, "-chessCaptureDir");
            if (directoryIndex >= 0 && directoryIndex + 1 < args.Length) directory = args[directoryIndex + 1];
            Directory.CreateDirectory(directory);
            int width = ArgumentInt(args, "-screen-width", Screen.width), height = ArgumentInt(args, "-screen-height", Screen.height);
            yield return null; Canvas.ForceUpdateCanvases();
            if (screenshot) Capture(app, Path.Combine(directory, "menu.png"), width, height);
            Task test = VerifyAsync(app);
            while (!test.IsCompleted) yield return null;
            if (test.IsFaulted)
            {
                Debug.LogException(test.Exception); Debug.LogError("CHESS_PLAYER_TEST_FAILED"); Application.Quit(1); yield break;
            }
            yield return null;
            if (screenshot) Capture(app, Path.Combine(directory, "gameplay.png"), width, height);
            if (screenshot)
            {
                Task setup = app.Session.StartAsync(new MatchSettings(Side.White, app.Configuration.Difficulties[0], 60, 0, true, "4k3/P7/8/8/8/8/8/4K3 w - - 0 1"));
                while (!setup.IsCompleted) yield return null;
                if (setup.IsFaulted) { Debug.LogException(setup.Exception); Application.Quit(1); yield break; }
                app.Session.TryHumanMove(48, 56, false); yield return new WaitForSecondsRealtime(app.Configuration.PanelDuration + .05f);
                Capture(app, Path.Combine(directory, "promotion.png"), width, height);
                app.Session.Promote(PieceType.Knight); yield return new WaitForSecondsRealtime(app.Configuration.PanelDuration + .05f);
                Capture(app, Path.Combine(directory, "result.png"), width, height);
            }
            Debug.Log("CHESS_PLAYER_TEST_PASSED"); Application.Quit(0);
        }

        private static async Task VerifyAsync(ChessApplication app)
        {
            if (app.Board == null || app.Board.Grid.GetComponentsInChildren<ChessSquareInput>(true).Length != 64) throw new InvalidOperationException("Gameplay UI did not initialize.");
            var fast = new DifficultyPreset { Name = "Verification", Mode = StrengthMode.Skill, Skill = 0, ThinkMilliseconds = 100 };
            await app.Session.StartAsync(new MatchSettings(Side.White, fast, 60, 2, true));
            if (!app.Session.TryHumanMove(12, 28, false)) throw new InvalidOperationException("Human e4 was rejected.");
            int startFrame = Time.frameCount;
            await app.Session.PendingWork;
            if (app.Session.Game.History.Count != 2 || app.Session.State != SessionState.PlayerTurn || Time.frameCount <= startFrame)
                throw new InvalidOperationException("Real AI response or frame responsiveness failed: " + app.Session.LastError);
            await app.Session.UndoAsync();
            if (app.Session.Game.Position.ToFen() != Position.StartingFen) throw new InvalidOperationException("Player undo failed.");
            await app.Session.StartAsync(new MatchSettings(Side.Black, fast, 0, 0, true));
            await app.Session.PendingWork;
            if (app.Session.Game.History.Count != 1) throw new InvalidOperationException("White AI did not open.");
            app.Session.Pause(); await app.Session.ResumeAsync();
            await app.Session.StartAsync(new MatchSettings(Side.White, fast, 60, 1, true));
            app.Session.TryHumanMove(12, 28, false); await Task.Delay(10); await app.RestartAsync();
            if (app.Session.Game.History.Count != 0) throw new InvalidOperationException("Restart applied a stale move.");
            app.Session.TryHumanMove(12, 28, false); await app.Session.PendingWork;
            Debug.Log("CHESS_PLAYER_REAL_MOVES " + app.Session.Game.MoveText());
        }

        private static int ArgumentInt(string[] args, string key, int fallback)
        {
            int index = Array.IndexOf(args, key);
            return index >= 0 && index + 1 < args.Length && int.TryParse(args[index + 1], out int value) ? Mathf.Clamp(value, 320, 4096) : fallback;
        }
        public static void Capture(ChessApplication app, string path, int width, int height)
        {
            Canvas canvas = app.Canvas;
            Camera camera = Camera.main;
            if (camera == null || canvas == null) throw new InvalidOperationException("Chess camera or canvas missing.");
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(width, height, TextureFormat.RGBA32, false);
            RenderTexture active = RenderTexture.active, previousTarget = camera.targetTexture;
            RenderMode mode = canvas.renderMode; Camera previousCamera = canvas.worldCamera; float distance = canvas.planeDistance, aspect = camera.aspect;
            try
            {
                target.Create(); camera.targetTexture = target; camera.aspect = (float)width / height;
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
                app.LayoutForCapture(width, height);
                Canvas.ForceUpdateCanvases();
                if (GraphicsSettings.currentRenderPipeline != null) RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
                else camera.Render();
                RenderTexture.active = target; pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0); pixels.Apply();
                File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget; camera.aspect = aspect; canvas.renderMode = mode; canvas.worldCamera = previousCamera; canvas.planeDistance = distance;
                RenderTexture.active = active; target.Release(); Destroy(target); Destroy(pixels);
            }
        }
    }
}
