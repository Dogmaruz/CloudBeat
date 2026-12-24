using System;
using CloudBeat.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RadioArchipelago.UI
{
    public sealed partial class RadioMenuPresenter
    {
        private IRadioAds ads;
        private Button dailyAd, doubleStars, buy;
        private TMP_Text homeBalance, runBalance, offerCaption, offerTitle, offerKind, offerWallet;
        private GameObject runPurse, starOffer;
        private Image offerPreview;
        private string pendingId;
        private Action applyPurchase;

        private IRadioAds CreateAds()
        {
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool("CloudBeat.QA.HouseAds",false))
                return new CloudAdBreaks(canvas,safeArea,font,game,English,ReviewNetwork);
            if (UnityEditor.SessionState.GetBool(RadioAdOverlay.SessionKey, false))
                return RadioAdOverlay.Create(canvas,safeArea,displayFace,art,resources,game);
#endif
#if UNITY_ANDROID && (CLOUDBEAT_YANDEX_DEMO || CLOUDBEAT_YANDEX_RELEASE) && !UNITY_EDITOR
            return new CloudAdBreaks(canvas,safeArea,font,game,English,new CloudYandexAds());
#else
            return NoRadioAds.Instance;
#endif
        }

        internal bool CanOfferRevive => initialized && reviveButton && ads.IsRewardReady(RewardPlacement.Revive);

        private bool TryShowReward(RewardPlacement placement, Action<bool> finished)
        {
            if (ads.IsShowing || !ads.IsRewardReady(placement)) return false;
            var provider=ads;
            bool closed=false;
            return provider.TryShowRewarded(placement,earned=>
            {
                if (closed || !this || !initialized || provider!=ads) return;
                closed=true;
                finished(earned);
            });
        }

        private void BuildHomeWallet(Transform root)
        {
            var button=Button("HomeWallet",root,"",19,BerryInk,new Vector2(.024f,.761f),new Vector2(.302f,.819f),Paper,
                ()=>{Navigate("Workshop"); ShowWorkshopCategory(0);});
            Lift(button.image,3);
            CloudSprite("Currency",button.transform,"Star",.02f,.04f,.46f,.96f);
            homeBalance=Display("StarBalance",button.transform,"0",23,BerryInk,.425f,.025f,.94f,.99f);
        }

        private GameObject AddLock(Transform parent,float x,float y,float right,float top)
        {
            var badge=CloudSprite("Locked",parent,"Mask",x,y,right,top);
            badge.color=BerryInk;
            Color gold=new Color32(255,215,100,255);
            CloudSprite("Shackle",badge.transform,"Mask",.285f,.406f,.715f,.864f).color=gold;
            CloudSprite("Opening",badge.transform,"Mask",.373f,.494f,.627f,.776f).color=BerryInk;
            Panel("Lock",badge.transform,new Vector2(.222f,.195f),new Vector2(.778f,.579f),gold);
            CloudSprite("Keyhole",badge.transform,"Mask",.431f,.32f,.569f,.46f).color=BerryInk;
            return badge.gameObject;
        }

        private void BuildStoreOffer()
        {
            starOffer=Rect("StarOffer",safeArea,Vector2.zero,Vector2.one).gameObject;
            Panel("Shade",starOffer.transform,Vector2.zero,Vector2.one,new Color32(22,31,66,169)).raycastTarget=true;
            var panel=Panel("Card",starOffer.transform,new Vector2(.077f,.222f),new Vector2(.923f,.778f),Paper,true);
            Lift(panel,6);
            var card=panel.transform;
            offerKind=Display("Type",card,"",17,SeaGreen,.08f,.864f,.92f,.961f);
            offerTitle=Display("Title",card,"",30,BerryInk,.05f,.755f,.95f,.888f);
            var plate=CloudSprite("Plate",card,"Gold",.245f,.431f,.755f,.764f);
            var clip=CloudSprite("Circle",plate.transform,"Mask",.065f,.065f,.935f,.935f);
            clip.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            offerPreview=Panel("Preview",clip.transform,Vector2.zero,Vector2.one,Color.white);
            offerPreview.preserveAspect=true;
            CloudSprite("Star",card,"Star",.17f,.323f,.33f,.442f);
            offerWallet=Display("Wallet",card,"",21,BerryInk,.331f,.332f,.9f,.431f,TextAlignmentOptions.MidlineLeft);
            offerCaption=Display("Hint",card,"",17,Dusk,.05f,.255f,.95f,.345f);
            buy=ActionButton("BuyForStars",card,"",25,.09f,.116f,.91f,.256f,ConfirmPurchase);
            var back=Tap("CancelStarPurchase",card,.125f,.006f,.875f,.118f,HideOffer);
            Display("Cancel",back.transform,L("Назад","Back"),21,SeaGreen,.10f,0,.90f,1);
            HideOffer();
        }

        private void HideOffer()
        {
            bool restore = starOffer.activeSelf && previewIndex >= 0;
            pendingId=null;
            applyPurchase=null;
            starOffer.SetActive(false);
            if(restore) ResetCourierStrip();
        }

        public void SelectCourier(int index)
        {
            if(!initialized || ads.IsShowing || game.Phase!=RunPhase.Menu || index<0 || index>=couriers.entries.Length) return;
            var hero=couriers.entries[index];
            if(profile.HasItem(hero.id)) courierSelection.Select(index);
            else Offer(hero.id,HeroName(hero),hero.icon,L("Герой и базовый рюкзак","Hero and starter backpack"),()=>courierSelection.Select(index));
        }

        private void PickItem(WorkshopItem row)
        {
            if(ads.IsShowing || starOffer.activeSelf || game.Phase!=RunPhase.Menu) return;
            if(row.heroIndex>=0) { SelectCourier(row.heroIndex); return; }
            var item=row.equipment;
            var kind=(CourierEquipmentKind)(workshopCategory-1);
            if(item==null || profile.HasItem(item.id)) courierSelection.Equip(kind,item?.id);
            else if(CourierPrices.PackOwner(item.id) is string owner)
                SelectCourier(Array.FindIndex(couriers.entries,hero=>hero.id==owner));
            else Offer(item.id,GearName(item),item.icon,kind switch
            {
                CourierEquipmentKind.Backpack => L("Рюкзак","Backpack"),
                CourierEquipmentKind.Scarf => L("Шарф","Scarf"),
                _ => L("На голову","Headwear")
            },()=>courierSelection.EquipPurchased(kind,item.id));
        }

        private void Offer(string id,string name,Sprite icon,string kind,Action equip)
        {
            if(starOffer.activeSelf || game.Phase!=RunPhase.Menu) return;
            int price=CourierPrices.Price(id);
            if(price<=0) return;
            pendingId=id;
            applyPurchase=equip;
            offerTitle.text=name;
            offerKind.text=kind;
            offerPreview.sprite=icon;
            offerWallet.text=L("Баланс   ","Balance   ")+profile.Gold.ToString("N0");
            int missing=price-profile.Gold;
            offerCaption.text=missing>0 ? L("Не хватает звёзд  ·  ","Stars needed  ·  ")+missing.ToString("N0") :
                couriers.Find(id)!=null ? L("Сразу станет активным героем","Play as this hero right away") :
                    L("Для всех героев","For all heroes");
            offerCaption.color=missing>0 ? new Color32(186,65,41,255) : SeaGreen;
            LabelInButton(buy).text=string.Format(L("Купить за {0}","Buy for {0} stars"),price.ToString("N0"));
            buy.interactable=missing<=0;
            starOffer.transform.SetAsLastSibling();
            starOffer.SetActive(true);
        }

        private void ConfirmPurchase()
        {
            if (ads.IsShowing || game.Phase!=RunPhase.Menu || !starOffer.activeInHierarchy ||
                !profile.TryUnlockItem(pendingId)) return;
            Action apply=applyPurchase;
            HideOffer();
            apply?.Invoke();
            RefreshCouriers();
        }

        private void BuildStoreBonus(Transform root)
        {
            if(!ads.SupportsReward(RewardPlacement.DailyStars)) return;
            dailyAd=Button("DailyStarsAd",root,"",17,BerryInk,new Vector2(.058f,.005f),new Vector2(.942f,.071f),
                Splash,()=>
                {
                    var offered=DateTime.Now;
                    if(!profile.CanClaimShopGift(offered) || ads.IsShowing) return;
                    if(!TryShowReward(RewardPlacement.DailyStars,earned=>
                    {
                        if(earned) profile.ClaimShopGift(offered);
                        RefreshWorkshopSelection();
                    })) SetGiftVisible(false);
                });
            LabelInButton(dailyAd).font=displayFace;
            SetAnchors(LabelInButton(dailyAd).rectTransform,new Vector2(.025f,.074f),new Vector2(.975f,1));
        }

        private void UpdateWallet()
        {
            if(homeBalance==null) return;
            homeBalance.text=wallet.text=profile.Gold.ToString("N0");
            RefreshGiftDate();
        }

        private float nextGiftCheck;
        private void SetGiftVisible(bool visible)
        {
            dailyAd.gameObject.SetActive(visible);
            ((RectTransform)workshopScroll.transform).anchorMin=new Vector2(.06f,visible ? .082f : .012f);
        }

        private void RefreshGiftDate()
        {
            if(!dailyAd) return;
            nextGiftCheck=Time.unscaledTime+1f;
            dailyAd.interactable=profile.CanClaimShopGift(DateTime.Now);
            SetGiftVisible(!dailyAd.interactable || ads.IsRewardReady(RewardPlacement.DailyStars));
            LabelInButton(dailyAd).text=dailyAd.interactable ?
                string.Format(L("Получить {0} звёзд за рекламу","Watch an ad for {0} stars"),PlayerJourney.ShopGift) :
                L("Подарок получен · снова завтра","Gift claimed · Come back tomorrow");
        }

        private void BuildStarRunCounter()
        {
            var purse=Panel("CollectedStars",hud.transform,new Vector2(.041f,.811f),new Vector2(.313f,.877f),Paper,true);
            runPurse=purse.gameObject;
            Lift(purse,2);
            CloudSprite("Star",purse.transform,"Star",.02f,.04f,.47f,.96f);
            runBalance=Display("Collected",purse.transform,"",23,BerryInk,.425f,.03f,.95f,.97f);
            runPurse.SetActive(false);
        }

        private void UpdateRunCounter()
        {
            // The celebration is still part of the run. The results card takes
            // over the same earned amount only when the dance has finished.
            bool show=game.Phase==RunPhase.Playing && game.RunStarCount>0;
            if (runPurse.activeSelf!=show) runPurse.SetActive(show);
            if(show && shownCoins!=game.RunStarCount)
            {
                shownCoins=game.RunStarCount;
                runBalance.text="+"+shownCoins;
            }
        }
        private int shownCoins=-1;

        private void DoubleReward()
        {
            var quote=game.CurrentReceipt;
            if(ads.IsShowing || game.Phase!=RunPhase.Results || !game.WinSequence ||
                quote==null || !quote.islandReward || quote.doubled || !quote.eligible) return;
            if(!TryShowReward(RewardPlacement.DoubleStars,earned=>
            {
                if(earned) game.DoubleRunStars(quote);
                if(game.Phase==RunPhase.Results) RefreshOverlay();
            })) RefreshOverlay(suppressBonus:true);
        }

        private void OfferRevive()
        {
            if(!game.CanRevive || ads.IsShowing) return;
            var attempt=game.AttemptId;
            if(!TryShowReward(RewardPlacement.Revive,earned=>
            {
                if(attempt!=game.AttemptId || !game.CanRevive) return;
                if(earned) game.Revive();
#if UNITY_EDITOR || CLOUDBEAT_YANDEX_DEMO || CLOUDBEAT_YANDEX_RELEASE
                else if(ads is CloudAdBreaks) game.AcceptFailure();
#endif
            })) game.AcceptFailure();
        }

        private void AfterBreak(Action proceed,bool betweenIslands=false)
        {
            if(ads.IsShowing) return;
#if UNITY_EDITOR || CLOUDBEAT_YANDEX_DEMO || CLOUDBEAT_YANDEX_RELEASE
            if(ads is CloudAdBreaks && !betweenIslands) { proceed(); return; }
#endif
            if(!ads.TryShowInterstitial(proceed)) proceed();
        }
    }
}
