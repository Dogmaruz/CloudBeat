using System.Collections;
using System.Linq;
using CloudBeat.Game;
using RadioArchipelago.UI;
using UnityEngine;
using UnityEngine.UI;

namespace RadioArchipelago.Editor
{
    public static partial class MobileLaunchReview
    {
        static IEnumerator CheckHouseAds(IslandRun game,RadioMenuPresenter menu)
        {
            var end=new WaitForEndOfFrame();
            yield return end;
            bool Visible(string id)=>menu.UICanvas.GetComponentsInChildren<Button>().Any(b=>b.name==id);
            void Press(string id)
            {
                var button=menu.UICanvas.GetComponentsInChildren<Button>().Single(b=>b.name==id);
                Require(button.IsInteractable(),"Disabled "+id);
                button.onClick.Invoke();
            }
            void CheckOpen(int previousShows)
            {
                Require(menu.ReviewNetworkShows==previousShows,"Cached network ad used behind an offline VPN.");
                Require(Visible("HouseAdClose") && !Visible("DoubleStarsButton") && AudioListener.pause &&
                    Time.timeScale==0,"Offline ad not displayed over paused game.");
            }
            void CheckClosed()
            {
                Require(!Visible("HouseAdClose") && !AudioListener.pause && Time.timeScale==1,"Playback not restored.");
            }
            Require(CloudAdRoute.HasInternet(true,false,false) && CloudAdRoute.HasInternet(true,true,true),
                "Validated direct and VPN routes must allow network ads.");
            Require(!CloudAdRoute.HasInternet(false,false,true) && !CloudAdRoute.HasInternet(false,true,true)
                && !CloudAdRoute.HasInternet(true,true,false),"Unvalidated or isolated VPN was accepted.");
            game.SetVolume(0);
            R.menuOnly=R.detached && game.Map==null;
            Press("PlayButton");
            R.asyncLoad=game.Phase==RunPhase.Menu && game.Map==null;
            while(game.Phase==RunPhase.Menu)yield return end;
            R.worldReady=game.Phase==RunPhase.Playing && game.IslandStage.IsActiveFor("LumiLai");
            Require(R.menuOnly && R.asyncLoad && R.worldReady,"Expected a normal mobile run.");
            for(int i=0;i<3;i++)
            {
                while(game.Phase==RunPhase.Playing) yield return end;
                Require(game.CanRevive && Visible("ReviveButton"),"Missing revive screen.");
                Shot("Offer");
                int score=game.Score;
                menu.SetReviewUplink(i==2);
                Press("ReviveButton");
                if(i==2)
                {
                    yield return end;
                    CheckClosed();
                    Require(menu.ReviewNetworkShows==1 && game.Phase==RunPhase.Results && game.Score==score,
                        "A dismissed network ad after reconnection must not grant a revive or show a second ad.");
                    break;
                }
                menu.SetReviewUplink(true);
                float seconds=game.ReviveSeconds;
                yield return end;
                CheckOpen(0);
                for(int f=0;f<10;f++)yield return end;
                Require(Mathf.Abs(seconds-game.ReviveSeconds)<.01f,"Revive countdown not frozen.");
                Shot("Rewarded");
                if(i==0)
                {
                    Press("HouseAdClose");
                    yield return end;
                    CheckClosed();
                    Require(game.Phase==RunPhase.Results && game.Score==score,"Early close granted reward.");
                    Press("RetryButton");
                    yield return end;
                    CheckClosed();
                    Press("ReadyPlayButton");
                    yield return end;
                }
                else
                {
                    // A background Editor may never deliver focus to the Game view.
                    // Exercise the same resume messages as a foreground phone.
                    var card=menu.UICanvas.GetComponentInChildren<SorcererHouseAd>();
                    card.SendMessage("OnApplicationPause",false);
                    card.SendMessage("OnApplicationFocus",true);
                    float started=Time.realtimeSinceStartup;
                    while(Visible("HouseAdClose"))
                    {
                        Require(Time.realtimeSinceStartup-started<15,"Local ad did not finish in the foreground.");
                        yield return end;
                    }
                    CheckClosed();
                    Require(game.Phase==RunPhase.Playing && game.RemainingProtection>0 && game.Score==score,"No revive.");
                    Shot("Revived");
                    while(game.Phase==RunPhase.Playing) yield return end;
                    Require(game.Phase==RunPhase.Results && !Visible("ReviveButton"),"Revived twice.");
                    Press("RetryButton");
                    yield return end;
                    Press("ReadyPlayButton");
                    yield return end;
                }
            }
            Press("HomeButton");
            yield return end;
            CheckClosed();
            var finish=StarShopLiveReview.ReachResults(game,menu);
            while(finish.MoveNext()) yield return finish.Current;
            yield return end;
            Require(game.WinSequence && game.Phase==RunPhase.Results && !Visible("DoubleStarsButton"),"Missing win.");
            int wallet=game.Progression.Gold;
            menu.SetReviewUplink(false);
            Press("NextTrackButton");
            yield return end;
            CheckOpen(1);
            Shot("Interstitial");
            Press("HouseAdClose");
            yield return end;
            CheckClosed();
            Require(game.Phase==RunPhase.Menu && game.Selected.id=="TikoTa" && game.Progression.Gold==wallet,
                "Island transition lost the reward or selected the wrong song.");
            Shot("Next");
        }
    }
}
