using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StockFishChess.Chess.Tests
{
    public sealed class MatchInterstitialAdsLifecycleTests
    {
        [UnityTest]
        public IEnumerator StoppingPlayModeWithLoadedInterstitialDoesNotLeaveSdkObjects()
        {
            yield return new EnterPlayMode();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/ChessGame.unity", new LoadSceneParameters(LoadSceneMode.Single));
            var app = Object.FindAnyObjectByType<ChessApplication>();
            Assert.That(app, Is.Not.Null);
            object ads = typeof(ChessApplication).GetField("matchAds", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app);
            FieldInfo loadedAd = ads.GetType().GetField("ad", BindingFlags.Instance | BindingFlags.NonPublic);
            var executor = System.Type.GetType("GoogleMobileAds.Common.MobileAdsEventExecutor, GoogleMobileAds.Common", true);
            executor.GetMethod("Initialize").Invoke(null, null);
            ads.GetType().GetMethod("Load", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ads, null);
            double deadline = Time.realtimeSinceStartupAsDouble + 5;
            while (loadedAd.GetValue(ads) == null && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(loadedAd.GetValue(ads), Is.Not.Null, "Load an Editor test ad even when the test runner uses batch mode.");
            yield return new ExitPlayMode();
            Assert.That(GameObject.Find("AdBehaviour"), Is.Null);
        }
    }
}
