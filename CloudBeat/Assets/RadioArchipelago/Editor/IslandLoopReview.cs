using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using CloudBeat.Game;
using RadioArchipelago.UI;
using RhythmGame.Services;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    // Run each real transition in Play Mode. Seeking skips the intervening
    // song body, not the finish jump, opening arc, landing or failure flow.
    [InitializeOnLoad]
    public static partial class IslandLoopReview
    {
        const string Key="RadioArchipelago.LoopQA";
        static bool AudioRun=>SessionState.GetBool(Key+".audio",false);
        static string Folder=>"Library/RadioArchipelago/"+(RestartRun?"RestartTempo":AudioRun?"LoopAudio":"IslandLoopReview");
        const string Pilot="Assets/RadioArchipelago/Scenes/EmeraldAbyssPilot.unity";
        const int Fps=30;
        sealed class Clock : IAudioClock { public double DspTime {get;set;} }
        [Serializable] sealed class Level
        {
            public string song;
            public int transitions, firstLandings, score;
            public int holdPearls, glidePearls, holds, holdsWithGuides, guidePearls;
            public bool passed;
            public float speed;
            public int frames;
        }
        [Serializable] sealed class Report
        {
            public string state="running",error,output;
            public string scope="Play Mode, seeks to each final jump, virtual song clock. 3 continuous seams then deliberate miss on lap 4. No full-song, hardware audio or physical input claims.";
            public bool restored;
            public int wraps, maximumScore, stars;
            public int touchStreak, touchReversals;
            public bool touchHoldExit, touchRestored;
            public double maxClockDelta;
            public List<Level> levels=new();
            public List<RestartSample> restarts=new();
        }
        static readonly FieldInfo ClockField=typeof(IslandRun).GetField("_songClock",BindingFlags.NonPublic|BindingFlags.Instance);
        static readonly FieldInfo Destination=typeof(IslandRun).GetField("_steeringX",BindingFlags.NonPublic|BindingFlags.Instance);
        static readonly PropertyInfo TimeProperty=typeof(IslandRun).GetProperty(nameof(IslandRun.GameTime));
        static bool Active=>SessionState.GetBool(Key,false);
        static Report report;
        static Report Current=>report??=JsonUtility.FromJson<Report>(SessionState.GetString(Key+"report",""));

        static IslandLoopReview()
        {
            EditorApplication.playModeStateChanged+=Mode;
            Application.logMessageReceived+=Log;
            if(Active) EditorApplication.update+=Tick;
        }

        [MenuItem("Ритм облаков/Проверки/Три перехода на каждом острове")]
        public static void Begin()=>StartTest(false);
        public static void BeginAudio()=>StartTest(true);
        static void StartTest(bool audio,bool restart=false)
        {
            Require(!Active && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                !EditorApplication.isUpdating && SceneManager.sceneCount==1 && SceneManager.GetActiveScene().path==Pilot &&
                !SceneManager.GetActiveScene().isDirty,"Start in the clean public island scene.");
            SessionState.SetBool(Key+".audio",audio);
            SessionState.SetBool(Key+".restart",restart);
            if(!audio && !Application.isBatchMode)
                Require(!SessionState.GetBool("RadioArchipelago.EditorReview.viewCaptured",false),"Game View is in use.");
            if(restart)
            {
                SessionState.SetBool(Key+"hadGuide",PlayerPrefs.HasKey(Guide));
                SessionState.SetInt(Key+"guide",PlayerPrefs.GetInt(Guide,0));
            }
            SessionState.SetString(Key+"save",PlayerPrefs.GetString(PlayerJourney.SaveKey,""));
            SessionState.SetBool(Key+"exists",PlayerPrefs.HasKey(PlayerJourney.SaveKey));
            SessionState.SetInt(Key+"hero",PlayerPrefs.GetInt(CourierSelection.PreferenceKey));
            SessionState.SetBool(Key+"savedHero",PlayerPrefs.HasKey(CourierSelection.PreferenceKey));
            SessionState.SetFloat(Key+"delta",Time.captureDeltaTime);
            SessionState.SetFloat(Key+"deadline",(float)EditorApplication.timeSinceStartup+420);
            SessionState.SetBool(Key+"started",false);
            report=new Report {output=Folder+"/"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")};
            if(audio)report.scope="Continuous Unity DSP playback of Lumi-Lai. Automated steering, two full laps, no seeks, no hardware output test.";
            if(restart)report.scope="Play Mode, virtual touch through the first hold, seek to last jump, second lap and miss, UI Home/Retry/Records paths. Virtual song clock.";
            Directory.CreateDirectory(report.output);
            Save();
            SessionState.SetBool(Key,true);
            EditorApplication.update+=Tick;
            try
            {
                var state=new JourneySnapshot{selectedSong=RadioIslandMenuPolicy.SongId(0)};
                if(!audio && !Application.isBatchMode) RadioEditorValidation.SelectGameViewSize(540,960);
                if(restart) PlayerPrefs.SetInt(Guide,1);
                PlayerPrefs.SetString(PlayerJourney.SaveKey,JsonUtility.ToJson(state));
                PlayerPrefs.SetInt(CourierSelection.PreferenceKey,CourierSelection.HeroToken(CourierPrices.Starter));
                PlayerPrefs.Save();
                EditorApplication.EnterPlaymode();
            }
            catch(Exception e){ Fail(e.ToString()); Restore(); throw; }
        }

        static void Save()
        {
            var json=JsonUtility.ToJson(Current,true);
            SessionState.SetString(Key+"report",json);
            File.WriteAllText(Folder+"/report.json",json);
            File.WriteAllText(Current.output+"/report.json",json);
        }
        static void Mode(PlayModeStateChange mode)
        {
            if(!Active)return;
            if(mode==PlayModeStateChange.ExitingPlayMode) {RestoreProfile();EditorApplication.update-=Tick;}
            if(mode==PlayModeStateChange.EnteredEditMode) Restore();
        }
        static void RestoreProfile()
        {
            Time.captureDeltaTime=SessionState.GetFloat(Key+"delta",0);
            string save=SessionState.GetString(Key+"save","");
            bool exists=SessionState.GetBool(Key+"exists",false);
            if(exists) PlayerPrefs.SetString(PlayerJourney.SaveKey,save);
            else PlayerPrefs.DeleteKey(PlayerJourney.SaveKey);
            int hero=SessionState.GetInt(Key+"hero",0);
            bool savedHero=SessionState.GetBool(Key+"savedHero",false);
            if(savedHero) PlayerPrefs.SetInt(CourierSelection.PreferenceKey,hero);
            else PlayerPrefs.DeleteKey(CourierSelection.PreferenceKey);
            if(RestartRun)
            {
                if(SessionState.GetBool(Key+"hadGuide",false)) PlayerPrefs.SetInt(Guide,SessionState.GetInt(Key+"guide",0));
                else PlayerPrefs.DeleteKey(Guide);
            }
            PlayerPrefs.Save();
            Current.restored=PlayerPrefs.HasKey(PlayerJourney.SaveKey)==exists &&
                PlayerPrefs.GetString(PlayerJourney.SaveKey,"")==save &&
                PlayerPrefs.HasKey(CourierSelection.PreferenceKey)==savedHero &&
                PlayerPrefs.GetInt(CourierSelection.PreferenceKey)==hero &&
                (!RestartRun || PlayerPrefs.HasKey(Guide)==SessionState.GetBool(Key+"hadGuide",false) &&
                    PlayerPrefs.GetInt(Guide)==SessionState.GetInt(Key+"guide",0));
        }
        static void Restore()
        {
            EditorApplication.update-=Tick;
            RestoreProfile();
            if(!AudioRun && !Application.isBatchMode)
            {
                try { RadioEditorValidation.RestoreGameView(); }
                catch(Exception e) { Fail(e.ToString()); }
            }
            Current.state=Current.state=="completed" && Current.restored && !SceneManager.GetActiveScene().isDirty &&
                string.IsNullOrEmpty(Current.error) ? "passed" : "failed";
            SessionState.SetBool(Key,false);
            if(Current.restored)SessionState.EraseString(Key+"save");
            Save();
        }
        static void Log(string text,string trace,LogType kind)
        {
            if(Active && kind is LogType.Exception or LogType.Error or LogType.Assert)
                Fail(text+"\n"+trace);
        }
        static void Fail(string error)
        {
            if(string.IsNullOrEmpty(Current.error))Current.error=error;
            SessionState.SetString(Key+"report",JsonUtility.ToJson(Current));
        }
        static void Stop()
        {
            EditorApplication.update-=Tick;
            Save();
            if(EditorApplication.isPlayingOrWillChangePlaymode)EditorApplication.isPlaying=false;
            else Restore();
        }
        static void Tick()
        {
            if(!Active)return;
            try
            {
                if(!string.IsNullOrEmpty(Current.error)) {Stop();return;}
                Require(EditorApplication.timeSinceStartup<SessionState.GetFloat(Key+"deadline",0),"Endless review timed out.");
                if(!EditorApplication.isPlaying || SessionState.GetBool(Key+"started",false))return;
                var game=Object.FindAnyObjectByType<IslandRun>();
                if(game==null || game.Phase!=RunPhase.Menu || game.Presenter is not RadioMenuPresenter menu || !menu.UICanvas)return;
                SessionState.SetBool(Key+"started",true);
                Time.captureFramerate=AudioRun?0:Fps;
                menu.StartCoroutine(Check(RestartRun?ExerciseRestarts(game,menu):AudioRun?RealClock(game):Exercise(game,menu)));
            }
            catch(Exception e){Fail(e.ToString());Stop();}
        }
        static IEnumerator Check(IEnumerator exercise)
        {
            while(Active)
            {
                try {if(!exercise.MoveNext())break;}
                catch(Exception e){Fail(e.ToString());break;}
                yield return exercise.Current;
            }
            Stop();
        }
        static void Require(bool ok,string message)
        {
            if(!ok) throw new InvalidOperationException(message);
        }

        static IEnumerator Exercise(IslandRun game,RadioMenuPresenter menu)
        {
            yield return null;
            var clock=new Clock {DspTime=AudioSettings.dspTime};
            ClockField.SetValue(game,clock);
            game.SetVolume(0);
            game.Endless=true;
            var end=Application.isBatchMode ? null : new WaitForEndOfFrame();
            var labels=menu.UICanvas.GetComponentsInChildren<TMP_Text>(true);
            var badge=labels.Single(t=>t.name=="Lap");
            var number=labels.Single(t=>t.name=="LapNumber");
            var tempo=labels.Single(t=>t.name=="LapTempo");
            string[] tempos={"Темп ×1","Темп ×1,05","Темп ×1,10","Темп ×1,15"};
            for(int index=0;index<menu.VisibleSongs.Count;index++)
            {
                var song=menu.VisibleSongs[index];
                var level=new Level {song=song.id};
                Current.levels.Add(level); Save();
                if (index>0) game.Progression.SaveAttempt(menu.VisibleSongs[index-1].id,3,1,false,true,DateTime.Today);
                Require(menu.SelectSong(song.catalogId),"Selection failed "+song.id);
                game.BeginRun();
                game.Music.Stop();
                // Unity destroys the previous island's disabled proxies at frame end.
                // Wait with the virtual song clock still parked at the start.
                yield return end;
                var stage=game.IslandStage;
                var songMap=game.Map;
                foreach(var tile in game.Tiles.Where(t=>t.element.id==9 || t.element.id==5))
                {
                    bool hold=tile.element.id==9;
                    var bead=tile.transform.Find(hold?"Point":"Sphere");
                    Require(bead && bead.GetComponentsInChildren<MeshRenderer>(true).Length==1 &&
                        !bead.GetComponentInChildren<ParticleSystem>(true) && tile.transform.Find("Chime/Grace") &&
                        tile.GetComponent<Collider>().enabled,"Unexpected checkpoint on "+song.id);
                    if(hold) level.holdPearls++; else level.glidePearls++;
                }
                Require(level.holdPearls==songMap.segments.Where(s=>s.kind=="Hold").Sum(s=>
                    (s.holdTicks??Array.Empty<HoldTick>()).Count(t=>t.z>s.z+.01f)) &&
                    level.glidePearls==songMap.elements.Count(e=>e.id==5),"Missing pearl on "+song.id);
                var views=stage.transform.Find("Island stage world view/Route tile visual proxies");
                var guides=views.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name=="Hold guide pearl").ToArray();
                foreach(var tile in game.Tiles.Where(t=>t.element.id==2 || t.element.id==3))
                {
                    level.holds++;
                    float last=tile.initialZ;
                    int count=0;
                    foreach(var tick in tile.segment.holdTicks)
                    {
                        if(tick.z<=last+.01f) continue;
                        count+=Mathf.CeilToInt((tick.z-last)*stage.Definition.DistanceScale/2f)-1;
                        last=tick.z;
                    }
                    var parent=views.Find("Island "+tile.element.kind+" "+tile.element.sourceIndex);
                    int actual=guides.Count(r=>r.transform.parent==parent);
                    Require(parent && actual==count,
                        $"Guide density on {song.id} / {tile.element.sourceIndex}: expected {count}, found {actual}, parent {parent}.");
                    if(count>0) level.holdsWithGuides++;
                    level.guidePearls+=count;
                }
                Require(level.guidePearls==guides.Length && guides.All(r=>r.enabled && r.sharedMaterial &&
                    r.GetComponent<MeshFilter>().sharedMesh && !r.GetComponentInChildren<Collider>(true) &&
                    !r.GetComponentInChildren<RhythmPad>(true) && !r.GetComponentInChildren<ParticleSystem>(true)),
                    "Guide pearls must be purely visual on "+song.id);
                var finish=game.Tiles.Single(t=>t.element.kind=="FinishJump");
                var first=game.Tiles.First(t=>t.element.kind!="Start" && t.element.id<=4);
                var exit=game.Tiles.FirstOrDefault(t=>t.element.id==10);
                var starBatch=game.Tiles.FirstOrDefault(t=>t.GlideStars!=null)?.GlideStars;
                var z=finish.initialZ;
                Require(game.LapNumber==1 && game.PlaybackRate==1f && game.Phase==RunPhase.Playing &&
                    stage.IsActiveFor(song.id) && game.Map.id==song.id,"Wrong first lap.");
                for(int lap=1;lap<=3;lap++)
                {
                    if(starBatch!=null)
                    {
                        var star=starBatch[0];
                        Require(starBatch.Collect(star.x,star.z,stage.Definition.LateralScale,stage.Definition.DistanceScale) &&
                            !starBatch.Collect(star.x,star.z,stage.Definition.LateralScale,stage.Definition.DistanceScale),
                            "Pickup did not reset or paid twice.");
                    }
                    int score=game.Score;
                    double seconds=finish.element.gameTime;
                    clock.DspTime+=(seconds-game.GameTime)/game.PlaybackRate;
                    TimeProperty.SetValue(game,seconds);
                    foreach(var tile in game.Tiles)
                    {
                        if(tile.initialZ<z)tile.MarkConsumed();
                        tile.Tick(z);
                    }
                    game.Actor.position=finish.ContactPosition+Vector3.up*JumpPhysics.GroundOffset;
                    Destination.SetValue(game,game.Actor.position.x);
                    Physics.SyncTransforms();
                    game.HitPad(finish);
                    stage.UpdatePresentation(game.Actor.position,true);
                    Require(finish.consumed && game.Score>score,"No final jump or score.");
                    int launchScore=game.Score;
                    float speed=game.PlaybackRate;
                    bool covered=false;
                    int ticks=0;
                    while (game.LapNumber==lap)
                    {
                        Require(++ticks<=Fps*2,"Timed out on the last jump.");
                        if(!covered && game.LapCloud>.95f)
                        {
                            Require(number.isActiveAndEnabled && number.text=="Круг "+(lap+1) &&
                                tempo.isActiveAndEnabled && tempo.text==tempos[lap] && !badge.isActiveAndEnabled &&
                                !tempo.isTextTruncated,"Conflicting or missing tempo during lap change.");
                            if(index==0) Shot("Transition"+(lap+1));
                            covered=true;
                        }
                        if(!Application.isBatchMode && lap==1) Capture(level);
                        clock.DspTime+=1d/Fps;
                        yield return end;
                        CheckActive();
                    }
                    level.transitions++;
                    Require(guides.All(r=>r && r.enabled),"Guide pearls did not reset on lap "+game.LapNumber);
                    Require(game.LapNumber==lap+1 && covered && game.GameTime<.1,"Missed lap handoff.");
                    Require(badge.isActiveAndEnabled && badge.text=="Круг "+(lap+1)+" · "+tempos[lap] &&
                        !badge.isTextTruncated,"Wrong tempo on the first frame of the new lap.");
                    Require(game.PlaybackRate>speed && Mathf.Abs(game.Music.pitch-game.PlaybackRate)<.001f &&
                        game.Music.loop && game.Score==launchScore,"Music speed, loop or score changed at the seam.");
                    Require(game.Map==songMap && game.Tiles.Contains(finish) && finish.initialZ==z &&
                        !finish.consumed && !first.consumed && (starBatch==null || !starBatch[0].collected),
                        "The lap allocated a new track, shifted or left consumed tiles.");
                    Require(Vector3.Distance(stage.WorldActorPosition,stage.Route.Evaluate(stage.Definition.StartDistance).Position)<3,
                        "Actor did not return to the entrance.");
                    if(lap==3)break;
                    while(!first.consumed)
                    {
                        Require(++ticks<=Fps*3,"No first landing on new lap.");
                        Destination.SetValue(game,first.ContactPosition.x);
                        if(!Application.isBatchMode && lap==1)Capture(level);
                        clock.DspTime+=1d/Fps;
                        yield return end;
                        CheckActive();
                    }
                    Require(game.Score>launchScore,"First note did not increase score.");
                    level.firstLandings++;

                    void CheckActive()
                    {
                        Require(game.Phase==RunPhase.Playing && !game.WinSequence && !stage.Celebration.Started &&
                            stage.VisibleFinishCoinCount==0 && (!exit || !exit.gameObject.activeInHierarchy),
                            "Lost active loop or triggered a normal finale.");
                    }
                }
                level.speed=game.PlaybackRate;
                // Miss the first landing on lap four. No reward, continue
                // prompt, campaign completion or new island should be granted.
                for (int j=0;j<Fps*3 && game.Phase==RunPhase.Playing;j++)
                {
                    Destination.SetValue(game,first.ContactPosition.x>=0 ? -1.5f : 1.5f);
                    clock.DspTime+=1d/Fps;
                    yield return end;
                }
                level.score=game.Score;
                Require(game.Phase==RunPhase.Results && !game.CanRevive && !game.WinSequence &&
                    game.Progression.BestScore(song.id,true)==game.Score && game.Progression.SongProgress(song.id).starts==1 &&
                    game.Progression.SongProgress(song.id).completions==0 &&
                    RadioIslandMenuPolicy.FirstUnfinished(game.Progression)==index,
                    "Miss did not preserve the separate record or affected campaign progress.");
                level.passed=true;
                Save();
                game.Home();yield return null;
            }
            Require(Current.levels.Count==RadioIslandMenuPolicy.IslandCount,"Incomplete public level coverage.");
            Current.state="completed";Save();
        }

        static IEnumerator RealClock(IslandRun game)
        {
            game.SetVolume(0);
            game.Endless=true;
            game.BeginRun();
            int lap=1,previous=0;
            var end=new WaitForEndOfFrame();
            var level=new Level {song=game.Selected.id};
            Current.levels.Add(level);
            for(;;)
            {
                yield return end;
                Require(game.Phase==RunPhase.Playing && !game.WinSequence && !game.IslandStage.Celebration.Started &&
                    game.IslandStage.VisibleFinishCoinCount==0,"Interrupted after "+game.GameTime+" seconds at lap "+lap);
                if(game.LapNumber!=lap)
                {
                    lap=game.LapNumber;level.transitions++;level.speed=game.PlaybackRate;
                    Require(game.Score>=Current.maximumScore && Mathf.Abs(game.Music.pitch-level.speed)<.001f,"Score or speed mismatch");
                    Save();
                }
                Current.maximumScore=Math.Max(Current.maximumScore,game.Score);
                Current.stars=game.RunStarCount;
                int now=game.Music.timeSamples;
                if (now+game.Music.clip.frequency<previous)Current.wraps++;
                previous=now;
                if(game.GameTime>game.Map.delayTime+.2 && game.Music.isPlaying)
                {
                    var actual=(double)now/game.Music.clip.frequency;
                    Current.maxClockDelta=Math.Max(Current.maxClockDelta,Math.Abs(actual-game.GameTime+game.Map.delayTime));
                }
                if(lap==3 && game.GameTime>2) break;
                float z=game.Actor.position.z;
                float x=0;
                if (game.Support && game.Support.element.id==4 && game.Support.segment!=null)
                {
                    var points=game.Support.segment.path;
                    float ahead=z+game.Map.forwardSpeed*.078f*game.PlaybackRate;
                    x=points[points.Length-1].x;
                    for(int i=1;i<points.Length;i++) if(ahead<=points[i].z)
                    {
                        x=Mathf.Lerp(points[i-1].x,points[i].x,Mathf.InverseLerp(points[i-1].z,points[i].z,ahead));
                        break;
                    }
                }
                else if(game.Support)x=game.Support.CenterX;
                else foreach(var tile in game.Tiles)
                    if(!tile.consumed && tile.element.id!=7 && tile.element.id!=8 && tile.element.id!=10 && tile.initialZ>z-.1f)
                    {x=tile.ContactPosition.x;break;}
                Destination.SetValue(game,x);
            }
            Require(Current.wraps==2 && level.transitions==2 && Current.maxClockDelta<.09,
                "Playback synchronization outside the 90 ms monitoring window: "+Current.maxClockDelta+" s, wraps "+Current.wraps);
            level.passed=true;
            Current.state="completed";Save();
        }

        static void Capture(Level level)
        {
            string path=Current.output+"/"+level.song;
            if(level.frames==0)Directory.CreateDirectory(path);
            var shot=ScreenCapture.CaptureScreenshotAsTexture();
            try {File.WriteAllBytes($"{path}/{level.frames++:D4}.jpg",shot.EncodeToJPG(90));}
            finally{Object.Destroy(shot);}
        }
    }
}
