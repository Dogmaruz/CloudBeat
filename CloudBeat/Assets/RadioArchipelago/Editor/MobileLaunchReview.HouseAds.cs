using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CloudBeat.Game;
using RadioArchipelago.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RadioArchipelago.Editor
{
    public static partial class MobileLaunchReview
    {
        static void CheckHouseAdLayout(SorcererHouseAd card,bool english)
        {
            Require(card && card.IsShowing,"Missing local ad.");
            var close=card.GetComponentsInChildren<Button>().Single(b=>b.name=="HouseAdClose");
            Require(close.IsInteractable(),"Local ad close button disabled.");
            var rows=new Dictionary<string,Rect>();
            foreach(var label in card.GetComponentsInChildren<TMP_Text>())
            {
                if(!label.isActiveAndEnabled || label.canvasRenderer.cull || label.canvasRenderer.GetInheritedAlpha()<.01f ||
                    string.IsNullOrWhiteSpace(label.text)) continue;
                string where=$"{Screen.width}x{Screen.height} {label.name}: {label.text}";
                Require(!label.isTextTruncated && !label.isTextOverflowing,"Overflow on "+where);
                if(english) Require(!label.text.Any(c=>c>='\u0400' && c<='\u04ff'),"Untranslated "+where);
                // Compare rendered glyphs, not the deliberately padded text containers.
                Vector2 min=Vector2.positiveInfinity,max=Vector2.negativeInfinity;
                for(int i=0;i<label.textInfo.characterCount;i++)
                {
                    var glyph=label.textInfo.characterInfo[i];
                    if(!glyph.isVisible) continue;
                    min=Vector2.Min(min,label.transform.TransformPoint(glyph.bottomLeft));
                    max=Vector2.Max(max,label.transform.TransformPoint(glyph.topRight));
                }
                Require(min.x<max.x && min.y<max.y && min.x>=-1 && min.y>=-1 &&
                    max.x<=Screen.width+1 && max.y<=Screen.height+1,"Missing or offscreen text on "+where);
                rows.Add(label.name,Rect.MinMaxRect(min.x,min.y,max.x,max.y));
            }
            Require(rows.ContainsKey("HouseAdLabel"),"Missing ad disclosure.");
            string previous=null;
            foreach(var id in new[]{"HouseAdTimer","HouseAdTitle","HouseAdSubtitle","HouseAdDescription","Store"})
            {
                Require(rows.TryGetValue(id,out var row),"Missing local ad text "+id);
                if(previous!=null)
                    Require(rows[previous].yMin>=row.yMax,$"{Screen.width}x{Screen.height} overlap: {previous} and {id}.");
                previous=id;
            }
        }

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
            // Use the real canvas and body font without switching the saved language
            // or consuming a network placement in the VPN scenarios below.
            try
            {
                RadioEditorValidation.SelectGameViewSize(540,1170);
                for(int f=0;f<60 && (Screen.width!=540 || Screen.height!=1170);f++) yield return end;
                Require(Screen.width==540 && Screen.height==1170,"English ad Game View did not resize.");
                yield return end;
                var canvas=menu.UICanvas;
                var safeArea=(RectTransform)canvas.transform.Find("SafeArea");
                var font=(TMP_FontAsset)typeof(RadioMenuPresenter).GetField("font",
                    System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(menu);
                using var english=SorcererHouseAd.Create(canvas,safeArea,font,true);
                english.Show(false,_=>{});
                yield return end;
                Shot("English");
                CheckHouseAdLayout(english,true);
                Press("HouseAdClose");
                Require(!english.IsShowing,"English ad did not close.");
            }
            finally { RadioEditorValidation.SelectGameViewSize(540,960); }
            for(int f=0;f<60 && (Screen.width!=540 || Screen.height!=960);f++) yield return end;
            Require(Screen.width==540 && Screen.height==960,"Ad Game View was not restored.");
            yield return end;
            CheckClosed();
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
                CheckHouseAdLayout(menu.UICanvas.GetComponentInChildren<SorcererHouseAd>(),false);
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
            CheckHouseAdLayout(menu.UICanvas.GetComponentInChildren<SorcererHouseAd>(),false);
            Press("HouseAdClose");
            yield return end;
            CheckClosed();
            Require(game.Phase==RunPhase.Menu && game.Selected.id=="TikoTa" && game.Progression.Gold==wallet,
                "Island transition lost the reward or selected the wrong song.");
            Shot("Next");
        }
    }
}
