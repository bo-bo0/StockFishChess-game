using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StockFishChess.Chess.Tests
{
    public sealed class ChessLocalizationSceneTests
    {
        [UnityTest, Timeout(90000)]
        public IEnumerator EveryLocaleLocalizesMenusGameplayPromotionAndDialogs()
        {
            string saved = PlayerPrefs.GetString("Chess.PlayerPreferences.v1", "");
            try
            {
                foreach (GameLanguage language in Enum.GetValues(typeof(GameLanguage)))
                {
#if UNITY_EDITOR
                    yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                        "Assets/Scenes/ChessGame.unity", new LoadSceneParameters(LoadSceneMode.Single));
#else
                    yield return SceneManager.LoadSceneAsync("ChessGame");
#endif
                    var app = UnityEngine.Object.FindAnyObjectByType<ChessApplication>();
                    string playLabel = Button(app, "Start game").GetComponentInChildren<Text>(true).text;
                    ChessLocalization.SetLanguage(language);
                    Type localizer = typeof(ChessApplication).Assembly.GetType("StockFishChess.Chess.ChessLocalizationRuntime");
                    localizer.GetMethod("Apply", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { app.transform });
                    object menu = typeof(ChessApplication).GetField("menu", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app);
                    menu.GetType().GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(menu, new object[] { app.Configuration, app.Preferences, (Action)(() => { }) });
                    app.Preferences.Animations = false;
                    AssertLabel(app, "Start game", ChessLocalization.Text(playLabel));
                    AssertLabel(app, "Difficulty 0", ChessLocalization.Text("Beginner"));
                    AssertLabel(app, "Color White", ChessLocalization.Text("White"));
                    AssertLabel(app, "New game", ChessLocalization.Text("New game"));
                    Button(app, "Gameplay preferences").onClick.Invoke();
                    AssertLabel(app, "Gameplay preferences", ChessLocalization.Format("Advanced settings {0}", "-"));
                    Button(app, "Next time").onClick.Invoke();
                    string time = app.Preferences.TimeIndex == app.Configuration.TimeControls.Length ? "Custom" : app.Configuration.TimeControls[app.Preferences.TimeIndex].Name;
                    Assert.That(Label(app, "Selected time").text, Is.EqualTo(ChessLocalization.Text(time)));
                    yield return Complete(app.Session.StartAsync(new MatchSettings(Side.White, app.Configuration.Difficulties[0], 0, 0, true)));
                    Assert.That(Label(app, "Turn status").text, Is.EqualTo(ChessLocalization.Text("Your turn")));
                    Assert.That(Label(app, "Match details").text, Is.EqualTo(ChessLocalization.Format("{0} opponent", ChessLocalization.Text("Beginner"))));
                    Assert.That(app.GetComponentsInChildren<Text>(true).Any(text => text.text == ChessLocalization.Text("WHITE / YOU")), Is.True);
                    Assert.That(app.GetComponentsInChildren<Text>(true).Any(text => text.text == ChessLocalization.Text("Unlimited")), Is.True);
                    Button(app, "Resign").onClick.Invoke();
                    Transform confirmation = Dialog(app, "Confirmation dialog");
                    Assert.That(confirmation.Find("Dialog title").GetComponent<Text>().text, Is.EqualTo(ChessLocalization.Text("Resign this game?")));
                    Assert.That(confirmation.Find("Dialog message").GetComponent<Text>().text,
                        Is.EqualTo(ChessLocalization.Text("This will end the current match.") + " " + ChessLocalization.Text("Both clocks are paused while you decide.")));
                    AssertLabel(app, "Cancel", ChessLocalization.Text("Keep playing"));
                    Button(app, "Confirm").onClick.Invoke();
                    Assert.That(Dialog(app, "Result dialog").Find("Dialog title").GetComponent<Text>().text,
                        Is.EqualTo(ChessLocalization.Text("You resigned. Your opponent won.")));
                    AssertLabel(app, "Play again", ChessLocalization.Text("Play again"));
                    yield return Complete(app.Session.StartAsync(new MatchSettings(Side.White, app.Configuration.Difficulties[0], 0, 0, true,
                        "4k3/P7/8/8/8/8/8/4K3 w - - 0 1")));
                    Assert.That(app.Session.TryHumanMove(48, 56, false), Is.True);
                    Assert.That(Dialog(app, "Promotion dialog").Find("Dialog title").GetComponent<Text>().text,
                        Is.EqualTo(ChessLocalization.Text("Promote your pawn")));
                    AssertLabel(app, "Promote to Queen", ChessLocalization.Text("Queen"));
                    Button(app, "Cancel promotion").onClick.Invoke();
                    typeof(ChessApplication).GetMethod("ShowError", BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(app, new object[] { new TimeoutException() });
                    Assert.That(Dialog(app, "Engine error dialog").Find("Dialog message").GetComponent<Text>().text,
                        Is.EqualTo(ChessLocalization.Text("The opponent took too long to respond. Your position is safe and both clocks are paused.")));
                    AssertLabel(app, "Retry opponent", ChessLocalization.Text("Retry"));
                    yield return Complete(app.Session.MenuAsync());
                }
            }
            finally
            {
                ChessLocalization.SetLanguage(GameLanguage.EnglishUS);
                if (saved.Length == 0) PlayerPrefs.DeleteKey("Chess.PlayerPreferences.v1"); else PlayerPrefs.SetString("Chess.PlayerPreferences.v1", saved);
                PlayerPrefs.Save();
            }
        }

        private static Button Button(ChessApplication app, string name) => app.GetComponentsInChildren<Button>(true).Single(button => button.name == name);
        private static Text Label(ChessApplication app, string name) => app.GetComponentsInChildren<Text>(true).Single(text => text.name == name);
        private static Transform Dialog(ChessApplication app, string name) => app.GetComponentsInChildren<Transform>(true).Single(item => item.name == name);
        private static void AssertLabel(ChessApplication app, string name, string expected)
            => Assert.That(Button(app, name).GetComponentInChildren<Text>(true).text, Is.EqualTo(expected), ChessLocalization.Locale + ": " + name);
        private static IEnumerator Complete(Task task)
        {
            while (!task.IsCompleted) yield return null;
            Assert.That(task.IsFaulted, Is.False, task.Exception?.ToString());
            Assert.That(task.IsCanceled, Is.False);
        }
    }
}
