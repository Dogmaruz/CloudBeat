#if CLOUDBEAT_YANDEX_DEMO && CLOUDBEAT_YANDEX_RELEASE
#error Select exactly one Yandex ad mode.
#endif
#if UNITY_ANDROID && (CLOUDBEAT_YANDEX_DEMO || CLOUDBEAT_YANDEX_RELEASE) && !UNITY_EDITOR
using System;
using UnityEngine;
using YandexMobileAds;
using YandexMobileAds.Base;

namespace RadioArchipelago.UI
{
    // Both APKs have the same package name. Select placements at compile time.
    internal sealed class CloudYandexAds : ICloudAdNetwork
    {
#if CLOUDBEAT_YANDEX_RELEASE
        const string Revive="R-M-20733122-2", Between="R-M-20733122-1";
        const string LogPrefix="Cloud Beat Yandex release ";
#else
        const string Revive="demo-rewarded-yandex", Between="demo-interstitial-yandex";
        const string LogPrefix="Cloud Beat Yandex demo ";
#endif
        const double Retry=30, Expire=45*60;
        RewardedAdLoader reviveLoader;
        InterstitialAdLoader transitionLoader;
        RewardedAd revive;
        Interstitial transition;
        double loadReviveAt, loadTransitionAt, reviveExpiry, transitionExpiry, nextPoll;
        Action<CloudAdResult> done;
        bool disposed, forReward, earned, dismissed, shown, failed;
        float waiting;
        int dismissedFrame;

        internal CloudYandexAds()
        {
            try
            {
                // Manifest opts out of automatic initialization. Apply privacy
                // settings before constructing either loader or requesting ads.
                YandexAds.SetAgeRestricted(true);
                YandexAds.SetUserConsent(false);
                YandexAds.SetLocationTracking(false);
                // The Unity Lite bridge does not expose this Android SDK setting.
                // Do not automatically report app sessions to AppMetrica via Ads.
                using(var androidAds=new AndroidJavaClass("com.yandex.mobile.ads.common.YandexAds"))
                    androidAds.CallStatic("setAppAdAnalyticsReporting",false);
                reviveLoader=new RewardedAdLoader();
                transitionLoader=new InterstitialAdLoader();
            }
            catch(Exception e)
            {
                Debug.LogWarning("Cloud Beat Yandex SDK unavailable: "+e.Message);
                Dispose();
            }
        }

        bool? lastOnline;
        public bool IsOnline()
        {
            bool online=CloudAdRoute.IsOnline();
            if(lastOnline!=online)
                Debug.Log(online ? "Cloud Beat ads: online" : "Cloud Beat ads: offline");
            lastOnline=online;
            return online;
        }

        public void Tick()
        {
            if(disposed || !Application.isFocused) return;
            if(done!=null)
            {
                // The native activity may pause Unity. Only count foreground
                // time and finish on the game thread after native dismissal.
                waiting+=Mathf.Min(.25f,Time.unscaledDeltaTime);
                if(dismissed && (!forReward || earned || Time.frameCount>dismissedFrame+2))
                    Complete(earned ? CloudAdResult.Rewarded : CloudAdResult.Dismissed);
                else if(failed || (!shown && waiting>12) || waiting>150)
                    Complete(shown ? CloudAdResult.Dismissed : CloudAdResult.Unavailable);
                return;
            }
            double now=Time.realtimeSinceStartupAsDouble;
            if(now<nextPoll) return;
            nextPoll=now+1;
            if(revive!=null && now>=reviveExpiry) DropRevive();
            if(transition!=null && now>=transitionExpiry) DropTransition();
            if((revive!=null || now<loadReviveAt) && (transition!=null || now<loadTransitionAt)) return;
            if(!IsOnline()) return;
            if(revive==null && now>=loadReviveAt)
            {
                loadReviveAt=double.PositiveInfinity;
                try { reviveLoader.LoadAd(new AdRequest(Revive),ad=>
                {
                    if(disposed) {ad.Destroy();return;}
                    revive=ad;
                    reviveExpiry=Time.realtimeSinceStartupAsDouble+Expire;
                    ad.OnAdShown+=Shown;
                    ad.OnAdDismissed+=Dismissed;
                    ad.OnAdFailedToShow+=Failed;
                    ad.OnRewarded+=Rewarded;
                    Debug.Log(LogPrefix+"revive ready");
                },_=>{
                    loadReviveAt=Time.realtimeSinceStartupAsDouble+Retry;
                    Debug.LogWarning(LogPrefix+"revive unavailable, retrying in 30s");
                }); }
                catch(Exception e) { loadReviveAt=now+Retry; Debug.LogWarning(e.Message); }
            }
            if(transition==null && now>=loadTransitionAt)
            {
                loadTransitionAt=double.PositiveInfinity;
                try { transitionLoader.LoadAd(new AdRequest(Between),ad=>
                {
                    if(disposed) {ad.Destroy();return;}
                    transition=ad;
                    transitionExpiry=Time.realtimeSinceStartupAsDouble+Expire;
                    ad.OnAdShown+=Shown;
                    ad.OnAdDismissed+=Dismissed;
                    ad.OnAdFailedToShow+=Failed;
                    Debug.Log(LogPrefix+"transition ready");
                },_=>{
                    loadTransitionAt=Time.realtimeSinceStartupAsDouble+Retry;
                    Debug.LogWarning(LogPrefix+"transition unavailable, retrying in 30s");
                }); }
                catch(Exception e) { loadTransitionAt=now+Retry; Debug.LogWarning(e.Message); }
            }
        }

