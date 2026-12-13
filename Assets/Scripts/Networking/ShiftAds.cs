using System;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
#endif

namespace HaulBots.Networking
{
    // Google demo units only. Never substitute production IDs in exam builds.
    internal static class ShiftAds
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        internal static bool Supported => true;
        private const string BannerId = "ca-app-pub-3940256099942544/6300978111";
        private const string RewardId = "ca-app-pub-3940256099942544/5224354917";
        private static bool initializing, ready;

        private static bool EnsureReady()
        {
            if (!initializing)
            {
                initializing = true;
                try
                {
                    MobileAds.SetRequestConfiguration(new RequestConfiguration
                    {
                        AgeRestrictedTreatment = AgeRestrictedTreatment.Teen,
                        MaxAdContentRating = MaxAdContentRating.G
                    });
                    MobileAds.Initialize(status => MobileAdsEventExecutor.ExecuteInUpdate(() => ready = status != null));
                }
                catch (Exception ex) { Debug.LogWarning(ex.Message); }
            }
            return ready;
        }
#else
        internal static bool Supported => false;
#endif

        internal sealed class MenuBanner : IDisposable
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            private BannerView view;
            private float height, retryAt;

            public float Update(bool visible)
            {
                if (!visible || Application.internetReachability == NetworkReachability.NotReachable) { Dispose(); return 0; }
                if (!EnsureReady() || Time.realtimeSinceStartup < retryAt) return 0;
                if (view == null)
                {
                    try
                    {
                        float scale = MobileAds.Utils.GetDeviceScale();
                        if (Screen.safeArea.width < 320 * scale || Screen.safeArea.height < 260 * scale) return 0;
                        height = Mathf.Ceil(60 * scale);
                        var current = view = new BannerView(BannerId, AdSize.Banner, AdPosition.Bottom);
                        current.OnBannerAdLoadFailed += error => MobileAdsEventExecutor.ExecuteInUpdate(() =>
                        {
                            if (view != current) return;
                            Dispose();
                            retryAt = Time.realtimeSinceStartup + 60;
                        });
                        current.LoadAd(new AdRequest());
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning(ex.Message);
                        Dispose();
                        retryAt = Time.realtimeSinceStartup + 60;
                    }
                }
                return height;
            }

            public void Dispose()
            {
                view?.Destroy();
                view = null;
                height = 0;
            }
#else
            public float Update(bool visible) => 0;
            public void Dispose() { }
#endif
        }

        // Each offer belongs to one result screen. Ignore stale callbacks after leaving it.
        internal sealed class Offer : IDisposable
        {
            public bool Available { get; private set; }
            public bool Showing { get; private set; }
            public bool Failed { get; private set; }
#if UNITY_ANDROID && !UNITY_EDITOR
            private RewardedAd ad;
            private bool requested, disposed;
            private float startedAt = -1;

            public void Prepare()
            {
                if (disposed || Failed || Available || Showing) return;
                if (Application.internetReachability == NetworkReachability.NotReachable) { Failed = true; return; }
                if (startedAt < 0) startedAt = Time.realtimeSinceStartup;
                if (Time.realtimeSinceStartup - startedAt > 20) { Failed = true; return; }
                if (requested || !EnsureReady()) return;
                requested = true;
                try
                {
                    RewardedAd.Load(RewardId, new AdRequest(), (loaded, error) =>
                        MobileAdsEventExecutor.ExecuteInUpdate(() =>
                        {
                            if (disposed || Failed || error != null || loaded == null)
                            {
                                loaded?.Destroy();
                                Failed = true;
                                return;
                            }
                            ad = loaded;
                            Available = true;
                        }));
                }
                catch (Exception ex) { Debug.LogWarning(ex.Message); Failed = true; }
            }

            public void Show(Action earned)
            {
                if (!Available || disposed || Showing) return;
                Available = false;
                Showing = true;
                bool paid = false;
                void Finish()
                {
                    if (disposed) return;
                    Showing = false;
                    Failed = !paid;
                    Dispose();
                }
                try
                {
                    if (!ad.CanShowAd()) { Finish(); return; }
                    ad.OnAdFullScreenContentFailed += error => MobileAdsEventExecutor.ExecuteInUpdate(Finish);
                    ad.OnAdFullScreenContentClosed += () => MobileAdsEventExecutor.ExecuteInUpdate(Finish);
                    ad.Show(reward => MobileAdsEventExecutor.ExecuteInUpdate(() =>
                    {
                        if (disposed || paid) return;
                        paid = true;
                        earned();
                    }));
                }
                catch (Exception ex) { Debug.LogWarning(ex.Message); Finish(); }
            }

            public void Dispose()
            {
                disposed = true;
                Available = false;
                ad?.Destroy();
                ad = null;
            }
#else
            public void Prepare() { }
            public void Show(Action earned) { }
            public void Dispose() { }
#endif
        }
    }
}
