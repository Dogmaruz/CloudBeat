#if UNITY_EDITOR || CLOUDBEAT_YANDEX_DEMO || CLOUDBEAT_YANDEX_RELEASE
using System;
using CloudBeat.Game;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace RadioArchipelago.UI
{
    // The local card is a separate placement. It can replace an unavailable
    // impression, never a skipped ad or a rejected SDK reward.
    internal sealed class CloudAdBreaks : IRadioAds
    {
        private readonly IslandRun game;
        private readonly CanvasGroup behind;
        private readonly SorcererHouseAd house;
        private readonly ICloudAdNetwork network;
        private Action<bool> pending;
        private bool disposed, reward, oldAudio, oldInput, oldRaycasts;
        private float oldScale;
        private int request;

        internal CloudAdBreaks(Canvas canvas, RectTransform safeArea, TMP_FontAsset font, IslandRun game,
            bool english, ICloudAdNetwork network)
        {
            this.game=game;
            this.network=network;
            if(!safeArea.TryGetComponent(out behind))
                behind=safeArea.gameObject.AddComponent<CanvasGroup>();
            house=SorcererHouseAd.Create(canvas,safeArea,font,english);
        }

        public bool IsShowing => pending!=null;
        public bool SupportsBanner => false;
        public void SetBannerVisible(bool visible) { }
        public bool SupportsReward(RewardPlacement placement) => placement==RewardPlacement.Revive;
        public bool IsRewardReady(RewardPlacement placement) => !disposed && SupportsReward(placement);

        public bool TryShowRewarded(RewardPlacement placement, Action<bool> finished)
        {
            if(!IsRewardReady(placement) || !game.CanRevive) return false;
            return Begin(true,finished);
        }

        public bool TryShowInterstitial(Action finished)
        {
            if(game.Phase!=RunPhase.Results || game.Endless || !game.WinSequence) return false;
            return Begin(false,_=>finished());
        }

        private bool Begin(bool forReward, Action<bool> finished)
        {
            if(disposed || IsShowing || finished==null) return false;
            pending=finished;
            reward=forReward;
            int current=++request;
            oldScale=Time.timeScale;
            oldAudio=AudioListener.pause;
            oldInput=behind.interactable;
            oldRaycasts=behind.blocksRaycasts;
            game.SetAdPause(true);
            Time.timeScale=0;
            AudioListener.pause=true;
            behind.interactable=behind.blocksRaycasts=false;
            if(EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            // Recheck even for a cached ad. Never switch providers during a show.
            if(network==null || !network.IsOnline() || !network.TryShow(forReward,result=>Resolve(current,result)))
                Resolve(current,CloudAdResult.Unavailable);
            return true;
        }

        private void Resolve(int current, CloudAdResult result)
        {
            if(disposed || !IsShowing || current!=request || house.IsShowing) return;
            if(result!=CloudAdResult.Unavailable) { Finish(result==CloudAdResult.Rewarded); return; }
            try
            {
                house.Show(reward,earned=>{ if(current==request) Finish(earned); });
                Debug.Log(reward ? "Cloud Beat house revive shown" : "Cloud Beat house transition shown");
            }
            catch(Exception e)
            {
                Debug.LogWarning("Cloud Beat house ad unavailable: "+e.Message);
                Finish(false);
            }
        }

        private void Finish(bool earned)
        {
            var callback=pending;
            if(callback==null) return;
            if(reward && !disposed) Debug.Log("Cloud Beat revive earned: "+earned);
            pending=null;
            if(behind) { behind.interactable=oldInput; behind.blocksRaycasts=oldRaycasts; }
            Time.timeScale=oldScale;
            AudioListener.pause=oldAudio;
            if(game) game.SetAdPause(false);
            if(!disposed && game) callback(earned && reward);
        }

        internal void Tick()
        {
            if(house && house.IsShowing)
            {
                if(Keyboard.current?.escapeKey.wasPressedThisFrame==true) house.CloseEarly();
                return;
            }
            network?.Tick();
        }

        public void Dispose()
        {
            if(disposed) return;
            disposed=true;
            Finish(false);
            if(house) house.Dispose();
            network?.Dispose();
        }
    }

    internal enum CloudAdResult { Unavailable, Dismissed, Rewarded }
    internal interface ICloudAdNetwork : IDisposable
    {
        bool IsOnline();
        void Tick();
        bool TryShow(bool rewarded, Action<CloudAdResult> finished);
    }

#if UNITY_EDITOR
    public sealed partial class RadioMenuPresenter
    {
        // Simulate a ready ad behind a VPN that keeps VALIDATED as its uplink changes.
        sealed class CachedAds : ICloudAdNetwork
        {
            public bool uplink=true;
            public int shows;
            public bool IsOnline() => CloudAdRoute.HasInternet(true,true,uplink);
            public bool TryShow(bool rewarded, Action<CloudAdResult> finished)
            {
                shows++;
                finished(CloudAdResult.Dismissed);
                return true;
            }
            public void Tick() { }
            public void Dispose() { }
        }
        readonly CachedAds ReviewNetwork=new CachedAds();
        public void SetReviewUplink(bool value) => ReviewNetwork.uplink=value;
        public int ReviewNetworkShows => ReviewNetwork.shows;
    }
#endif
}
#endif
