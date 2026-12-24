using System;
using System.Collections;
using System.IO;
using System.Linq;
using CloudBeat.Game;
using RadioArchipelago.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using TouchPhase=UnityEngine.InputSystem.TouchPhase;

namespace RadioArchipelago.Editor
{
    public static partial class IslandLoopReview
    {
        const string Guide="DancingCatsClone.v1.howToPlaySeen";
        static bool RestartRun=>SessionState.GetBool(Key+".restart",false);

        [Serializable] sealed class RestartSample
        {
            public string path, song, firstLabel, renderedLabel, resultLabel;
            public float lapTwo, resumed, failedPitch, failedRate, readyPitch, newRate, newPitch;
            public int newLap, points, chain, multiplier, stars, firstHit, best, resultScore, savedMarks;
        }

        [MenuItem("Ритм облаков/Проверки/Новый забег после падения")]
        public static void BeginRestartReview()=>StartTest(false,true);

        static void Shot(string name)
        {
            if (Application.isBatchMode) return;
            var frame=ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(Path.Combine(Current.output,name+".png"),frame.EncodeToPNG()); }
            finally { UnityEngine.Object.Destroy(frame); }
        }

        static IEnumerator ExerciseRestarts(IslandRun game, RadioMenuPresenter menu)
        {
            var end=new WaitForEndOfFrame();
            yield return end;
            var clock=new Clock {DspTime=AudioSettings.dspTime};
            ClockField.SetValue(game,clock);
            game.SetVolume(0);

            void Press(string name)
            {
                var button=menu.UICanvas.GetComponentsInChildren<Button>().Single(b=>b.name==name);
                Require(button.IsInteractable(),"Disabled control "+name);
                button.onClick.Invoke();
            }
            TMP_Text Label(string name)=>menu.UICanvas.GetComponentsInChildren<TMP_Text>().Single(t=>t.name==name);

            // Unlock just one extra song in the isolated review profile.
            game.Progression.SaveAttempt(menu.VisibleSongs[0].id,3,200,false,true,DateTime.Today);
            CloudBeat.Game.Editor.IslandTouchInputProbe.Verify(game);
            game.Endless=true;
            game.BeginRun();
            game.Music.Stop();
            // Drive the opening notes through the Input System without injecting
            // an actor position or destination. Includes reversals and a hold.
            var hold=game.Tiles.First(t=>t.element.id==2 || t.element.id==3);
            var afterHold=game.Tiles.First(t=>t.initialZ>hold.segment.endZ && t.element.id<=4);
            var previous=Touchscreen.current;
            var finger=InputSystem.AddDevice<Touchscreen>("Island run touch review");
            float x=0, direction=0;
            void Touch(TouchPhase phase)
            {
                InputSystem.QueueStateEvent(finger,new TouchState { touchId=742, phase=phase,
                    position=new Vector2(Screen.width*(.5f+x*.075f),Screen.height*.28f),
                    pressure=phase==TouchPhase.Ended?0:1 });
            }
            try
            {
                Touch(TouchPhase.Began);
                yield return end;
                for(int i=0;i<15*60 && !afterHold.consumed;i++)
                {
                    var target=game.Tiles.First(t=>!t.consumed && t.element.id!=7 && t.element.id!=8 &&
                        t.initialZ>game.Actor.position.z-.1f);
                    var aim=game.Support ? game.Support.CenterX : target.ContactPosition.x;
                    float next=Mathf.MoveTowards(x,aim,.2f);
                    if(Mathf.Abs(next-x)>.001f)
                    {
                        if((next-x)*direction<0) Current.touchReversals++;
                        direction=Mathf.Sign(next-x);
                    }
                    x=next;
                    Touch(TouchPhase.Moved);
                    clock.DspTime+=1d/60;
                    yield return end;
                    Require(game.Phase==RunPhase.Playing && finger.primaryTouch.press.isPressed,"Lost the touch run at "+game.GameTime);
                    if(game.Streak==ComboScore.ChainLength && Current.touchStreak<game.Streak)
                    {
                        Require(game.ScoreMultiplier==2 && Label("Combo").text=="Серия 8 · Очки ×2" &&
                            Label("Lap").text=="Круг 1 · Темп ×1" && game.PlaybackRate==1 && game.Music.pitch==1,
                            "The score bonus must be distinct from tempo");
                        Shot("ScoreBonus");
                    }
                    Current.touchStreak=Math.Max(Current.touchStreak,game.Streak);
                }
                Current.touchHoldExit=hold.consumed && afterHold.consumed;
                Touch(TouchPhase.Ended);
                yield return end;
            }
            finally
            {
                if(finger.added) InputSystem.RemoveDevice(finger);
                if(previous!=null && previous.added) previous.MakeCurrent();
                Current.touchRestored=Touchscreen.current==previous && !finger.added;
            }
            Require(Current.touchStreak>=ComboScore.ChainLength && Current.touchReversals>=2 &&
                Current.touchHoldExit && Current.touchRestored,"Touch review did not cover the opening run");
            foreach (string path in new[]{"Home","Retry","Records"})
            {
                var sample=new RestartSample{path=path};
                Current.restarts.Add(sample);
                Require(game.LapNumber==1 && game.PlaybackRate==1 && game.Phase==RunPhase.Playing,"Initial speed");
                game.Music.Stop();
                var finish=game.Tiles.Single(t=>t.element.kind=="FinishJump");
                var first=game.Tiles.First(t=>t.element.kind!="Start" && t.element.id<=4);
                double time=finish.element.gameTime;
                clock.DspTime+=(time-game.GameTime)/game.PlaybackRate;
                TimeProperty.SetValue(game,time);
                foreach(var tile in game.Tiles)
                {
                    if(tile.initialZ<finish.initialZ) tile.MarkConsumed();
                    tile.Tick(finish.initialZ);
                }
                game.Actor.position=finish.ContactPosition+Vector3.up*JumpPhysics.GroundOffset;
                Destination.SetValue(game,game.Actor.position.x);
                Physics.SyncTransforms();
                game.HitPad(finish);
                game.IslandStage.UpdatePresentation(game.Actor.position,true);
                for(int i=0;i<3*Fps && game.LapNumber==1;i++)
                {
                    clock.DspTime+=1d/Fps;
                    yield return end;
                }
                sample.lapTwo=game.PlaybackRate;
                Require(game.LapNumber==2 && Mathf.Abs(sample.lapTwo-1.05f)<.0001f,"Second lap tempo");
                Require(Label("Lap").text=="Круг 2 · Темп ×1,05","Second lap badge");
                game.Pause();
                yield return end;
                Require(game.Phase==RunPhase.Paused && game.PlaybackRate==sample.lapTwo &&
                    Mathf.Abs(game.Music.pitch-sample.lapTwo)<.001f,"Tempo changed during pause");
                if(path=="Home") Shot("Paused");
                game.Resume();
                sample.resumed=game.Music.pitch;
                Require(game.LapNumber==2 && Mathf.Abs(sample.resumed-sample.lapTwo)<.001f,"Pausing reset tempo");
                game.Music.Stop();
                for(int i=0;i<3*Fps && game.Phase==RunPhase.Playing;i++)
                {
                    Destination.SetValue(game,first.ContactPosition.x>=0 ? -1.5f : 1.5f);
                    clock.DspTime+=1d/Fps;
                    yield return end;
                    if(i==11 && path=="Home") Shot("Lap2");
                }
                Require(game.Phase==RunPhase.Results && !game.WinSequence,"Missing result after deliberate miss");
                sample.failedPitch=game.Music.pitch;
                sample.failedRate=game.PlaybackRate;
                sample.best=game.Progression.BestScore(game.Selected.id,true);
                sample.resultLabel=Label("Detail").text;
                sample.resultScore=game.Score;
                sample.savedMarks=game.Progression.SongProgress(game.Selected.id).endlessStars;
                Require(sample.best>=game.Score && game.Score>0 && game.Progression.LastScore(game.Selected.id,true)==game.Score &&
                    sample.savedMarks==3 && sample.resultLabel.EndsWith("Круг 2") && Label("Score").text=="Очки  "+game.Score.ToString("N0"),
                    "Endless result or progress was lost");
                yield return end;
                if(path=="Home") Shot("AfterMiss");
                var ads=menu.UICanvas.GetComponentInChildren<RadioAdOverlay>(true);
                Time.captureFramerate=0;
                Press(path=="Records"?"NextTrackButton":path+"Button");
                double until=Time.realtimeSinceStartupAsDouble+15;
                while (game.Phase==RunPhase.Results && Time.realtimeSinceStartupAsDouble<until)
                {
                    if (ads && ads.IsShowing && menu.UICanvas.GetComponentsInChildren<Button>()
                        .Any(b=>b.name=="AdSkip" && b.IsInteractable())) Press("AdSkip");
                    yield return end;
                }
                Time.captureFramerate=Fps;
                Require(game.Phase==(path=="Retry"?RunPhase.Ready:RunPhase.Menu),"Failed to return via "+path);
                if(path=="Records")
                {
                    Press("SongRow_1");
                    yield return end;
                }
                sample.readyPitch=game.Music.pitch;
                yield return end;
                Press(path=="Retry"?"ReadyPlayButton":"PlayButton");
                Require(game.Phase==RunPhase.Playing && game.Endless,"New run did not start");
                sample.song=game.Selected.id;
                sample.newRate=game.PlaybackRate;
                sample.newPitch=game.Music.pitch;
                sample.newLap=game.LapNumber;
                sample.points=game.Score;
                sample.chain=game.Streak;
                sample.multiplier=game.ScoreMultiplier;
                sample.stars=game.RunStarCount;
                sample.firstLabel=Label("Lap").text;
                Require(Label("Progress").text=="0%" && Label("Combo").text=="Слушай и веди","Stale progress or combo");
                game.Music.Stop();
                yield return end;
                sample.renderedLabel=Label("Lap").text;
                Require(!Label("Lap").isTextTruncated,"Lap text was clipped");
                Shot(path+"Restart");
                var next=game.Tiles.First(t=>t.element.kind!="Start" && t.element.id<=4);
                Require(!next.consumed,"First pad already consumed");
                for(int i=0;i<3*Fps && !next.consumed;i++)
                {
                    Destination.SetValue(game,next.ContactPosition.x);
                    clock.DspTime+=1d/Fps;
                    yield return end;
                }
                sample.firstHit=game.Score;
                Save();
            }
            foreach(var s in Current.restarts)
            {
                Require(s.newLap==1 && s.newRate==1 && s.newPitch==1 && s.points==0 && s.chain==0 &&
                    s.stars==0 && s.multiplier==1 && s.firstHit==50,"Carried state via "+s.path);
                Require(s.failedPitch==1 && s.failedRate==1 && s.readyPitch==1,"Speed not reset when leaving "+s.path);
                Require(s.firstLabel==s.renderedLabel && s.firstLabel=="Круг 1 · Темп ×1","Stale speed badge via "+s.path);
            }
            Current.state="completed";Save();
        }
    }
}
