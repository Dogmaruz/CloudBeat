using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CloudBeat.Game;
using CloudBeat.Game.Editor;
using RadioArchipelago.UI;
using RadioArchipelago.World;
using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    // A final authoring pass over the already terrain-fitted public charts.
    // Re-run after rebuilding an early island. The source song maps stay intact.
    public static class EarlyIslandRides
    {
        static readonly string[] Songs={"LumiLai","TikoTa","NoriNo","RadioTrio","FiraRa","MiroRaka"};
        static readonly int[] Goals={3,4,5,5,6,7};
        [Serializable] sealed class RouteData {public Vector3[] points=Array.Empty<Vector3>();}
        [Serializable] sealed class Receipt
        {
            public string song;
            public int events,existing,added,stars,movers;
            public double[] starts,durations;
        }
        [Serializable] sealed class Batch
        {
            public string backup;
            public List<Receipt> levels=new List<Receipt>();
        }
        sealed class Option
        {
            public int first,last;
            public float startX,endX;
            public double score;
        }

        [MenuItem("Ритм облаков/Маршруты/Боковые проезды на первых шести островах")]
        public static void Publish()
        {
            IslandReliefJobs.RequireEditMode();
            var catalog=AssetDatabase.LoadAssetAtPath<RadioIslandMenuCatalog>(RadioIslandMenuJobs.AssetPath);
            catalog.Validate();
            const string root="Library/RadioArchipelago/EarlyRides";
            var report=new Batch{backup=root+"/"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")};
            Directory.CreateDirectory(report.backup);
            var changes=new List<(string path,byte[] before,string after)>();
            for(int i=0;i<Songs.Length;i++)
            {
                var stage=catalog.ForSong(Songs[i]).Definition;
                string path=AssetDatabase.GetAssetPath(stage.Chart);
                if(!path.StartsWith("Assets/RadioArchipelago/Content/Islands/",StringComparison.Ordinal))
                    throw new InvalidDataException("Expected a dedicated island chart for "+Songs[i]);
                string text=File.ReadAllText(path);
                byte[] original=File.ReadAllBytes(path);
                var result=Prepare(i,stage,stage.RouteJson.text,stage.ElevationJson.text,text,out string updated);
                report.levels.Add(result);
                if(result.added==0)continue;
                File.WriteAllBytes(report.backup+"/"+Path.GetFileName(path),original);
                changes.Add((path,original,updated));
            }
            foreach(var edit in changes)
                if(!File.ReadAllBytes(edit.path).SequenceEqual(edit.before))
                    throw new InvalidDataException("Another process changed "+edit.path);
            try
            {
                foreach(var edit in changes)File.WriteAllText(edit.path,edit.after);
                foreach(var edit in changes)AssetDatabase.ImportAsset(edit.path,ImportAssetOptions.ForceSynchronousImport);
                File.WriteAllText(root+"/latest.json",JsonUtility.ToJson(report,true));
            }
            catch
            {
                foreach(var edit in changes)File.WriteAllBytes(edit.path,edit.before);
                foreach(var edit in changes)AssetDatabase.ImportAsset(edit.path,ImportAssetOptions.ForceSynchronousImport);
                throw;
            }
        }

        // Replay the final publication step in memory. Prepare also checks timings,
        // full-size moving rounds and swept ride/Hold spacing against the bound profile.
        internal static void VerifyPublishedLumiLai(IslandStageDefinition stage, string generatedChart)
        {
            var receipt=Prepare(Array.IndexOf(Songs,LumiLaiChartAuthoring.SongId),stage,
                stage.RouteJson.text,stage.ElevationJson.text,generatedChart,out var replay);
            if(receipt.existing!=0 || receipt.added!=3 || replay!=stage.Chart.text)
                throw new InvalidDataException("Replaying the three Lumi-Lai rides did not reproduce the published chart.");
        }

        static Receipt Prepare(int level,IslandStageDefinition stage,string routeJson,string heights,string source,out string updated)
        {
            var map=JsonUtility.FromJson<Beatmap>(source);
            if(map.id!=Songs[level] || map.id!=stage.SongId)throw new InvalidDataException("Unexpected island binding.");
            var route=new IslandRoute(JsonUtility.FromJson<RouteData>(routeJson).points,IslandElevationProfile.FromJson(heights));
            var settings=new IslandDynamicSupportSpacing.Settings(stage.StartDistance,stage.DistanceScale,
                stage.VisibleAhead,stage.VisibleBehind,map.forwardSpeed,stage.LateralScale);
            var times=map.segments.Where(s=>s.kind=="Follow").Select(s=>s.audioTime).ToList();
            var report=new Receipt{song=map.id,events=map.events.Length,existing=times.Count};
            var s=map.segments;
            double finish=s.Last().audioTime;
            var options=times.Count<Goals[level] ? Options(level,map,stage.LateralScale) : null;
            // Where a single authored ride already closes the introductory
            // sequence, space the new ones before it. Give the second and
            // third rides enough time for a pair or a trio of side stars.
            bool intro=times.Count==1 && Goals[level]==4;
            double end=intro ? times[0] : finish;
            var groups=new Dictionary<int,Option>();
            for(int slot=0;slot<Goals[level] && times.Count<Goals[level];slot++)
            {
                double target=intro ? end*(slot+.5)/Goals[level] : 6+(finish-12)*(slot+.5)/Goals[level];
                double penalty=slot==0 || !intro ? 0 : .80;
                double Time(Option p)=>s[p.first].audioTime;
                if(times.Any(t=>Math.Abs(t-target)<4.5) && times.Count>slot)continue;
                foreach(var candidate in options.Where(p=>times.All(t=>Math.Abs(t-Time(p))>=6))
                    .OrderBy(p=>p.score+Math.Abs(Time(p)-target)*(stage.LateralScale>2 ? .11 : .07)
                        +(s[p.last].audioTime-Time(p)<.86 ? penalty : 0)))
                {
                    if(!Fits(candidate,map,route,settings))continue;
                    groups.Add(candidate.first,candidate);
                    times.Add(Time(candidate));
                    break;
                }
            }
            if(times.Count<Goals[level])throw new InvalidDataException(map.id+" has only "+times.Count+" reachable rides.");
            var segments=new List<BeatPhrase>();
            for(int i=0;i<s.Length;i++)
            {
                segments.Add(s[i]);
                if(!groups.TryGetValue(i,out var group))continue;
                Connect(group,map);
                i=group.last;
            }
            map.segments=segments.ToArray();
            report.added=groups.Count;
            updated=groups.Count==0?source:JsonUtility.ToJson(map,true);
            var result=JsonUtility.FromJson<Beatmap>(updated);
            AudioChartGeneratorValidation.ValidateMap(result);
            if(!result.events.Select(e=>(e.mStartSample,e.mEndSample,e.command)).SequenceEqual(
                map.events.Select(e=>(e.mStartSample,e.mEndSample,e.command))))throw new InvalidDataException("Song events changed.");
            float radius=IslandSupportSpacing.NativeJumpRadius;
            var radii=new float[result.elements.Length];
            IslandDynamicSupportSpacing.Resolve(route,settings,result.elements,Enumerable.Repeat(radius,radii.Length).ToArray(),radii);
            if(radii.Min()<radius)throw new InvalidDataException(map.id+" lost a full size tile.");
            var spans=IslandSpanSupportSpacing.Audit(result,route,settings,stage.TileThickness,stage.TileElevation);
            if(!spans.passed)throw new InvalidDataException(map.id+" ride overlaps a hold: "+JsonUtility.ToJson(spans));
            var rides=result.segments.Where(x=>x.kind=="Follow").ToArray();
            report.starts=rides.Select(x=>x.audioTime).ToArray();
            report.durations=rides.Select(x=>x.duration).ToArray();
            report.movers=result.elements.Count(e=>e.updateType==3);
            report.stars=rides.Select((r,j)=>new IslandGlideStars(r,j).Count).Sum();
            return report;
        }

        static float[] ReadSource(Beatmap map)
        {
            var clip=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/CustomAudio/Music/"+map.id+".mp3");
            if(!clip || clip.frequency!=map.sampleRate || clip.channels!=map.audio.channels ||
                Math.Abs(clip.samples-map.audio.declaredLengthSeconds*clip.frequency)>.5)
                throw new InvalidDataException("Mismatched master for "+map.id);
            return ChartPcmReader.Read(clip);
        }

        // Test the master at every original contact, including the middle
        // markers. Pool channel power to avoid cancellation in wide stereo.
        // An existing jump across a break must not become a glide checkpoint.
        static bool[] Audible(Beatmap map,float[] pcm)
        {
            var audible=new bool[map.segments.Length];
            int channels=map.audio.channels,rate=map.sampleRate;
            double minimumPower=Math.Pow(10,-29.0/10);
            for(int i=0;i<map.segments.Length;i++)
            {
                var s=map.segments[i];
                if(s.kind!="Jump")continue;
                int a=(int)Math.Round((s.audioTime-.015)*rate)*channels;
                int b=(int)Math.Round((s.audioTime+.064)*rate)*channels;
                if(a<0 || b>pcm.Length || b<=a)continue;
                double power=0;
                for(int j=a;j<b;j++)power+=pcm[j]*pcm[j];
                audible[i]=power/(b-a)>=minimumPower;
            }
            return audible;
        }

        // Match a phrase to its existing neighbours. Earlier songs have
        // smaller side sweeps and longer pickup windows. Prefer a beat after
        // the exit and retain moving rounds wherever a static run fits.
        static List<Option> Options(int level,Beatmap map,float scale)
        {
            var s=map.segments;
            var list=new List<Option>();
            var audible=Audible(map,ReadSource(map));
            var pulse=map.tempoSections[0];
            double beat=pulse.samplesPerBeat/map.sampleRate;
            if(beat>.75)beat*=.5;
            double phase=pulse.startSample/(double)map.sampleRate;
            for(int i=6;i<s.Length-6;i++)
            {
                double start=s[i].audioTime;
                double before=start-s[i-1].endAudioTime;
                if(start<5 || before<.195)continue;
                int moving=0;
                for(int j=i;j<=i+4;j++)
                {
                    if(!audible[j] || s[j].kind!="Jump" || s[j].elementIndices.Length!=1)break;
                    if(map.elements[s[j].sourceIndex].updateType!=0 && ++moving>2)break;
                    double duration=s[j].audioTime-start;
                    double after=s[j+1].audioTime-s[j].audioTime;
                    if(j<i+2 || duration<.59 || duration>.982 || after<.195 || s[j].audioTime>s.Last().audioTime-5)continue;
                    if(s.Any(m=>m.kind=="Hold" && start-m.endAudioTime<.93 && m.audioTime-s[j].audioTime<.93))continue;
                    float a=ChartRouteComposer.LandingX(map.elements[s[i-1].elementIndices.Last()]);
                    float b=ChartRouteComposer.LandingX(map.elements[s[j+1].sourceIndex]);
                    float left=(float)Math.Min(.93,before*2.7),right=(float)Math.Min(.93,after*2.7);
                    double pulseAt=(s[j+1].audioTime-phase)/beat;
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        float extent=.42f+level*.045f;
                        float x=Mathf.Clamp(-sign*extent,a-left,a+left),y=Mathf.Clamp(sign*extent,b-right,b+right);
                        if(-sign*x<.17f || sign*y<.17f || Math.Abs(y-x)>2.12*duration)continue;
                        double rank=moving*(scale>2 ? .48 : .85)+Math.Abs(pulseAt-Math.Round(pulseAt))
                            +Math.Abs(duration-(.88-level*.028))+.16*(Math.Abs(x-a)+Math.Abs(y-b));
                        list.Add(new Option{first=i,last=j,startX=x,endX=y,score=rank});
                    }
                }
            }
            return list;
        }

        static bool Fits(Option option,Beatmap map,IslandRoute route,IslandDynamicSupportSpacing.Settings settings)
        {
            var elements=(PadNote[])map.elements.Clone();
            var first=map.segments[option.first];var last=map.segments[option.last];
            elements[first.sourceIndex]=new PadNote{id=4,updateType=2,pos=elements[first.sourceIndex].pos,mfendPos=last.z-first.z};
            for(int i=first.sourceIndex+1;i<=last.sourceIndex;i++)elements[i]=new PadNote{id=5};
            return IslandDynamicSupportSpacing.CanKeepRadius(route,settings,elements,first.sourceIndex,IslandSupportSpacing.NativeJumpRadius);
        }

        static void Connect(Option option,Beatmap map)
        {
            var s=map.segments[option.first];var last=map.segments[option.last];
            s.kind=s.name="Follow";s.id=4;s.x=option.startX;
            s.endZ=last.z;s.endGameTime=last.gameTime;s.endAudioTime=last.audioTime;
            s.duration=s.endAudioTime-s.audioTime;
            s.elementIndices=Enumerable.Range(s.sourceIndex,last.sourceIndex-s.sourceIndex+1).ToArray();
            s.path=new ChartPoint[s.elementIndices.Length];
            for(int k=0;k<s.path.Length;k++)
            {
                var e=map.elements[s.elementIndices[k]];
                float t=(float)((e.audioTime-s.audioTime)/s.duration);
                e.pos.x=Mathf.Lerp(option.startX,option.endX,t);
                e.id=k==0?4:k==s.path.Length-1?6:5;
                e.name=e.kind=e.id==4?"Follow":e.id==5?"FollowMid":"FollowEnd";
                e.updateType=e.id==4?2:0;e.msLeft=0;
                e.mfendPos=e.id==4?s.endZ-s.z:0;
                if(e.id!=6)e.jumpDistance=0;
                s.path[k]=new ChartPoint{sourceIndex=e.sourceIndex,kind=e.kind,x=e.pos.x,z=e.pos.z,gameTime=e.gameTime,
                    audioTime=e.audioTime,relativeTime=e.audioTime-s.audioTime,updateType=e.updateType};
            }
            s.motion.updateType=2;s.motion.msLeft=0;s.motion.jumpDistance=0;s.motion.mfendPos=s.endZ-s.z;
        }
    }
}