        public bool TryShow(bool rewarded,Action<CloudAdResult> finished)
        {
            if(disposed || done!=null) return false;
            double now=Time.realtimeSinceStartupAsDouble;
            if(rewarded ? revive==null || now>=reviveExpiry : transition==null || now>=transitionExpiry) return false;
            forReward=rewarded;
            earned=shown=dismissed=failed=false;
            waiting=0;
            done=finished;
            try { if(forReward) revive.Show(); else transition.Show(); }
            catch(Exception e) { failed=true; Debug.LogWarning("Cloud Beat Yandex show: "+e.Message); }
            return true;
        }

        bool Current(object sender) => done!=null && ReferenceEquals(sender,forReward ? (object)revive : transition);
        void Shown(object sender,EventArgs args)
        {
            if(!Current(sender)) return;
            shown=true;
            Debug.Log(forReward ? LogPrefix+"revive shown" : LogPrefix+"transition shown");
        }
        void Dismissed(object sender,EventArgs args)
        {
            if(!Current(sender)) return;
            dismissed=true;
            dismissedFrame=Time.frameCount;
        }
        void Failed(object sender,AdFailureEventArgs args) { if(Current(sender)) failed=true; }
        void Rewarded(object sender,Reward value) { if(forReward && Current(sender)) earned=true; }
        void Complete(CloudAdResult result)
        {
            Debug.Log(LogPrefix+"result: "+result);
            var cb=done;
            done=null;
            try { if(forReward) DropRevive(); else DropTransition(); }
            finally { cb(result); }
        }
        void DropRevive()
        {
            var ad=revive; revive=null;
            if(ad==null) return;
            loadReviveAt=Time.realtimeSinceStartupAsDouble+(failed ? Retry : 0);
            ad.OnAdShown-=Shown;
            ad.OnAdDismissed-=Dismissed;
            ad.OnAdFailedToShow-=Failed;
            ad.OnRewarded-=Rewarded;
            ad.Destroy();
        }
        void DropTransition()
        {
            var ad=transition; transition=null;
            if(ad==null) return;
            loadTransitionAt=Time.realtimeSinceStartupAsDouble+(failed ? Retry : 0);
            ad.OnAdShown-=Shown;
            ad.OnAdDismissed-=Dismissed;
            ad.OnAdFailedToShow-=Failed;
            ad.Destroy();
        }
        public void Dispose()
        {
            if(disposed) return;
            disposed=true; done=null;
            try { reviveLoader?.CancelLoading(); transitionLoader?.CancelLoading(); DropRevive(); DropTransition(); }
            catch(Exception e) { Debug.LogWarning("Cloud Beat Yandex cleanup: "+e.Message); }
        }
    }
}
#endif
