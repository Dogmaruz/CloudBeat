using System;
using CloudBeat.Game;
using UnityEngine;
using UnityEngine.UI;

namespace RadioArchipelago.UI
{
    public sealed partial class RadioMenuPresenter
    {
        const string GuideSeenKey="DancingCatsClone.v1.howToPlaySeen";
        GameObject guideScreen, rideTip;
        RectTransform guideHand, guideDot;
        float guideStart;
        bool guideStartsSong, showRideHint;
        double hintAt=-1, hintUntil;

        partial void OnStartingSong(ref bool handled)
        {
            if (guideScreen && guideScreen.activeSelf) {handled=true;return;}
            if (PlayerPrefs.GetInt(GuideSeenKey,0)!=0) return;
            handled=true;
            OpenGuide(true);
        }

        void RepeatGuide() => OpenGuide(false);

        void OpenGuide(bool beforeSong)
        {
            if (game.Phase!=RunPhase.Menu && game.Phase!=RunPhase.Ready) return;
            ClosePopup();
            guideStartsSong=beforeSong;
            if(!guideScreen) BuildGuide();
            guideScreen.transform.SetAsLastSibling();
            guideScreen.SetActive(true);
            guideStart=Time.unscaledTime;
            UpdateGuide();
        }

        void CloseGuide()
        {
            if(guideScreen) guideScreen.SetActive(false);
        }

        void AcceptGuide()
        {
            CloseGuide();
            PlayerPrefs.SetInt(GuideSeenKey,1);
            PlayerPrefs.Save();
            showRideHint=true;
            if(guideStartsSong) StartSelectedSong();
        }

        void BuildGuide()
        {
            var root=Rect("FirstFlight",safeArea,Vector2.zero,Vector2.one);
            guideScreen=root.gameObject;
            Panel("Shade",root,Vector2.zero,Vector2.one,new Color32(17,34,72,151)).raycastTarget=true;
            var card=Panel("Card",root,new Vector2(.055f,.19f),new Vector2(.945f,.79f),Paper,true);
            Lift(card,7);
            var t=card.transform;
            CloudSprite("Music",t,"Note",.34f,.855f,.66f,1.115f);
            var close=Tap("CloseGuide",t,.827f,.849f,.99f,.993f,CloseGuide);
            CloudSprite("Cross",close.transform,"Close",.22f,.2f,.78f,.8f);
            Display("GuideTitle",t,L("Как играть","How to play"),41,BerryInk,.08f,.735f,.92f,.86f);
            Display("Control",t,L("Веди пальцем влево и вправо","Slide your finger left and right"),24,SeaGreen,.04f,.656f,.96f,.735f);
            Display("Jump",t,L("Герой прыгает сам","Your hero jumps automatically"),21,Dusk,.05f,.599f,.95f,.666f);
            CloudButtonFace.Add(Rect("Rail",t,new Vector2(.133f,.48f),new Vector2(.867f,.514f)),new Color32(166,230,224,255));
            guideDot=CloudSprite("Knob",t,"Mask",.44f,.448f,.56f,.546f).rectTransform;
            guideDot.GetComponent<Image>().color=Mint;
            Lift(guideDot.GetComponent<Image>(),3);
            guideHand=Rect("Finger",t,new Vector2(.40f,.338f),new Vector2(.60f,.521f));
            var hand=guideHand.gameObject.AddComponent<CloudPointer>();
            hand.raycastTarget=false;
            var hint=CloudButtonFace.Add(Rect("Ride",t,new Vector2(.067f,.215f),new Vector2(.933f,.327f)),new Color32(255,214,222,255),CloudButtonFace.Shape.Row);
            CloudSprite("FlyingStar",hint.transform,"Star",.02f,.085f,.235f,.926f);
            // Match the centre of the confirm button, with equal margins for the star and the free side.
            Display("RideTitle",hint.transform,L("На розовой плитке","On pink tiles,"),18,BerryInk,.235f,.478f,.765f,.958f);
            Display("RideHow",hint.transform,L("веди героя к звёздам","aim for the stars"),18,BerryInk,.235f,.086f,.765f,.545f);
            ActionButton("AcceptGuide",t,L("ПОНЯТНО","GOT IT"),25,.139f,.052f,.861f,.182f,AcceptGuide);
        }

        partial void RefreshGuide()
        {
            if(game.Phase!=RunPhase.Playing)
            {
                if(rideTip) rideTip.SetActive(false);
                if(game.Phase!=RunPhase.Paused) hintAt=-1;
                return;
            }
            CloseGuide();
            if(!showRideHint || hintAt>=0) return;
            var ride=Array.Find(game.Map.segments,s=>s.kind=="Follow");
            if(ride==null)return;
            hintAt=Math.Max(0,ride.gameTime-2.65);
            hintUntil=ride.endGameTime+.32;
        }

        partial void UpdateGuide()
        {
            if(guideScreen && guideScreen.activeSelf)
            {
                float x=.5f+.31f*Mathf.Sin((Time.unscaledTime-guideStart)*2.59f);
                SetAnchors(guideDot,new Vector2(x-.06f,.448f),new Vector2(x+.06f,.546f));
                SetAnchors(guideHand,new Vector2(x-.073f,.32f),new Vector2(x+.112f,.51f));
            }
            if (!showRideHint || hintAt<0 || game.GameTime<hintAt) return;
            if(game.GameTime>hintUntil)
            {
                showRideHint=false;
                if(rideTip)rideTip.SetActive(false);
                return;
            }
            if(!rideTip)
            {
                var tip=CloudButtonFace.Add(Rect("PinkTileTip",hud.transform,new Vector2(.13f,.176f),new Vector2(.87f,.245f)),new Color32(255,223,227,245));
                rideTip=tip.gameObject;
                CloudSprite("Star",tip.transform,"Star",.018f,.14f,.202f,.887f);
                Display("RideTip",tip.transform,L("Веди к звёздам!","Aim for the stars!"),24,BerryInk,.197f,.08f,.952f,.956f);
            }
            if(!rideTip.activeSelf)rideTip.SetActive(true);
        }
    }
}
