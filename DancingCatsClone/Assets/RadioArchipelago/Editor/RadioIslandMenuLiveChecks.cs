using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CloudBeat.Game;
using RadioArchipelago.UI;
using RadioArchipelago.World;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RadioArchipelago.Editor
{
    /// <summary>Runs against the real composed menu in Play Mode; the root Editor review owns entering/leaving Play.</summary>
    [InitializeOnLoad]
    public static class RadioIslandMenuLiveChecks
    {
        private const string ReviewKey="RadioArchipelago.ThreeIslandMenuReview", GuideKey="DancingCatsClone.v1.howToPlaySeen", CourierKey="RadioArchipelago.v1.courier";
        private const string FrameFolder=RadioIslandMenuJobs.ReviewFolder+"/Frames";
        private const string SpinFolder=RadioIslandMenuJobs.ReviewFolder+"/SpinFrames";
        private const string PortraitFolder=RadioIslandMenuJobs.ReviewFolder+"/Portraits";
        private static readonly Vector2Int[] PortraitSizes={
            new(494,876),new(390,844),new(540,960),new(1080,2400),new(494,876)
        };
        private const string TimingPath=RadioIslandMenuJobs.ReviewFolder+"/menu-timing";
        private const int FrameRate=24, Width=540, Height=960;
        private static bool Recording => SessionState.GetBool(ReviewKey+".frames",false);
        [Serializable] private sealed class SavedPreferences
        {
            public bool hadProfile,hadGuide,hadCourier;
            public string profile;
            public int guide,courier;
        }
        [Serializable] private sealed class ReviewState
        {
            public string state,error;
            public bool prePlayProfileRestored,guideRestored,courierRestored,sceneClean;
            public int recordedFrames;
        }
        static RadioIslandMenuLiveChecks()
        {
            EditorApplication.playModeStateChanged+=OnMode;
            if(SessionState.GetBool(ReviewKey,false) && EditorApplication.isPlaying)
            {EditorApplication.update-=AwaitMenu;EditorApplication.update+=AwaitMenu;}
        }

        public static void BeginReview()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || SessionState.GetBool(ReviewKey,false))
                throw new InvalidOperationException("Begin the public-menu review in stable Edit Mode with no other menu review running.");
            for(int i=0;i<SceneManager.sceneCount;i++)
                Require(!SceneManager.GetSceneAt(i).isDirty && !string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path),"Save the current scene before reviewing its menu.");
            // Opt in once before the existing island-menu-playtest bridge action.
            const string request=RadioIslandMenuJobs.ReviewFolder+"/capture-frames.request";
            const string gateRequest=RadioIslandMenuJobs.ReviewFolder+"/island-locks.request";
            const string spinRequest=RadioIslandMenuJobs.ReviewFolder+"/spin-frames.request";
            const string portraitRequest=RadioIslandMenuJobs.ReviewFolder+"/portrait-layout.request";
            bool spin=File.Exists(spinRequest);
            Require(!spin || !File.Exists(request),"Choose either the normal menu recording or the rotation review.");
            bool portraits=File.Exists(portraitRequest);
            Require(!portraits || !spin && !File.Exists(request),"Run portrait layout checks separately from menu recordings.");
            bool gates=File.Exists(gateRequest);
            Require(!gates || !portraits && !spin && !File.Exists(request),"Run island lock captures separately.");
            bool record=portraits || spin || gates || File.Exists(request);
            bool timing=File.Exists(TimingPath+".request");
            Require(!record || !timing,"Run menu timing separately from image capture.");
            if(timing) File.Delete(TimingPath+".request");
            if(record)
            {
                Require(!SessionState.GetBool("RadioArchipelago.EditorReview.viewCaptured",false),"Another review owns the Game View.");
                File.Delete(portraits ? portraitRequest : spin ? spinRequest : gates ? gateRequest : request);
                Directory.CreateDirectory(portraits ? PortraitFolder : spin ? SpinFolder : FrameFolder);
            }
            RadioIslandMenuJobs.RunChecks();
            var snapshot=new SavedPreferences {hadProfile=PlayerPrefs.HasKey(PlayerJourney.SaveKey),profile=PlayerPrefs.GetString(PlayerJourney.SaveKey,""),
                hadGuide=PlayerPrefs.HasKey(GuideKey),guide=PlayerPrefs.GetInt(GuideKey,0),hadCourier=PlayerPrefs.HasKey(CourierKey),courier=PlayerPrefs.GetInt(CourierKey,0)};
            SessionState.SetBool(ReviewKey+".frames",record);
            SessionState.SetBool(ReviewKey+".gates",gates);
            SessionState.SetBool(ReviewKey+".spin",spin);
            SessionState.SetBool(ReviewKey+".portraits",portraits);
            SessionState.SetBool(ReviewKey+".timing",timing);
            SessionState.SetInt(ReviewKey+".count",0);
            SessionState.SetFloat(ReviewKey+".delta",Time.captureDeltaTime);
            SessionState.SetString(ReviewKey+".snapshot",JsonUtility.ToJson(snapshot));
            SessionState.SetBool(ReviewKey,true);SessionState.SetBool(ReviewKey+".executed",false);
            SessionState.SetFloat(ReviewKey+".deadline",(float)EditorApplication.timeSinceStartup+30);
            SessionState.SetString(ReviewKey+".state","running");SessionState.SetString(ReviewKey+".error","");
            try
            {
                WriteReviewState(new ReviewState {state="running"});
                if(portraits) RadioEditorValidation.SelectGameViewSize(PortraitSizes[0].x,PortraitSizes[0].y);
                else if(record) RadioEditorValidation.SelectGameViewSize(Width,Height);
                PlayerPrefs.SetInt(GuideKey,1);PlayerPrefs.Save();
                EditorApplication.isPlaying=true;
            }
            catch
            {
                OnMode(PlayModeStateChange.EnteredEditMode);
                throw;
            }
        }

        private static void OnMode(PlayModeStateChange mode)
        {
            if(!SessionState.GetBool(ReviewKey,false)) return;
            if(mode==PlayModeStateChange.EnteredPlayMode)
            {EditorApplication.update-=AwaitMenu;EditorApplication.update+=AwaitMenu;}
            else if(mode==PlayModeStateChange.ExitingPlayMode)
            {
                EditorApplication.update-=AwaitMenu;
                IslandMenuAudioCheck.StopCapture();
                if(Recording) Time.captureDeltaTime=SessionState.GetFloat(ReviewKey+".delta",0);
                RestoreSavedPreferences();
            }
            else if(mode==PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.update-=AwaitMenu;
                var result=RestoreSavedPreferences();
                result.state=SessionState.GetString(ReviewKey+".state","failed");result.error=SessionState.GetString(ReviewKey+".error","");
                if(Recording)
                {
                    result.recordedFrames=SessionState.GetInt(ReviewKey+".count",0);
                    try {RadioEditorValidation.RestoreGameView();}
                    catch(Exception error) {result.state="failed";result.error+=" Game View restoration failed: "+error;}
                    SessionState.SetBool(ReviewKey+".frames",false);
                    SessionState.SetBool(ReviewKey+".spin",false);
                    SessionState.SetBool(ReviewKey+".portraits",false);
                }
                if(result.state=="running") {result.state="failed";result.error="Menu review was stopped before its checks completed.";}
                result.sceneClean=true;
                for(int i=0;i<SceneManager.sceneCount;i++) result.sceneClean&=!SceneManager.GetSceneAt(i).isDirty;
                if(!result.prePlayProfileRestored || !result.guideRestored || !result.courierRestored || !result.sceneClean) result.state="failed";
                SessionState.SetBool(ReviewKey,false);SessionState.EraseString(ReviewKey+".snapshot");
                WriteReviewState(result);
                Debug.Log("PUBLIC_ISLAND_MENU_REVIEW "+result.state.ToUpperInvariant()+": checks and pre-Play preferences restored; "+RadioIslandMenuJobs.ReviewFolder);
            }
        }

        // These diagnostics run against a saved and restored Editor profile.
        // Satisfy the real gate without adding a player-facing unlock override.
        internal static void CompletePredecessors(IslandRun game,string songId)
        {
            int target=RadioIslandMenuPolicy.IndexOf(songId);
            for(int i=0;i<target;i++)
            {
                string id=RadioIslandMenuPolicy.SongId(i);
                var previous=game.Progression.SongProgress(id);
                if(previous==null)
                {
                    previous=new IslandResult {id=id};
                    game.Progression.State.songs.Add(previous);
                }
                previous.completions=Math.Max(1,previous.completions);
            }
            game.NotifyChanged();
        }

        private static void AwaitMenu()
        {
            if(!SessionState.GetBool(ReviewKey,false)) {EditorApplication.update-=AwaitMenu;return;}
            if(SessionState.GetBool(ReviewKey+".executed",false))
            {
                if(EditorApplication.timeSinceStartup>SessionState.GetFloat(ReviewKey+".deadline",0))
                    Finish(new TimeoutException("Timed out reviewing the menu. Keep the Game View visible."));
                return;
            }
            var game=UnityEngine.Object.FindFirstObjectByType<IslandRun>();
            var menu=game?.Presenter as RadioMenuPresenter;
            bool ready=game!=null && menu?.UICanvas!=null && game.Phase==RunPhase.Menu && menu.VisibleSongs.Count==RadioIslandMenuPolicy.IslandCount;
            if(!ready && EditorApplication.timeSinceStartup<SessionState.GetFloat(ReviewKey+".deadline",0)) return;
            SessionState.SetBool(ReviewKey+".executed",true);
            try
            {
                Require(ready,"Timed out waiting for the initialized public menu.");
                CompletePredecessors(game,menu.VisibleSongs.Last().id);
                if (Recording)
                {
                    // This review cycles through the entire cast. Shop gating
                    // is tested separately on a clean profile by StarShopLiveReview.
                    var cast=AssetDatabase.LoadAssetAtPath<CourierCatalog>("Assets/RadioArchipelago/Content/CourierCatalog.asset");
                    foreach (var hero in cast.entries)
                        if (!game.Progression.HasItem(hero.id)) game.Progression.State.ownedCosmetics.Add(hero.id);
                }
                if(SessionState.GetBool(ReviewKey+".timing",false))
                {
                    // Measure the first visit before the normal validation activates all the songs.
                    SessionState.SetFloat(ReviewKey+".deadline",(float)EditorApplication.timeSinceStartup+180);
                    menu.StartCoroutine(RunSequence(MeasureNavigation(game,menu)));
                    return;
                }
                if(SessionState.GetBool(ReviewKey+".portraits",false))
                {
                    SessionState.SetFloat(ReviewKey+".deadline",(float)EditorApplication.timeSinceStartup+180);
                    Time.captureFramerate=FrameRate;
                    menu.StartCoroutine(RunSequence(PortraitFrames(menu)));
                    return;
                }
                RunChecks();
                if(!Recording)
                {
                    SessionState.SetFloat(ReviewKey+".deadline",(float)EditorApplication.timeSinceStartup+300);
                    menu.StartCoroutine(RunSequence(IslandMenuAudioCheck.RecordPreviews(game,menu)));
                    return;
                }
                bool spin=SessionState.GetBool(ReviewKey+".spin",false);
                SessionState.SetFloat(ReviewKey+".deadline",(float)EditorApplication.timeSinceStartup+(spin ? 480 : 300));
                Time.captureFramerate=FrameRate;
                menu.StartCoroutine(RunSequence(MenuFrames(game,menu,spin)));
            }
            catch(Exception error) {Finish(error);}
        }

        private static void Finish(Exception error=null)
        {
            EditorApplication.update-=AwaitMenu;
            SessionState.SetString(ReviewKey+".state",error==null?"passed":"failed");
            if(error!=null) {SessionState.SetString(ReviewKey+".error",error.ToString());Debug.LogException(error);}
            EditorApplication.isPlaying=false;
        }

        private static IEnumerator RunSequence(IEnumerator frames)
        {
            while(true)
            {
                bool more;
                try {more=frames.MoveNext();}
                catch(Exception error) {Finish(error);yield break;}
                if(!more) {Finish();yield break;}
                yield return frames.Current;
            }
        }

        [Serializable] private sealed class TapTiming
        {
            public string pass,button,song;
            public double callbackMs,nextFrameMs,worstFrameMs;
            public int frames;
        }

        [Serializable] private sealed class TimingReport
        {
            public int width,height;
            public double idleFrameMs,meanCallbackMs,maxCallbackMs,meanNextFrameMs,maxNextFrameMs,worstFrameMs;
            public List<TapTiming> taps=new List<TapTiming>();
        }

        private static IEnumerator MeasureNavigation(IslandRun game,RadioMenuPresenter menu)
        {
            var buttons=menu.UICanvas.GetComponentsInChildren<Button>();
            var next=buttons.Single(b=>b.name=="NextSongButton");
            var back=buttons.Single(b=>b.name=="PreviousSongButton");
            var title=menu.UICanvas.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="SelectedSongTitle");
            var result=new TimingReport {width=Screen.width,height=Screen.height};
            // Use wall time in a normal PlayerLoop, with no forced frame rate, readback or file IO.
            for(int i=0;i<8;i++) yield return null;
            double idle=Time.realtimeSinceStartupAsDouble;
            for(int i=0;i<12;i++) yield return null;
            result.idleFrameMs=(Time.realtimeSinceStartupAsDouble-idle)*1000/12;
            int count=menu.VisibleSongs.Count;
            for(int i=0;i<3*count;i++)
            {
                bool rapid=i>=count*2;
                var button=i<count || rapid ? next : back;
                var tap=new TapTiming {pass=rapid?"rapid":i<count?"first":"repeat",button=button.name};
                string before=title.text;
                double start=Time.realtimeSinceStartupAsDouble,last=start;
                button.onClick.Invoke();
                tap.callbackMs=(Time.realtimeSinceStartupAsDouble-start)*1000;
                do
                {
                    yield return null;
                    double now=Time.realtimeSinceStartupAsDouble;
                    double gap=(now-last)*1000;
                    if(tap.frames++==0) tap.nextFrameMs=gap;
                    tap.worstFrameMs=Math.Max(tap.worstFrameMs,gap);
                    last=now;
                } while(last-start < (rapid && i+1<3*count ? .10 : 1.2));
                Require(before!=title.text && menu.CurrentView=="Play","Song arrow did not update the active title.");
                if (!rapid || i+1==3*count)
                    Require(game.Music.clip!=null && game.Music.clip.name==game.Selected.id && game.Music.loop && game.Music.isPlaying,
                        "The selected song did not start previewing: "+game.Selected.id);
                tap.song=title.text;
                result.taps.Add(tap);
            }
            result.meanCallbackMs=result.taps.Average(t=>t.callbackMs);
            result.maxCallbackMs=result.taps.Max(t=>t.callbackMs);
            result.meanNextFrameMs=result.taps.Average(t=>t.nextFrameMs);
            result.maxNextFrameMs=result.taps.Max(t=>t.nextFrameMs);
            result.worstFrameMs=result.taps.Max(t=>t.worstFrameMs);
            File.WriteAllText(TimingPath+".json",JsonUtility.ToJson(result,true));
        }

        private static void SelectLead(RadioMenuPresenter menu,string song)
        {
            string id=song switch {
                "LumiLai"=>"sail","TikoTa"=>"signal","NoriNo"=>"orbit","FiraRa"=>"fira","MiroRaka"=>"miro",
                "BoroToke"=>"boro","PikoSela"=>"piko","RumiNeli"=>"rumi","SoliSuni"=>"soli","VelaPela"=>"vela",_=>null};
            if(id==null) return;
            var heroes=AssetDatabase.LoadAssetAtPath<CourierCatalog>("Assets/RadioArchipelago/Content/CourierCatalog.asset");
            int index=Array.FindIndex(heroes.entries,hero=>hero.id==id);
            Require(index>=0,"Missing lead for "+song);
            menu.SelectCourier(index);
        }

        private static IEnumerator PortraitFrames(RadioMenuPresenter menu)
        {
            var end=new WaitForEndOfFrame();
            yield return end;
            CheckPortraits(menu); // Check startup before hiding or reopening Home.
            var heroes=AssetDatabase.LoadAssetAtPath<CourierCatalog>("Assets/RadioArchipelago/Content/CourierCatalog.asset");
            var name=menu.UICanvas.GetComponentsInChildren<TMP_Text>().Single(label=>label.name=="SelectedCourierName");
            for(int i=0;i<heroes.entries.Length;i++)
            {
                menu.SelectCourier(i);
                yield return end;
                CheckPortraits(menu);
                Require(name.text==heroes.entries[i].displayName,"Hero selection did not update: "+heroes.entries[i].id);
            }
            SelectLead(menu,menu.VisibleSongs.Last().id);
            Require(menu.SelectSong(menu.VisibleSongs.Last().catalogId),"Cannot preview the last island.");
            for(int i=0;i<PortraitSizes.Length;i++)
            {
                var size=PortraitSizes[i];
                if(i!=0) RadioEditorValidation.SelectGameViewSize(size.x,size.y);
                for(int wait=0;wait<60 && (Screen.width!=size.x || Screen.height!=size.y);wait++) yield return end;
                Require(Screen.width==size.x && Screen.height==size.y,"Game View did not resize to "+size);
                for(int frame=0;frame<(i==0 ? 32 : 4);frame++)
                {
                    yield return end;
                    CheckPortraits(menu);
                }
                var shot=ScreenCapture.CaptureScreenshotAsTexture();
                try
                {
                    Require(shot.width==size.x && shot.height==size.y,"Unexpected portrait capture size.");
                    File.WriteAllBytes($"{PortraitFolder}/{i}_{size.x}x{size.y}.png",shot.EncodeToPNG());
                }
                finally {UnityEngine.Object.Destroy(shot);}
            }
            SessionState.SetInt(ReviewKey+".count",PortraitSizes.Length);
            RunChecks();
        }

        private static void CheckPortraits(RadioMenuPresenter menu)
        {
            var home=menu.UICanvas.transform.Find("SafeArea/Home");
            var corners=new Vector3[4];
            Rect BoundsOf(string path)
            {
                var rect=(RectTransform)home.Find(path);
                Require(rect!=null && rect.gameObject.activeInHierarchy,"Missing menu element: "+path);
                rect.GetWorldCorners(corners);
                return Rect.MinMaxRect(corners[0].x,corners[0].y,corners[2].x,corners[2].y);
            }
            float top=BoundsOf("SongLibraryButton").yMin,bottom=BoundsOf("PlayButton").yMax;
            float maxDiameter=Mathf.Min(Screen.safeArea.width*.254f,Screen.safeArea.height*.131f);
            float right=Screen.safeArea.xMin;
            foreach(string button in new[]{"PreviousCourierButton","CourierButton_1","NextCourierButton"})
            {
                var frame=BoundsOf("HomeCourierStrip/"+button+"/Selection");
                float diameter=maxDiameter*(button=="CourierButton_1" ? 1f : .875f);
                Require(frame.yMin>bottom && frame.yMax<top && frame.xMin>right && frame.xMax<Screen.safeArea.xMax &&
                    Mathf.Abs(frame.width-diameter)<1 && Mathf.Abs(frame.height-diameter)<1,
                    $"Incorrect portrait {button} at {Screen.width}x{Screen.height}: {frame}, expected diameter {diameter}.");
                right=frame.xMax;
            }
        }

        private static IEnumerator MenuFrames(IslandRun game,RadioMenuPresenter menu,bool spin)
        {
            const string next="NextSongButton",back="PreviousSongButton",hero="NextCourierButton";
            const int hold=32,rapid=6,show=FrameRate*5;
            string folder=spin ? SpinFolder : FrameFolder;
            int last=menu.VisibleSongs.Count-1,number=0;
            var steps=new List<(string button,int index,int length)> {(null,0,spin ? show : 18)};
            for(int i=1;i<=last;i++) steps.Add((next,i,spin ? show : hold));
            int burst=Math.Min(3,last);
            if(spin)
            {
                steps.Add((next,0,rapid));
                for(int i=1;i<=burst;i++) steps.Add((next,i,rapid));
                for(int i=burst-1;i>=0;i--) steps.Add((back,i,i==0 ? hold : rapid));
            }
            else
            {
                steps.Add((hero,last,FrameRate));
                for(int i=last-1;i>=0;i--) steps.Add((back,i,hold));
                for(int i=1;i<=burst;i++) steps.Add((next,i,rapid));
                steps.Add((back,burst-1,hold));
            }
            menu.Navigate("Play");
            SelectLead(menu,menu.VisibleSongs[0].id);
            Require(menu.SelectSong(menu.VisibleSongs[0].catalogId),"Cannot select the first island.");
            var label=menu.UICanvas.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="SelectedCourierName");
            var end=new WaitForEndOfFrame();
            Invoke(menu,"SettingsButton");
            yield return end;
            var settingsButtons=menu.UICanvas.GetComponentsInChildren<Button>(false);
            foreach(var toggle in new[]{"SoundToggle","VibrationToggle","EffectsToggle"})
                Require(settingsButtons.Count(b=>b.name==toggle)==1,"Missing control: "+toggle);
            Require(!settingsButtons.Any(b=>b.name.StartsWith("Calibration",StringComparison.Ordinal)),
                "The old timing controls are still present.");
            var settingsCapture=ScreenCapture.CaptureScreenshotAsTexture();
            try {File.WriteAllBytes(folder+"/settings.png",settingsCapture.EncodeToPNG());}
            finally {UnityEngine.Object.Destroy(settingsCapture);}
            var channels=menu.UICanvas.GetComponentsInChildren<Slider>();
            var music=channels.Single(s=>s.name=="MusicVolume");
            var effects=channels.Single(s=>s.name=="EffectVolume");
            var savedMix=game.Progression.State.settings;
            float musicStart=savedMix.musicVolume,effectsStart=savedMix.effectsVolume;
            bool muted=!savedMix.sound;
            if(muted) Invoke(menu,"SoundToggle");
            music.value=37;
            effects.value=72;
            yield return end;
            CapturePanel("mix");
            Invoke(menu,"ClosePanelButton_Settings");
            game.Progression.SetMix(musicStart,effectsStart);
            if(muted)
            {
                menu.Navigate("Settings");
                Invoke(menu,"SoundToggle");
                menu.ClosePopup();
            }
            var progressed=game.Progression.State.songs;
            int previousBalance=game.Progression.State.gold;
            game.Progression.State.gold=0;
            game.Progression.State.songs=new List<IslandResult>();
            try
            {
                game.NotifyChanged();
                Invoke(menu,"SongLibraryButton");
                Invoke(menu,"SongRow_1");
                yield return end;
                CapturePanel("songs-locked");
                menu.Navigate("Atlas");
                Invoke(menu,"Station_1");
                yield return end;
                CapturePanel("atlas-locked");
                menu.Navigate("Play");
                int boro=RadioIslandMenuPolicy.IndexOf("BoroToke");
                game.Progression.State.gold=20000;
                CompletePredecessors(game,menu.VisibleSongs[boro].id);
                Require(menu.SelectSong(menu.VisibleSongs[boro].catalogId),"Boro must open after six clears.");
                Invoke(menu,"SongLibraryButton");
                menu.UICanvas.GetComponentsInChildren<ScrollRect>().Single(s=>s.name=="SongScroll").verticalNormalizedPosition=0;
                Invoke(menu,"SongRow_"+(boro+1));
                yield return end;
                CapturePanel("songs-boro");
                menu.Navigate("Atlas");
                menu.UICanvas.GetComponentsInChildren<ScrollRect>().Single(s=>s.name=="AtlasScroll").verticalNormalizedPosition=0;
                yield return end;
                CapturePanel("atlas-boro");
                menu.Navigate("Play");
                Require(menu.SelectSong(menu.VisibleSongs[0].catalogId),"Cannot return to the first island.");
                // Illustrative scores exist only on this temporary review profile.
                for(int i=0;i<boro;i++)
                {
                    var row=game.Progression.SongProgress(menu.VisibleSongs[i].id);
                    row.bestClearScore=26300+2591*i;
                    row.lastClearScore=row.bestClearScore-(i%3)*137;
                    row.endlessScore=37420+9811*i;
                    row.lastEndlessScore=row.endlessScore-(i%2)*1489;
                    if (i<3)
                    {
                        row.previousBestClearScore=21210+911*i;
                        row.previousEndlessScore=48800+3681*i;
                    }
                }
                bool savedMode=game.Endless;
                Invoke(menu,"HomeModeButton");
                Invoke(menu,"NormalModeButton");
                yield return end;
                CapturePanel("records");
                Invoke(menu,"EndlessModeButton");
                yield return end;
                CapturePanel("endless-records");
                Invoke(menu,savedMode?"EndlessModeButton":"NormalModeButton");
                Invoke(menu,"ClosePanelButton_Songs");
            }
            finally
            {
                game.Progression.State.songs=progressed;
                game.Progression.State.gold=previousBalance;
                game.NotifyChanged();
            }
            if(SessionState.GetBool(ReviewKey+".gates",false))
            {
                SessionState.SetInt(ReviewKey+".count",8);
                yield break;
            }
            Invoke(menu,"SongLibraryButton");
            yield return end;
            CapturePanel("songs");
            menu.UICanvas.GetComponentsInChildren<ScrollRect>().Single(s=>s.name=="SongScroll").verticalNormalizedPosition=0;
            yield return end;
            CapturePanel("songs-last");
            bool originalMode=game.Endless;
            Invoke(menu,originalMode?"NormalModeButton":"EndlessModeButton");
            Require(game.Endless!=originalMode,"Mode button is not reachable.");
            Invoke(menu,originalMode?"EndlessModeButton":"NormalModeButton");
            Require(game.Endless==originalMode,"Mode button did not restore the run type.");
            Invoke(menu,"ClosePanelButton_Songs");
            menu.Navigate("Atlas");
            yield return end;
            CapturePanel("atlas");
            menu.UICanvas.GetComponentsInChildren<ScrollRect>().Single(s=>s.name=="AtlasScroll").verticalNormalizedPosition=0;
            yield return end;
            CapturePanel("atlas-last");
            menu.Navigate("Workshop");
            yield return end;
            CapturePanel("wardrobe");
            menu.ShowWorkshopCategory(2);
            yield return end;
            var scroll=menu.UICanvas.GetComponentsInChildren<ScrollRect>().Single(r=>r.name=="OutfitScroll");
            scroll.StopMovement();
            scroll.verticalNormalizedPosition=0;
            yield return end;
            CapturePanel("winter");
            if(!game.Progression.State.starHeadphonesOwned)
            {
                Invoke(menu,"WorkshopItem_hat_CloudStar");
                yield return end;
                CapturePanel("offer");
                Invoke(menu,"CancelStarPurchase");
            }
            menu.ShowWorkshopCategory(0);
            menu.Navigate("Play");
            void CapturePanel(string file)
            {
                var shot=ScreenCapture.CaptureScreenshotAsTexture();
                try {File.WriteAllBytes(folder+"/"+file+".png",shot.EncodeToPNG());}
                finally {UnityEngine.Object.Destroy(shot);}
            }
            // Let the previously saved selection finish moving before frame zero.
            for(int i=0;i<hold;i++) yield return end;
            var log=new List<string> {"firstFrame,lastFrame,button,song,settled,fps"};
            if(spin) File.WriteAllText(folder+"/motion.csv","song,frame,selectedChanged,maxDistantChanged,sampleSize\n");
            foreach(var step in steps)
            {
                string before=label.text,id=menu.VisibleSongs[step.index].id;
                IslandSample[] previous=null;
                if(step.button==next && step.length!=rapid) SelectLead(menu,id);
                if(step.button!=null) Invoke(menu,step.button);
                for(int i=0;i<step.length;i++)
                {
                    yield return end;
                    Require(game.Selected.id==id && menu.CurrentView=="Play","Unexpected menu selection at frame "+number+", expected "+id);
                    var pixels=ScreenCapture.CaptureScreenshotAsTexture();
                    try
                    {
                        Require(pixels!=null && pixels.width==Width && pixels.height==Height,"Expected a 540x960 Game View.");
                        File.WriteAllBytes(folder+"/"+number.ToString("D4")+".png",pixels.EncodeToPNG());
                        if(spin && step.length==show && (i==hold || i==show/2 || i==show-1))
                            previous=CheckMotion(menu,step.index,number,previous);
                        number++;
                    }
                    finally {if(pixels!=null) UnityEngine.Object.Destroy(pixels);}
                }
                if(step.button==hero) Require(label.text!=before,"Hero did not change.");
                if(step.length!=rapid) CheckIslandRects(menu,step.index);
                log.Add($"{number-step.length},{number-1},{step.button},{id},{step.length!=rapid},{FrameRate}");
            }
            File.WriteAllLines(folder+"/frames.csv",log);
            SessionState.SetInt(ReviewKey+".count",number);
        }

        // Sample each layer in isolation: the animated courier and steps otherwise
        // look like rotation even when the island itself is a static image.
        private sealed class IslandSample
        {
            public Color32[] pixels;
            public Bounds bounds;
        }

        private static IslandSample[] CheckMotion(RadioMenuPresenter menu,int selected,int frame,IslandSample[] previous)
        {
            const int size=96;
            string id=menu.VisibleSongs[selected].id;
            var root=(RectTransform)menu.UICanvas.transform;
            var images=root.GetComponentsInChildren<RawImage>();
            var current=new IslandSample[menu.VisibleSongs.Count];
            var active=RenderTexture.active;
            var target=RenderTexture.GetTemporary(size,size,0,RenderTextureFormat.ARGB32);
            var copy=new Texture2D(size,size,TextureFormat.RGBA32,false);
            int foreground=0,distant=0;
            try
            {
                for(int i=0;i<current.Length;i++)
                {
                    var image=images.Single(item=>item.name=="MenuIsland_"+menu.VisibleSongs[i].id);
                    Require(image.texture!=null,"Missing island texture: "+image.name);
                    Graphics.Blit(image.texture,target);
                    RenderTexture.active=target;
                    copy.ReadPixels(new Rect(0,0,size,size),0,0,false);
                    var sample=current[i]=new IslandSample {pixels=copy.GetPixels32(),
                        bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(root,image.rectTransform)};
                    if(previous==null) continue;
                    int changed=0;
                    for(int j=0;j<sample.pixels.Length;j++)
                    {
                        var a=previous[i].pixels[j]; var b=sample.pixels[j];
                        if(a.a<16 && b.a<16) continue;
                        if(Math.Abs(a.a-b.a)+Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b)>24) changed++;
                    }
                    if(i==selected) foreground=changed;
                    else
                    {
                        var delta=sample.bounds.center-previous[i].bounds.center;
                        Require(Mathf.Abs(delta.x)<.01f && Mathf.Abs(delta.y)<root.rect.height*.012f &&
                            Vector3.Distance(sample.bounds.size,previous[i].bounds.size)<.02f,"Distant island drifted beyond its tether: "+image.name);
                        distant=Math.Max(distant,changed);
                    }
                }
            }
            finally
            {
                RenderTexture.active=active;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(copy);
            }
            if(previous!=null)
            {
                File.AppendAllText(SpinFolder+"/motion.csv",$"{id},{frame},{foreground},{distant},{size*size}\n");
                Require(foreground>size*size/100,"Selected island texture stopped changing: "+id+" at frame "+frame);
                Require(distant==0,"A distant island texture changed while "+id+" was selected.");
            }
            return current;
        }

        private static void CheckIslandRects(RadioMenuPresenter menu,int selected)
        {
            var root=(RectTransform)menu.UICanvas.transform;
            var images=root.GetComponentsInChildren<RawImage>();
            Require(root.GetComponentsInChildren<MenuLandingDisc>(true).Length==0,"Menu tile path returned.");
            float foreground=0,largestOther=0;
            for(int i=0;i<menu.VisibleSongs.Count;i++)
            {
                string name="MenuIsland_"+menu.VisibleSongs[i].id;
                var island=images.SingleOrDefault(image=>image.name==name);
                Require(island!=null && island.isActiveAndEnabled && island.texture!=null && island.color.a>0 &&
                    !island.canvasRenderer.cull && island.canvasRenderer.GetInheritedAlpha()>0,"Island image hidden: "+name);
                var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(root,island.rectTransform);
                float area=bounds.size.x*bounds.size.y;
                Require(area>0 && root.rect.Overlaps(new Rect(bounds.min,bounds.size)),"Island outside canvas: "+name);
                if(i==selected)
                {
                    foreground=area;
                    float width = bounds.size.x / root.rect.width;
                    Require(Mathf.Abs(bounds.center.x-root.rect.center.x)<.001f*root.rect.width,
                        "The selected island should be centered behind the courier.");
                    // The spinning model's render surface includes a transparent guard band.
                    float maxWidth=island.texture is RenderTexture ? .90f : .82f;
                    float padding = island.texture is RenderTexture ? root.rect.width*.05f : 0;
                    Require(width>.70f && width<maxWidth && bounds.min.x>root.rect.xMin-padding && bounds.max.x<root.rect.xMax+padding,
                        "The foreground island no longer fits the reference framing: "+width);
                }
                else largestOther=Mathf.Max(largestOther,area);
            }
            Require(foreground>largestOther,"Selected island is not largest: "+menu.VisibleSongs[selected].id);
        }

        private static ReviewState RestoreSavedPreferences()
        {
            var saved=JsonUtility.FromJson<SavedPreferences>(SessionState.GetString(ReviewKey+".snapshot","{}"));
            if(saved.hadProfile) PlayerPrefs.SetString(PlayerJourney.SaveKey,saved.profile); else PlayerPrefs.DeleteKey(PlayerJourney.SaveKey);
            if(saved.hadGuide) PlayerPrefs.SetInt(GuideKey,saved.guide); else PlayerPrefs.DeleteKey(GuideKey);
            if(saved.hadCourier) PlayerPrefs.SetInt(CourierKey,saved.courier); else PlayerPrefs.DeleteKey(CourierKey);
            PlayerPrefs.Save();
            return new ReviewState {prePlayProfileRestored=PlayerPrefs.HasKey(PlayerJourney.SaveKey)==saved.hadProfile && (!saved.hadProfile || PlayerPrefs.GetString(PlayerJourney.SaveKey)==saved.profile),
                guideRestored=PlayerPrefs.HasKey(GuideKey)==saved.hadGuide && (!saved.hadGuide || PlayerPrefs.GetInt(GuideKey)==saved.guide),
                courierRestored=PlayerPrefs.HasKey(CourierKey)==saved.hadCourier && (!saved.hadCourier || PlayerPrefs.GetInt(CourierKey)==saved.courier)};
        }
        private static void WriteReviewState(ReviewState state)
        {Directory.CreateDirectory(RadioIslandMenuJobs.ReviewFolder);File.WriteAllText(RadioIslandMenuJobs.ReviewFolder+"/menu-review-state.json",JsonUtility.ToJson(state,true));}

        [Serializable] private sealed class StageProof
        {
            public string song, definition, chart, currentSky, expectedSky;
            public float routeLength, expectedRouteLength;
            public bool activeIsland, correctLighting, previewWithoutRebuild, launchedFromMenu;
        }
        [Serializable] private sealed class RouteDocument { public Vector3[] points; }
        [Serializable] private sealed class Report
        {
            public bool passed, exactLibrary, exactAtlas, atlasCardsClear, forwardWrap, backwardWrap, resultsNextPolicy, hiddenApiRejected;
            public bool rawCatalogRetained, stateRestored, savedProfileRestored, sequentialLocks;
            public bool volumeChannels, playerRecords;
            public int underlyingSongs;
            public string[] libraryTitles, atlasTitles;
            public StageProof[] selectedStages;
        }

        private static void CheckTrackList(Button[] rows,int selected)
        {
            var list=rows[0].GetComponentInParent<ScrollRect>();
            Require(list && list.vertical && list.verticalScrollbar && list.viewport.GetComponent<RectMask2D>(),
                "Missing scroll controls for "+rows[0].name);
            var corners=new Vector3[4];
            Rect Bounds(RectTransform rect)
            {
                rect.GetWorldCorners(corners);
                return Rect.MinMaxRect(corners[0].x,corners[0].y,corners[2].x,corners[2].y);
            }
            Rect viewport=Bounds(list.viewport);
            void Visible(int i)
            {
                Rect card=Bounds((RectTransform)rows[i].transform);
                Require(card.yMin>=viewport.yMin-.5f && card.yMax<=viewport.yMax+.5f && card.height>0,
                    rows[i].name+" is clipped after scrolling or opening the selected track.");
            }
            Visible(selected);
            for(int i=1;i<rows.Length;i++)
                Require(Bounds((RectTransform)rows[i].transform).yMax<Bounds((RectTransform)rows[i-1].transform).yMin,
                    "Overlapping cards at "+rows[i].name);
            list.verticalNormalizedPosition=1;
            Canvas.ForceUpdateCanvases();
            Visible(0);
            list.verticalNormalizedPosition=0;
            Canvas.ForceUpdateCanvases();
            Visible(rows.Length-1);
        }

        private static void CheckLockedRoutes(IslandRun game,RadioMenuPresenter menu)
        {
            var first=menu.VisibleSongs[0];
            Require(menu.SelectSong(first.catalogId),"First island must be available.");
            var played=game.Progression.State.songs;
            game.Progression.State.songs=new List<IslandResult>();
            try
            {
                game.NotifyChanged();
                int wallet=game.Progression.Gold;
                foreach(var song in menu.VisibleSongs.Skip(1))
                    Require(!menu.SelectSong(song.catalogId) && !game.SelectSong(song.catalogId) &&
                        !game.PreviewTrack(song.catalogId),"Locked song selected directly: "+song.id);
                Require(!menu.SelectNextSong() && !game.CanNext && !game.CanSkipIsland,"Results can skip the first island.");
                game.NextSong();
                Invoke(menu,"NextSongButton");
                Invoke(menu,"PreviousSongButton");
                Require(game.Selected==first && menu.CurrentView=="Play","Carousel escaped the first island.");
                foreach(var (panel,prefix) in new[] {("Songs","SongRow_"),("Atlas","Station_")})
                {
                    menu.Navigate(panel);
                    for(int i=1;i<menu.VisibleSongs.Count;i++)
                    {
                        var card=menu.UICanvas.GetComponentsInChildren<Button>(false).Single(b=>b.name==prefix+i);
                        Require(card.GetComponentsInChildren<Image>(false).Any(image=>image.name=="Locked"),
                            "Missing padlock on "+card.name);
                        card.onClick.Invoke();
                        Require(menu.CurrentView==panel && game.Selected==first &&
                            game.Progression.Gold==wallet && !game.Progression.CanPlaySong(menu.VisibleSongs[i].id),
                            "Locked card granted or charged for access: "+card.name);
                    }
                    Require(menu.UICanvas.GetComponentsInChildren<TMP_Text>(false)
                        .Any(t=>t.text.Contains(RadioIslandMenuPolicy.IslandName(0)) && t.text.Contains("Сначала")),
                        "No guidance for the first required island on "+panel);
                }
            }
            finally
            {
                game.Progression.State.songs=played;
                menu.Navigate("Play");
                game.NotifyChanged();
            }
        }

        private static void CheckControls(IslandRun game,RadioMenuPresenter menu,Report report)
        {
            var settings=game.Progression.State.settings;
            float savedMusic=settings.musicVolume, savedEffects=settings.effectsVolume;
            bool wasMuted=!settings.sound, mode=game.Endless;
            var songs=game.Progression.State.songs;
            try
            {
                menu.Navigate("Play");
                Invoke(menu,"SettingsButton");
                var sliders=menu.UICanvas.GetComponentsInChildren<Slider>();
                var music=sliders.Single(s=>s.name=="MusicVolume");
                var sounds=sliders.Single(s=>s.name=="EffectVolume");
                var fx=game.GetComponents<AudioSource>().Single(s=>s!=game.Music);
                var speech=game.ReviewVoiceSource;
                if(wasMuted) Invoke(menu,"SoundToggle");
                music.value=37; sounds.value=72;
                Require(speech && Mathf.Abs(speech.volume-.72f*IslandRun.VoiceGain)<.001f &&
                    Mathf.Abs(game.Music.volume-.37f)<.001f && Mathf.Abs(fx.volume-.72f)<.001f,
                    "Mix preview did not reach independent music and effects sources.");
                Invoke(menu,"SoundToggle");
                Require(game.Music.volume==0 && fx.volume==0 && speech.volume==0 && !music.interactable && !sounds.interactable,
                    "Master silence failed.");
                Invoke(menu,"SoundToggle");
                menu.ClosePopup();
                Require(Mathf.Abs(settings.musicVolume-.37f)<.001f && Mathf.Abs(settings.effectsVolume-.72f)<.001f &&
                    Mathf.Abs(game.Music.volume-.37f)<.001f && Mathf.Abs(fx.volume-.72f)<.001f,
                    "Mute or closing settings lost mix values.");
                report.volumeChannels=true;
                game.Progression.State.songs=new List<IslandResult>();
                string first=menu.VisibleSongs[0].id;
                game.Progression.SaveAttempt(first,3,795,false,true,DateTime.Now);
                game.Progression.SaveAttempt(first,3,610,false,true,DateTime.Now);
                game.Progression.SaveAttempt(first,0,971,true,false,DateTime.Now);
                game.Progression.SaveAttempt(first,0,823,true,false,DateTime.Now);
                game.Progression.SongProgress(first).previousBestClearScore=949;
                game.Progression.SongProgress(first).previousEndlessScore=987;
                Invoke(menu,"HomeModeButton");
                var row=menu.UICanvas.GetComponentsInChildren<Button>().Single(b=>b.name=="SongRow_0");
                string Value(string key)=>row.transform.Find(key).GetComponent<TMP_Text>().text;
                Invoke(menu,"NormalModeButton");
                Require(!game.Endless && Value("Best")=="795" && Value("Latest")=="610","Normal records mismatch.");
                Require(Value("Detail").Contains("949"),"Earlier island record missing.");
                Invoke(menu,"EndlessModeButton");
                Require(game.Endless && Value("Best")=="971" && Value("Latest")=="823","Endless records mismatch.");
                Require(Value("Detail").Contains("987"),"Earlier endless record missing.");
                report.playerRecords=true;
            }
            finally
            {
                menu.ClosePopup();
                game.Endless=mode;
                game.Progression.State.songs=songs;
                game.Progression.SetMix(savedMusic,savedEffects);
                if(settings.sound==wasMuted) Invoke(menu,"SoundToggle");
                game.NotifyChanged();
            }
        }

        public static void RunChecks()
        {
            if(!Application.isPlaying || EditorApplication.isCompiling) throw new InvalidOperationException("Live menu checks require the initialized menu in stable Play Mode.");
            var game=UnityEngine.Object.FindFirstObjectByType<IslandRun>();
            var menu=game?.Presenter as RadioMenuPresenter;
            Require(menu!=null && menu.UICanvas!=null && game.Phase==RunPhase.Menu,"Open the fully initialized public menu before these checks.");
            var content=Resources.Load<RadioIslandMenuCatalog>(RadioIslandMenuCatalog.ResourcePath); content.Validate();
            string stateJson=game.Progression.ToJson(), originalId=game.Selected.id, originalView=menu.CurrentView;
            bool hadSave=PlayerPrefs.HasKey(PlayerJourney.SaveKey);
            string saved=PlayerPrefs.GetString(PlayerJourney.SaveKey,"");
            SongRecord[] underlying=game.Songs;
            string[] underlyingIds=underlying.Select(s=>s.id).ToArray();
            var report=new Report {underlyingSongs=underlying.Length};
            try
            {
                Require(menu.VisibleSongs.Count==RadioIslandMenuPolicy.IslandCount && menu.VisibleSongs.Select(s=>s.id).SequenceEqual(Enumerable.Range(0,RadioIslandMenuPolicy.IslandCount).Select(RadioIslandMenuPolicy.SongId)),"Public presentation does not expose exactly the public ordered songs.");
                CheckControls(game,menu,report);
                CheckLockedRoutes(game,menu);
                report.sequentialLocks=true;
                CompletePredecessors(game,menu.VisibleSongs.Last().id);
                menu.Navigate("Songs"); Canvas.ForceUpdateCanvases();
                var rows=menu.UICanvas.GetComponentsInChildren<Button>(false).Where(b=>b.name.StartsWith("SongRow_",StringComparison.Ordinal)).ToArray();
                report.libraryTitles=rows.Select(b=>b.GetComponentsInChildren<TMP_Text>(false).Single(t=>t.name=="Title").text).ToArray();
                Require(rows.Length==RadioIslandMenuPolicy.IslandCount && report.libraryTitles.SequenceEqual(menu.VisibleSongs.Select(s=>s.title)),"Song library contains extra/missing/misordered titles.");
                CheckTrackList(rows,RadioIslandMenuPolicy.IndexOf(game.Selected.id));
                rows[rows.Length-1].onClick.Invoke();
                Require(game.Selected.id=="VelaPela" && menu.CurrentView=="Play","Last song row must preview Vela Pela.");
                report.exactLibrary=true;
                menu.Navigate("Atlas"); Canvas.ForceUpdateCanvases();
                var stations=menu.UICanvas.GetComponentsInChildren<Button>(false).Where(b=>b.name.StartsWith("Station_",StringComparison.Ordinal)).OrderBy(b=>b.transform.GetSiblingIndex()).ToArray();
                report.atlasTitles=stations.Select(b=>b.GetComponentsInChildren<TMP_Text>(false).Single(t=>t.name=="Name").text).ToArray();
                Require(stations.Length==RadioIslandMenuPolicy.IslandCount && report.atlasTitles.SequenceEqual(Enumerable.Range(0,RadioIslandMenuPolicy.IslandCount).Select(RadioIslandMenuPolicy.IslandName)),"Atlas contains placeholder or unrelated island headings.");
                report.exactAtlas=true;
                var footer=menu.UICanvas.GetComponentsInChildren<Button>(false).Single(b=>b.name=="AtlasPlayButton");
                var footerRect=(RectTransform)footer.transform;
                var list=stations[0].GetComponentInParent<ScrollRect>();
                var area=(RectTransform)list.transform;
                Require(area.anchorMin.y>footerRect.anchorMax.y+.01f && area.anchorMax.y<=.751f,
                    "Atlas viewport overlaps footer or summary.");
                CheckTrackList(stations,RadioIslandMenuPolicy.IndexOf(game.Selected.id));
                for(int i=0;i<stations.Length;i++)
                {
                    var rect=(RectTransform)stations[i].transform;
                    var thumbnail=rect.GetComponentInChildren<RawImage>();
                    Require(thumbnail && thumbnail.texture is RenderTexture image && image.IsCreated(),"Missing atlas preview: "+i);
                }
                report.atlasCardsClear=true;
                stations[stations.Length-1].onClick.Invoke();
                Require(game.Selected.id=="VelaPela" && menu.CurrentView=="Play","Last atlas card must preview Vela Pela.");
                menu.Navigate("Atlas");
                list.verticalNormalizedPosition=1;
                var proofs=new StageProof[RadioIslandMenuPolicy.IslandCount];
                // The first atlas card and the actual Home navigation buttons
                // exercise the same callbacks available to a player.
                for(int i=0;i<proofs.Length;i++)
                {
                    var previousMap=game.Map;
                    var previousStage=game.IslandStage.Definition;
                    var previousTile=game.Tiles[0];
                    if(i==0) stations[0].onClick.Invoke();
                    else Invoke(menu,"NextSongButton");
                    var song=menu.VisibleSongs[i];
                    Require(game.Selected==song && game.Progression.State.selectedSong==song.id &&
                        game.Music.clip!=null && game.Music.clip.name==song.id && game.Music.loop &&
                        game.Music.clip.loadType==AudioClipLoadType.CompressedInMemory &&
                        Math.Abs(game.Music.clip.length-song.audioLengthSeconds)<.15,
                        "Wrong preview after selection: "+song.id);
                    Require(ReferenceEquals(previousMap,game.Map) && game.IslandStage.Definition==previousStage &&
                        game.Tiles[0]==previousTile,"Menu navigation rebuilt a playable level.");
                    Invoke(menu,"PlayButton");
                    Require(game.Phase==RunPhase.Playing && game.Music.clip==song.LoadAudio() && !game.Music.loop,
                        "Play did not start the selected song: "+song.id);
                    proofs[i]=CheckStage(game,content,RadioIslandMenuPolicy.SongId(i));
                    proofs[i].previewWithoutRebuild=true;
                    proofs[i].launchedFromMenu=true;
                    game.Home();
                }
                Invoke(menu,"NextSongButton"); Require(game.Selected.id=="LumiLai","Forward navigation escaped the public menu."); report.forwardWrap=true;
                Invoke(menu,"PreviousSongButton"); Require(game.Selected.id==RadioIslandMenuPolicy.SongId(RadioIslandMenuPolicy.IslandCount-1),"Backward navigation escaped the public menu."); report.backwardWrap=true;
                Require(!menu.SelectNextSong() && game.Selected.id=="VelaPela","The final island wrapped to the first song instead of ending the campaign.");
                Invoke(menu,"PreviousSongButton");
                Require(menu.SelectNextSong() && game.Selected.id=="VelaPela","A normal Next choice missed the next island.");
                report.resultsNextPolicy=true; report.selectedStages=proofs;
                foreach(var hidden in underlying.Where(s=>RadioIslandMenuPolicy.IndexOf(s.id)<0))
                {
                    string selected=game.Selected.id;
                    Require(!menu.SelectSong(hidden.catalogId) && game.Selected.id==selected,"A hidden title remained accessible through the menu API.");
                }
                report.hiddenApiRejected=true;
                Require(ReferenceEquals(game.Songs,underlying) && game.Songs.Select(s=>s.id).SequenceEqual(underlyingIds),"Public menu changed the full catalog.");
                report.rawCatalogRetained=true; report.passed=true;
            }
            finally
            {
                // Keep both the in-memory profile and the exact stored bytes,
                // including absence, intact after exercising real menu saves.
                var original=menu.VisibleSongs.First(s=>s.id==originalId);
                menu.SelectSong(original.catalogId);
                JsonUtility.FromJsonOverwrite(stateJson,game.Progression.State);
                if(hadSave) PlayerPrefs.SetString(PlayerJourney.SaveKey,saved); else PlayerPrefs.DeleteKey(PlayerJourney.SaveKey);
                PlayerPrefs.Save(); menu.Navigate(originalView); game.NotifyChanged();
                report.stateRestored=game.Progression.ToJson()==stateJson;
                report.savedProfileRestored=PlayerPrefs.HasKey(PlayerJourney.SaveKey)==hadSave && (!hadSave || PlayerPrefs.GetString(PlayerJourney.SaveKey)==saved);
                report.passed=report.passed && report.stateRestored && report.savedProfileRestored;
                Directory.CreateDirectory(RadioIslandMenuJobs.ReviewFolder);
                File.WriteAllText(RadioIslandMenuJobs.ReviewFolder+"/live-menu-checks.json",JsonUtility.ToJson(report,true));
                Require(report.stateRestored && report.savedProfileRestored,"Live menu check did not restore the user's profile.");
            }
            Debug.Log("PUBLIC_ISLAND_MENU_LIVE PASS: real library/atlas, both arrow wraps, ResultsNext, hidden API and all public scene-owned island bindings; profile restored.");
        }

        private static StageProof CheckStage(IslandRun game,RadioIslandMenuCatalog content,string id)
        {
            var entry=content.ForSong(id);
            string actualDefinition=AssetDatabase.GetAssetPath(game.IslandStage?.Definition), expectedDefinition=AssetDatabase.GetAssetPath(entry.Definition);
            bool active=game.IslandStage!=null && game.IslandStage.IsActiveFor(id);
            Require(game.Selected.id==id && game.Map.id==id && game.IslandStage!=null && game.IslandStage.Definition==entry.Definition && active,
                "Selected song did not activate its real island chart and scenery: expectedSong="+id+", actualSong="+game.Selected?.id+", map="+game.Map?.id+", actualDefinition="+actualDefinition+", expectedDefinition="+expectedDefinition+", active="+active);
            float expectedLength=new IslandRoute(JsonUtility.FromJson<RouteDocument>(entry.Definition.RouteJson.text).points).Length;
            float actualLength=game.IslandStage.Route!=null?game.IslandStage.Route.Length:0;
            Require(expectedLength>0 && Mathf.Abs(actualLength-expectedLength)<.01f,
                "Selected island route differs from its actual source geometry: "+id+", actualLength="+actualLength+", expectedLength="+expectedLength);
            string actualSky=AssetDatabase.GetAssetPath(RenderSettings.skybox), expectedSky=AssetDatabase.GetAssetPath(entry.Skybox);
            Require(RenderSettings.skybox==entry.Skybox,"Selected island lighting did not switch: "+id+", actualSky="+actualSky+", expectedSky="+expectedSky);
            return new StageProof {song=id,definition=AssetDatabase.GetAssetPath(entry.Definition),chart=AssetDatabase.GetAssetPath(entry.Definition.Chart),
                routeLength=actualLength,expectedRouteLength=expectedLength,currentSky=actualSky,expectedSky=expectedSky,activeIsland=true,correctLighting=true};
        }
        private static void Invoke(RadioMenuPresenter menu,string name)
        {
            var buttons=menu.UICanvas.GetComponentsInChildren<Button>(true).Where(b=>b.name==name).ToArray();
            Require(buttons.Length==1,"Menu button not uniquely found: "+name); buttons[0].onClick.Invoke();
        }
        private static void Require(bool condition,string message) {if(!condition) throw new InvalidOperationException(message);}
    }
}
