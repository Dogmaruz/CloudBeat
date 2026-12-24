#requires -Version 7.0
<#
.SYNOPSIS
Compile the actual Android provider in both modes against recording test doubles.
No device, ad request, network connection or signing key is used.
#>
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$ui = Join-Path $PSScriptRoot '../../CloudBeat/Assets/RadioArchipelago/Runtime/UI'
$provider = Get-Content -LiteralPath "$ui/CloudYandexAds.cs" -Raw
$breaks = Get-Content -LiteralPath "$ui/CloudAdBreaks.cs" -Raw
$contract = [regex]::Match($breaks, '(?s)internal enum CloudAdResult.*?internal interface ICloudAdNetwork.*?\n    }').Value
if (!$contract) { throw 'Check the ICloudAdNetwork contract' }
$fixture = @'
namespace UnityEngine {
    public static class Application { public static bool isFocused=true; }
    public static class Time {
        public static double realtimeSinceStartupAsDouble;
        public static int frameCount;
        public static float unscaledDeltaTime=.25f;
    }
    public static class Mathf { public static float Min(float a,float b)=>Math.Min(a,b); }
    public static class Debug {
        public static void Log(string message) {}
        public static void LogWarning(string message) { throw new Exception(message); }
    }
    public sealed class AndroidJavaClass : IDisposable {
        public AndroidJavaClass(string name) {
            if(name!="com.yandex.mobile.ads.common.YandexAds") throw new Exception(name);
        }
        public void CallStatic(string method, bool value) {
            if(method!="setAppAdAnalyticsReporting" || value) throw new Exception(method);
            YandexAds.reportingOff=true;
        }
        public void Dispose() {}
    }
}
namespace YandexMobileAds.Base {
    public class AdFailureEventArgs : EventArgs {}
    public class Reward : EventArgs {}
    public class AdRequest {
        public string id;
        public AdRequest(string unit) { id=unit; }
    }
}
namespace YandexMobileAds {
    public static class YandexAds {
        public static bool child,consentOff,locationOff,reportingOff;
        public static void SetAgeRestricted(bool active) => child=active;
        public static void SetUserConsent(bool consent) => consentOff=!consent;
        public static void SetLocationTracking(bool active) => locationOff=!active;
        public static void CheckSettings(){
            if(!child || !consentOff || !locationOff || !reportingOff) throw new Exception("Privacy must precede loaders");
        }
    }
    public class Interstitial {
        public event EventHandler OnAdShown, OnAdDismissed;
        public event EventHandler<AdFailureEventArgs> OnAdFailedToShow;
        public int shows;
        public void Show(){ shows++; OnAdShown?.Invoke(this,EventArgs.Empty); }
        public void Dismiss()=>OnAdDismissed?.Invoke(this,EventArgs.Empty);
        public void Fail()=>OnAdFailedToShow?.Invoke(this,new AdFailureEventArgs());
        public void Destroy() {}
    }
    public sealed class RewardedAd : Interstitial {
        public event EventHandler<Reward> OnRewarded;
        public void Earn()=>OnRewarded?.Invoke(this,new Reward());
    }
    public class Loader<T> where T:Interstitial,new() {
        public static string unit;
        public static T current;
        public Loader(){ YandexAds.CheckSettings(); }
        public void LoadAd(AdRequest request,Action<T> loaded,Action<object> failed){
            unit=request.id; current=new T(); loaded(current);
        }
        public void CancelLoading() {}
    }
    public class RewardedAdLoader : Loader<RewardedAd> {}
    public class InterstitialAdLoader : Loader<Interstitial> {}
}
namespace RadioArchipelago.UI {
    static class CloudAdRoute {
        public static bool online;
        public static bool IsOnline()=>online;
    }
    public static class Check {
        static void Expect(bool value,string message){ if(!value) throw new Exception(message); }
        public static void Run(string between,string revive){
            using var provider=new CloudYandexAds();
            provider.Tick();
            Expect(RewardedAdLoader.current==null && InterstitialAdLoader.current==null,"Offline preload");
            CloudAdRoute.online=true;
            Time.realtimeSinceStartupAsDouble=2;
            provider.Tick();
            Expect(InterstitialAdLoader.unit==between && RewardedAdLoader.unit==revive,"Incorrect ad placement");
            int calls=0;
            CloudAdResult result=CloudAdResult.Unavailable;
            void Done(CloudAdResult value){ calls++; result=value; }
            var video=RewardedAdLoader.current;
            var ad=InterstitialAdLoader.current;
            Expect(provider.TryShow(true,Done) && video.shows==1 && ad.shows==0,"Wrong reward");
            Expect(!provider.TryShow(false,Done),"Overlapping ad");
            video.Dismiss(); provider.Tick();
            Expect(calls==0,"Dismissal race");
            video.Earn(); video.Earn(); provider.Tick();
            video.Dismiss(); provider.Tick();
            Expect(calls==1 && result==CloudAdResult.Rewarded,"Reward must be delivered exactly once");
            Expect(provider.TryShow(false,Done) && ad.shows==1,"Wrong interstitial");
            ad.Dismiss(); provider.Tick();
            Expect(calls==2 && result==CloudAdResult.Dismissed,"Interstitial must not reward");
            Time.realtimeSinceStartupAsDouble+=2; provider.Tick();
            Expect(provider.TryShow(true,Done),"Second attempt unavailable");
            RewardedAdLoader.current.Dismiss(); Time.frameCount+=3; provider.Tick();
            Expect(calls==3 && result==CloudAdResult.Dismissed,"Early close must not reward");
            provider.Dispose();
            Expect(!provider.TryShow(false,Done),"Disposed provider accepted an ad");
        }
    }
}
'@
foreach($mode in 'Demo','Release'){
    $scope = 'AdCheck' + $mode + [Guid]::NewGuid().ToString('N')
    $source = "#define UNITY_ANDROID`n#define CLOUDBEAT_YANDEX_$($mode.ToUpperInvariant())`nnamespace $scope {`n" +
        $provider + "`nnamespace RadioArchipelago.UI { $contract }`n" + $fixture + "`n}"
    $types = Add-Type -TypeDefinition $source -PassThru
    $check = $types | Where-Object FullName -eq "$scope.RadioArchipelago.UI.Check"
    if ($mode -eq 'Release') { $check::Run('R-M-20733122-1','R-M-20733122-2') }
    else { $check::Run('demo-interstitial-yandex','demo-rewarded-yandex') }
    "PASS $mode — privacy before load, offline, placement routing, duplicate callbacks and early dismissal"
}
