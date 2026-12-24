using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CloudBeat.Game;
using RadioArchipelago.UI;
using RhythmGame.Services;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    /// <summary>Exercises the composed shop, local ad controls and rewards in the pilot Game View.</summary>
    [InitializeOnLoad]
    public static class StarShopLiveReview
    {
        const string Key="RadioArchipelago.StarShopReview";
        static string Folder => "Library/RadioArchipelago/"+(Current.width==320 ? "StarShopSmall" : "StarShop");
        const string Guide="DancingCatsClone.v1.howToPlaySeen", Pilot="Assets/RadioArchipelago/Scenes/EmeraldAbyssPilot.unity";
        const string CatalogPath="Assets/RadioArchipelago/Content/CourierCatalog.asset";
        const string Scarf="scarf_TikoCoral", Pack="backpack_Lumen", Upgrade="backpack_Tiko_Resonator";
        static readonly WaitForEndOfFrame End=new();
        [Serializable] sealed class Preference { public string key; public bool existed; public int value; }
        [Serializable] sealed class Backup
        {
            public bool hadProfile,audioPaused;
            public string profile;
            public Preference[] slots;
            public float delta,scale;
        }
        [Serializable] sealed class Report
        {
            public string state="running",error;
            public string scope="Clean temporary Editor profile, 200 test stars, real UI callbacks and a real miss. One seek to the final approach for the results check. Local simulated ads only.";
            public bool locked,heroBought,scarfBought,reloaded,interstitial,cancelled,revived,doubleCancelled,doubled;
            public bool dailyGift,dailyGiftCancelled,preferencesRestored,viewRestored,sceneClean;
            public bool defaultPackIncluded,upgradeBought,previewEquipped,actorEquipped,packSaved,secondIslandUnlocked;
            public bool winSavedDuringDance, firstRecord, shieldRetained;
            public float protectionBeforePause, protectionAfterResume;
            public int width,height,addedForUpgrade,afterUpgrade;
            public int afterShopping,afterRun,afterDouble,afterDailyGift,collected,preferencesChecked,pricesChecked;
            public float frozenSeconds,resumedSeconds;
            public List<string> screenshots=new();
        }
        sealed class FrameClock : IAudioClock { public double DspTime { get; set; } }
        static bool Active => SessionState.GetBool(Key,false);
        static Report report;
        static Report Current => report ??= JsonUtility.FromJson<Report>(SessionState.GetString(Key+".report",""));
        static Backup Saved => JsonUtility.FromJson<Backup>(SessionState.GetString(Key+".backup",""));

        static StarShopLiveReview()
        {
            EditorApplication.playModeStateChanged+=OnMode;
            EditorApplication.quitting+=OnQuit;
            Application.logMessageReceived+=OnLog;
            if(Active) EditorApplication.update+=Tick;
        }

        [MenuItem("Radio Archipelago/Review star shop and local ads")]
        public static void Begin() => BeginReview(540,960);

        [MenuItem("Radio Archipelago/Review star shop on small screen")]
        public static void BeginSmall() => BeginReview(320,568);

        static void BeginReview(int width,int height)
        {
            Require(!Active && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                !EditorApplication.isUpdating && !EditorApplication.isPaused &&
                !SessionState.GetBool("RadioArchipelago.EditorReview.viewCaptured",false),"Start from an idle Editor.");
            Require(CleanPilot(),"Open the saved Emerald Abyss pilot scene before reviewing the shop.");
            var catalog=AssetDatabase.LoadAssetAtPath<CourierCatalog>(CatalogPath);
            var keys=new List<string> {Guide,CourierSelection.PreferenceKey};
            foreach(var hero in catalog.entries)
                foreach(CourierEquipmentKind kind in Enum.GetValues(typeof(CourierEquipmentKind)))
                    keys.Add("RadioArchipelago.v1.outfit."+hero.id+"."+kind);
            var backup=new Backup {
                hadProfile=PlayerPrefs.HasKey(PlayerJourney.SaveKey),
                profile=PlayerPrefs.GetString(PlayerJourney.SaveKey,""),
                slots=keys.Distinct().Select(k=>new Preference{key=k,existed=PlayerPrefs.HasKey(k),value=PlayerPrefs.GetInt(k)}).ToArray(),
                delta=Time.captureDeltaTime,scale=Time.timeScale,audioPaused=AudioListener.pause
            };
            report=new Report {width=width,height=height};
            Directory.CreateDirectory(Folder);
            Persist();
            SessionState.SetString(Key+".backup",JsonUtility.ToJson(backup));
            SessionState.SetFloat(Key+".deadline",(float)EditorApplication.timeSinceStartup+240);
            SessionState.SetBool(Key+".started",false);
            SessionState.SetBool(Key,true);
            SessionState.SetBool(RadioAdOverlay.SessionKey,true);
            EditorApplication.update+=Tick;
            try
            {
                RadioEditorValidation.SelectGameViewSize(width,height);
                PlayerPrefs.DeleteKey(PlayerJourney.SaveKey);
                foreach(var entry in backup.slots) PlayerPrefs.DeleteKey(entry.key);
                PlayerPrefs.DeleteKey(Guide);
                PlayerPrefs.Save();
                EditorApplication.EnterPlaymode();
            }
            catch(Exception e) { Fail(e.ToString()); Restore(); throw; }
        }

        static bool CleanPilot() => SceneManager.sceneCount==1 && SceneManager.GetActiveScene().path==Pilot &&
            !SceneManager.GetActiveScene().isDirty && (EditorSceneManager.playModeStartScene==null ||
            AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene)==Pilot);

        static void OnMode(PlayModeStateChange mode)
        {
            if(!Active) return;
            if(mode==PlayModeStateChange.ExitingPlayMode)
            {
                EditorApplication.update-=Tick;
                var b=Saved;
                Time.captureDeltaTime=b.delta;
                Time.timeScale=b.scale;
                AudioListener.pause=b.audioPaused;
                RestorePreferences(b);
            }
            if(mode==PlayModeStateChange.EnteredEditMode) Restore();
        }

        static void OnQuit() { if(Active) RestorePreferences(Saved); }
        static void OnLog(string message,string trace,LogType kind)
        {
            if(Active && kind is LogType.Exception or LogType.Error or LogType.Assert) Fail(message+"\n"+trace);
        }

        static void Tick()
        {
            if(!Active) return;
            try
            {
                if(!string.IsNullOrEmpty(Current.error)) { Stop();return; }
                if(EditorApplication.timeSinceStartup>SessionState.GetFloat(Key+".deadline",0))
                    throw new TimeoutException("Timed out waiting for the shop review. Is the Game View visible?");
                if(!EditorApplication.isPlaying || SessionState.GetBool(Key+".started",false)) return;
                var game=Object.FindAnyObjectByType<IslandRun>();
                if(game==null || game.Phase!=RunPhase.Menu || game.Presenter is not RadioMenuPresenter menu || !menu.UICanvas) return;
                SessionState.SetBool(Key+".started",true);
                menu.StartCoroutine(Guard(Run(game,menu)));
            }
            catch(Exception e) { Fail(e.ToString());Stop(); }
        }

        static IEnumerator Guard(IEnumerator run)
        {
            while(Active)
            {
                bool more;
                try { more=run.MoveNext(); }
                catch(Exception e) { Fail(e.ToString());Stop();yield break; }
                if(!more) { Current.state="completed";Stop();yield break; }
                yield return run.Current;
            }
        }

        static IEnumerator Run(IslandRun game,RadioMenuPresenter menu)
        {
            yield return null;
            yield return End;
            game.SetVolume(0);
            game.Endless=false;
            var profile=game.Progression;
            var catalog=AssetDatabase.LoadAssetAtPath<CourierCatalog>(CatalogPath);
            var prefs=new PlayerPrefsProfileStore();
            var ads=menu.UICanvas.GetComponentInChildren<RadioAdOverlay>(true);
            var items=catalog.entries.Select(hero=>hero.id).Concat(catalog.equipment.Select(item=>item.id)).ToArray();
            Require(items.Distinct().Count()==CourierPrices.Count && items.All(id=>CourierPrices.Price(id)>=0) &&
                CourierPrices.Price("signal")==0 && CourierPrices.Price("sail")==60 &&
                CourierPrices.Price(Scarf)==60 && CourierPrices.Price(Pack)==0 && CourierPrices.Price(Upgrade)==140 &&
                catalog.entries.All(h=>CourierPrices.PackOwner(h.defaultBackpackId)==h.id),
                "The character or equipment price table does not match the catalog.");
            Current.pricesChecked=items.Length;
            Require(ads && !ads.IsShowing && profile.Gold==0 && profile.HasItem("signal") &&
                profile.HasItem("backpack_Tiko") && !profile.HasItem("sail") &&
                !profile.HasItem(Pack) && !profile.HasItem(Scarf),"Expected a fresh store and the local ad provider.");
            Require(profile.CanPlaySong("LumiLai") && !profile.CanPlaySong("TikoTa"),"Fresh profile island order.");
            Button Find(string name)=>menu.UICanvas.GetComponentsInChildren<Button>().Single(b=>b.name==name);
            bool Visible(string name)=>menu.UICanvas.GetComponentsInChildren<Transform>().Any(t=>t.name==name);
            void Press(string name)
            {
                var b=Find(name);
                Require(b.IsInteractable(),name+" is disabled.");
                b.onClick.Invoke();
            }
            void AdVisible(bool rewarded)
            {
                Require(ads.IsShowing && Visible("AdOverlay") && !Visible("AdBanner") &&
                    Visible("AdComplete")==rewarded && Time.timeScale==0 && AudioListener.pause && menu.IsBlockingInput,
                    "Full-screen ad, format or pause state is incorrect.");
            }
            void AdClosed()
            {
                Require(!ads.IsShowing && !Visible("AdOverlay") && Time.timeScale==Saved.scale &&
                    AudioListener.pause==Saved.audioPaused,"The ad did not fully release the game.");
            }
            void Song(string id)
            {
                Require(menu.SelectSong(menu.VisibleSongs.Single(s=>s.id==id).catalogId),"Cannot select "+id);
            }

            Shot("01-empty");
            menu.SelectCourier(1);
            yield return End;
            Require(Visible("StarOffer") && !Find("BuyForStars").IsInteractable() &&
                menu.UICanvas.GetComponentsInChildren<TMP_Text>(true).Single(t=>t.name=="SelectedCourierName").text==catalog.entries[0].displayName &&
                new CourierSelection(catalog,prefs).SelectedId=="signal","Insufficient stars unlocked a paid hero.");
            Current.locked=true;
            Shot("02-insufficient");
            Press("CancelStarPurchase");
            profile.DepositStars(200);
            yield return End;
            Require(Find("HomeWallet").GetComponentsInChildren<TMP_Text>().Any(label=>label.text.Contains("200")),
                "The wallet does not show the updated balance.");
            Shot("03-wallet");
            Press("HomeWallet");
            yield return End;
            Require(menu.CurrentView=="Workshop","Home wallet did not open the workshop.");
            menu.ShowWorkshopCategory(0);
            yield return End;
            Shot("04-heroes");
            Press("WorkshopItem_Hero_1");
            yield return End;
            Require(Visible("StarOffer") && Find("BuyForStars").IsInteractable(),"Hero cannot be purchased.");
            Shot("05-buy-hero");
            Press("BuyForStars");
            yield return End;
            Press("WorkshopItem_Hero_1");
            Require(profile.Gold==140 && profile.HasItem("sail") && !Visible("StarOffer") &&
                new CourierSelection(catalog,prefs).SelectedId=="sail",
                "Hero purchase, persistence or duplicate debit.");
            Current.heroBought=true;
            Current.defaultPackIncluded=profile.HasItem(Pack) && !profile.TryUnlockItem(Pack) &&
                profile.Gold==140 && new CourierSelection(catalog,prefs).SelectedEquipment(CourierEquipmentKind.Backpack)?.id==Pack;
            Require(Current.defaultPackIncluded,"Lumen must receive the classic pack with no second payment.");
            menu.ShowWorkshopCategory(3);
            yield return End;
            Shot("06-scarves");
            Press("WorkshopItem_"+Scarf);
            yield return End;
            Shot("07-buy-scarf");
            Press("BuyForStars");
            yield return End;
            Press("WorkshopItem_"+Scarf);
            yield return End;
            Require(!Visible("StarOffer") && profile.Gold==80 && profile.HasItem(Scarf),
                "Scarf was not purchased exactly once.");
            Current.scarfBought=true;
            Current.afterShopping=profile.Gold;
            Shot("08-equipped");
            VerifyReload(profile,catalog,prefs);
            Current.reloaded=true;
            menu.Navigate("Play");
            Song("LumiLai");
            yield return End;
            Press("PlayButton");
            yield return End;
            Require(Visible("FirstFlight") && game.Phase==RunPhase.Menu,"First launch skipped the tutorial.");
            var finger=menu.UICanvas.GetComponentsInChildren<CloudPointer>().Single().transform;
            float originX=finger.position.x;
            for(int t=0;t<12;t++)yield return End;
            Require(Math.Abs(finger.position.x-originX)>4,"The steering example did not move.");
            var guide=finger.parent;
            var accept=(RectTransform)guide.Find("AcceptGuide");
            var star=(RectTransform)guide.Find("Ride/FlyingStar");
            float centre=accept.TransformPoint(accept.rect.center).x;
            foreach(var name in new[] {"RideTitle","RideHow"})
            {
                var label=guide.Find("Ride/"+name).GetComponent<TMP_Text>();
                label.ForceMeshUpdate();
                float textCentre=label.transform.TransformPoint(label.textBounds.center).x;
                float textStart=label.transform.TransformPoint(label.textBounds.min).x;
                float starEdge=star.TransformPoint(star.rect.max).x;
                Require(!label.isTextTruncated && Mathf.Abs(textCentre-centre)<2f && textStart>=starEdge,
                    $"Guide alignment for {name}: text {textCentre}, accept {centre}, left {textStart}, star {starEdge}.");
            }
            Shot("08b-guide");
            Press("AcceptGuide");
            yield return null;
            Require(!Visible("FirstFlight") && game.Phase==RunPhase.Playing,"Tutorial did not launch the selected song.");
            Press("PauseButton");
            yield return End;
            Require(game.Phase==RunPhase.Paused && Visible("AdBanner"),"Missing pause banner.");
            Shot("09-pause-banner");
            Press("HomeButton");
            yield return End;
            AdVisible(false);
            Require(!Find("AdSkip").IsInteractable(),"The interstitial allowed immediate skipping.");
            Shot("10-interstitial");
            while(ads.IsShowing && !Find("AdSkip").IsInteractable()) yield return End;
            Press("AdSkip");
            yield return End;
            AdClosed();
            Require(game.Phase==RunPhase.Menu && !Visible("AdBanner"),"Interstitial did not return to Home.");
            Current.interstitial=true;
            Song("LumiLai");
            Press("PlayButton");
            while(game.Phase==RunPhase.Playing) yield return null;
            yield return End;
            Require(game.CanRevive && Visible("AdBanner"),"Missing genuine miss, banner or revive.");
            Shot("11-miss");
            Press("ReviveButton");
            Current.frozenSeconds=game.ReviveSeconds;
            yield return End;
            AdVisible(true);
            Require(!Find("AdComplete").IsInteractable(),"Reward button unlocked too early.");
            Shot("12-revive-ad");
            for(int i=0;i<8;i++) yield return End;
            Require(Mathf.Abs(game.ReviveSeconds-Current.frozenSeconds)<.02f,"Revive timer ran behind the ad.");
            Press("AdSkip");
            AdClosed();
            Current.resumedSeconds=game.ReviveSeconds;
            Require(game.CanRevive && Mathf.Abs(game.ReviveSeconds-Current.frozenSeconds)<.02f,"Cancelled ad changed revive state.");
            Current.cancelled=true;
            yield return End;
            Press("ReviveButton");
            while(ads.IsShowing && !Find("AdComplete").IsInteractable()) yield return End;
            AdVisible(true);
            Require(game.CanRevive,"Successful ad consumed the revive timer.");
            Shot("13-revive-ready");
            Press("AdComplete");
            AdClosed();
            Require(game.Phase==RunPhase.Playing && !game.CanRevive,"Ad did not resume the level.");
            Current.revived=true;
            yield return End;
            Shot("14-revived");
            Press("PauseButton");
            Current.protectionBeforePause=game.RemainingProtection;
            float pausedAt=Time.unscaledTime;
            while(Time.unscaledTime-pausedAt<3.12f) yield return End;
            Press("ResumeButton");
            Current.protectionAfterResume=game.RemainingProtection;
            Current.shieldRetained=Current.protectionBeforePause>0 &&
                Mathf.Abs(Current.protectionAfterResume-Current.protectionBeforePause)<.01f;
            Require(Current.shieldRetained,"Pausing spent the revive shield.");
            Press("PauseButton");
            Press("HomeButton");
            Require(game.Phase==RunPhase.Menu && !ads.IsShowing,"Interstitial repeated during cooldown.");

            Song("LumiLai");
            yield return null;
            int beforeRun=profile.Gold;
            var finish=ReachResults(game,menu);
            while(finish.MoveNext()) yield return finish.Current;
            yield return End;
            Require(game.WinSequence && game.Phase==RunPhase.Results && Visible("AdBanner"),"Missing native result or banner.");
            Current.afterRun=profile.Gold;
            Current.collected=game.RunStarCount;
            Current.secondIslandUnlocked=profile.CanPlaySong("TikoTa") && !profile.CanPlaySong("NoriNo");
            Require(Current.secondIslandUnlocked,"Lumi-Lai victory must open just the next island.");
            Current.firstRecord=game.IsNewRecord && game.PreviousBestScore==0 && profile.BestScore("LumiLai",false)==game.Score;
            Require(Current.firstRecord && Current.winSavedDuringDance && profile.SongProgress("LumiLai")?.completions==1,
                "The first record or the pre-dance finish was missing, or results counted the win twice.");
            Shot("15-results");
            Require(Current.collected>0 && Current.afterRun==beforeRun+Current.collected &&
                game.CurrentReceipt!=null && !game.CurrentReceipt.doubled &&
                game.CurrentReceipt.totalGold==Current.collected,"The result must pay exactly the collected stars.");
            Press("DoubleStarsButton");
            yield return End;
            AdVisible(true);
            Shot("16-double-ad");
            Press("AdSkip");
            AdClosed();
            Require(profile.Gold==Current.afterRun && !game.CurrentReceipt.doubled,"Cancelling a double award paid stars.");
            Current.doubleCancelled=true;
            yield return End;
            Press("DoubleStarsButton");
            while(ads.IsShowing && !Find("AdComplete").IsInteractable()) yield return End;
            Press("AdComplete");
            AdClosed();
            yield return End;
            Current.afterDouble=profile.Gold;
            Require(Current.afterDouble==Current.afterRun+Current.collected && game.CurrentReceipt.doubled &&
                game.CurrentReceipt.totalGold==2*Current.collected &&
                (!Visible("DoubleStarsButton") || !Find("DoubleStarsButton").IsInteractable()),"Double award did not settle once.");
            string settledRun=game.CurrentReceipt.runId;
            game.CommitRunReward();
            Require(profile.Gold==Current.afterDouble,"Repeated settlement paid the same run again.");
            Require(VerifyReload(profile,catalog,prefs).GetRunReceipt(settledRun)?.doubled==true,
                "The saved profile lost the double-award receipt.");
            Current.doubled=true;
            Shot("17-doubled");
            Press("HomeButton");
            yield return End;
            AdClosed();
            Press("HomeWallet");
            yield return End;
            Require(menu.CurrentView=="Workshop" && profile.Gold==Current.afterDouble &&
                Find("DailyStarsAd").IsInteractable(),"Shop gift did not start available.");
            Press("DailyStarsAd");
            yield return End;
            AdVisible(true);
            Shot("18-daily-ad");
            Press("AdSkip");
            AdClosed();
            Require(profile.Gold==Current.afterDouble && profile.CanClaimShopGift(DateTime.Now) &&
                Find("DailyStarsAd").IsInteractable(),"Skipping the daily ad spent its reward.");
            Current.dailyGiftCancelled=true;
            yield return End;
            Press("DailyStarsAd");
            while(ads.IsShowing && !Find("AdComplete").IsInteractable()) yield return End;
            Press("AdComplete");
            AdClosed();
            yield return End;
            Current.afterDailyGift=profile.Gold;
            Require(Current.afterDailyGift==Current.afterDouble+10 && !Find("DailyStarsAd").IsInteractable(),
                "The daily gift did not award exactly ten stars once.");
            var saved=VerifyReload(profile,catalog,prefs);
            Require(!saved.CanClaimShopGift(DateTime.Now) && saved.CanClaimShopGift(DateTime.Now.AddDays(1)),
                "Daily gift cooldown did not survive reload.");
            Current.dailyGift=true;
            Shot("19-daily-claimed");

            // Supply only the test balance needed for a separate, optional pack.
            Current.addedForUpgrade=Math.Max(0,CourierPrices.Price(Upgrade)-profile.Gold);
            if(Current.addedForUpgrade>0) profile.DepositStars(Current.addedForUpgrade);
            Press("OutfitCategory_1");
            var preview=menu.UICanvas.GetComponentsInChildren<CourierMenuPreview>().Single(p=>p.name=="OutfitPreview");
            CourierWardrobeRig PreviewRig() => preview.PreviewCamera.transform.parent.GetComponentInChildren<CourierWardrobeRig>();
            preview.RotatePreview(155-preview.PreviewYaw);
            yield return End;
            var before=PreviewRig();
            bool ActorHas(string id) => game.IslandStage.GetComponentsInChildren<CourierWardrobeRig>(true)
                .Any(rig=>rig.name=="sail" && rig.gameObject.activeSelf && HasPack(rig,id));
            Require(before && before.name=="Preview_sail" && catalog.entries[1].defaultBackpackId==Pack &&
                !Visible("WorkshopItem_None") && HasPack(before,Pack) && ActorHas(Pack) &&
                !profile.HasItem(Upgrade),"Missing classic pack in one of the Lumen rigs.");
            Shot("20-backpack-before");
            Press("WorkshopItem_"+Pack);
            yield return End;
            Require(!Visible("StarOffer") && profile.Gold==Current.afterDailyGift+Current.addedForUpgrade,
                "The included backpack must be wearable without purchase.");
            Press("WorkshopItem_"+Upgrade);
            yield return End;
            Require(Visible("StarOffer") && Find("BuyForStars").IsInteractable(),"Premium backpack offer is unavailable.");
            Shot("21-buy-backpack");
            Press("BuyForStars");
            yield return End;
            Current.afterUpgrade=profile.Gold;
            Current.upgradeBought=profile.HasItem(Upgrade) &&
                profile.Gold==Current.afterDailyGift+Current.addedForUpgrade-CourierPrices.Price(Upgrade);
            Current.previewEquipped=HasPack(PreviewRig(),Upgrade);
            Current.actorEquipped=ActorHas(Upgrade);
            Shot("22-backpack-equipped");
            Require(Current.upgradeBought && Current.previewEquipped && Current.actorEquipped,
                "Buying the optional pack must update both Lumen models on the next frame.");
            var reloaded=VerifyReload(profile,catalog,prefs);
            Current.packSaved=reloaded.HasItem(Pack) && reloaded.HasItem(Upgrade) &&
                prefs.GetInt("RadioArchipelago.v1.outfit.sail.Backpack",int.MinValue)==CourierSelection.StableToken(Upgrade) &&
                new CourierSelection(catalog,prefs).SelectedEquipment(CourierEquipmentKind.Backpack)?.id==Upgrade;
            Require(Current.packSaved,"Lumen's backpack was lost on reload.");
            Press("WorkshopItem_"+Pack);
            yield return End;
            Require(!Visible("StarOffer") && HasPack(PreviewRig(),Pack) && ActorHas(Pack) &&
                profile.Gold==Current.afterUpgrade,"The original pack could not be worn again for free.");
            Shot("23-classic-restored");
        }

        static bool HasPack(CourierWardrobeRig rig,string id)
        {
            if(!rig) return false;
            var pack=rig.Equipped(CourierEquipmentKind.Backpack);
            return pack && pack.name=="Equipped_"+id && pack.activeSelf &&
                pack.GetComponentsInChildren<Renderer>(true).Any(r=>r.enabled && r.gameObject.activeSelf);
        }

        static PlayerJourney VerifyReload(PlayerJourney profile,CourierCatalog catalog,PlayerPrefsProfileStore prefs)
        {
            var reload=PlayerJourney.FromJson(profile.Config,prefs.Read(),new ResourceSongCatalog(new UnityGameResources()),prefs);
            var selection=new CourierSelection(catalog,prefs);
            Require(reload.Gold==profile.Gold && reload.HasItem("sail") && reload.HasItem(Scarf) &&
                selection.SelectedId=="sail" &&
                selection.SelectedEquipment(CourierEquipmentKind.Scarf)?.id==Scarf,"Reload lost the wallet or outfit.");
            return reload;
        }

        // As in the separate finish review, one seek onto a real jump. All later
        // pickups, the result and the reward ledger stay under gameplay control.
        internal static IEnumerator ReachResults(IslandRun game,RadioMenuPresenter menu)
        {
            FieldInfo Field(string name)=>typeof(IslandRun).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance);
            var clockField=Field("_songClock");
            var destination=Field("_steeringX");
            var previous=clockField.GetValue(game);
            var clock=new FrameClock {DspTime=AudioSettings.dspTime};
            float delta=Time.captureDeltaTime;
            try
            {
                Time.captureFramerate=24;
                clockField.SetValue(game,clock);
                menu.StartSelectedSong();
                game.Music.Stop();
                var finish=game.Tiles.Single(t=>t.element.kind=="FinishJump");
                var start=game.Tiles.Last(t=>(t.element.id==0 || t.element.id==1) && t.element.jumpDistance>0 &&
                    t.initialZ<=finish.initialZ-2*game.Map.forwardSpeed);
                clock.DspTime+=(start.element.gameTime-game.GameTime)/game.PlaybackRate;
                typeof(IslandRun).GetProperty(nameof(game.GameTime)).SetValue(game,start.element.gameTime);
                foreach(var tile in game.Tiles)
                {
                    if(tile.initialZ<start.initialZ) tile.MarkConsumed();
                    tile.Tick(start.initialZ);
                }
                game.Actor.position=start.ContactPosition+Vector3.up*JumpPhysics.GroundOffset;
                Physics.SyncTransforms();
                game.HitPad(start);
                Require(start.consumed && game.IslandIsInFlight,"Could not start the last approach.");
                game.IslandStage.UpdatePresentation(game.Actor.position,true);
                for(int frame=0;frame<480 && game.Phase==RunPhase.Playing;frame++)
                {
                    yield return End;
                    if(Active && game.WinSequence && game.Phase==RunPhase.Playing && !Current.winSavedDuringDance)
                    {
                        var store=new PlayerPrefsProfileStore();
                        var during=PlayerJourney.FromJson(game.Progression.Config,store.Read(),
                            new ResourceSongCatalog(new UnityGameResources()),store);
                        Current.winSavedDuringDance=during.Gold==game.Progression.Gold && during.CanPlaySong("TikoTa") &&
                            during.SongProgress("LumiLai")?.completions==1 && during.BestScore("LumiLai",false)==game.Score &&
                            during.GetRunReceipt(game.CurrentReceipt.runId)?.totalGold==game.RunStarCount;
                        Require(Current.winSavedDuringDance,"The finish snapshot is incomplete during the victory dance.");
                    }
                    float x=0;
                    if(game.Support && game.Support.element.id!=4) x=game.Support.CenterX;
                    else foreach(var tile in game.Tiles)
                        if(!tile.consumed && tile.element.id!=7 && tile.element.id!=8 && tile.initialZ>game.Actor.position.z-.1f)
                        {x=tile.ContactPosition.x;break;}
                    destination.SetValue(game,x);
                    clock.DspTime+=1d/24;
                }
            }
            finally {clockField.SetValue(game,previous);Time.captureDeltaTime=delta;}
        }

        static void Shot(string name)
        {
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                Require(image && image.width==Current.width && image.height==Current.height,
                    $"Expected a {Current.width}x{Current.height} Game View.");
                File.WriteAllBytes(Folder+"/"+name+".png",image.EncodeToPNG());
            }
            finally {if(image) Object.Destroy(image);}
            Current.screenshots.Add(name+".png");
            Persist();
        }

        static void Stop()
        {
            EditorApplication.update-=Tick;
            try {Persist();}
            finally
            {
                if(EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.isPlaying=false;
                else Restore();
            }
        }

        static void RestorePreferences(Backup b)
        {
            SessionState.EraseBool(RadioAdOverlay.SessionKey);
            if(b.hadProfile) PlayerPrefs.SetString(PlayerJourney.SaveKey,b.profile);
            else PlayerPrefs.DeleteKey(PlayerJourney.SaveKey);
            foreach(var slot in b.slots)
                if(slot.existed) PlayerPrefs.SetInt(slot.key,slot.value); else PlayerPrefs.DeleteKey(slot.key);
            PlayerPrefs.Save();
            Current.preferencesChecked=b.slots.Length+1;
            Current.preferencesRestored=PlayerPrefs.HasKey(PlayerJourney.SaveKey)==b.hadProfile &&
                PlayerPrefs.GetString(PlayerJourney.SaveKey,"")==b.profile &&
                b.slots.All(slot=>PlayerPrefs.HasKey(slot.key)==slot.existed && PlayerPrefs.GetInt(slot.key)==slot.value);
        }

        static void Restore()
        {
            EditorApplication.update-=Tick;
            try {RestorePreferences(Saved);}
            catch(Exception e) {Fail(e.ToString());}
            try {RadioEditorValidation.RestoreGameView();Current.viewRestored=true;}
            catch(Exception e) {Fail(e.ToString());}
            Current.sceneClean=CleanPilot();
            Current.state=Current.state=="completed" && string.IsNullOrEmpty(Current.error) &&
                Current.sceneClean && Current.preferencesRestored && Current.viewRestored ? "passed" : "failed";
            SessionState.SetBool(Key,false);
            if(Current.preferencesRestored) SessionState.EraseString(Key+".backup");
            Persist();
            Debug.Log("STAR_SHOP_REVIEW "+Current.state+" "+Folder+"/report.json");
        }

        static void Fail(string message)
        {
            if(string.IsNullOrEmpty(Current.error)) Current.error=message;
            Current.state="failed";
            SessionState.SetString(Key+".report",JsonUtility.ToJson(Current));
        }
        static void Persist()
        {
            string json=JsonUtility.ToJson(Current,true);
            SessionState.SetString(Key+".report",json);
            File.WriteAllText(Folder+"/report.json",json);
        }
        static void Require(bool ok,string message) { if(!ok) throw new InvalidOperationException(message); }
    }
}
