using System;
using System.Threading.Tasks;
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
using UnityEngine;

namespace StockFishChess.Chess
{
    internal sealed class MatchInterstitialAds : IDisposable
    {
        private const string PreferenceKey = "Chess.MatchAds.MatchesUntilAd.v1";
        private const string AndroidTestAdUnit = "ca-app-pub-3940256099942544/1033173712";
        private const string IosTestAdUnit = "ca-app-pub-3940256099942544/4411468910";
        private static Task initialization;
        private readonly MatchAdSchedule schedule;
        private readonly Action beforeShow;
        private readonly string adUnitId;
        private InterstitialAd ad;
        private bool initialized, loading, disposed;
        private double loadedAt, retryAt;
        public bool IsShowing { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetInitialization() => initialization = null;

        internal MatchInterstitialAds(Action beforeShow, string productionAdUnitId)
        {
            this.beforeShow = beforeShow;
            adUnitId = !Application.isEditor && !string.IsNullOrWhiteSpace(productionAdUnitId)
                ? productionAdUnitId.Trim()
                : Application.platform == RuntimePlatform.IPhonePlayer ? IosTestAdUnit : AndroidTestAdUnit;
            int remaining = 3;
            try { remaining = Mathf.Clamp(PlayerPrefs.GetInt(PreferenceKey, 3), 0, 3); }
            catch (Exception ex) { Debug.LogWarning("Could not read the match ad schedule: " + ex.Message); }
            schedule = new MatchAdSchedule(remaining);
        }

        internal async void Initialize()
        {
            if (Application.isBatchMode || (!Application.isEditor && Application.platform != RuntimePlatform.Android && Application.platform != RuntimePlatform.IPhonePlayer)) return;
            try
            {
                if (initialization == null)
                {
                    var completion = new TaskCompletionSource<bool>();
                    initialization = completion.Task;
                    try { MobileAds.Initialize(_ => completion.TrySetResult(true)); }
                    catch (Exception ex) { completion.TrySetException(ex); }
                }
                await initialization;
                if (disposed) return;
                initialized = true;
                Load();
            }
            catch (Exception ex) { Debug.LogWarning("Interstitial initialization failed: " + ex.Message); }
        }

        internal void SessionChanged(GameSession session)
        {
            if (disposed || !schedule.Observe(session.Game, session.State, Time.realtimeSinceStartupAsDouble)) return;
            SaveSchedule();
            if (!schedule.AdDue || IsShowing) return;
            try
            {
                if (ad == null || Time.realtimeSinceStartupAsDouble - loadedAt >= 55 * 60 || !ad.CanShowAd()) return;
                IsShowing = true;
                beforeShow();
                ad.Show();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Interstitial could not be shown: " + ex.Message);
                ReleaseAd();
            }
        }

        internal void Tick()
        {
            if (disposed || !initialized || loading || IsShowing) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if ((ad == null && now >= retryAt) || (ad != null && now - loadedAt >= 55 * 60)) Load();
        }

        private void Load()
        {
            if (disposed || loading || IsShowing) return;
            ReleaseAd();
            loading = true;
            try
            {
                InterstitialAd.Load(adUnitId, new AdRequest(), (loaded, error) => MobileAdsEventExecutor.ExecuteInUpdate(() =>
                {
                    loading = false;
                    if (disposed) { loaded?.Destroy(); return; }
                    if (error != null || loaded == null)
                    {
                        loaded?.Destroy();
                        retryAt = Time.realtimeSinceStartupAsDouble + 30;
                        Debug.LogWarning("Interstitial could not be loaded: " + error);
                        return;
                    }
                    ad = loaded;
                    loadedAt = Time.realtimeSinceStartupAsDouble;
                    ad.OnAdFullScreenContentOpened += () => MobileAdsEventExecutor.ExecuteInUpdate(() =>
                    {
                        if (!disposed && ad == loaded) AdOpened();
                    });
                    ad.OnAdFullScreenContentClosed += () => MobileAdsEventExecutor.ExecuteInUpdate(() =>
                    {
                        if (!disposed && ad == loaded) ReleaseAd();
                    });
                    ad.OnAdFullScreenContentFailed += errorInfo => MobileAdsEventExecutor.ExecuteInUpdate(() =>
                    {
                        if (disposed || ad != loaded) return;
                        Debug.LogWarning("Interstitial failed to open: " + errorInfo);
                        ReleaseAd();
                    });
                }));
            }
            catch (Exception ex)
            {
                loading = false;
                retryAt = Time.realtimeSinceStartupAsDouble + 30;
                Debug.LogWarning("Interstitial could not be loaded: " + ex.Message);
            }
        }

        private void AdOpened()
        {
            if (disposed) return;
            schedule.AdShown();
            SaveSchedule();
        }

        private void SaveSchedule()
        {
            try { PlayerPrefs.SetInt(PreferenceKey, schedule.MatchesUntilAd); PlayerPrefs.Save(); }
            catch (Exception ex) { Debug.LogWarning("Could not save the match ad schedule: " + ex.Message); }
        }

        private void ReleaseAd()
        {
            IsShowing = false;
            InterstitialAd previous = ad;
            ad = null;
            previous?.Destroy();
            retryAt = Time.realtimeSinceStartupAsDouble + 1;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            ReleaseAd();
        }
    }
}
