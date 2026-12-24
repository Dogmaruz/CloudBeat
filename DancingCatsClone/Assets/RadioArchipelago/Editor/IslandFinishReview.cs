using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CloudBeat.Game;
using RadioArchipelago.UI;
using RadioArchipelago.World;
using RhythmGame.Services;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    /// <summary>Short visual regression runs from the last few tiles. No full-song or DSP timing claims.</summary>
    [InitializeOnLoad]
    public static class IslandFinishReview
    {
        const string Key="RadioArchipelago.IslandFinishReview", Folder="Library/RadioArchipelago/IslandFinishReview";
        const string Guide="DancingCatsClone.v1.howToPlaySeen", Pilot="Assets/RadioArchipelago/Scenes/EmeraldAbyssPilot.unity";
        const int Fps=24, Width=540, Height=960;
        static readonly string[] Heroes={"sail","signal","orbit","soli","fira","miro","boro","piko","rumi","soli","vela"};
        static readonly FieldInfo ClockField=Field("_songClock"), Destination=Field("_steeringX");
        static FieldInfo Field(string name) => typeof(IslandRun).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance);
        sealed class FrameClock : IAudioClock { public double DspTime { get; set; } }

        [Serializable] sealed class Backup
        {
            public bool hadProfile,hadGuide,hadCourier;
            public string profile;
            public int guide,courier;
            public float delta;
        }
        [Serializable] sealed class Level
        {
            public string song,hero,error;
            public int frames,airborne,grounded,coins,rewardBursts,turn,dance,leftSteps,rightSteps,fireworks;
            public int celebrationCounterFrames,starsAtResults;
            public float maxRouteError,maxHeightError,maxDanceCenterError;
            public double startSeconds,finishJumpSeconds;
            public bool results,passed;
        }
        [Serializable] sealed class Report
        {
            public string state="running",error,output;
            public string scope="Play Mode Game View. One seek to an existing jump per song, scripted lateral targets, silent fixed-step clock. Native contacts, camera, rewards and celebration.";
            public int fps=Fps,width=Width,height=Height;
            public bool preferencesRestored,viewRestored,sceneClean;
            public List<Level> levels=new();
        }

        static bool Active => SessionState.GetBool(Key,false);
        static Report report;
        static Report Current => report ??= JsonUtility.FromJson<Report>(SessionState.GetString(Key+".report",""));
        static Backup Saved => JsonUtility.FromJson<Backup>(SessionState.GetString(Key+".backup",""));

        static IslandFinishReview()
        {
            EditorApplication.playModeStateChanged+=OnMode;
            Application.logMessageReceived+=OnLog;
            if(Active) EditorApplication.update+=Tick;
        }

        [MenuItem("Radio Archipelago/Review all island finishes")]
        public static void Begin()
        {
            Require(!Active && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                !EditorApplication.isUpdating && !EditorApplication.isPaused &&
                !SessionState.GetBool("RadioArchipelago.EditorReview.viewCaptured",false),"Start from an idle Editor.");
            Require(CleanPilot(),"Open the saved Emerald Abyss pilot scene before reviewing finishes.");
            var backup=new Backup {
                hadProfile=PlayerPrefs.HasKey(PlayerJourney.SaveKey),profile=PlayerPrefs.GetString(PlayerJourney.SaveKey,""),
                hadGuide=PlayerPrefs.HasKey(Guide),guide=PlayerPrefs.GetInt(Guide),
                hadCourier=PlayerPrefs.HasKey(CourierSelection.PreferenceKey),courier=PlayerPrefs.GetInt(CourierSelection.PreferenceKey),
                delta=Time.captureDeltaTime
            };
            report=new Report {output=Folder+"/"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")};
            Directory.CreateDirectory(report.output);
            Persist();
            SessionState.SetString(Key+".backup",JsonUtility.ToJson(backup));
            SessionState.SetFloat(Key+".deadline",(float)EditorApplication.timeSinceStartup+420);
            SessionState.SetBool(Key+".started",false);
            SessionState.SetBool(Key,true);
            EditorApplication.update+=Tick;
            try
            {
                RadioEditorValidation.SelectGameViewSize(Width,Height);
                PlayerPrefs.SetString(PlayerJourney.SaveKey,JsonUtility.ToJson(new JourneySnapshot
                    { selectedSong=RadioIslandMenuPolicy.SongId(0) }));
                PlayerPrefs.SetInt(Guide,1);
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
                Time.captureDeltaTime=Saved.delta;
                RestorePreferences();
            }
            if(mode==PlayModeStateChange.EnteredEditMode) Restore();
        }

        static void OnLog(string message,string trace,LogType kind)
        {
            if(Active && (kind==LogType.Exception || kind==LogType.Error || kind==LogType.Assert))
                Fail(message+"\n"+trace);
        }

        static void Tick()
        {
            if(!Active) return;
            try
            {
                if(!string.IsNullOrEmpty(Current.error)) { Stop(); return; }
                if(EditorApplication.timeSinceStartup>SessionState.GetFloat(Key+".deadline",0))
                    throw new TimeoutException("Timed out waiting for the finish capture in the Game View.");
                if(!EditorApplication.isPlaying || SessionState.GetBool(Key+".started",false)) return;
                var game=Object.FindAnyObjectByType<IslandRun>();
                if(game==null || game.Phase!=RunPhase.Menu || game.Presenter is not RadioMenuPresenter menu || !menu.UICanvas) return;
                Require(menu.VisibleSongs.Count==Heroes.Length && ClockField!=null && Destination!=null,"Unexpected public menu or controller.");
                SessionState.SetBool(Key+".started",true);
                Time.captureFramerate=Fps;
                menu.StartCoroutine(Review(game,menu));
            }
            catch(Exception e) { Fail(e.ToString()); Stop(); }
        }

        static IEnumerator Review(IslandRun game,RadioMenuPresenter menu)
        {
            yield return null;
            var catalog=AssetDatabase.LoadAssetAtPath<CourierCatalog>("Assets/RadioArchipelago/Content/CourierCatalog.asset");
            game.Endless=false;
            game.SetVolume(0);
            // Use the isolated review profile, restored together with the game view.
            foreach (var hero in catalog.entries)
            {
                game.Progression.State.ownedCosmetics.Add(hero.id);
            }
            var originalClock=ClockField.GetValue(game);
            for(int index=0;index<Heroes.Length;index++)
            {
                var level=new Level {song=menu.VisibleSongs[index].id,hero=Heroes[index]};
                Current.levels.Add(level);
                Persist();
                var run=Capture(game,menu,catalog,index,level);
                while(Active)
                {
                    try {if(!run.MoveNext()) break;}
                    catch(Exception e) {level.error=e.ToString();break;}
                    yield return run.Current;
                }
                ClockField.SetValue(game,originalClock);
                Persist();
                if(index+1<Heroes.Length)
                {
                    game.Home();
                    yield return null;
                }
            }
            Current.state=Current.levels.All(l=>l.passed) ? "completed" : "failed";
            Stop();
        }

        static IEnumerator Capture(IslandRun game,RadioMenuPresenter menu,CourierCatalog catalog,int index,Level level)
        {
            string path=Current.output+"/"+level.song;
            Require(RadioIslandMenuPolicy.FirstUnfinished(game.Progression)==index &&
                game.Progression.CanPlaySong(level.song) &&
                (index+1==Heroes.Length || !game.Progression.CanPlaySong(menu.VisibleSongs[index+1].id)),
                "Only the next uncompleted island should be available.");
            Directory.CreateDirectory(path+"/Frames");
            menu.SelectCourier(Array.FindIndex(catalog.entries,hero=>hero.id==level.hero));
            Require(menu.SelectSong(menu.VisibleSongs[index].catalogId),"Cannot preview "+level.song);
            var clock=new FrameClock {DspTime=AudioSettings.dspTime};
            ClockField.SetValue(game,clock);
            menu.StartSelectedSong();
            Require(!game.Endless && game.LapNumber==1 && game.PlaybackRate==1 && game.Music.pitch==1,
                "Normal island did not start at standard tempo.");
            game.Music.Stop();
            var stage=game.IslandStage;
            Require(game.Phase==RunPhase.Playing && game.Map.id==level.song && stage.IsActiveFor(level.song) &&
                stage.GroundFinishPath!=null,"Wrong playable stage or missing ground finish.");
            var finish=game.Tiles.Single(t=>t.element.kind=="FinishJump");
            var start=game.Tiles.Last(t=>(t.element.id==0 || t.element.id==1) && t.element.jumpDistance>0 &&
                t.initialZ<=finish.initialZ-2*game.Map.forwardSpeed);
            level.startSeconds=start.element.gameTime;
            level.finishJumpSeconds=finish.element.gameTime;
            // The one seek leaves the remaining track and victory state untouched.
            clock.DspTime+=(level.startSeconds-game.GameTime)/game.PlaybackRate;
            typeof(IslandRun).GetProperty(nameof(game.GameTime)).SetValue(game,level.startSeconds);
            foreach(var tile in game.Tiles)
            {
                if(tile.initialZ<start.initialZ) tile.MarkConsumed();
                tile.Tick(start.initialZ);
            }
            game.Actor.position=start.ContactPosition+Vector3.up*JumpPhysics.GroundOffset;
            Physics.SyncTransforms();
            game.HitPad(start);
            Require(start.consumed && game.IslandIsInFlight,"Could not start the approach on the selected jump.");
            stage.UpdatePresentation(game.Actor.position,true);
            var end=new WaitForEndOfFrame();
            var seen=new HashSet<string>();
            var labels=menu.UICanvas.GetComponentsInChildren<TMP_Text>(true);
            var counter=labels.Single(t=>t.name=="Collected" && t.transform.parent.name=="CollectedStars");
            var reward=labels.Single(t=>t.name=="Reward" && t.transform.parent.name=="SessionCard");
            while(level.frames<Fps*20)
            {
                yield return end;
                bool results=game.Phase==RunPhase.Results && game.WinSequence;
                if(results)
                {
                    Require(!counter.gameObject.activeInHierarchy && Visible(reward) &&
                        reward.text.StartsWith("Звёзды +"+level.coins+" ",StringComparison.Ordinal) &&
                        game.RunStarCount==level.coins,"The results card did not take over the earned stars.");
                    level.starsAtResults=game.RunStarCount;
                }
                else if(game.WinSequence || stage.Celebration.Started)
                {
                    Require(Visible(counter) && counter.text=="+"+game.RunStarCount &&
                        (!stage.Celebration.Started || game.RunStarCount==stage.Celebration.CollectedCoinsAtStart),
                        $"Missing or stale star total at celebration frame {level.frames}: {counter.text}, expected +{game.RunStarCount}.");
                    level.celebrationCounterFrames++;
                }
                string phase=results ? "09-results" : Observe(game,stage,level);
                var image=ScreenCapture.CaptureScreenshotAsTexture();
                try
                {
                    Require(image && image.width==Width && image.height==Height,"Unexpected Game View size.");
                    if(!results) File.WriteAllBytes($"{path}/Frames/{level.frames++:D4}.jpg",image.EncodeToJPG(92));
                    if(phase!=null && seen.Add(phase)) File.WriteAllBytes($"{path}/{phase}.png",image.EncodeToPNG());
                }
                finally { Object.Destroy(image); }
                if(results) { level.results=true;break; }
                Require(game.Phase==RunPhase.Playing,"Unexpected phase "+game.Phase+" at "+game.GameTime);
                Destination.SetValue(game,Steer(game));
                clock.DspTime+=1d/Fps;
            }
            Require(level.results && finish.consumed && level.airborne>0 && level.grounded>Fps && level.coins>=20 &&
                level.turn>0 && level.dance>Fps && level.leftSteps>0 && level.rightSteps>0 && level.fireworks>0,
                "Missing finish jump, run, rewards, dance, fireworks or results.");
            Require(level.rewardBursts==level.coins,
                $"Expected one visible burst per star, got {level.rewardBursts} for {level.coins}.");
            Require(level.celebrationCounterFrames>=level.turn+level.dance && level.starsAtResults==level.coins,
                "The star total did not cover the turn, dance and results.");
            Require(level.maxRouteError<.05f && level.maxHeightError<.05f && level.maxDanceCenterError<.035f,
                "Finish left the island route or the dance left the camera center.");
            Require(RadioIslandMenuPolicy.FirstUnfinished(game.Progression)==index+1,"Winning did not open the next island.");
            level.passed=true;
        }

        static bool Visible(TMP_Text label)
        {
            if(!label.isActiveAndEnabled || !label.canvas || !label.canvas.isActiveAndEnabled ||
                label.canvasRenderer.cull || label.canvasRenderer.GetInheritedAlpha()<=.01f ||
                label.isTextTruncated || label.textInfo.characterCount==0) return false;
            var bounds=label.textBounds;
            var min=label.transform.TransformPoint(bounds.min);
            var max=label.transform.TransformPoint(bounds.max);
            return bounds.size.x>0 && bounds.size.y>0 &&
                min.x>=0 && min.y>=0 && max.x<=Screen.width && max.y<=Screen.height;
        }

        static float Steer(IslandRun game)
        {
            if(game.Support && game.Support.element.id!=4) return game.Support.CenterX;
            foreach(var tile in game.Tiles)
                if(!tile.consumed && tile.element.id!=7 && tile.element.id!=8 && tile.initialZ>game.Actor.position.z-.1f)
                    return tile.ContactPosition.x;
            return 0;
        }

        static string Observe(IslandRun game,IslandStagePresentation stage,Level level)
        {
            var path=stage.GroundFinishPath;
            var chart=game.Actor.position;
            var at=stage.WorldActorPosition;
            var c=stage.Celebration;
            level.coins=game.RunStarCount;
            level.rewardBursts=Math.Max(level.rewardBursts,stage.ParticleProjection.ProjectedRewardBursts);
            Require(stage.VisibleFinishPlatformCount==0 && stage.UnmappedFinishCoinCount==0,"Visible finish platform or unmapped pickup.");
            if(c.Started)
            {
                Require(game.WinSequence && c.CollectedCoinsAtStart==level.coins,"Dance began too early or lost rewards.");
                if(c.FireworksVisible) level.fireworks++;
                if(c.Turn>.3f && c.Turn<.8f) {level.turn++;return "06-turn";}
                if(c.CameraBlend<1) return null;
                var courier=stage.GetComponentInChildren<CourierMotion>();
                Require(courier && courier.IsMenuDance,"Missing dancing courier.");
                var viewport=stage.Camera.WorldToViewportPoint(at+Vector3.up*.62f);
                Require(viewport.z>0 && viewport.y>.15f && viewport.y<.8f,"Dance outside the camera.");
                level.maxDanceCenterError=Mathf.Max(level.maxDanceCenterError,Mathf.Abs(viewport.x-.5f));
                level.dance++;
                var pose=courier.ReadEditorTimingPose();
                if(pose.leftFootLift>pose.rightFootLift+.025f) level.leftSteps++;
                if(pose.rightFootLift>pose.leftFootLift+.025f) level.rightSteps++;
                return c.Elapsed>2.6f ? "08-finale" : c.Elapsed>1.5f ? "07-dance" : null;
            }
            if(game.IslandIsInFlight && path.IsFinalFlight(game.IslandJumpStart,game.IslandJumpDistance))
            {
                level.airborne++;
                return game.JumpPercent>.42f ? "02-flight" : null;
            }
            if(chart.z<path.LandingChartZ || game.IslandIsInFlight)
                return level.frames>=Fps/2 ? "01-approach" : null;
            level.grounded++;
            var d=stage.Definition;
            var frame=stage.Route.Evaluate(d.StartDistance+chart.z*d.DistanceScale);
            var expected=frame.Position+frame.Right*(chart.x*d.LateralScale);
            level.maxRouteError=Mathf.Max(level.maxRouteError,Vector3.ProjectOnPlane(at-expected,Vector3.up).magnitude);
            float height=stage.GetPresentationSurfaceY(chart.z)+chart.y+stage.VisualFinishHoverOffset+stage.ActorSurfaceOffset;
            level.maxHeightError=Mathf.Max(level.maxHeightError,Mathf.Abs(at.y-height));
            float progress=Mathf.InverseLerp(path.LandingChartZ,path.EndChartZ,chart.z);
            return progress>.74f ? "05-run-end" : progress>.38f ? "04-run" : "03-landing";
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

        static void RestorePreferences()
        {
            var b=Saved;
            if(b.hadProfile) PlayerPrefs.SetString(PlayerJourney.SaveKey,b.profile); else PlayerPrefs.DeleteKey(PlayerJourney.SaveKey);
            if(b.hadGuide) PlayerPrefs.SetInt(Guide,b.guide); else PlayerPrefs.DeleteKey(Guide);
            if(b.hadCourier) PlayerPrefs.SetInt(CourierSelection.PreferenceKey,b.courier); else PlayerPrefs.DeleteKey(CourierSelection.PreferenceKey);
            PlayerPrefs.Save();
            Current.preferencesRestored=PlayerPrefs.HasKey(PlayerJourney.SaveKey)==b.hadProfile &&
                PlayerPrefs.GetString(PlayerJourney.SaveKey,"")==b.profile &&
                PlayerPrefs.HasKey(Guide)==b.hadGuide && PlayerPrefs.GetInt(Guide)==b.guide &&
                PlayerPrefs.HasKey(CourierSelection.PreferenceKey)==b.hadCourier && PlayerPrefs.GetInt(CourierSelection.PreferenceKey)==b.courier;
        }

        static void Restore()
        {
            EditorApplication.update-=Tick;
            try { RestorePreferences(); }
            catch(Exception e) { Fail(e.ToString()); }
            try {RadioEditorValidation.RestoreGameView();Current.viewRestored=true;}
            catch(Exception e) { Fail(e.ToString()); }
            Current.sceneClean=CleanPilot();
            Current.state=Current.state=="completed" && string.IsNullOrEmpty(Current.error) &&
                Current.sceneClean && Current.preferencesRestored && Current.viewRestored ? "passed" : "failed";
            SessionState.SetBool(Key,false);
            if(Current.preferencesRestored) SessionState.EraseString(Key+".backup");
            Persist();
            Debug.Log("ISLAND_FINISH_REVIEW "+Current.state+" "+Folder+"/report.json");
        }

        static void Persist()
        {
            string json=JsonUtility.ToJson(Current,true);
            SessionState.SetString(Key+".report",json);
            File.WriteAllText(Folder+"/report.json",json);
            File.WriteAllText(Current.output+"/report.json",json);
        }
        static void Fail(string message)
        {
            if(string.IsNullOrEmpty(Current.error)) Current.error=message;
            Current.state="failed";
            SessionState.SetString(Key+".report",JsonUtility.ToJson(Current));
        }
        static void Require(bool ok,string message) { if(!ok) throw new InvalidOperationException(message); }
    }
}
