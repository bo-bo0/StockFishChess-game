using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StockFishChess.Chess.Tests
{
    public sealed class ChessBoardAnimationTests
    {
        private ChessBoardView board;
        private ChessConfiguration configuration;
        private PlayerPreferences preferences;
        private float timeScale;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            timeScale = Time.timeScale;
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/ChessGame.unity", new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("ChessGame");
#endif
            var app = Object.FindAnyObjectByType<ChessApplication>();
            configuration = Object.Instantiate(app.Configuration);
            configuration.MoveDuration = .44f; configuration.CaptureDuration = .4f;
            preferences = new PlayerPreferences { Animations = true };
            board = Object.Instantiate(app.Board, app.Canvas.transform);
            board.gameObject.SetActive(true);
            RectTransform rect = (RectTransform)board.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero; rect.sizeDelta = Vector2.one * 640;
            board.Initialize(configuration, preferences); board.CanInteract = () => false;
            Canvas.ForceUpdateCanvases();
            Time.timeScale = 0;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = timeScale;
            if (board != null) Object.Destroy(board.gameObject);
            if (configuration != null) Object.Destroy(configuration);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ConsecutiveMovesKeepTheirVisualPositionAndFinishWithUnscaledTime()
        {
            var game = new ChessGame();
            Show(game); Play(game, "e2e4");
            Image white = Piece("e4");
            Vector2 start = white.rectTransform.anchoredPosition;
            yield return new WaitForSecondsRealtime(.06f);
            Assert.That(Vector2.Distance(start, white.rectTransform.anchoredPosition), Is.GreaterThan(.1f));
            Vector2 beforeReply = white.rectTransform.anchoredPosition;
            Play(game, "e7e5");
            Assert.That(Vector2.Distance(beforeReply, white.rectTransform.anchoredPosition), Is.LessThan(.1f), "AI reply must preserve the ongoing human animation.");
            Advance(1); Resting(white); Resting(Piece("e5"));

            Play(game, "g1f3"); Advance(.06f);
            Play(game, "b8c6");
            Vector3 knightPosition = Piece("f3").rectTransform.position;
            Play(game, "f3g5");
            Assert.That(Vector3.Distance(knightPosition, Piece("g5").rectTransform.position), Is.LessThan(.1f), "Retarget from the current visual position.");
            board.CancelEffects(); Resting(Piece("g5")); Resting(Piece("c6"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator CapturesWaitForImpactThenFadeAndCleanUp()
        {
            var game = new ChessGame("4k3/8/8/4p3/3P4/8/8/4K3 w - - 0 1");
            Show(game); Play(game, "d4e5");
            Image victim = board.Grid.Find("Capture effect").GetComponent<Image>();
            MoveIndicator pulse = board.Grid.Find("Impact pulse").GetComponent<MoveIndicator>();
            Assert.That(victim.sprite, Is.EqualTo(configuration.Piece(-1)));
            Assert.That(victim.color.a, Is.EqualTo(1));
            Assert.That(pulse.color.a, Is.Zero, "Impact pulse starts on arrival.");
            Assert.That(pulse.GetComponent<CanvasRenderer>(), Is.Not.Null, "Effects must be renderable immediately, including in older saved scenes.");
            Assert.That(victim.transform.GetSiblingIndex(), Is.LessThan(Piece("e5").transform.GetSiblingIndex()));
            Advance(.2f);
            Assert.That(victim.color.a, Is.EqualTo(1), "Victim stays visible throughout the leap.");
            Assert.That(board.Grid.GetComponentsInChildren<Image>(true).Count(image => image.name == "Capture spark"), Is.EqualTo(10));
            Advance(.18f);
            Assert.That(victim.color.a, Is.InRange(.01f, .99f));
            Assert.That(victim.rectTransform.localScale.x, Is.GreaterThan(1), "Victim visibly bursts before fading.");
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(0, victim.rectTransform.localEulerAngles.z)), Is.GreaterThan(20));
            Assert.That(board.Grid.anchoredPosition.magnitude, Is.GreaterThan(.1f), "Capture produces a short board kick.");
            Assert.That(pulse.color.a, Is.GreaterThan(0));
            Advance(1); yield return null;
            Assert.That(board.Grid.Find("Capture effect"), Is.Null);
            Assert.That(board.Grid.Find("Impact pulse"), Is.Null);
            Assert.That(board.Grid.Find("Capture spark"), Is.Null);
            Assert.That(board.Grid.anchoredPosition, Is.EqualTo(Vector2.zero));
            Resting(Piece("e5"));

            game = new ChessGame("4k3/8/8/3pP3/8/8/8/4K3 w - d6 0 1");
            Show(game); Play(game, "e5d6");
            victim = board.Grid.Find("Capture effect").GetComponent<Image>();
            Assert.That(victim.rectTransform.anchorMin, Is.EqualTo(Piece("d5").rectTransform.anchorMin), "En passant effect belongs to the captured pawn square.");
            board.CancelEffects(); yield return null;
            Assert.That(board.Grid.Find("Capture effect"), Is.Null);
            Assert.That(board.Grid.Find("Impact pulse"), Is.Null);
        }

        [UnityTest]
        public IEnumerator KnightsLeapAboveTheBoardWithTrailsShadowsAndLandingRings()
        {
            var game = new ChessGame(); Show(game); Play(game, "g1f3");
            Image knight = Piece("f3");
            Assert.That(board.Grid.GetComponentsInChildren<Image>(true).Count(image => image.name == "Move afterimage"), Is.EqualTo(3));
            Assert.That(board.Grid.Find("Jump shadow"), Is.Not.Null);
            Advance(.18f);
            Vector2 cell = board.Grid.rect.size / 8;
            Vector2 offset = knight.rectTransform.anchoredPosition;
            float straightLineY = -2 * offset.x * cell.y / cell.x;
            Assert.That(offset.y - straightLineY, Is.GreaterThan(cell.y * .5f), "Leap must clear at least half a square above the direct path.");
            Assert.That(knight.rectTransform.localScale.x, Is.GreaterThan(1.15f));
            Advance(.17f);
            var pulse = board.Grid.Find("Landing pulse").GetComponent<MoveIndicator>();
            Assert.That(pulse.color.a, Is.GreaterThan(0));
            board.CancelEffects(); yield return null;
            Assert.That(board.Grid.Find("Move afterimage"), Is.Null);
            Assert.That(board.Grid.Find("Jump shadow"), Is.Null);
            Assert.That(board.Grid.Find("Landing pulse"), Is.Null);
            Resting(knight);
        }

        [UnityTest]
        public IEnumerator CastlingPromotionUndoAndAnimationToggleRestoreCleanTransforms()
        {
            var game = new ChessGame("4k3/8/8/8/8/8/8/R3K2R w KQ - 0 1");
            Show(game, Side.Black); Play(game, "e1g1", Side.Black);
            Assert.That(Piece("g1").rectTransform.anchoredPosition.x, Is.GreaterThan(0));
            Assert.That(Piece("f1").rectTransform.anchoredPosition.x, Is.LessThan(0));
            Advance(.1f);
            Assert.That(game.Undo(), Is.True); Show(game, Side.Black);
            Resting(Piece("e1")); Resting(Piece("h1")); Resting(Piece("g1")); Resting(Piece("f1"));

            game = new ChessGame("4k3/P7/8/8/8/8/8/4K3 w - - 0 1");
            Show(game); Play(game, "a7a8q");
            Assert.That(Piece("a8").sprite, Is.EqualTo(configuration.Piece(1)), "Pawn travels before revealing the promoted piece.");
            Advance(1); yield return null;
            Assert.That(Piece("a8").sprite, Is.EqualTo(configuration.Piece(5))); Resting(Piece("a8"));

            game = new ChessGame(); Show(game); Play(game, "e2e4"); Advance(.06f);
            preferences.Animations = false; Show(game);
            Resting(Piece("e4")); Play(game, "e7e5"); Resting(Piece("e5"));
            preferences.Animations = true;
            configuration.MoveDuration = configuration.CaptureDuration = 0;
            game = new ChessGame("4k3/8/8/4p3/3P4/8/8/4K3 w - - 0 1");
            Show(game); Play(game, "d4e5"); Resting(Piece("e5"));
            Assert.That(board.Grid.Find("Capture effect"), Is.Null);
            Assert.That(board.Grid.Find("Impact pulse"), Is.Null);
            game = new ChessGame("4k3/P7/8/8/8/8/8/4K3 w - - 0 1");
            Show(game); Play(game, "a7a8q"); Resting(Piece("a8"));
            Assert.That(Piece("a8").sprite, Is.EqualTo(configuration.Piece(5)));
            Assert.That(board.Grid.Find("Impact pulse"), Is.Null);
        }

        [UnityTest]
        public IEnumerator CheckCreatesAnAnimatedDangerOverlayWithoutMovingOrBlockingTheKing()
        {
            var game = new ChessGame("4k3/8/8/8/8/8/4r3/4K3 w - - 0 1");
            Show(game);
            CheckDangerEffect effect = board.Grid.GetComponentsInChildren<CheckDangerEffect>().Single();
            Assert.That(effect.raycastTarget, Is.False);
            Assert.That(effect.transform.GetSiblingIndex(), Is.LessThan(Piece("e1").transform.GetSiblingIndex()));
            AssertDangerCentered(effect, "e1");
            Image square = board.Grid.Find("e1/Highlight").GetComponent<Image>();
            float initialAlpha = square.color.a;
            Canvas.ForceUpdateCanvases();
            Color32[] before = effect.canvasRenderer.GetMesh().colors32;
            AdvanceCheck(.1f); Canvas.ForceUpdateCanvases();
            Assert.That(square.color.a, Is.GreaterThan(initialAlpha + .1f), "Heartbeat brightens the checked square even with timeScale zero.");
            Assert.That(effect.canvasRenderer.GetMesh().colors32.SequenceEqual(before), Is.False);
            Resting(Piece("e1"));
            Assert.That(board.Grid.GetComponentsInChildren<CheckDangerEffect>().Length, Is.EqualTo(1));
            yield return null;
        }

        [UnityTest]
        public IEnumerator CheckDangerFollowsOrientationAndClearsOnEscapeResetOrDisable()
        {
            var game = new ChessGame("4k3/8/8/8/8/8/4r3/4K3 w - - 0 1");
            Show(game);
            Play(game, "e1d1");
            Assert.That(board.Grid.GetComponentsInChildren<CheckDangerEffect>().Length, Is.Zero, "Escaping check removes the alarm immediately.");
            yield return null;
            Assert.That(board.Grid.Find("Check danger"), Is.Null);
            Assert.That(game.Undo(), Is.True); Show(game, Side.Black);
            AssertDangerCentered(board.Grid.GetComponentsInChildren<CheckDangerEffect>().Single(), "e1");
            board.gameObject.SetActive(false); yield return null;
            Assert.That(board.Grid.Find("Check danger"), Is.Null);
            board.gameObject.SetActive(true); Show(game);
            Assert.That(board.Grid.GetComponentsInChildren<CheckDangerEffect>().Length, Is.EqualTo(1));
            Show(new ChessGame()); yield return null;
            Assert.That(board.Grid.Find("Check danger"), Is.Null, "Starting a safe position removes the previous check warning.");
            Assert.That(board.Grid.Find("e1/Highlight").GetComponent<Image>().color.a, Is.Zero);
        }

        [UnityTest]
        public IEnumerator CheckPreferencesKeepAStaticWarningOrRemoveItCompletely()
        {
            preferences.Animations = false;
            var game = new ChessGame("4k3/8/8/8/8/8/4r3/4K3 w - - 0 1");
            Show(game);
            CheckDangerEffect effect = board.Grid.GetComponentsInChildren<CheckDangerEffect>().Single();
            Canvas.ForceUpdateCanvases();
            Vector3[] vertices = effect.canvasRenderer.GetMesh().vertices;
            Color32[] colors = effect.canvasRenderer.GetMesh().colors32;
            AdvanceCheck(.4f); Canvas.ForceUpdateCanvases();
            Assert.That(effect.canvasRenderer.GetMesh().vertices.SequenceEqual(vertices), Is.True);
            Assert.That(effect.canvasRenderer.GetMesh().colors32.SequenceEqual(colors), Is.True);
            Assert.That(board.Grid.Find("e1/Highlight").GetComponent<Image>().color, Is.EqualTo(configuration.CheckSquare));
            preferences.HighlightCheck = false; Show(game); yield return null;
            Assert.That(board.Grid.Find("Check danger"), Is.Null);
            Assert.That(board.Grid.Find("e1/Highlight").GetComponent<Image>().color.a, Is.Zero);
        }

        private void AssertDangerCentered(CheckDangerEffect effect, string square)
        {
            Canvas.ForceUpdateCanvases();
            Mesh mesh = effect.canvasRenderer.GetMesh();
            Assert.That(mesh, Is.Not.Null); Assert.That(mesh.vertexCount, Is.GreaterThan(0));
            Vector2 expected = effect.transform.InverseTransformPoint(board.Grid.Find(square).position);
            Assert.That(mesh.vertices.Any(vertex => Vector2.Distance(vertex, expected) < .1f), Is.True, "Danger aura must follow the checked king in either perspective.");
        }

        private void AdvanceCheck(float seconds)
        {
            FieldInfo start = typeof(ChessBoardView).GetField("checkStartedAt", BindingFlags.NonPublic | BindingFlags.Instance);
            start.SetValue(board, (float)start.GetValue(board) - seconds);
            typeof(ChessBoardView).GetMethod("UpdateCheckEffect", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(board, null);
        }

        private Image Piece(string square) => board.Grid.Find("Piece " + square).GetComponent<Image>();
        private void Show(ChessGame game, Side side = Side.White) => board.Render(game.Position, side,
            game.History.Count == 0 ? null : game.History[game.History.Count - 1]);
        private void Play(ChessGame game, string move, Side side = Side.White)
        {
            Assert.That(game.TryPlay(move), Is.True, move);
            board.Render(game.Position, side, game.History[game.History.Count - 1], true);
        }

        private void Advance(float seconds)
        {
            var motions = (IEnumerable)typeof(ChessBoardView).GetField("motions", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(board);
            foreach (object motion in motions)
            {
                FieldInfo start = motion.GetType().GetField("Start", BindingFlags.NonPublic | BindingFlags.Instance);
                start.SetValue(motion, (float)start.GetValue(motion) - seconds);
            }
            typeof(ChessBoardView).GetMethod("UpdateMotions", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(board, null);
        }

        private static void Resting(Image image)
        {
            Assert.That(image.rectTransform.anchoredPosition, Is.EqualTo(Vector2.zero));
            Assert.That(image.rectTransform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(Quaternion.Angle(image.rectTransform.localRotation, Quaternion.identity), Is.LessThan(.01f));
            Assert.That(image.color, Is.EqualTo(Color.white));
        }
    }
}
