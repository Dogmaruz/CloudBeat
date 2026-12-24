using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CloudBeat.Game;
using CloudBeat.Game.Editor;
using RadioArchipelago.World;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    // Island-only choreography. No edits to the master, catalog timing, source
    // events or the order of samples. Each call starts from a fresh candidate.
    internal static class IslandGestureAuthoring
    {
        const double MinimumRide=.39, RoundGap=.18, EntryGap=.214;
        static readonly string[] Songs={"BoroToke","PikoSela","RumiNeli","SoliSuni","VelaPela"};
        internal static bool Applies(string id) => Array.IndexOf(Songs,id)>=0;

        sealed class Phrase
        {
            public BeatPhrase segment;
            public PadNote[] notes;
            public double Start => segment.audioTime;
            public double End => segment.endAudioTime;
            public bool Round => segment.kind is "Jump" or "BigJump";
            public bool Tiny => segment.kind=="Hold" && End-Start<MinimumRide;
            public IEnumerable<HoldTick> Contacts()
            {
                if (!Round) return segment.holdTicks;
                return new[]{new HoldTick{z=segment.z,gameTime=segment.gameTime,audioTime=segment.audioTime}};
            }
        }

        internal static int Prepare(Beatmap map)
        {
            if (!Applies(map.id)) return 0;
            var landings=PcmContactTiming.LandingSamples(map);
            bool Reattack(Phrase p)=>landings.Contains((int)Math.Round(p.Start*map.sampleRate));
            int joined=IslandChartRelease.JoinShortFlights(map);
            var phrases=new List<Phrase>();
            foreach(var segment in map.segments)
            {
                if(segment.kind=="Hold" && segment.duration<MinimumRide && segment.holdTicks.Length>=2 &&
                    segment.holdTicks.Skip(1).Select((tick,i)=>tick.audioTime-segment.holdTicks[i].audioTime)
                        .All(g=>g>=RoundGap-.00001))
                {
                    foreach(var tick in segment.holdTicks)
                        phrases.Add(Single(tick,segment.x,map.sampleRate));
                }
                else phrases.Add(new Phrase { segment=segment,
                    notes=segment.elementIndices.Select(i=>map.elements[i]).ToArray() });
            }

            // Close pairs that cannot physically fit two round supports borrow
            // an adjacent attack for a full ride instead of losing that beat.
            for(int i=1;i<phrases.Count-1;i++)
            {
                while(phrases[i].Tiny)
                {
                    var here=phrases[i];
                    bool Next(Phrase p) => (p.Round || p.segment.kind=="Hold") && p.End-here.Start<=1.95;
                    bool after=Next(phrases[i+1]) && !Reattack(phrases[i+1]) && phrases[i+1].Start-here.End<=.59;
                    bool before=(phrases[i-1].Round || phrases[i-1].segment.kind=="Hold") &&
                        !Reattack(phrases[i-1]) && here.Start-phrases[i-1].End<=.59 && here.End-phrases[i-1].Start<=1.95;
                    if(!before && !after)break;
                    // A long gap after a rapid ornament is usually an outgoing
                    // flight. Extend the entry instead of swallowing that leap.
                    if(before && (!after || phrases[i+1].Start-here.End>.5 ||
                        Math.Abs(here.End-phrases[i-1].Start-.56)<
                        Math.Abs(phrases[i+1].End-here.Start-.56))) i--;
                    var a=phrases[i];var b=phrases[i+1];
                    var ticks=a.Contacts().Concat(b.Contacts()).ToArray();
                    joined+=b.Contacts().Count();
                    var s=a.segment;var e=a.notes[0];
                    e.id=s.id=2; e.kind=e.name=s.kind=s.name="Hold";
                    e.msLeft=s.motion.msLeft=e.updateType=s.motion.updateType=0;
                    e.holdTicks=s.holdTicks=ticks;
                    s.endZ=b.segment.endZ; s.endGameTime=b.segment.endGameTime;
                    s.endAudioTime=b.End; s.duration=s.endAudioTime-s.audioTime;
                    e.se=s.motion.se=new Vector2(0,s.z-s.endZ);
                    e.ext=s.motion.ext=string.Join(",",ticks.Select(t=>t.z.ToString("R",CultureInfo.InvariantCulture)));
                    phrases.RemoveAt(i+1);
                }
            }

            int song=Array.IndexOf(Songs,map.id);
            var rides=ChooseRides(phrases,song,map,Reattack);
            var result=new List<BeatPhrase>();
            var elements=new List<PadNote>();
            int ordinal=0;
            for(int i=0;i<phrases.Count;i++)
            {
                var phrase=phrases[i];
                if(rides.TryGetValue(i,out int count))
                {
                    phrase=Ride(phrases,i,count,((ordinal+song)&1)==0?1:-1);
                    ordinal++; i+=count-1;
                }
                var s=phrase.segment;
                s.sourceIndex=elements.Count;
                s.elementIndices=new int[phrase.notes.Length];
                for(int k=0;k<phrase.notes.Length;k++)
                {
                    var e=phrase.notes[k];
                    s.elementIndices[k]=e.sourceIndex=elements.Count;
                    if(s.kind=="Follow")s.path[k].sourceIndex=elements.Count;
                    elements.Add(e);
                }
                result.Add(s);
            }
            foreach(var s in result)
            {
                int k=s.elementIndices.Last();
                elements[k].jumpDistance=k+1<elements.Count ? elements[k+1].pos.z-s.endZ : 5;
                s.motion.jumpDistance=elements[s.sourceIndex].jumpDistance;
            }
            map.elements=elements.ToArray();
            map.segments=result.ToArray();
            return joined;
        }

        static Phrase Single(HoldTick tick,float lane,int rate)
        {
            var edge=new Vector2(.775f,-.775f);
            var e=new PadNote { id=0,name="Jump",kind="Jump",ext="",se=edge,
                begin=50,end=5,pos=new Vector3(lane,0,tick.z),audioTime=tick.audioTime,gameTime=tick.gameTime,
                audioSampleFromPosition=tick.audioTime*rate,holdTicks=Array.Empty<HoldTick>() };
            var s=new BeatPhrase {id=0,name=e.name,kind=e.kind,x=lane,z=tick.z,endZ=tick.z,
                gameTime=tick.gameTime,endGameTime=tick.gameTime,audioTime=tick.audioTime,endAudioTime=tick.audioTime,
                holdTicks=e.holdTicks,path=Array.Empty<ChartPoint>(),
                motion=new MotionParameters{begin=50,end=5,se=edge,ext=""}};
            return new Phrase {segment=s,notes=new[]{e}};
        }

        static Dictionary<int,int> ChooseRides(List<Phrase> p,int song,Beatmap map,Func<Phrase,bool> reattack)
        {
            double beat=map.tempoSections[0].samplesPerBeat/map.sampleRate;
            double phase=map.tempoSections[0].startSample/(double)map.sampleRate;
            double Residual(double time)
            {
                double position=(time-phase)/beat;
                return Math.Abs(position-Math.Round(position));
            }
            // Reserve room on both ends and a longer gap beside a Hold.
            // The spacing audit covers the full width of a moving Follow.
            var choices=new List<(int first,int count,double quality)>();
            double finish=p.Last().Start;
            for(int i=6;i<p.Count-5;i++)
            {
                if(!p[i].Round || p[i].Start<4.6 || p[i].Start-p[i-1].End<EntryGap)continue;
                int j=i;
                while (j<p.Count-2 && j<i+6 && p[j].segment.kind=="Jump" && !reattack(p[j]))
                {
                    if(j>i && p[j].Start-p[j-1].End>.51)break;
                    double duration=p[j].End-p[i].Start;
                    if(duration>2.08*beat || p[j].End>finish-4.1)break;
                    if (j>=i+2 && duration>=.64 && p[j+1].Start-p[j].End>=EntryGap &&
                        !p.Any(n=>(n.segment.kind is "Hold" or "Follow") &&
                            n.Start<p[j].End+1.15 && n.End>p[i].Start-1.15))
                    {
                        // Prefer the last weak subdivision before a beat as
                        // takeoff. Let the following accent be a real jump.
                        double ideal=(song+i)%3==0?2*beat:1.55*beat;
                        double weight=Math.Abs(duration-ideal)+1.2*Residual(p[j+1].Start)
                            -.1*Residual(p[j].End)-.25*Math.Min(.47,p[i].Start-p[i-1].End);
                        choices.Add((i,j-i+1,weight));
                    }
                    j++;
                }
            }
            var result=new Dictionary<int,int>();
            int goal=7+song;
            for(int k=0;k<goal;k++)
            {
                double target=5+(finish-10)*(k+.5)/goal;
                var pick=choices.Where(c=>Math.Abs(p[c.first].Start-target)<5.4 &&
                        result.Keys.All(n=>Math.Abs(p[n].Start-p[c.first].Start)>5))
                    .OrderBy(c=>c.quality+.098*Math.Abs(p[c.first].Start-target)).FirstOrDefault();
                if(pick.count>0)result.Add(pick.first,pick.count);
            }
            return result;
        }

        static Phrase Ride(List<Phrase> p,int i,int count,int sign)
        {
            var s=p[i].segment;
            var last=p[i+count-1].segment;
            s.kind=s.name="Follow"; s.id=4;
            s.endZ=last.z; s.endGameTime=last.gameTime; s.endAudioTime=last.audioTime;
            s.duration=s.endAudioTime-s.audioTime;
            s.holdTicks=Array.Empty<HoldTick>();s.path=new ChartPoint[count];
            var notes=new PadNote[count];
            float extent=Mathf.Min(.89f,.97f*(float)s.duration);
            for (int j=0;j<count;j++)
            {
                var e=p[i+j].notes[0];
                float t=(float)((e.audioTime-s.audioTime)/s.duration);
                float blend=.52f*t+.48f*t*t*(3-2*t);
                float x=sign*extent*(2*blend-1);
                e.pos.x=x;
                e.id=j==0?4:j==count-1?6:5;
                e.kind=e.name=j==0?"Follow":j==count-1?"FollowEnd":"FollowMid";
                e.updateType=j==0?2:0; e.msLeft=0;
                e.jumpDistance=0; e.mfendPos=j==0?s.endZ-s.z:0;
                e.holdTicks=Array.Empty<HoldTick>(); e.ext=""; e.mstartPos=Vector3.zero;
                e.se=new Vector2(.775f,-.775f);
                s.path[j]=new ChartPoint {kind=e.kind,x=x,z=e.pos.z,gameTime=e.gameTime,
                    audioTime=e.audioTime,relativeTime=e.audioTime-s.audioTime,updateType=e.updateType};
                notes[j]=e;
            }
            s.x=notes[0].pos.x;
            s.motion=new MotionParameters {updateType=2,begin=notes[0].begin,end=notes[0].end,
               mfendPos=notes[0].mfendPos,se=notes[0].se,ext=""};
            return new Phrase {segment=s,notes=notes};
        }

        internal static void Movers(Beatmap map,IslandRoute route,IslandDynamicSupportSpacing.Settings settings)
        {
            var segments=map.segments;
            double priorTime=-5;
            int last=-5,run=0,placed=0;
            for(int i=6;i<segments.Length-2;i++)
            {
                var s=segments[i];
                bool Round(BeatPhrase node) => node.kind is "Jump" or "BigJump";
                if(!Round(s) || !Round(segments[i-1]) || !Round(segments[i+1]) ||
                    s.audioTime<4 || s.audioTime>segments.Last().audioTime-3 ||
                    s.audioTime-segments[i-1].endAudioTime<.20 || segments[i+1].audioTime-s.endAudioTime<.20 ||
                    Math.Abs(s.x)>1f)continue;
                bool pair=last==i-1;
                if(pair && (run>=2 || placed%3==0 || Math.Abs(s.x-ChartRouteComposer.LandingX(map.elements[segments[last].sourceIndex]))>.63f))continue;
                if(!pair && s.audioTime-priorTime<.405)continue;
                var e=map.elements[s.sourceIndex];
                float landing=s.x;
                e.pos.x=Mathf.Asin(landing)*5/(2*Mathf.PI);
                e.updateType=3;
                e.msLeft=pair?map.elements[segments[last].sourceIndex].msLeft:((int)Math.Floor(s.audioTime/1.76))&1;
                if(!IslandDynamicSupportSpacing.CanKeepRadius(route,settings,map.elements,e.sourceIndex,
                    IslandSupportSpacing.NativeJumpRadius))
                {
                    e.pos.x=landing;e.updateType=e.msLeft=0;continue;
                }
                s.x=e.pos.x; s.motion.updateType=3; s.motion.msLeft=e.msLeft;
                run=pair?2:1;
                priorTime=s.audioTime;last=i;placed++;
            }
        }

        [Serializable] internal sealed class GestureReport
        {
            public string id;
            public int contacts,holds,shortHolds,moving,glides,markers,rounds,longestMovingRun,restoredLandings;
            public double minHold=10,minGlide=10,maxHold,maxGlide,maxGlideSpeed,maxJumpSpeed,maxTargetSpeed;
            public float maximumTargetError,trackingError30,trackingError60,trackingError120;
            public List<Gesture> gestures=new List<Gesture>();
        }

        [Serializable] internal sealed class Gesture
        {
            public string kind;
            public double start,end;
            public float from,to;
            public int checkpoints,sourceIndex,direction;
            public ChartPoint[] path;
        }

        // Simulate the native steering filter at the actual scored contact
        // times, with pointer targets interpolated between successive lanes.
        // This checks the steering budget, not the physics contacts in Unity.
        static float TrackingError(Beatmap map,float scale,int fps)
        {
            double dt=1.0/fps;
            double time=0;
            float x=0,peak=0;
            int next=1;
            while(next<map.elements.Length)
            {
                var previous=map.elements[next-1];
                var e=map.elements[next];
                double from=previous.holdTicks.Length>0?previous.holdTicks.Last().gameTime:previous.gameTime;
                float a=ChartRouteComposer.LandingX(previous),b=ChartRouteComposer.LandingX(e);
                float target=Mathf.Lerp(a,b,(float)((time-from)/(e.gameTime-from)));
                float endpoint=JumpPhysics.SteerLateral(x,target,(float)dt);
                if(time+dt>=e.gameTime)
                {
                    float at=Mathf.Lerp(x,endpoint,(float)((e.gameTime-time)/dt));
                    peak=Mathf.Max(peak,Mathf.Abs(at-b)*scale);
                    next++;
                }
                x=endpoint;
                time+=dt;
            }
            return peak;
        }

        internal static GestureReport Audit(Beatmap map,float scale)
        {
            var r=new GestureReport{id=map.id,contacts=map.events.Length};
            var restored=PcmContactTiming.LandingSamples(map);
            r.restoredLandings=restored.Count;
            int run=0;
            PadNote prior=null;
            BeatPhrase previous=null;
            foreach(var s in map.segments)
            {
                var e=map.elements[s.sourceIndex];
                var last=map.elements[s.elementIndices.Last()];
                float from=ChartRouteComposer.LandingX(e),to=ChartRouteComposer.LandingX(last);
                if (prior!=null)
                {
                    double gap=s.audioTime-previous.endAudioTime;
                    double step=Math.Abs(from-ChartRouteComposer.LandingX(prior));
                    if (gap<.15999 || step>Math.Min(.95,2.7*gap)+.0001 ||
                        step>ChartRouteComposer.MaxLateralShift(gap)+.0001)
                        throw new InvalidDataException($"Unreachable exit before {s.audioTime:F4}.");
                    r.maxJumpSpeed=Math.Max(r.maxJumpSpeed,step/gap);
                }
                prior=last;previous=s;
                if (e.updateType==3)
                {
                    r.moving++;run++;
                    r.longestMovingRun=Math.Max(run,r.longestMovingRun);
                    float x=JumpPhysics.MoveCycleX(e.pos.x,0,e.msLeft!=0);
                    float error=Mathf.Abs(x-from);
                    r.maximumTargetError=Mathf.Max(r.maximumTargetError,error);
                    r.maxTargetSpeed=Math.Max(r.maxTargetSpeed,
                        new PadSweep(e.pos.x,e.msLeft!=0).SpeedAtContact*map.forwardSpeed);
                    if(error>.0001f || run>2 || e.id>1)throw new InvalidDataException("Inconsistent mover.");
                }
                else run=0;
                if(s.kind=="Follow")
                {
                    r.glides++;r.markers+=s.path.Length-2;
                    r.minGlide=Math.Min(r.minGlide,s.duration);
                    r.maxGlide=Math.Max(r.maxGlide,s.duration);
                    if(s.duration<.25 || s.duration>6 || Math.Abs(from-to)<.2 || s.path.Length<2)
                        throw new InvalidDataException("Invalid Follow span at "+s.audioTime);
                    for(int j=1;j<s.path.Length;j++)
                    {
                        var a=s.path[j-1];var b=s.path[j];
                        var note=map.elements[s.elementIndices[j]];
                        if(b.sourceIndex!=note.sourceIndex || b.kind!=note.kind ||
                            Math.Abs(b.x-note.pos.x)>.0001f || Math.Abs(b.z-note.pos.z)>.0001f ||
                            Math.Round(b.audioTime*map.sampleRate)!=Math.Round(note.audioTime*map.sampleRate))
                            throw new InvalidDataException("Follow path and marker disagree at "+b.audioTime);
                        double gap=b.audioTime-a.audioTime;
                        double speed=Math.Abs(a.x-b.x)/gap;
                        if(gap<.0624 || speed>2.51 || Math.Abs(b.x)>1.0001f)
                            throw new InvalidDataException("Unreachable Follow at "+b.audioTime);
                        r.maxGlideSpeed=Math.Max(r.maxGlideSpeed,speed);
                    }
                }
                else if(s.kind=="Hold")
                {
                    r.holds++;
                    if(s.duration<MinimumRide)r.shortHolds++;
                    r.minHold=Math.Min(r.minHold,s.duration);
                    r.maxHold=Math.Max(r.maxHold,s.duration);
                }
                else if(s.kind is "Jump" or "BigJump")
                {
                    r.rounds++;
                    restored.Remove((int)Math.Round(s.audioTime*map.sampleRate));
                }
                if(e.updateType==3 || s.kind is "Hold" or "Follow")
                    r.gestures.Add(new Gesture {kind=e.updateType==3?"Moving":s.kind,start=s.audioTime,end=s.endAudioTime,
                        from=from,to=to,checkpoints=s.kind=="Follow"?s.path.Length:s.kind=="Hold"?s.holdTicks.Length:1,
                        path=s.kind=="Follow"?s.path:Array.Empty<ChartPoint>(),
                        sourceIndex=s.sourceIndex,direction=e.updateType==3?(e.msLeft!=0?1:-1):Math.Sign(to-from)});
            }
            if(r.glides==0)r.minGlide=0;
            if(r.holds==0)r.minHold=0;
            if(restored.Count!=0) throw new InvalidDataException("A recovered accent was merged into a sustained support.");
            if(r.shortHolds>0) throw new InvalidDataException("A short ornament was left as an unusable hold.");
            if(r.glides<3 || r.moving==0)throw new InvalidDataException("Island has too few gestures.");
            r.trackingError30=TrackingError(map,scale,30);
            r.trackingError60=TrackingError(map,scale,60);
            r.trackingError120=TrackingError(map,scale,120);
            if(Mathf.Max(r.trackingError30,Mathf.Max(r.trackingError60,r.trackingError120))>=IslandSupportSpacing.NativeJumpRadius)
                throw new InvalidDataException("The native steering filter cannot reach all timed lanes.");
            return r;
        }
    }
}
