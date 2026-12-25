using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CloudBeat.Game;
using RadioArchipelago.UI;
using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    public static partial class MobileLaunchReview
    {
        static IEnumerator CheckHoldGuides(IslandRun game,RadioMenuPresenter menu)
        {
            var end=new WaitForEndOfFrame();
            yield return end;
            R.menuOnly=R.detached && game.Map==null;
            var roster=AssetDatabase.LoadAssetAtPath<CourierCatalog>("Assets/RadioArchipelago/Content/CourierCatalog.asset");
            game.Progression.State.ownedCosmetics.Add("miro");
            menu.SelectCourier(Array.FindIndex(roster.entries,h=>h.id=="miro"));
            var field=typeof(IslandRun).GetField("_songClock",BindingFlags.NonPublic|BindingFlags.Instance);
            var steer=typeof(IslandRun).GetField("_steeringX",BindingFlags.NonPublic|BindingFlags.Instance);
            var clock=new Clock{DspTime=AudioSettings.dspTime};
            field.SetValue(game,clock);
            game.SetVolume(0);
            yield return end;
            menu.StartSelectedSong();
            R.asyncLoad=game.Phase==RunPhase.Menu && game.Map==null;
            while(game.Phase==RunPhase.Menu)yield return end;
            R.worldReady=game.Phase==RunPhase.Playing && game.IslandStage.IsActiveFor("LumiLai");
            Require(R.menuOnly && R.asyncLoad && R.worldReady,"Expected mobile start on LumiLai.");
            game.Music.Stop();
            var track=menu.UICanvas.GetComponentInChildren<CloudSongProgress>(true);
            Require(track && track.canvasRenderer && !track.raycastTarget,"Missing or interactive song progress.");
            var combo=menu.UICanvas.GetComponentInChildren<CloudComboFlash>(true);
            Require(combo && combo.mainTexture && !combo.raycastTarget && !combo.enabled,"Invalid initial combo HUD.");
            int lastStreak=0, milestones=0;
            var beads=game.Tiles.Where(t=>t.element.id==9).ToArray();
            Require(beads.Count(t=>t.element.sourceIndex==15)==2 && beads.Count(t=>t.element.sourceIndex==58)==1,
                "The musical checkpoints have changed.");
            var curve=game.IslandStage.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Island Hold 58");
            var guides=curve.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name=="Hold guide pearl").ToArray();
            var samples=new[]{(5.65,"ShortApproach"),(5.85,"Short"),(23.48,"Approach"),(23.75,"Entry"),
                (24.11,"Riding"),(24.48,"Exit"),(24.90,"Next")};
            int next=0;
            string path=Path.Combine(Folder,"samples.csv");
            File.WriteAllText(path,"shot,time,score,streak,stars,checkpointsHit,visibleGuides\n");
            for(int frame=0;frame<1400 && next<samples.Length;frame++)
            {
                var target=game.Tiles.First(t=>!t.consumed && t.element.id!=7 && t.element.id!=8 &&
                    t.element.id!=10 && t.initialZ>game.Actor.position.z-.1f);
                steer.SetValue(game,game.Support && game.Support.element.id!=4 ? game.Support.CenterX : target.ContactPosition.x);
                clock.DspTime+=1d/45;
                yield return end;
                Require(game.Phase==RunPhase.Playing,"Miss at "+game.GameTime);
                Require(track.isActiveAndEnabled && Mathf.Abs(track.Progress-game.Progress)<.001f,
                    "Song progress detached from the run clock.");
                if(game.Streak!=lastStreak)
                {
                    lastStreak=game.Streak;
                    if(lastStreak is 2 or 8 or 16 or 24)
                    {
                        milestones++;
                        Require(combo.isActiveAndEnabled==game.Progression.State.settings.postProcessing,
                            "Incorrect milestone feedback at "+lastStreak);
                    }
                    if(lastStreak<2) Require(!combo.enabled,"Flash before a streak.");
                }
                if(game.GameTime<samples[next].Item1)continue;
                string label=samples[next++].Item2;
                int visible=guides.Count(r=>r.enabled && r.gameObject.activeInHierarchy);
                Shot(label);
                File.AppendAllText(path,FormattableString.Invariant(
                    $"{label},{game.GameTime:F3},{game.Score},{game.Streak},{game.RunStarCount},{beads.Count(t=>t.consumed)},{visible}\n"));
                if(label=="Entry" || label=="Approach") Require(visible==3,"Expected three guides before the final note.");
                if(label=="Exit" || label=="Next") Require(visible==0,"A guide remained behind the player.");
                if(label=="Riding")
                {
                    Require(visible==2 && game.Support && game.Support.element.sourceIndex==58,"Wrong guide progress.");
                    int score=game.Score;
                    float progress=track.Progress;
                    game.Pause();
                    yield return end;
                    Require(game.Phase==RunPhase.Paused && game.Score==score && track.Progress==progress &&
                        guides.Count(r=>r.enabled && r.gameObject.activeInHierarchy)==visible,"Pause changed the hold.");
                    game.Resume();
                    game.Music.Stop();
                }
            }
            Require(milestones==4,"Expected the first streak and three multiplier increases.");
            Require(next==samples.Length && beads.Where(t=>t.element.sourceIndex==58).Single().consumed,"Missing exit.");
        }
    }
}
