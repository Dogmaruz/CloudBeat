/*
 * This file is a part of the Yandex Advertising Network
 *
 * Version for Android (C) 2023 YANDEX
 *
 * You may not use this file except in compliance with the License.
 * You may obtain a copy of the License at https://legal.yandex.com/partner_ch/
 */

using System;
using System.Threading;
using YandexMobileAds.Base;
using YandexMobileAds.Common;
using UnityEngine;

namespace YandexMobileAds.Platforms.Android
{
    internal class RewardedAdClient : AndroidJavaProxy, IRewardedAdClient
    {

        public const string UnityRewardedAdListenerClassName =
            "com.yandex.mobile.ads.unity.wrapper.rewarded.UnityRewardedAdListener";

        public event EventHandler<EventArgs> OnAdClicked;
        public event EventHandler<EventArgs> OnAdShown;
        public event EventHandler<EventArgs> OnAdDismissed;
        public event EventHandler<ImpressionData> OnAdImpression;
        public event EventHandler<AdFailureEventArgs> OnAdFailedToShow;
        public event EventHandler<Reward> OnRewarded;

        private AndroidJavaObject _rewarded;
        private readonly AdInfo _adInfo;
        private const string GuardClass = "com.dogmaruz.cloudbeat.RewardedPresentationGuard";
        private static int nextPresentation;
        private int presentation;

        public RewardedAdClient(AndroidJavaObject rewarded) : base(UnityRewardedAdListenerClassName)
        {
            if (rewarded == null)
            {
                return;
            }

            this._rewarded = rewarded;

            AndroidJavaObject adInfoObject = NativeApi.GetInfo(rewarded);
            if (adInfoObject != null)
            {

                this._adInfo = AdInfoFactory.CreateAdInfo(adInfoObject);
            }

            NativeApi.SetUnityRewardedAdListener(rewarded, this);
        }

        public AdInfo GetInfo()
        {
            return this._adInfo;
        }

        public void Show()
        {
            if (_rewarded == null)
            {
                return;
            }

            using var activity = Utils.GetCurrentActivity();
            StopPresentationGuard();
            var request = Interlocked.Increment(ref nextPresentation);
            Volatile.Write(ref presentation, request);
            try
            {
                using var guard = new AndroidJavaClass(GuardClass);
                guard.CallStatic("arm", activity, request, new PresentationTimeout(this, request));
                NativeApi.Show(_rewarded, activity);
            }
            catch
            {
                StopPresentationGuard();
                throw;
            }
        }

        public void Destroy()
        {
            StopPresentationGuard();
            this.OnAdClicked = null;
            this.OnAdShown = null;
            this.OnAdDismissed = null;
            this.OnAdImpression = null;
            this.OnAdFailedToShow = null;
            this.OnRewarded = null;

            if (_rewarded == null)
            {
                return;
            }

            NativeApi.DestroyRewardedAd(_rewarded);
        }

        #region  UnityRewardedAdListener implementation
#pragma warning disable IDE1006

        public void onAdShown()
        {
            if (this.OnAdShown != null)
            {
                this.OnAdShown(this, EventArgs.Empty);
            }
        }

        public void onAdFailedToShow(string errorDescription)
        {
            StopPresentationGuard();
            if (this.OnAdFailedToShow != null)
            {
                AdFailureEventArgs args = new AdFailureEventArgs()
                {
                    Message = errorDescription
                };
                this.OnAdFailedToShow(this, args);
            }
        }

        public void onAdDismissed()
        {
            StopPresentationGuard();
            if (this.OnAdDismissed != null)
            {
                this.OnAdDismissed(this, EventArgs.Empty);
            }
        }

        public void onAdClicked()
        {
            if (this.OnAdClicked != null)
            {
                this.OnAdClicked(this, EventArgs.Empty);
            }
        }

        public void onAdImpression(string rawImpressionData)
        {
            SignalPresentationGuard("markImpression", Volatile.Read(ref presentation));
            if (this.OnAdImpression != null)
            {
                ImpressionData impressionData = new ImpressionData(rawImpressionData);
                this.OnAdImpression(this, impressionData);
            }
        }

        public void onRewarded(int amount, string type)
        {
            if (this.OnRewarded != null)
            {
                Reward reward = new Reward(amount, type);
                this.OnRewarded(this, reward);
            }
        }
#pragma warning restore IDE1006
        #endregion

        private void StopPresentationGuard() =>
            SignalPresentationGuard("disarm", Interlocked.Exchange(ref presentation, 0));

        private static void SignalPresentationGuard(string operation, int request)
        {
            if (request == 0) return;
            using var guard = new AndroidJavaClass(GuardClass);
            guard.CallStatic(operation, request);
        }

        private void ReturnAfterTimeout(int request)
        {
            if (Interlocked.CompareExchange(ref presentation, 0, request) == request)
                OnAdDismissed?.Invoke(this, EventArgs.Empty);
        }

        private sealed class PresentationTimeout : AndroidJavaProxy
        {
            private readonly RewardedAdClient client;
            private readonly int request;

            public PresentationTimeout(RewardedAdClient client, int request)
                : base(GuardClass + "$TimeoutListener")
            {
                this.client = client;
                this.request = request;
            }

            // The fullscreen SDK Activity can pause Unity, so this signal starts on Android's UI thread.
            [UnityEngine.Scripting.Preserve]
            public void onTimeout() => client.ReturnAfterTimeout(request);
        }

        private static class NativeApi
        {
            public static void SetUnityRewardedAdListener(AndroidJavaObject rewardedAd, object listener)
            {
                rewardedAd.Call("setUnityRewardedAdListener", listener);
            }

            public static void ClearUnityRewardedListener(AndroidJavaObject rewardedAd)
            {
                rewardedAd.Call("clearUnityRewardedAdListener");
            }

            public static AndroidJavaObject GetInfo(AndroidJavaObject rewardedAd)
            {
                return rewardedAd.Call<AndroidJavaObject>("getAdInfo");
            }

            public static void Show(AndroidJavaObject rewardedAd, AndroidJavaObject activity)
            {
                rewardedAd.Call("show", activity);
            }

            public static void DestroyRewardedAd(AndroidJavaObject rewardedAd)
            {
                rewardedAd.Call("destroyRewardedAd");
            }
        }
    }
}
