using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using CloudBeat.Game;
using CloudBeat.Game.Editor;
using RadioArchipelago.World;
using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    /// <summary>Publish a measured candidate, without opening a scene or altering the island surface.</summary>
    public static class FiraTakaRelease
    {
        [MenuItem("Radio Archipelago/Fira Taka/Publish generated chart")]
        public static void Publish() =>
            new IslandChartRelease("FiraRa", 20006, "Fira Taka", "Firebloom",
                "1421dc5044f54b29d7552350cf27b5d86f7bd8924d248fa2546cff783e39eae4").Publish();
    }

    /// <summary>Shared version-13 publishing contract for a single music and island pair.</summary>
    internal sealed class IslandChartRelease
    {
        const string Artist = "Ритм облаков";
        const string Review = "Library/CloudBeatCharts";
        const string Catalog = "Assets/Resources/CustomData/songs.json";
        readonly string Id, Title, StageId, ExpectedSha;
        readonly int CatalogId;
        internal string Candidate => Review + "/current/" + Id + ".json";
        internal string Master => "Assets/Resources/CustomAudio/Music/" + Id + ".mp3";
        string BaseMap => "Assets/Resources/CustomData/Maps/" + Id + ".timeline.json";
        string Island => "Assets/RadioArchipelago/Content/Islands/" + StageId + "/";
        string IslandMap => Island + Id + StageId + ".timeline.json";

        internal IslandChartRelease(string id,int catalogId,string title,string stageId,string sha)
        {
            Id=id; CatalogId=catalogId; Title=title; StageId=stageId; ExpectedSha=sha;
        }
        const float Speed = 6.5f, Delay = .6f, Radius = IslandSupportSpacing.NativeJumpRadius;
        const double MinGap = .18, MaxGap = 1.95;
        static readonly Encoding Utf8 = new UTF8Encoding(false,true);

        [Serializable] sealed class RouteData { public Vector3[] points = Array.Empty<Vector3>(); public bool closed = false; }

        [Serializable] sealed class Summary
        {
            public string title, generator, audioSha, chartSha;
            public int events, supports, holds, follows, bigJumps, moving, leftEdge, rightEdge;
            public float largestShift, maxLaneSpeed, minGap = float.PositiveInfinity, maxGap;
        }

        [Serializable] sealed class Publication
        {
            public string state, error, candidateSha, pcmSha, routeSha, elevationSha, baseSha, catalogSha;
            public int protectedSongs, spanPairs, splitHolds, joinedAttacks;
            public float minRadius, maxBodyError, maxCapError, maxSpanGrade;
            public Summary candidate, island;
        }

        internal void Publish(bool prepare=false)
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling,
                "Publish in Edit Mode after compilation.");
            string folder = Review + "/publication" + (Id=="FiraRa" ? "" : "/"+Id);
            string run = folder + "/" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
            Directory.CreateDirectory(run);
            var report = new Publication { state="validating" };
            string[] targets = {BaseMap, IslandMap, Catalog};
            byte[][] before = targets.Select(ReadOptional).ToArray();
            try
            {
                for (int i=0;i<targets.Length;i++)
                    if (before[i]!=null) File.WriteAllBytes(Path.Combine(run,"before-"+Path.GetFileName(targets[i])),before[i]);
                if (before[1]!=null)
                    File.WriteAllText(run+"/before.json", JsonUtility.ToJson(Describe(ReadMap(before[1]),Hash(before[1])),true), Utf8);

                byte[] candidate = File.ReadAllBytes(Candidate);
                report.candidateSha = Hash(candidate);
                File.WriteAllBytes(run+"/candidate.json",candidate);
                var map = ReadMap(candidate);
                BindMaster(map);
                report.pcmSha = map.sourceMapBundleSha256;
                report.candidate = Describe(map,report.candidateSha);
                var baseBytes = Encode(map);
                var islandBytes = baseBytes;
                var stage = AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(Island+StageId+".asset");
                if (!prepare || stage!=null && stage.Chart!=null)
                {
                    Require(stage!=null && stage.SongId==Id && stage.UniformRoundTiles && stage.UnifiedHoldTiles &&
                        AssetDatabase.GetAssetPath(stage.Chart)==IslandMap, "Unexpected chart binding for "+StageId);
                    byte[] routeBytes = File.ReadAllBytes(AssetDatabase.GetAssetPath(stage.RouteJson));
                    byte[] heights = File.ReadAllBytes(AssetDatabase.GetAssetPath(stage.ElevationJson));
                    report.routeSha = Hash(routeBytes);
                    report.elevationSha = Hash(heights);
                    var path = JsonUtility.FromJson<RouteData>(Text(routeBytes));
                    Require(path.closed, "Expected a closed island route.");
                    var profile = IslandElevationProfile.FromJson(Text(heights));
                    var route = new IslandRoute(path.points,profile);

                    // Both published files must have the same serialization history.
                    // A second round trip through JsonUtility can shift a double by one ULP.
                    var playable = ReadMap(candidate);
                    SetMasterMetadata(playable);
                    bool gestureCourse=IslandGestureAuthoring.Applies(playable.id);
                    if(gestureCourse)
                        report.joinedAttacks=PrepareGestures(playable);
                    FitSpans(playable, stage, profile, report);
                    var settings = new IslandDynamicSupportSpacing.Settings(stage.StartDistance,stage.DistanceScale,
                        stage.VisibleAhead,stage.VisibleBehind,Speed,stage.LateralScale);
                    SetLanes(playable,stage,route,settings);
                    islandBytes = Encode(playable);
                    playable = ReadMap(islandBytes);
                    AudioChartGeneratorValidation.ValidateMap(playable);
                    if (!gestureCourse && report.splitHolds==0 && report.joinedAttacks==0) IslandChartAuthoring.Verify(ReadMap(baseBytes),playable);
                    ConfirmContacts(map, playable);
                    if (gestureCourse)
                        File.WriteAllText(run+"/gestures.json",JsonUtility.ToJson(IslandGestureAuthoring.Audit(playable,stage.LateralScale),true),Utf8);
                    CheckGeometry(playable,stage,route,settings,report);
                    report.island = Describe(playable,Hash(islandBytes));
                    Require(report.island.leftEdge>0 && report.island.rightEdge>0, "No safe full-width accents on both sides.");
                }
                else
                {
                    report.island=report.candidate;
                    Directory.CreateDirectory(Island);
                }
                var catalogBytes = ReplaceRecord(before[2], map, report);
                report.baseSha = Hash(baseBytes);
                report.catalogSha = Hash(catalogBytes);
                Require(Hash(File.ReadAllBytes(Candidate))==report.candidateSha &&
                    Hash(File.ReadAllBytes(Master))==ExpectedSha, "Candidate or master changed during preflight.");
                var next = new[] { baseBytes, islandBytes, catalogBytes };
                Commit(targets,before,next);
                report.state = report.routeSha==null ? "prepared" : "published";
                Debug.Log($"{Id} {report.state}: {report.island.events} contacts, {report.island.holds} holds, " +
                    $"{report.island.moving} moving platforms. Reports: {run}");
            }
            catch(Exception error)
            {
                report.state="failed";
                report.error=error.ToString();
                throw;
            }
            finally
            {
                var json=JsonUtility.ToJson(report,true);
                File.WriteAllText(run+"/after.json",json,Utf8);
                File.WriteAllText(folder+"/latest.json",json,Utf8);
            }
        }

        void BindMaster(Beatmap map)
        {
            Require(map.id==Id && map.catalog.id==CatalogId && map.mapAssetId=="custom:"+Id &&
                map.audio.assetId=="custom:"+Id && map.sourceMapBundle.StartsWith("pcm-",StringComparison.Ordinal) &&
                map.sourceMapBundle.Contains("-v13"), "Expected the generated v13 candidate for "+Id+".");
            Require(map.tempoSections!=null && map.tempoSections.Length>0 &&
                map.tempoSections[0].samplesPerBeat>0 && !double.IsInfinity(map.tempoSections[0].samplesPerBeat),
                "The generated pulse is missing or invalid.");
            Require(Hash(File.ReadAllBytes(Master))==ExpectedSha && map.audio.rawSha256==ExpectedSha &&
                map.audio.sourceContainerSha256==ExpectedSha, Title+" MP3 and candidate do not match.");
            AssetDatabase.ImportAsset(Master,ImportAssetOptions.ForceSynchronousImport);
            var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(Master);
            Require(clip!=null && clip.channels==map.audio.channels && clip.frequency==map.sampleRate &&
                map.audio.frequency==clip.frequency && Math.Abs(clip.samples-map.audio.declaredLengthSeconds*clip.frequency)<.5 &&
                map.forwardSpeed==Speed && map.delayTime==Delay,"Imported source length, format or chart clock mismatch.");
            float[] pcm=ChartPcmReader.Read(clip);
            using (var sha=SHA256.Create())
            {
                byte[] block=new byte[32768];
                for(int i=0;i<pcm.Length;i+=block.Length/sizeof(float))
                {
                    int n=Math.Min(block.Length,(pcm.Length-i)*sizeof(float));
                    Buffer.BlockCopy(pcm,i*sizeof(float),block,0,n);
                    if(!BitConverter.IsLittleEndian) for(int j=0;j<n;j+=4) Array.Reverse(block,j,4);
                    sha.TransformBlock(block,0,n,block,0);
                }
                sha.TransformFinalBlock(Array.Empty<byte>(),0,0);
                Require(Hex(sha.Hash)==map.sourceMapBundleSha256,"The game import decodes differently from the trial clip.");
            }
            SetMasterMetadata(map);
        }

        void SetMasterMetadata(Beatmap map)
        {
            map.audio.rawFile=map.audio.sourceContainer=Master;
            map.audio.name=Id;
            map.audio.rawBytes=new FileInfo(Master).Length;
            map.catalog.musicPath=Id;
            map.catalog.musicName=Title;
            map.catalog.artName=Artist;
            AudioChartGeneratorValidation.ValidateMap(map);
        }

        internal static int PrepareGestures(Beatmap map) => IslandGestureAuthoring.Prepare(map);

        // The native Hold is a straight vertical chord, with caps extending 0.70 m
        // either side. A nearly linear incline is as usable as a level plateau.
        // On sharper transitions keep exactly the existing checkpoint attacks.
        // Fold sub-diameter phrases before fitting the terrain. Every contact
        // remains on its original PCM sample. Only the support type changes.
        internal static int JoinShortFlights(Beatmap map)
        {
            var segments=new List<BeatPhrase>();
            var elements=new List<PadNote>();
            int joins=0;
            foreach(var current in map.segments)
            {
                var prior=segments.LastOrDefault();
                if(prior!=null && prior.kind is "Jump" or "Hold" or "BigJump" &&
                    current.kind is "Jump" or "Hold" or "BigJump" && current.audioTime-prior.endAudioTime < MinGap)
                {
                    var entry=elements[prior.sourceIndex];
                    var ticks=new List<HoldTick>();
                    void Append(BeatPhrase s)
                    {
                        if(s.kind=="Hold") ticks.AddRange(s.holdTicks);
                        else ticks.Add(new HoldTick {z=s.z,gameTime=s.gameTime,audioTime=s.audioTime});
                    }
                    Append(prior);Append(current);
                    joins+=current.kind=="Hold" ? current.holdTicks.Length : 1;
                    entry.name=entry.kind=prior.name=prior.kind="Hold";
                    entry.id=prior.id=2;
                    entry.updateType=prior.motion.updateType=0;
                    entry.msLeft=prior.motion.msLeft=0;
                    prior.endZ=current.endZ;
                    prior.endAudioTime=current.endAudioTime;
                    prior.endGameTime=current.endGameTime;
                    prior.duration=prior.endAudioTime-prior.audioTime;
                    prior.holdTicks=entry.holdTicks=ticks.ToArray();
                    entry.ext=prior.motion.ext=string.Join(",",ticks.Select(t=>t.z.ToString("R",CultureInfo.InvariantCulture)));
                    entry.se=prior.motion.se=new Vector2(0,prior.z-prior.endZ);
                    entry.jumpDistance=prior.motion.jumpDistance=map.elements[current.sourceIndex].jumpDistance;
                    continue;
                }
                foreach(int j in Enumerable.Range(0,current.elementIndices.Length))
                {
                    var e=map.elements[current.elementIndices[j]];
                    e.sourceIndex=current.elementIndices[j]=elements.Count;
                    if(current.kind=="Follow") current.path[j].sourceIndex=elements.Count;
                    elements.Add(e);
                }
                current.sourceIndex=current.elementIndices[0];
                segments.Add(current);
            }
            map.segments=segments.ToArray();
            map.elements=elements.ToArray();
            return joins;
        }

        static void FitSpans(Beatmap map, IslandStageDefinition stage, IslandElevationProfile profile, Publication report)
        {
            var elements = new List<PadNote>();
            var segments = new List<BeatPhrase>();
            for(int index=0;index<map.segments.Length;index++)
            {
                var s=map.segments[index];
                // A short ornament immediately after a sustain can be closer
                // than one tile diameter. Keep its exact score samples as
                // checkpoints instead of forcing an impossible sideways leap.
                if(s.kind=="Hold" && index+1<map.segments.Length &&
                    map.segments[index+1].audioTime-s.endAudioTime < .16)
                {
                    var ticks=s.holdTicks.ToList();
                    while(index+1<map.segments.Length)
                    {
                        var next=map.segments[index+1];
                        if(next.audioTime-s.endAudioTime >= MinGap) break;
                        if(next.kind=="Hold" && next.duration<MinGap)
                            ticks.AddRange(next.holdTicks);
                        else if(next.kind=="Jump")
                            ticks.Add(new HoldTick {z=next.z, gameTime=next.gameTime, audioTime=next.audioTime});
                        else break;
                        s.endZ=next.endZ;
                        s.endAudioTime=next.endAudioTime;
                        s.endGameTime=next.endGameTime;
                        index++;
                        report.joinedAttacks+=next.kind=="Hold" ? next.holdTicks.Length : 1;
                    }
                    var entry=map.elements[s.sourceIndex];
                    entry.holdTicks=s.holdTicks=ticks.ToArray();
                    entry.ext=s.motion.ext=string.Join(",",s.holdTicks.Select(t=>t.z.ToString("R",CultureInfo.InvariantCulture)));
                    entry.se=s.motion.se=new Vector2(0,s.z-s.endZ);
                    s.duration=s.endAudioTime-s.audioTime;
                }
                if (s.kind=="Hold" || s.kind=="Follow")
                {
                    float start=stage.StartDistance+s.z*stage.DistanceScale;
                    float end=stage.StartDistance+s.endZ*stage.DistanceScale;
                    float cap=IslandSpanSupportSpacing.NativeHoldRadius;
                    float y=profile.Evaluate(start), rise=profile.Evaluate(end)-y;
                    float body=0, edge=0, grade=0;
                    int count=Mathf.CeilToInt((end-start+2*cap)/.025f);
                    for(int i=0;i<=count;i++)
                    {
                        float at=Mathf.Lerp(start-cap,end+cap,i/(float)count);
                        float error=Mathf.Abs(profile.Evaluate(at)-y-rise*((at-start)/(end-start)));
                        if (at>=start && at<=end) body=Mathf.Max(body,error);
                        else edge=Mathf.Max(edge,error);
                        grade=Mathf.Max(grade,Mathf.Abs(profile.Grade(at)));
                    }
                    report.maxBodyError=Mathf.Max(report.maxBodyError,body);
                    report.maxCapError=Mathf.Max(report.maxCapError,edge);
                    report.maxSpanGrade=Mathf.Max(report.maxSpanGrade,grade);
                    if (body>.010f || edge>.020f || grade>.4f)
                    {
                        // A sliding phrase on a bend can also be played as its
                        // individual contacts. Keep every original sample.
                        var ticks=s.kind=="Follow"
                            ? s.path.Select(p=>new HoldTick {z=p.z, gameTime=p.gameTime, audioTime=p.audioTime}).ToArray()
                            : s.holdTicks;
                        bool split=ticks.Length>=2 &&
                            ticks.Skip(1).Select((tick,i)=>tick.audioTime-ticks[i].audioTime)
                                .All(g=>g>=MinGap-1e-5 && g<=MaxGap);
                        Require(split,$"Cannot keep span {s.sourceIndex} at {s.audioTime:F4}s on {start:F3}–{end:F3} m. " +
                            $"Body/cap deviations {body:F5}/{edge:F5} m, max grade {grade:F5}. Cannot split its measured attacks.");
                        foreach(var tick in ticks) AddRound(tick,elements,segments,map.sampleRate);
                        report.splitHolds++;
                        continue;
                    }
                }
                for(int i=0;i<s.elementIndices.Length;i++)
                {
                    var e=map.elements[s.elementIndices[i]];
                    e.sourceIndex=s.elementIndices[i]=elements.Count;
                    if(s.kind=="Follow") s.path[i].sourceIndex=elements.Count;
                    elements.Add(e);
                }
                s.sourceIndex=s.elementIndices[0];
                segments.Add(s);
            }
            if (report.splitHolds==0 && report.joinedAttacks==0) return;
            map.elements=elements.ToArray();
            map.segments=segments.ToArray();
            foreach(var s in segments)
            {
                int i=s.elementIndices.Last();
                var exit=elements[i];
                exit.jumpDistance=i+1<elements.Count ? elements[i+1].pos.z-s.endZ : 5;
                s.motion.jumpDistance=elements[s.sourceIndex].jumpDistance;
            }
        }

        static void AddRound(HoldTick tick, List<PadNote> elements,List<BeatPhrase> segments,int rate)
        {
            int i=elements.Count;
            var edge=new Vector2(.775f,-.775f);
            elements.Add(new PadNote {sourceIndex=i,id=0,name="Jump",kind="Jump",ext="",se=edge,
                begin=50,end=5,pos=new Vector3(0,0,tick.z),audioTime=tick.audioTime,gameTime=tick.gameTime,
                audioSampleFromPosition=tick.audioTime*rate,holdTicks=Array.Empty<HoldTick>()});
            segments.Add(new BeatPhrase {sourceIndex=i,id=0,name="Jump",kind="Jump",z=tick.z,endZ=tick.z,
                gameTime=tick.gameTime,endGameTime=tick.gameTime,audioTime=tick.audioTime,endAudioTime=tick.audioTime,
                elementIndices=new[]{i},holdTicks=Array.Empty<HoldTick>(),path=Array.Empty<ChartPoint>(),
                motion=new MotionParameters {begin=50,end=5,se=edge,ext=""}});
        }

        // Find the lowest-cost reachable sequence, considering both neighbours of
        // every landing. Equal musical phases revisit the same broad two-bar arc.
        // Narrower shifts are preferred on rapid notes. No attack time is moved.
        static void SetLanes(Beatmap map, IslandStageDefinition stage, IslandRoute route,
            IslandDynamicSupportSpacing.Settings settings)
        {
            var nodes=map.segments;
            int n=nodes.Length;
            var tempo=map.tempoSections[0];
            float limit=stage.LateralLimit;
            var options=new float[n][];
            var prior=new int[n][];
            var cost=new double[n][];
            var moving=new bool[n];
            for(int i=0;i<n;++i)
            {
                var s=nodes[i];
                var e=map.elements[s.sourceIndex];
                double beats=(s.audioTime*map.sampleRate-tempo.startSample)/tempo.samplesPerBeat;
                float authored=ChartRouteComposer.LandingX(e);
                // The wind course sweeps to both sides of the cloud banks.
                float sweep=stage.FinishTheme==IslandFinishTheme.CloudRegatta ? 1.47f : 1.23f;
                float desired=Mathf.Clamp(sweep*Mathf.Sin((float)beats*Mathf.PI/4)+.51f*authored,-limit,limit);
                // Favour movers as each broad arc passes its centre. Extreme
                // accents use static pads, outside the sine tile's reach.
                moving[i]=e.updateType==3 || (int)Math.Round(beats)%4==0;
                int reach=i<=3 || i==n-1 ? 0 : i==4 ? 2 : i==5 ? 5 : Mathf.RoundToInt(limit*10);
                options[i]=s.kind=="Follow" ? new[]{authored} :
                    Enumerable.Range(-reach,reach*2+1).Select(k=>k*.1f).ToArray();
                cost[i]=Enumerable.Repeat(double.PositiveInfinity,options[i].Length).ToArray();
                prior[i]=new int[options[i].Length];
                if(i==0){cost[i][0]=0;continue;}
                BeatPhrase previous=nodes[i-1];
                double gap=s.audioTime-previous.endAudioTime;
                // Swing subdivisions as short as 160 ms are allowed only if
                // the tighter native shift cap and actual footprint both fit.
                Require(gap>=.16-.00001 && (gap<=MaxGap+.00001 || s.kind=="FinishJump"),
                    $"Unplayable measured gap before {i}: {gap:F4}s.");
                float maxStep=Mathf.Min(.95f,2.7f*(float)gap,ChartRouteComposer.MaxLateralShift(gap));
                var a=route.Evaluate(stage.StartDistance+previous.endZ*stage.DistanceScale);
                var b=route.Evaluate(stage.StartDistance+s.z*stage.DistanceScale);
                float space=1.42f;
                if(previous.kind=="Hold") space+=.06f;
                if(s.kind=="Hold") space+=.06f;
                for(int j=0;j<options[i].Length;++j)
                {
                    float x=options[i][j];
                    Vector3 entry=b.Position + b.Right*(x*stage.LateralScale);
                    double miss=x-desired;
                    for(int k=0;k<options[i-1].Length;++k)
                    {
                        if(double.IsPositiveInfinity(cost[i-1][k])) continue;
                        float exit=previous.kind=="Follow" ?
                            ChartRouteComposer.LandingX(map.elements[previous.elementIndices.Last()]) : options[i-1][k];
                        float step=x-exit;
                        if(Math.Abs(step)>maxStep+.00001f) continue;
                        Vector3 diff=entry-a.Position-a.Right*(exit*stage.LateralScale);
                        if(diff.x*diff.x+diff.z*diff.z<space*space) continue;
                        double trial=cost[i-1][k]+miss*miss+.075*step*step;
                        if(trial>=cost[i][j])continue;
                        cost[i][j]=trial;
                        prior[i][j]=k;
                    }
                }
                Require(cost[i].Any(x=>!double.IsInfinity(x) && !double.IsNaN(x)),$"No reachable native-width lane at segment {i}, {s.audioTime:F4}s.");
            }
            int choice=0;
            for(int i=n-1;i>=0;--i)
            {
                var s=nodes[i];
                if(s.kind!="Follow")
                {
                    var e=map.elements[s.sourceIndex];
                    e.pos.x=s.x=options[i][choice];
                    e.updateType=s.motion.updateType=0;
                    e.msLeft=s.motion.msLeft=0;
                }
                choice=prior[i][choice];
            }
            // Encode the phase for this exact contact lane. Neighbours of
            // sustained bodies remain stationary throughout their lifetimes.
            if (IslandGestureAuthoring.Applies(map.id)) IslandGestureAuthoring.Movers(map,route,settings);
            else for(int i=6;i<n-2;++i)
            {
                var s=nodes[i];
                if (!moving[i] || s.kind!="Jump" || Math.Abs(s.x)>.90f ||
                    s.audioTime-nodes[i-1].endAudioTime<.20 || nodes[i+1].audioTime-s.endAudioTime<.20 ||
                    nodes[i-1].kind!="Jump" || nodes[i+1].kind!="Jump" ||
                    s.audioTime<4 || s.audioTime>nodes[n-1].audioTime-3) continue;
                var e=map.elements[s.sourceIndex];
                float x=s.x;
                e.pos.x=Mathf.Asin(x)*5/(2*Mathf.PI);
                e.updateType=3;
                e.msLeft=((int)Math.Floor(s.audioTime*map.sampleRate/tempo.samplesPerBeat/4))&1;
                if (!IslandDynamicSupportSpacing.CanKeepRadius(route,settings,map.elements,e.sourceIndex,Radius))
                {
                    e.pos.x=x;
                    e.updateType=e.msLeft=0;
                }
                s.x=e.pos.x;
                s.motion.updateType=e.updateType;
                s.motion.msLeft=e.msLeft;
            }
            map.normalizationNotes=(map.normalizationNotes??Array.Empty<string>()).Concat(new[] {
                stage.SongId+": two-bar contour, three centered contacts, conservative native-width approach and exit lanes. Scored samples preserved."
            }).ToArray();
        }

        static void CheckGeometry(Beatmap map, IslandStageDefinition stage, IslandRoute route,
            IslandDynamicSupportSpacing.Settings settings,Publication report)
        {
            var preferred=Enumerable.Repeat(Radius,map.elements.Length).ToArray();
            var radii=new float[preferred.Length];
            var limits=new IslandDynamicSupportSpacing.RadiusLimit[preferred.Length];
            IslandDynamicSupportSpacing.Resolve(route,settings,map.elements,preferred,radii,limits);
            report.minRadius=radii.Min();
            for(int i=0;i<radii.Length;i++)
                Require(radii[i]>=Radius,$"Round {i} would shrink to {radii[i]:F5} near {limits[i].otherIndex}.");
            var spans=IslandSpanSupportSpacing.Audit(map,route,settings,stage.TileThickness,stage.TileElevation);
            report.spanPairs=spans.coexistingSpanPairs;
            Require(spans.passed,"Hold cap or body collision: "+JsonUtility.ToJson(spans));
        }

        static void ConfirmContacts(Beatmap original,Beatmap island)
        {
            var starts=original.events.Select(e=>e.mStartSample).ToArray();
            Require(starts.SequenceEqual(island.events.Select(e=>e.mStartSample)) &&
                original.events.Select(e=>e.command).SequenceEqual(island.events.Select(e=>e.command)), "Scoring events changed.");
            var times=new List<int>();
            foreach(var e in island.elements.Skip(1))
            {
                times.Add((int)Math.Round(e.audioTime*island.sampleRate));
                foreach(var tick in e.holdTicks.Skip(1)) times.Add((int)Math.Round(tick.audioTime*island.sampleRate));
            }
            Require(times.SequenceEqual(starts),"Contact samples differ from the generated score.");
        }

        static Summary Describe(Beatmap map,string hash)
        {
            var summary=new Summary {title=map.catalog.musicName,generator=map.sourceMapBundle,
                chartSha=hash,audioSha=map.audio.rawSha256,events=map.events.Length,supports=map.segments.Length-2};
            for(int i=1;i<map.segments.Length;i++)
            {
                var previous=map.segments[i-1];
                var s=map.segments[i];
                var e=map.elements[s.sourceIndex];
                if(e.kind=="Hold")summary.holds++;
                if(e.kind=="Follow")summary.follows++;
                if(e.kind=="BigJump")summary.bigJumps++;
                if(e.updateType==3)summary.moving++;
                float x=ChartRouteComposer.LandingX(e);
                if(x>1.29f)summary.rightEdge++;
                if(x< -1.29f)summary.leftEdge++;
                float gap=(float)(s.audioTime-previous.endAudioTime);
                float dx=Math.Abs(x-ChartRouteComposer.LandingX(map.elements[previous.elementIndices.Last()]));
                summary.minGap=Math.Min(summary.minGap,gap);
                summary.maxGap=Math.Max(summary.maxGap,gap);
                summary.largestShift=Math.Max(summary.largestShift,dx);
                summary.maxLaneSpeed=Math.Max(summary.maxLaneSpeed,dx/gap);
            }
            return summary;
        }

        byte[] ReplaceRecord(byte[] original, Beatmap map,Publication report)
        {
            // Do not reserialize or reorder the surrounding catalog. Preserve any
            // existing BOM, whitespace and numeric spelling outside the one row.
            string raw=Utf8.GetString(original);
            var objects=AudioChartGenerator.CatalogObjects(raw);
            var records=objects.Select(JsonUtility.FromJson<SongRecord>).ToArray();
            int index=Array.FindIndex(records,r=>r.id==Id);
            Require(records.Count(r=>r.id==Id)<=1 &&
                AudioChartGenerator.ResolveCatalogId(Id,MusicLibrary.LoadReservedSongs(),records,CatalogId)==CatalogId &&
                (index<0 || records[index].catalogId==CatalogId),"Custom catalog identity collision.");
            var row=index<0 ? new SongRecord { id=Id,catalogId=CatalogId } : records[index];
            row.title=Title;
            row.artist=Artist;
            row.catalog=map.catalog;
            row.audioAssetId=map.audio.assetId;
            row.audioFile=Master;
            row.audioResource=row.previewAudioResource="CustomAudio/Music/"+Id;
            row.timeline=BaseMap;
            row.timelineResource="CustomData/Maps/"+Id+".timeline";
            row.sampleRate=map.sampleRate;
            row.audioLengthSeconds=map.audio.declaredLengthSeconds;
            row.forwardSpeed=map.forwardSpeed;
            row.delayTime=map.delayTime;
            row.elementCount=map.elements.Length;
            row.segmentCount=map.segments.Length;
            row.eventCount=map.events.Length;
            row.holdTickCount=map.elements.Sum(e=>e.holdTicks.Length);
            row.followPathPointCount=map.segments.Sum(s=>s.path.Length);
            row.finish=map.segments.Where(s=>s.kind=="FinishJump").ToArray();
            int offset=index<0 ? raw.LastIndexOf(']') : raw.IndexOf(objects[index],StringComparison.Ordinal);
            string record=JsonUtility.ToJson(row,true);
            string next=index<0 ? raw.Insert(offset,(objects.Length>0?",":"")+"\n"+record+"\n") :
                raw.Remove(offset,objects[index].Length).Insert(offset,record);
            var final=AudioChartGenerator.CatalogObjects(next);
            Require(final.Length==objects.Length+(index<0 ? 1 : 0) && objects.Select((text,i)=>i==index || text==final[i]).All(x=>x) &&
                MusicLibrary.FromJsonArray<SongRecord>(next.TrimStart('\uFEFF')).Length==final.Length,
                "Unexpected changes in the protected song catalog.");
            report.protectedSongs=final.Length-1;
            return Utf8.GetBytes(next);
        }

        static byte[] ReadOptional(string path)=>File.Exists(path) ? File.ReadAllBytes(path) : null;

        static void Commit(string[] targets,byte[][] before,byte[][] after)
        {
            var changed=Enumerable.Range(0,targets.Length).Where(i=>before[i]==null || !before[i].SequenceEqual(after[i])).ToArray();
            foreach(int i in changed)
                Require(before[i]==null ? !File.Exists(targets[i]) : File.ReadAllBytes(targets[i]).SequenceEqual(before[i]), "Concurrent edit detected: "+targets[i]);
            if(changed.Length==0)return;
            try
            {
                Write(after);
                foreach(int i in changed)
                    Require(File.ReadAllBytes(targets[i]).SequenceEqual(after[i]),"Unexpected bytes after importing "+targets[i]);
            }
            catch { Write(before); throw; }

            void Write(byte[][] payload)
            {
                AssetDatabase.StartAssetEditing();
                try
                {
                    foreach(int i in changed)
                        if (payload[i]!=null) File.WriteAllBytes(targets[i],payload[i]);
                        else if(File.Exists(targets[i])) AssetDatabase.DeleteAsset(targets[i]);
                }
                finally { AssetDatabase.StopAssetEditing(); }
                foreach(int i in changed)
                    if (payload[i]!=null) AssetDatabase.ImportAsset(targets[i],ImportAssetOptions.ForceSynchronousImport);
            }
        }

        static string Text(byte[] data)=>Utf8.GetString(data).TrimStart('\uFEFF');
        static Beatmap ReadMap(byte[] data)=>JsonUtility.FromJson<Beatmap>(Text(data));
        static byte[] Encode(Beatmap map)=>Utf8.GetBytes(JsonUtility.ToJson(map,true)+"\n");
        static string Hex(byte[] value)=>BitConverter.ToString(value).Replace("-","").ToLowerInvariant();
        static string Hash(byte[] bytes)
        {
            using(var sha=SHA256.Create()) return Hex(sha.ComputeHash(bytes));
        }
        static void Require(bool ok,string message)
        {
            if(!ok) throw new InvalidDataException(message);
        }
    }
}
