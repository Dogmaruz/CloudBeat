#if UNITY_EDITOR || CLOUDBEAT_YANDEX_DEMO || CLOUDBEAT_YANDEX_RELEASE
using UnityEngine;

namespace RadioArchipelago.UI
{
    public static class CloudAdRoute
    {
        // A persistent VPN can retain VALIDATED after losing its last underlying network.
        public static bool HasInternet(bool validated, bool vpn, bool hasUplink) =>
            validated && (!vpn || hasUplink);

#if UNITY_ANDROID && !UNITY_EDITOR
        static bool HasUplink(AndroidJavaObject caps)
        {
            const int Cellular=0, Wifi=1, Bluetooth=2, Ethernet=3, Usb=8, Satellite=10;
            return caps.Call<bool>("hasTransport",Wifi) || caps.Call<bool>("hasTransport",Cellular)
                || caps.Call<bool>("hasTransport",Ethernet) || caps.Call<bool>("hasTransport",Bluetooth)
                || caps.Call<bool>("hasTransport",Usb) || caps.Call<bool>("hasTransport",Satellite);
        }

        internal static bool IsOnline()
        {
            const int Validated=16, Vpn=4;
            try
            {
                var activity=UnityEngine.Android.AndroidApplication.currentActivity;
                if(activity==null) return false;
                using var manager=activity.Call<AndroidJavaObject>("getSystemService","connectivity");
                if(manager==null) return false;
                using var active=manager.Call<AndroidJavaObject>("getActiveNetwork");
                if(active==null) return false;
                using var caps=manager.Call<AndroidJavaObject>("getNetworkCapabilities",active);
                if(caps==null) return false;
                bool validated=caps.Call<bool>("hasCapability",Validated);
                bool vpn=caps.Call<bool>("hasTransport",Vpn);
                return HasInternet(validated,vpn,validated && vpn && HasUplink(caps));
            }
            catch(AndroidJavaException)
            {
                // If Android cannot confirm a route, the local card is still available.
                return false;
            }
        }
#endif
    }
}
#endif
