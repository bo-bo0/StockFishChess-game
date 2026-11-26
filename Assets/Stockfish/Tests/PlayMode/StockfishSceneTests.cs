using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StockFishChess.Stockfish.Tests
{
    public sealed class StockfishSceneTests
    {
        [UnityTest, Timeout(90000)]
        public IEnumerator DebugSceneRunsRealEngineAndSimulator()
        {
            yield return SceneManager.LoadSceneAsync("StockfishDebug");
            yield return null;
            Assert.That(UnityEngine.Object.FindAnyObjectByType<Canvas>(), Is.Not.Null);
            Assert.That(UnityEngine.Object.FindObjectsByType<Button>().Length, Is.GreaterThanOrEqualTo(15));
            Click("Initialize");
            yield return WaitForText("| Ready |");
            Click("Send");
            yield return WaitForText("uciok");
            int frame = Time.frameCount;
            Click("Search");
            yield return WaitForText("bestmove ");
            Assert.That(Time.frameCount - frame, Is.GreaterThan(2), "Search blocked the main thread.");
            Input("0 = time").text = "3";
            Input("Half-moves").text = "12";
            Click("Start / restart");
            yield return WaitForText("Completed: move limit reached");
            yield return WaitForText("Plies: 12 (total 12)");
            Click("Shutdown");
            yield return WaitForText("| Offline |");
            Click("Initialize");
            yield return WaitForText("| Ready |");
            Click("Shutdown");
            yield return WaitForText("| Offline |");
        }

        private static void Click(string label)
        {
            var button = UnityEngine.Object.FindObjectsByType<Button>()
                .Single(item => item.GetComponentInChildren<Text>().text == label);
            button.onClick.Invoke();
        }

        private static InputField Input(string hint)
        {
            return UnityEngine.Object.FindObjectsByType<InputField>()
                .Single(item => item.placeholder.GetComponent<Text>().text == hint);
        }

        private static IEnumerator WaitForText(string text)
        {
            float deadline = Time.realtimeSinceStartup + 30;
            while (!UnityEngine.Object.FindObjectsByType<Text>().Any(item => item.text.Contains(text)))
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("Timed out waiting for UI text: " + text);
                yield return null;
            }
        }
    }
}
