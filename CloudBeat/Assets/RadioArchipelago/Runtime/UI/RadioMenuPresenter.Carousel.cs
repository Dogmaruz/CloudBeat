using CloudBeat.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RadioArchipelago.UI
{
    public sealed partial class RadioMenuPresenter
    {
        private const float StepWidth = .257f;
        private const float CardWidth = .252f;
        private const float StripBase = .236f, StripTop = .374f;
        private const float SnapSeconds = .19f;

        // Only the three visible portraits and one incoming portrait per edge
        // ever exist. A slot swaps its contents as it crosses half a step.
        private sealed class PortraitSlot
        {
            public RectTransform tap, frame;
            public CanvasGroup group;
            public Image portrait, ring;
            public GameObject padlock;
            public int index;
        }

        private PortraitSlot[] portraitSlots;
        private CourierMenuPreview homePreview;
        private TMP_Text playCaption, unlockPrice;
        private GameObject playTriangle, unlockCaption;
        private int previewIndex=-1;
        private HomeCourierSwipe swipeOwner;
        private float position, dragFrom, stepPixels, lastMotionTime, speed;
        private float snapFrom, snapTime;
        private int snapTo;
        private bool snapping;

        private int Wrap(int i)
        {
            int length=couriers.entries.Length;
            return (i%length+length)%length;
        }

        private void BuildCourierStrip(Transform parent)
        {
            // Reserve the band between the wallet and song selector. The
            // large 3D figure can also be swiped without intercepting either.
            Image Zone(string name,Vector2 from,Vector2 to)
            {
                var image=Panel(name,parent,from,to,Color.clear);
                image.raycastTarget=true;
                image.gameObject.AddComponent<HomeCourierSwipe>().Bind(this);
                return image;
            }
            Zone("HomeHeroSwipe",new Vector2(.13f,.486f),new Vector2(.87f,.759f));
            var strip=Zone("HomeCourierStrip",new Vector2(0,StripBase),new Vector2(1,StripTop));
            strip.gameObject.AddComponent<RectMask2D>();
            string[] names={"LeftIncoming","PreviousCourierButton","CourierButton_1","NextCourierButton","RightIncoming"};
            portraitSlots=new PortraitSlot[names.Length];
            for(int i=0;i<names.Length;i++)
            {
                var slot=portraitSlots[i]=new PortraitSlot();
                var card=Tap(names[i],strip.transform,0,0,CardWidth,1,()=>TapCourier(slot));
                slot.tap=(RectTransform)card.transform;
                slot.group=card.gameObject.AddComponent<CanvasGroup>();
                var rim=CloudSprite("Selection",card.transform,"Ivory",0,0,1,1);
                slot.frame=rim.rectTransform;
                rim.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(0,-4);
                slot.ring=CloudSprite("Focus",slot.frame,"Gold",0,0,1,1);
                var cut=CloudSprite("Circle",slot.frame,"Mask",.069f,.069f,.931f,.931f);
                cut.gameObject.AddComponent<Mask>().showMaskGraphic=false;
                slot.portrait=Panel("Portrait",cut.transform,new Vector2(-.105f,-.105f),new Vector2(1.105f,1.105f),Color.white);
                slot.portrait.preserveAspect=true;
                slot.padlock=AddLock(slot.frame,.642f,.018f,.968f,.344f);
            }
        }

        private void FitCourierStrip(Rect area)
        {
            stepPixels=area.width*StepWidth;
            float radius=.5f*Mathf.Min(area.width*.254f,area.height*.131f);
            var half=new Vector2(radius/(area.width*CardWidth),radius/(area.height*(StripTop-StripBase)));
            var centre=Vector2.one*.5f;
            foreach(var slot in portraitSlots) SetAnchors(slot.frame,centre-half,centre+half);
            // The original drag origin is no longer in these screen units.
            if(swipeOwner!=null || snapping) ResetCourierStrip();
        }

        private void DrawPortraits(float scroll,bool rebind=false)
        {
            int nearest=Mathf.RoundToInt(scroll);
            bool changed=rebind || nearest!=Mathf.RoundToInt(position);
            position=scroll;
            for(int i=0;i<portraitSlots.Length;i++)
            {
                var slot=portraitSlots[i];
                int number=nearest+i-2;
                int index=Wrap(number);
                if(rebind || slot.index!=index)
                {
                    slot.index=index;
                    var hero=couriers.entries[index];
                    bool unavailable=!profile.HasItem(hero.id);
                    slot.portrait.sprite=hero.icon;
                    slot.portrait.color=unavailable ? new Color(.8f,.84f,.92f,.9f) : Color.white;
                    slot.padlock.SetActive(unavailable);
                }
                float offset=number-scroll;
                float x=.5f+offset*StepWidth;
                float d=Mathf.Abs(offset);
                float focus=Mathf.SmoothStep(1,0,Mathf.Clamp01(d));
                float edge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,1.85f,d));
                SetAnchors(slot.tap,new Vector2(x-CardWidth*.5f,0),new Vector2(x+CardWidth*.5f,1));
                slot.frame.localScale=Vector3.one*(.875f+.125f*focus-.115f*edge);
                slot.ring.color=new Color(1,1,1,focus);
                slot.group.alpha=1-edge;
                slot.group.blocksRaycasts=d<1.53f;
            }
            // The centre card owns the podium even while the finger is down.
            // Browsing is visual only, the save changes at the end of the swipe.
            if(!changed) return;
            int centre=Wrap(nearest);
            var definition=couriers.entries[centre];
            homePreview.ShowPortrait(definition);
            courierName.text=HeroName(definition);
            bool locked=!profile.HasItem(definition.id);
            previewIndex=locked ? centre : -1;
            playTriangle.SetActive(!locked);
            playCaption.gameObject.SetActive(!locked);
            unlockCaption.SetActive(locked);
            if(locked) unlockPrice.text=L("ОТКРЫТЬ · ","UNLOCK · ")+CourierPrices.Price(definition.id);
        }

        private void ResetCourierStrip()
        {
            swipeOwner=null;
            snapping=false;
            game.SetCarouselMoving(false);
            DrawPortraits(courierSelection.SelectedIndex,true);
        }

        private bool CanBrowse => initialized && home.activeInHierarchy && !ads.IsShowing &&
            !starOffer.activeSelf && game.Phase==RunPhase.Menu;

        private void TapCourier(PortraitSlot slot)
        {
            if(!CanBrowse || swipeOwner!=null || snapping) return;
            if(!profile.HasItem(couriers.entries[slot.index].id)) SelectCourier(slot.index);
            else SnapTo(Mathf.RoundToInt(position)+System.Array.IndexOf(portraitSlots,slot)-2);
        }

        private void HomeAction()
        {
            if(!CanBrowse || swipeOwner!=null || snapping) return;
            if(previewIndex>=0) SelectCourier(previewIndex);
            else StartSelectedSong();
        }

        internal bool BeginCourierSwipe(HomeCourierSwipe sender)
        {
            if(!CanBrowse || swipeOwner!=null || stepPixels<1 || couriers.entries.Length<2) return false;
            game.SetCarouselMoving(true);
            swipeOwner=sender;
            snapping=false;
            dragFrom=position;
            lastMotionTime=Time.unscaledTime;
            speed=0;
            return true;
        }

        internal void DragCouriers(HomeCourierSwipe sender,float delta)
        {
            if(swipeOwner!=sender) return;
            float next=dragFrom-delta/stepPixels;
            if(Mathf.Approximately(position,next)) return;
            float elapsed=Mathf.Max(.001f,Mathf.Max(Time.unscaledDeltaTime,Time.unscaledTime-lastMotionTime));
            speed=Mathf.Lerp(speed,Mathf.Clamp((next-position)/elapsed,-10,10),.65f);
            lastMotionTime=Time.unscaledTime;
            DrawPortraits(next);
        }

        internal void EndCourierSwipe(HomeCourierSwipe sender,float delta)
        {
            if(swipeOwner!=sender) return;
            DragCouriers(sender,delta);
            swipeOwner=null;
            float travel=Mathf.Abs(position-dragFrom);
            float lead=0;
            if(Time.unscaledTime-lastMotionTime<.1f && travel>.19f)
            {
                float limit=travel<.5f ? .27f : .11f;
                lead=Mathf.Clamp(speed*.052f,-limit,limit);
            }
            SnapTo(Mathf.RoundToInt(position+lead));
        }

        internal void CancelCourierSwipe(HomeCourierSwipe sender)
        {
            if(initialized && (swipeOwner==sender || snapping || previewIndex>=0))
                ResetCourierStrip();
        }

        private void SnapTo(int target)
        {
            snapFrom=position;
            snapTo=target;
            snapTime=0;
            snapping=true;
            game.SetCarouselMoving(true);
            if(Mathf.Abs(target-position)<.002f) CommitCourier();
        }

        private void TickCourierStrip(float dt)
        {
            if(!snapping)
            {
                if(swipeOwner==null && !loadingStage && CanBrowse && modal==null) homePreview.WarmNeighbour();
                return;
            }
            snapTime+=dt;
            if(snapTime>=SnapSeconds) {CommitCourier();return;}
            float t=1-snapTime/SnapSeconds;
            DrawPortraits(Mathf.Lerp(snapFrom,snapTo,1-t*t*t));
        }

        private void CommitCourier()
        {
            snapping=false;
            game.SetCarouselMoving(false);
            if(!CanBrowse) {ResetCourierStrip();return;}
            int next=Wrap(snapTo);
            // Only a settled, owned hero can change equipment or PlayerPrefs.
            DrawPortraits(next,true);
            if(previewIndex<0 && next!=courierSelection.SelectedIndex) courierSelection.Select(next);
        }
    }
}
