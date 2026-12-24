using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CloudBeat.Game;
using RadioArchipelago.UI;
using RadioArchipelago.World;
using RhythmGame.Services;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    // Only the transient Play copy uses Android's deferred island binding.
    [InitializeOnLoad]
    public static partial class MobileLaunchReview
    {
        const string Key="CloudBeat.MobileLaunch";
        static bool LightingReview=>SessionState.GetBool(Key+".light",false);
        static int StoreWidth=>SessionState.GetInt(Key+".store",0);
        static int LanguageWidth=>SessionState.GetInt(Key+".language",0);
        static bool HoldReview=>SessionState.GetBool(Key+".holds",false);
        static bool HouseReview=>SessionState.GetBool(Key+".house",false);
        static bool ClearanceReview=>SessionState.GetBool(Key+".clearance",false);
        static string Folder=>"Library/RadioArchipelago/"+(ClearanceReview?"PadClearance":HouseReview?"HouseAds":HoldReview?"HoldGuides":LanguageWidth>0?"Language"+LanguageWidth:
            StoreWidth>0?"Store"+StoreWidth:LightingReview?"CourierLight":"MobileLaunch");
        const string Guide="DancingCatsClone.v1.howToPlaySeen";
        [Serializable] sealed class Slot { public string key; public bool had; public int value; }
        [Serializable] sealed class Backup { public string profile; public bool had; public Slot[] slots; }
        [Serializable] sealed class Report
        {
            public string state="running",error="";
            public string scope="Play Mode copy with Android binding. Real menu button, timed chart steps, scripted lateral positions, normal physics and audio source. No device latency measurement.";
            public bool detached,menuOnly,asyncLoad,worldReady,preferencesRestored,viewRestored,sceneClean;
            public int scheduleCount,contacts,pearlRequests,pearlSubmits,pearlReturns;
            public int[] scores=new int[3],streaks=new int[3],requests=new int[3],samples=new int[3];
            public float[] offsets=new float[3];
        }
        sealed class Clock : IAudioClock { public double DspTime {get;set;} }
        static Report cached;
        static Report R=>cached??=JsonUtility.FromJson<Report>(SessionState.GetString(Key+".report",""));
        static bool Active=>SessionState.GetBool(Key,false);
        static Backup Saved=>JsonUtility.FromJson<Backup>(SessionState.GetString(Key+".backup",""));
        static bool Clean=>SceneManager.sceneCount==1 && SceneManager.GetActiveScene().path==CloudBeatBuild.MainScene &&
            !SceneManager.GetActiveScene().isDirty && (!EditorSceneManager.playModeStartScene ||
            AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene)==CloudBeatBuild.MainScene);

        static MobileLaunchReview()
        {
            SceneManager.sceneLoaded+=Loaded;
            EditorApplication.playModeStateChanged+=Mode;
            Application.logMessageReceived+=Log;
            EditorApplication.quitting+=Quit;
            if(Active) EditorApplication.update+=Tick;
        }

        static void Loaded(Scene scene,LoadSceneMode mode)
        {
            if (Active && Application.isPlaying && scene.path==CloudBeatBuild.MainScene)
                Detach();
        }

        public static void Begin()=>Begin(false);
        public static void BeginLighting()=>Begin(true);
        public static void BeginStore(bool small)=>Begin(false,small?320:1080);
        public static void BeginLanguage(bool small)=>Begin(false,0,small?320:590);
        public static void BeginHoldGuides()=>Begin(false,holds:true);
        public static void BeginHouseAds()=>Begin(false,house:true);
        public static void BeginClearance()=>Begin(false,clearance:true);
        static void Begin(bool lighting,int storeWidth=0,int languageWidth=0,bool holds=false,bool house=false,bool clearance=false)
        {
            Require(Clean && !Active && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                !EditorApplication.isUpdating && !SessionState.GetBool("RadioArchipelago.EditorReview.viewCaptured",false),
                "Start from a clean, idle public scene.");
            Require(!EditorSettings.enterPlayModeOptionsEnabled ||
                (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableSceneReload)==0,"Scene reload required for an isolated review.");
            var catalog=AssetDatabase.LoadAssetAtPath<CourierCatalog>("Assets/RadioArchipelago/Content/CourierCatalog.asset");
            var keys=catalog.entries.SelectMany(h=>Enum.GetNames(typeof(CourierEquipmentKind))
                .Select(k=>"RadioArchipelago.v1.outfit."+h.id+"."+k)).Concat(new[]{Guide,CourierSelection.PreferenceKey,RadioMenuPresenter.LanguageKey});
            var backup=new Backup {had=PlayerPrefs.HasKey(PlayerJourney.SaveKey),profile=PlayerPrefs.GetString(PlayerJourney.SaveKey,""),
                slots=keys.Distinct().Select(k=>new Slot{key=k,had=PlayerPrefs.HasKey(k),value=PlayerPrefs.GetInt(k)}).ToArray()};
            SessionState.SetBool(Key+".light",lighting);
            SessionState.SetBool(Key+".clearance",clearance);
            SessionState.SetBool(Key+".holds",holds);
            SessionState.SetBool(Key+".house",house);
            SessionState.SetBool("CloudBeat.QA.HouseAds",house);
            SessionState.SetInt(Key+".store",storeWidth);
            SessionState.SetInt(Key+".language",languageWidth);
            Directory.CreateDirectory(Folder);
            cached=new Report();
            if(clearance) cached.scope="Live island plant geometry against pad tops, including landing dip and moving lanes. NoriNo source 56 replay.";
            if(house) cached.scope="Validated VPN without uplink, one revive, second miss, reconnect and dismiss. Offline transition after skipping bonus. Cancel, retry, double stars once and continue without a second ad. RU/EN timers.";
            if(holds) cached.scope="LumiLai mobile run past the short and curved holds, scripted steering and virtual song clock.";
            if(lighting) cached.scope="Live mobile menu, workshop and shaded and sunny island views. Scripted steering, virtual song clock.";
            if(languageWidth>0) cached.scope="Play Mode language switches, settings, menu, guide, wardrobe, game and results at width "+languageWidth;
            if(storeWidth>0) cached.scope="Offline store capture. Play Mode, isolated profile, actual menus and game, scripted input and selected jumps.";
            Save();
            SessionState.SetString(Key+".backup",JsonUtility.ToJson(backup));
            SessionState.SetFloat(Key+".deadline",(float)EditorApplication.timeSinceStartup+(storeWidth>0?600:240));
            SessionState.SetBool(Key+".started",false);
            SessionState.SetBool(Key,true);
            EditorApplication.update+=Tick;
            try
            {
                if(languageWidth>0) RadioEditorValidation.SelectGameViewSize(languageWidth,languageWidth==320?568:1280);
                else if(storeWidth>0) RadioEditorValidation.SelectGameViewSize(storeWidth,storeWidth==320?568:1920);
                else if(lighting || holds || clearance) RadioEditorValidation.SelectGameViewSize(590,1280);
                else RadioEditorValidation.SelectGameViewSize(540,960);
                foreach(var slot in backup.slots) PlayerPrefs.DeleteKey(slot.key);
                // Cover both first run (no preference) and launch with an existing choice.
                if(languageWidth==320) PlayerPrefs.SetInt(RadioMenuPresenter.LanguageKey,1);
                PlayerPrefs.SetInt(Guide,1);
                PlayerPrefs.SetString(PlayerJourney.SaveKey,JsonUtility.ToJson(new JourneySnapshot{selectedSong="LumiLai"}));
                PlayerPrefs.Save();
                EditorApplication.EnterPlaymode();
            }
            catch(Exception e){Fail(e.ToString());Restore();throw;}
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Detach()
        {
            if(!Active || !Application.isPlaying || R.detached) return;
            try
            {
                var stage=Object.FindAnyObjectByType<IslandStagePresentation>(FindObjectsInactive.Include);
                if(!stage || stage.gameObject.scene.path!=CloudBeatBuild.MainScene || EditorUtility.IsPersistent(stage))return;
                MobileMenuScene.DetachStage(stage);
                R.detached=!stage.Definition;
                Save();
            }
            catch(Exception e){Fail(e.ToString());}
        }

        static void Mode(PlayModeStateChange mode)
        {
            if(!Active)return;
            if(mode==PlayModeStateChange.EnteredPlayMode) Detach();
            if(mode==PlayModeStateChange.ExitingPlayMode) { EditorApplication.update-=Tick; RestorePrefs(); }
            if(mode==PlayModeStateChange.EnteredEditMode) Restore();
        }

        static void Tick()
        {
            if(!Active)return;
            try
            {
                if(!string.IsNullOrEmpty(R.error)){Stop();return;}
                Require(EditorApplication.timeSinceStartup<SessionState.GetFloat(Key+".deadline",0),"Mobile launch review timeout.");
                if(!EditorApplication.isPlaying || SessionState.GetBool(Key+".started",false))return;
                var game=Object.FindAnyObjectByType<IslandRun>();
                if(!game || game.Phase!=RunPhase.Menu || game.Presenter is not RadioMenuPresenter menu || !menu.UICanvas)return;
                SessionState.SetBool(Key+".started",true);
                menu.StartCoroutine(Guard(ClearanceReview?CheckClearance(game,menu):HouseReview?CheckHouseAds(game,menu):HoldReview?CheckHoldGuides(game,menu):LanguageWidth>0?CheckLanguages(game,menu):
                    StoreWidth>0?CheckStore(game,menu):LightingReview?CheckLighting(game,menu):Exercise(game,menu)));
            }
            catch(Exception e){Fail(e.ToString());Stop();}
        }
        static IEnumerator Guard(IEnumerator test)
        {
            while(Active)
            {
                bool next;
                try {next=test.MoveNext();}
                catch(Exception e){Fail(e.ToString());Stop();yield break;}
                if(!next){R.state="completed";Stop();yield break;}
                yield return test.Current;
            }
        }

        static IEnumerator Exercise(IslandRun game,RadioMenuPresenter menu)
        {
            var end=new WaitForEndOfFrame();
            yield return end;
            var play=menu.UICanvas.GetComponentsInChildren<Button>().Single(b=>b.name=="PlayButton");
            R.menuOnly=R.detached && play.isActiveAndEnabled && play.IsInteractable() &&
                game.Tiles.Count==0 && game.Map==null && game.IslandStage && !game.IslandStage.Definition;
            Require(R.menuOnly,$"Expected the menu before Play. Detached {R.detached}, interactable {play.IsInteractable()}, tiles {game.Tiles.Count}, map {game.Map?.id}, stage {game.IslandStage?.Definition?.SongId}.");
            Shot("Menu");
            var field=typeof(IslandRun).GetField("_songClock",BindingFlags.NonPublic|BindingFlags.Instance);
            var steer=typeof(IslandRun).GetField("_steeringX",BindingFlags.NonPublic|BindingFlags.Instance);
            var saved=field.GetValue(game);
            var clock=new Clock{DspTime=AudioSettings.dspTime};
            field.SetValue(game,clock);
            void Observe(IslandRun.EditorTimingSample sample)
            {
                if(sample.game!=game)return;
                if(sample.stage=="schedule")R.scheduleCount++;
                if(sample.stage=="score-contact")R.contacts++;
                if(sample.resource!="Pearl")return;
                if(sample.stage=="effect-request")R.pearlRequests++;
                if(sample.stage=="effect-submit")R.pearlSubmits++;
                if(sample.stage=="effect-return")R.pearlReturns++;
            }
            IslandRun.EditorTimingObserved+=Observe;
            try
            {
                play.onClick.Invoke();
                R.asyncLoad=game.Phase==RunPhase.Menu && game.Map==null && game.Tiles.Count==0;
                Save();
                Require(R.asyncLoad,"Play did not defer the first island.");
                while(game.Phase==RunPhase.Menu)yield return end;
                R.worldReady=game.Phase==RunPhase.Playing && game.Map?.id=="LumiLai" &&
                    game.IslandStage.IsActiveFor("LumiLai") && game.Tiles.Count>3;
                Require(R.worldReady,"First island did not finish loading.");
                var notes=game.Tiles.Where(t=>!t.consumed && t.element.id==0 && t.element.kind=="Jump").Take(3).ToArray();
                var music=game.Music.clip;
                while(!game.Music.isPlaying || game.Music.timeSamples<200)yield return end;
                for(int i=0;i<notes.Length;i++)
                {
                    float offset=i==1?.42f:0f;
                    var at=notes[i].ContactPosition;
                    var x=at.x+offset/game.IslandLateralScale;
                    // Keep the pad's hit area and input checks intact. Substep
                    // through the real jump, targeting centre / edge / centre.
                    steer.SetValue(game,x);
                    game.Actor.position=new Vector3(x,game.Actor.position.y,game.Actor.position.z);
                    for(int j=0;j<100 && !notes[i].consumed;j++)
                    {
                        clock.DspTime+=1d/60;
                        yield return end;
                        Require(game.Phase==RunPhase.Playing,"Lost a valid landing.");
                    }
                    Require(notes[i].consumed,"The landing did not reach HitPad.");
                    R.offsets[i]=(game.Actor.position.x-at.x)*game.IslandLateralScale;
                    R.scores[i]=game.Score; R.streaks[i]=game.Streak; R.requests[i]=R.pearlRequests;
                    R.samples[i]=game.Music.timeSamples;
                    Require(game.Music.isPlaying && game.Music.clip==music && R.scheduleCount==1,"The music stopped or was rescheduled.");
                    Shot("Landing"+(i+1));
                    Save();
                }
                Require(R.contacts==3 && R.scores.SequenceEqual(new[]{50,75,125}) &&
                    R.streaks.SequenceEqual(new[]{1,0,1}),"Unexpected score or streak.");
                Require(R.requests.SequenceEqual(new[]{1,1,2}) && R.pearlSubmits==2 && R.pearlReturns==2,
                    "Expected Pearl only on the two centred hits.");
                Require(R.samples[0]<R.samples[1] && R.samples[1]<R.samples[2],"Music cursor did not advance.");
            }
            finally
            {
                IslandRun.EditorTimingObserved-=Observe;
                if(game)field.SetValue(game,saved);
            }
        }

        static void Shot(string name)
        {
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(Folder+"/"+name+".png",image.EncodeToPNG()); }
            finally {if(image)Object.Destroy(image);}
        }
        static void Log(string message,string trace,LogType kind)
        {
            if(Active && kind is LogType.Error or LogType.Exception or LogType.Assert) Fail(message+"\n"+trace);
        }
        static void Quit(){if(Active) RestorePrefs();}
        static void RestorePrefs()
        {
            SessionState.SetBool("CloudBeat.QA.HouseAds",false);
            var b=Saved;
            if(b.had)PlayerPrefs.SetString(PlayerJourney.SaveKey,b.profile);
            else PlayerPrefs.DeleteKey(PlayerJourney.SaveKey);
            foreach(var s in b.slots)if(s.had)PlayerPrefs.SetInt(s.key,s.value);else PlayerPrefs.DeleteKey(s.key);
            PlayerPrefs.Save();
            R.preferencesRestored=PlayerPrefs.HasKey(PlayerJourney.SaveKey)==b.had &&
                PlayerPrefs.GetString(PlayerJourney.SaveKey,"")==b.profile &&
                b.slots.All(s=>PlayerPrefs.HasKey(s.key)==s.had && PlayerPrefs.GetInt(s.key)==s.value);
        }
        static void Restore()
        {
            EditorApplication.update-=Tick;
            try {RestorePrefs();}catch(Exception e){Fail(e.ToString());}
            try {RadioEditorValidation.RestoreGameView();R.viewRestored=true;}catch(Exception e){Fail(e.ToString());}
            R.sceneClean=Clean;
            R.state=R.state=="completed" && string.IsNullOrEmpty(R.error) &&
                R.viewRestored && R.preferencesRestored && R.sceneClean ? "passed" : "failed";
            SessionState.SetBool(Key,false);
            if(R.preferencesRestored)SessionState.EraseString(Key+".backup");
            Save();
        }
        static void Stop()
        {
            EditorApplication.update-=Tick;
            Save();
            if(EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.isPlaying=false; else Restore();
        }
        static void Save()
        {
            string json=JsonUtility.ToJson(R,true);
            SessionState.SetString(Key+".report",json);
            File.WriteAllText(Folder+"/report.json",json);
        }
        static void Fail(string message)
        {
            if(string.IsNullOrEmpty(R.error))R.error=message;
            R.state="failed";
            SessionState.SetString(Key+".report",JsonUtility.ToJson(R));
        }
        static void Require(bool ok,string message) {if(!ok)throw new InvalidOperationException(message);}
    }
}

