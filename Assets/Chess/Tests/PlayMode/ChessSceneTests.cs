using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StockFishChess.Chess.Tests
{
    public sealed class ChessSceneTests
    {
        [TestCase(4)]
        [TestCase(6)]
        public void PreferencesRoundTripAndClamp(int difficultyIndex)
        {
            string saved = PlayerPrefs.GetString("Chess.PlayerPreferences.v1", "");
            try
            {
                var config = Resources.Load<ChessConfiguration>("ChessConfiguration");
                var preferences = new PlayerPreferences { DifficultyIndex = difficultyIndex, Color = ColorChoice.Random, TimeIndex = 3, CustomMinutes = 17, IncrementSeconds = 5, AllowUndo = false, AutoQueen = true, Sound = false };
                PreferencesStore.Save(preferences);
                PlayerPreferences loaded = PreferencesStore.Load(config);
                Assert.That(loaded.DifficultyIndex, Is.EqualTo(difficultyIndex)); Assert.That(loaded.Color, Is.EqualTo(ColorChoice.Random));
                Assert.That(loaded.CustomMinutes, Is.EqualTo(17)); Assert.That(loaded.IncrementSeconds, Is.EqualTo(5));
                Assert.That(loaded.AllowUndo, Is.False); Assert.That(loaded.AutoQueen, Is.True); Assert.That(loaded.Sound, Is.False);
                preferences.CustomMinutes = 999; preferences.IncrementSeconds = -5; preferences.Color = (ColorChoice)99;
                PreferencesStore.Save(preferences); loaded = PreferencesStore.Load(config);
                Assert.That(loaded.CustomMinutes, Is.EqualTo(180)); Assert.That(loaded.IncrementSeconds, Is.Zero); Assert.That(loaded.Color, Is.EqualTo(ColorChoice.White));
            }
            finally
            {
                if (saved.Length == 0) PlayerPrefs.DeleteKey("Chess.PlayerPreferences.v1"); else PlayerPrefs.SetString("Chess.PlayerPreferences.v1", saved);
                PlayerPrefs.Save();
            }
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator MaxDifficultyCanBeSelectedAndPlayALegalReply()
        {
            string saved = PlayerPrefs.GetString("Chess.PlayerPreferences.v1", "");
            try
            {
#if UNITY_EDITOR
                yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                    "Assets/Scenes/ChessGame.unity", new LoadSceneParameters(LoadSceneMode.Single));
#else
                yield return SceneManager.LoadSceneAsync("ChessGame");
#endif
                yield return null;
                var app = UnityEngine.Object.FindAnyObjectByType<ChessApplication>();
                int index = app.Configuration.Difficulties.Length - 1;
                Click("Difficulty " + index);
                Assert.That(app.Preferences.DifficultyIndex, Is.EqualTo(index));
                Assert.That(PreferencesStore.Load(app.Configuration).DifficultyIndex, Is.EqualTo(index));
                Click("Color White");
                app.Preferences.TimeIndex = 0;
                Click("Start game"); yield return Wait(() => app.Session.State == SessionState.PlayerTurn);
                Assert.That(app.Session.Settings.Difficulty.Name, Is.EqualTo("Max"));
                Assert.That(app.Session.Settings.Difficulty.ThinkMilliseconds, Is.GreaterThanOrEqualTo(app.Configuration.DesktopEngine.MaximumThinkMilliseconds));
                Assert.That(app.Session.Settings.Difficulty.ThinkMilliseconds, Is.GreaterThanOrEqualTo(app.Configuration.AndroidEngine.MaximumThinkMilliseconds));
                Tap(app, "e2", -1); Tap(app, "e4", -1);
                yield return Wait(() => app.Session.State == SessionState.PlayerTurn);
                Assert.That(app.Session.Game.History.Count, Is.EqualTo(2));
                yield return TaskDone(app.Session.MenuAsync());
            }
            finally
            {
                if (saved.Length == 0) PlayerPrefs.DeleteKey("Chess.PlayerPreferences.v1"); else PlayerPrefs.SetString("Chess.PlayerPreferences.v1", saved);
                PlayerPrefs.Save();
            }
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator PlayableSceneMouseTouchPromotionAndTransitions()
        {
            string saved = PlayerPrefs.GetString("Chess.PlayerPreferences.v1", "");
            try
            {
                yield return SceneManager.LoadSceneAsync("ChessGame"); yield return null;
                var app = UnityEngine.Object.FindAnyObjectByType<ChessApplication>();
                Assert.That(app, Is.Not.Null); Assert.That(app.Configuration.Pieces.All(piece => piece != null), Is.True, "Piece asset imports");
                Transform[] sceneObjects = app.GetComponentsInChildren<Transform>(true);
                Assert.That(sceneObjects.Length, Is.GreaterThan(500), "Static UI must already exist in the saved scene.");
                Assert.That(app.GetComponentsInChildren<Transform>(true).Count(item => item.name.EndsWith("dialog", StringComparison.Ordinal)), Is.EqualTo(4));
                app.Preferences.Color = ColorChoice.White; app.Preferences.TimeIndex = 0; app.Preferences.DifficultyIndex = 0;
                app.Preferences.AllowUndo = true; app.Preferences.AutoQueen = false;
                Click("Start game"); yield return Wait(() => app.Session.State == SessionState.PlayerTurn);
                Assert.That(app.Board.Grid.GetComponentsInChildren<ChessSquareInput>(true).Length, Is.EqualTo(64), "64 saved square input components");
                int frame = Time.frameCount;
                float humanMovedAt = Time.realtimeSinceStartup;
                Tap(app, "e2", -1); Tap(app, "e4", -1);
                yield return Wait(() => app.Session.State == SessionState.PlayerTurn);
                Assert.That(Time.realtimeSinceStartup - humanMovedAt, Is.GreaterThanOrEqualTo(app.Configuration.MinimumOpponentResponseSeconds - .01f), "Beginner reply respects the configured minimum response time.");
                Assert.That(app.Session.Game.History.Count, Is.EqualTo(2)); Assert.That(app.Session.Game.History[0].San, Is.EqualTo("e4"));
                Assert.That(Time.frameCount, Is.GreaterThan(frame), "AI search must allow frames");
                Click("Undo"); yield return Wait(() => app.Session.State == SessionState.PlayerTurn && app.Session.Game.History.Count == 0);
                Drag(app, "d2", "d5", 7); Assert.That(app.Session.Game.History.Count, Is.Zero, "Illegal touchscreen drop");
                Drag(app, "d2", "d4", 7); yield return Wait(() => app.Session.State == SessionState.PlayerTurn);
                Assert.That(app.Session.Game.History.Count, Is.EqualTo(2), "One move per touch gesture");
                Assert.That(app.Session.Game.History[0].San, Is.EqualTo("d4"));
                Click("Undo"); yield return Wait(() => app.Session.State == SessionState.PlayerTurn && app.Session.Game.History.Count == 0);
                var settings = new MatchSettings(Side.White, new DifficultyPreset { Name = "Test", Mode = StrengthMode.Skill, Skill = 20, ThinkMilliseconds = 1500 }, 60, 2, true);
                yield return TaskDone(app.Session.StartAsync(settings));
                Tap(app, "e2", -1); Tap(app, "e4", -1); yield return null;
                Click("New game"); Click("Confirm");
                yield return Wait(() => app.Session.State == SessionState.PlayerTurn);
                Assert.That(app.Session.Game.History.Count, Is.Zero, "restart during actual search");
                Tap(app, "d2", -1); Tap(app, "d4", -1); yield return null;
                Click("Settings"); Click("Cancel");
                yield return Wait(() => app.Session.State == SessionState.PlayerTurn);
                Click("Settings"); Click("Confirm"); yield return Wait(() => app.Session.State == SessionState.Configuration);
                Assert.That(app.Session.Game, Is.Null, "menu discards only after draining work");
                yield return TaskDone(app.Session.StartAsync(new MatchSettings(Side.Black, app.Configuration.Difficulties[0], 0, 0, true)));
                yield return Wait(() => app.Session.State == SessionState.PlayerTurn);
                Assert.That(app.Session.Game.History.Count, Is.EqualTo(1), "AI opens automatically");
                Assert.That(app.Board.Grid.Find("a1").GetComponent<RectTransform>().anchorMin.x, Is.EqualTo(7f / 8), "black perspective");
                yield return TaskDone(app.Session.StartAsync(new MatchSettings(Side.White, app.Configuration.Difficulties[0], 60, 0, true, "4k3/P7/8/8/8/8/8/4K3 w - - 0 1")));
                Tap(app, "a7", -1); Tap(app, "a8", -1);
                Assert.That(app.Session.State, Is.EqualTo(SessionState.PromotionSelection)); Assert.That(app.Session.Game.History.Count, Is.Zero);
                double before = app.Session.Clock.Remaining(Side.White); yield return new WaitForSecondsRealtime(.12f);
                Assert.That(app.Session.Clock.Remaining(Side.White), Is.LessThan(before), "promotion clock keeps running");
                Click("Promote to Knight"); Assert.That(app.Session.Game.Position[56], Is.EqualTo(2));
                Assert.That(app.Session.State, Is.EqualTo(SessionState.GameOver)); Click("View final board");
                Assert.That(app.Session.Game.History[0].San, Is.EqualTo("a8=N"));
                yield return TaskDone(app.Session.UndoAsync());
                app.Session.Pause(); before = app.Session.Clock.Remaining(Side.White); yield return new WaitForSecondsRealtime(.12f);
                Assert.That(app.Session.Clock.Remaining(Side.White), Is.EqualTo(before));
                yield return TaskDone(app.Session.ResumeAsync());
                UnityEngine.Random.State randomState = UnityEngine.Random.state;
                try
                {
                    app.Preferences.Color = ColorChoice.Random;
                    UnityEngine.Random.InitState(321); Side expected = UnityEngine.Random.Range(0, 2) == 0 ? Side.White : Side.Black;
                    UnityEngine.Random.InitState(321); yield return TaskDone(app.RestartAsync(true));
                    Assert.That(app.Session.Settings.HumanSide, Is.EqualTo(expected), "play again resolves random color anew");
                }
                finally { UnityEngine.Random.state = randomState; }
                yield return TaskDone(app.Session.MenuAsync());
                yield return new WaitForSecondsRealtime(.3f);
                Transform[] after = app.GetComponentsInChildren<Transform>(true);
                CollectionAssert.AreEquivalent(sceneObjects, after, "Match, promotion, confirmations, results and resets must reuse the saved static hierarchy.");
            }
            finally
            {
                if (saved.Length == 0) PlayerPrefs.DeleteKey("Chess.PlayerPreferences.v1"); else PlayerPrefs.SetString("Chess.PlayerPreferences.v1", saved);
                PlayerPrefs.Save();
            }
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator ResultDialogActionsWorkWithOrWithoutTheOptionalMessage()
        {
            for (int messageState = 0; messageState < 3; messageState++)
            {
#if UNITY_EDITOR
                yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                    "Assets/Scenes/ChessGame.unity", new LoadSceneParameters(LoadSceneMode.Single));
#else
                yield return SceneManager.LoadSceneAsync("ChessGame");
#endif
                var app = UnityEngine.Object.FindAnyObjectByType<ChessApplication>();
                app.Preferences.Animations = false; app.Preferences.Sound = false;
                Transform result = app.GetComponentsInChildren<Transform>(true).Single(item => item.name == "Result dialog");
                if (messageState == 1)
                {
                    var dialogs = (Array)typeof(ChessApplication).GetField("dialogs", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app);
                    object dialog = dialogs.Cast<object>().Single(item => (string)item.GetType().GetField("Kind", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(item) == "result");
                    dialog.GetType().GetField("body", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(dialog, null);
                    result.Find("Dialog message").GetComponent<Text>().text = "Outdated message";
                }
                else if (messageState == 2)
                {
                    UnityEngine.Object.Destroy(result.Find("Dialog message").gameObject);
                    yield return null;
                }
                var settings = new MatchSettings(Side.White, app.Configuration.Difficulties[0], 60, 0, true);
                yield return TaskDone(app.Session.StartAsync(settings));
                Click("Resign"); Click("Confirm");
                Assert.That(app.Session.State, Is.EqualTo(SessionState.GameOver));
                Assert.That(result.gameObject.activeInHierarchy, Is.True);
                Assert.That(result.Find("Dialog title").GetComponent<Text>().text, Is.EqualTo("You resigned. Your opponent won."));
                if (messageState != 2)
                    Assert.That(result.Find("Dialog message").GetComponent<Text>().text, Is.EqualTo("The final board and move history are yours to review."));
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (Button button in result.GetComponentsInChildren<Button>()) AssertButtonReceivesPointer(button);
                PointerClick("View final board");
                yield return null;
                Assert.That(result.parent.gameObject.activeSelf, Is.False, "Reviewing the board must keep the overlay closed.");
                Click("New game"); yield return Wait(() => app.Session.State == SessionState.PlayerTurn);
                app.Session.Resign(); yield return null;
                PointerClick("Play again"); yield return Wait(() => app.Session.State == SessionState.PlayerTurn);
                Assert.That(app.Session.Game.Result.IsOver, Is.False);
                Assert.That(result.parent.gameObject.activeSelf, Is.False);
                yield return TaskDone(app.Session.StartAsync(new MatchSettings(Side.White, app.Configuration.Difficulties[0], .05, 0, true)));
                yield return Wait(() => app.Session.State == SessionState.GameOver);
                Assert.That(app.Session.Game.Result.Reason, Is.EqualTo(EndReason.Time));
                Assert.That(result.gameObject.activeInHierarchy, Is.True);
                yield return null;
                PointerClick("Change settings"); yield return Wait(() => app.Session.State == SessionState.Configuration);
                Assert.That(result.parent.gameObject.activeSelf, Is.False);
                yield return TaskDone(app.Session.StartAsync(new MatchSettings(Side.White, app.Configuration.Difficulties[0], 60, 0, true,
                    "7k/8/5KQ1/8/8/8/8/8 w - - 0 1")));
                Assert.That(app.Session.TryHumanMove(46, 54, false), Is.True);
                Assert.That(app.Session.Game.Result.Reason, Is.EqualTo(EndReason.Checkmate));
                Assert.That(result.gameObject.activeInHierarchy, Is.True);
                Assert.That(result.Find("Dialog title").GetComponent<Text>().text, Is.EqualTo("You won by checkmate!"));
                yield return TaskDone(app.Session.MenuAsync());
            }
        }

        private static void AssertButtonReceivesPointer(Button button)
        {
            Canvas.ForceUpdateCanvases();
            var data = new PointerEventData(EventSystem.current) { position = Center(button.gameObject), button = PointerEventData.InputButton.Left };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            Assert.That(button.IsInteractable(), Is.True, button.name);
            Assert.That(hits.Count, Is.GreaterThan(0), button.name);
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject), Is.EqualTo(button.gameObject), button.name);
        }
        private static void PointerClick(string name)
        {
            Button button = UnityEngine.Object.FindObjectsByType<Button>().Single(item => item.name == name);
            AssertButtonReceivesPointer(button);
            var data = new PointerEventData(EventSystem.current) { position = Center(button.gameObject), button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(button.gameObject, data, ExecuteEvents.pointerClickHandler);
        }
        private static void Click(string name) => UnityEngine.Object.FindObjectsByType<Button>().Single(button => button.gameObject.name == name).onClick.Invoke();
        private static GameObject Square(ChessApplication app, string name) => app.Board.Grid.Find(name).gameObject;
        private static Vector2 Center(GameObject square) => RectTransformUtility.WorldToScreenPoint(null, square.transform.position);
        private static void Tap(ChessApplication app, string square, int pointer)
        {
            GameObject target = Square(app, square);
            var data = new PointerEventData(EventSystem.current) { pointerId = pointer, position = Center(target), button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(target, data, ExecuteEvents.pointerDownHandler); ExecuteEvents.Execute(target, data, ExecuteEvents.pointerUpHandler);
        }
        private static void Drag(ChessApplication app, string from, string to, int pointer)
        {
            GameObject target = Square(app, from);
            var data = new PointerEventData(EventSystem.current) { pointerId = pointer, position = Center(target), button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(target, data, ExecuteEvents.pointerDownHandler); ExecuteEvents.Execute(target, data, ExecuteEvents.beginDragHandler);
            data.position = Center(Square(app, to)); ExecuteEvents.Execute(target, data, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(target, data, ExecuteEvents.pointerUpHandler); ExecuteEvents.Execute(target, data, ExecuteEvents.endDragHandler);
        }
        private static IEnumerator TaskDone(Task task)
        {
            while (!task.IsCompleted) yield return null;
            Assert.That(task.IsFaulted, Is.False, task.Exception?.ToString()); Assert.That(task.IsCanceled, Is.False);
        }
        private static IEnumerator Wait(Func<bool> predicate)
        {
            float end = Time.realtimeSinceStartup + 25;
            while (!predicate()) { if (Time.realtimeSinceStartup > end) Assert.Fail("Timed out waiting for gameplay state."); yield return null; }
        }
    }
}
