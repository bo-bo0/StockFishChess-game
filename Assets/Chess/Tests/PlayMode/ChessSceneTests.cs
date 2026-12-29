using System;
using System.Collections;
using System.Linq;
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
        [Test]
        public void PreferencesRoundTripAndClamp()
        {
            string saved = PlayerPrefs.GetString("Chess.PlayerPreferences.v1", "");
            try
            {
                var config = Resources.Load<ChessConfiguration>("ChessConfiguration");
                var preferences = new PlayerPreferences { DifficultyIndex = 4, Color = ColorChoice.Random, TimeIndex = 3, CustomMinutes = 17, IncrementSeconds = 5, AllowUndo = false, AutoQueen = true, Sound = false };
                PreferencesStore.Save(preferences);
                PlayerPreferences loaded = PreferencesStore.Load(config);
                Assert.That(loaded.DifficultyIndex, Is.EqualTo(4)); Assert.That(loaded.Color, Is.EqualTo(ColorChoice.Random));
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
