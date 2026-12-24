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
            void CheckOpen()
            {
                Require(Visible("HouseAdClose") && !Visible("DoubleStarsButton") && AudioListener.pause &&
                    Time.timeScale==0,"Offline ad not displayed over paused game.");
            }
            void CheckClosed()
            {
                Require(!Visible("HouseAdClose") && !AudioListener.pause && Time.timeScale==1,"Playback not restored.");
            }
            game.SetVolume(0);
            R.menuOnly=R.detached && game.Map==null;
            Press("PlayButton");
            R.asyncLoad=game.Phase==RunPhase.Menu && game.Map==null;
            while(game.Phase==RunPhase.Menu)yield return end;
            R.worldReady=game.Phase==RunPhase.Playing && game.IslandStage.IsActiveFor("LumiLai");
            Require(R.menuOnly && R.asyncLoad && R.worldReady,"Expected a normal mobile run.");
            for(int i=0;i<2;i++)
            {
                while(game.Phase==RunPhase.Playing) yield return end;
                Require(game.CanRevive && Visible("ReviveButton"),"Missing revive screen.");
                Shot("Offer");
                int score=game.Score;
                Press("ReviveButton");
                float seconds=game.ReviveSeconds;
                yield return end;
                CheckOpen();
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
                    while(Visible("HouseAdClose")) yield return end;
                    CheckClosed();
                    Require(game.Phase==RunPhase.Playing && game.RemainingProtection>0 && game.Score==score,"No revive.");
                    Shot("Revived");
                    while(game.Phase==RunPhase.Playing) yield return end;
                    Require(game.Phase==RunPhase.Results && !Visible("ReviveButton"),"Revived twice.");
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
            Press("NextTrackButton");
            yield return end;
            CheckOpen();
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
