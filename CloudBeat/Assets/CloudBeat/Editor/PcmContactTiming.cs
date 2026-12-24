using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;

namespace CloudBeat.Game.Editor
{
    /// <summary>Reopen measured attacks inside a vocal sustain before compilation,
    /// then align the resulting contacts with the decoded gameplay master.</summary>
    public static class PcmContactTiming
    {
        const string Version = "pcm-contact-edge-v1";
        const string Output = "Library/RadioArchipelago/ContactTiming";
        // Measured chartClock - nominal time in the last 96 score contacts of
        // each of the five December 17 PlayReview runs (404 Jump, 33 BigJump,
        // 19 Hold entries and 24 Hold checkpoints). This is collider timing,
        // not an output device latency estimate. All values are in seconds.
        const double JumpLag = .0074, BigJumpLag = .0072, HoldLag = -.0053, TickLag = -.0307;
        const double Limit = .050;
        const string LandingPrefix = "Rearticulation event indices: ";

        // A pitch tracker can hear a single sustained vowel across several
        // separate sung syllables or percussion attacks. Recover the actual
        // attacks *before* grouping ornaments and assigning collider delays,
        // so the last note of the former hold becomes a landing, not a tick.
        internal static List<MusicalCue> ReleaseOnAccents(List<MusicalCue> input,float[] pcm,int rate,
            int channels,PcmVocalAnalysis.Evidence voice,List<double> restored)
        {
            if (!input.Any(c=>c.kind=="Hold" && c.endTime-c.time>=.39)) return input;
            var pulse=new Report();
            var edges=Measure(pcm,rate,channels,pulse);
            return Separate(input,edges,pulse,voice,restored);
        }

        internal static List<MusicalCue> Separate(List<MusicalCue> input,List<Edge> edges,Report pulse,
            PcmVocalAnalysis.Evidence voice,List<double> restored)
        {
            const double flight=.189;
            if (pulse.concentration<.32 || pulse.bpm<=0) return input;
            double beat=60/pulse.bpm;
            double Vocal(double time)
            {
                double vocal=0;
                if (voice!=null)
                    for(int i=0;i<voice.vocalAttackTimes.Length;i++)
                        if(Math.Abs(voice.vocalAttackTimes[i]-time)<.055)
                            vocal=Math.Max(vocal,voice.vocalAttackConfidence[i]);
                return vocal;
            }
            double Priority(Edge edge,bool extended)
            {
                bool down=BeatError(edge.time,pulse,1)<.037;
                bool onPulse=down || BeatError(edge.time,pulse,2)<.033;
                double vocal=Vocal(edge.time);
                // A quiet instrumental subdivision under a held vowel is
                // insufficient. A strong beat or an independently articulated
                // vocal needs its own landing, even at unchanged pitch.
                if (!onPulse || !(down && edge.strength>=(extended?.85:1.55)
                    || vocal>=.70 && edge.strength>=(extended?.65:1.25))) return 0;
                return edge.strength+vocal+(down?1:0);
            }
            var result=new List<MusicalCue>(input.Count);
            foreach(var cue in input)
            {
                if (cue.kind!="Hold" || cue.endTime-cue.time<.39) {result.Add(cue);continue;}
                double start=cue.time;
                // Pitch evidence can start on anticipation of the syllable.
                // Two entries closer than a tile width would be merged. Use
                // the verified transient if that opens a playable takeoff.
                if(result.Count>0 && start-result.Last().endTime<.18 && Vocal(start)<.70)
                {
                    var onset=edges.FirstOrDefault(e=>e.time>=result.Last().endTime+flight &&
                        e.time<=start+.125 && cue.endTime-e.time>=.405 &&
                        e.strength>=1.35 && BeatError(e.time,pulse,2)<.035);
                    if(onset!=null) start=onset.time;
                }
                double duration=cue.endTime-start;
                var hits=new List<double>();
                foreach(var candidate in edges.Where(e=>e.time>=start+flight && e.time<=cue.endTime-flight)
                    .Select(e=>(e.time,rank:Priority(e,duration>beat*1.25)))
                    .Where(e=>e.rank>0).OrderByDescending(e=>e.rank))
                    if(hits.All(t=>Math.Abs(t-candidate.time)>=flight))hits.Add(candidate.time);
                if(hits.Count==0)
                {
                    result.Add(start==cue.time ? cue : new MusicalCue{kind="Hold",time=start,endTime=cue.endTime,
                        lane=cue.lane,confidence=cue.confidence,reason=cue.reason});
                    continue;
                }
                hits.Sort();
                restored.AddRange(hits);
                foreach(double t in new[]{start}.Concat(hits).Append(cue.endTime))
                    result.Add(new MusicalCue{kind="Jump",time=t,endTime=t,confidence=cue.confidence,
                        lane=cue.lane,reason="Measured attack or release within a sustained phrase."});
            }
            return result;
        }

        // Ordinals survive collision calibration and the island lane pass.
        // Preserve them with the candidate so a later independent rebuild of
        // the route cannot silently put these jumps back inside a glide.
        internal static void MarkLandings(Beatmap map,List<double> restored)
        {
            var samples=new HashSet<int>(restored.Select(t=>(int)Math.Round(t*map.sampleRate)));
            var indices=map.events.Where(e=>samples.Contains(e.mStartSample)).Select(e=>e.index).ToArray();
            if(indices.Length!=restored.Count) throw new InvalidDataException("A recovered accent was not scored exactly once.");
            map.normalizationNotes=map.normalizationNotes.Concat(new[]{LandingPrefix+string.Join(",",indices)}).ToArray();
        }

        public static HashSet<int> LandingSamples(Beatmap map)
        {
            string note=map.normalizationNotes?.FirstOrDefault(n=>n!=null && n.StartsWith(LandingPrefix,StringComparison.Ordinal));
            if(note==null) return new HashSet<int>();
            return new HashSet<int>(note.Substring(LandingPrefix.Length).Split(',')
                .Select(index=>map.events[int.Parse(index,CultureInfo.InvariantCulture)].mStartSample));
        }

        [Serializable] public sealed class Report
        {
            public string song, pcmSha256, algorithm = Version;
            public double originalBpm, bpm, phaseSeconds, concentration, maxMoveMs;
            public double medianBeforeMs, medianAfterMs, p90BeforeMs, p90AfterMs;
            public int events, matched, shifted, constrained, quarter, eighth, offbeat;
            public string scope = "Matched PCM attack targets and median collision offsets. Errors describe the fitted schedule, not a new Play Mode recording or device output latency.";
            public List<Observation> contacts = new List<Observation>();
        }

        [Serializable] public sealed class Observation
        {
            public int index;
            public string kind;
            public double original, adjusted, lag, attack, strength, beforeMs, afterMs;
        }

        public static void Align(Beatmap map, AudioClip clip)
        {
            if (clip == null) throw new ArgumentNullException(nameof(clip));
            var report = AlignPcm(map, ChartPcmReader.Read(clip), clip.frequency, clip.channels);
            if (report == null) return;
            Directory.CreateDirectory(Output);
            File.WriteAllText(Path.Combine(Output,Path.GetFileName(report.song)+".json"),JsonUtility.ToJson(report,true));
        }

        internal static Report AlignPcm(Beatmap map,float[] pcm,int rate,int channels)
        {
            if (map == null || pcm == null || map.audio == null || map.tempoSections == null || map.tempoSections.Length != 1 ||
                rate != map.sampleRate || rate < 16000 || channels < 1 || channels != map.audio.channels ||
                pcm.LongLength != channels * (long)Math.Round(map.audio.declaredLengthSeconds*rate))
                throw new InvalidDataException("A single-tempo chart and matching decoded audio are required.");
            if (!string.Equals(Digest(pcm),map.sourceMapBundleSha256,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Contact timing PCM differs from the chart source.");
            if ((map.normalizationNotes ?? Array.Empty<string>()).Any(n=>n!=null && n.StartsWith(Version,StringComparison.Ordinal)))
                return null;
            AudioChartGeneratorValidation.ValidateMap(map);
            var section=map.tempoSections[0];
            var report=new Report { song=map.id, pcmSha256=map.sourceMapBundleSha256,
                originalBpm=60.0*rate/section.samplesPerBeat, events=map.events.Length };
            var edges=Measure(pcm,rate,channels,report);
            var confirmation=new SpectralCheck(pcm,rate,channels);
            var owners=new List<PadNote>(report.events);
            var delays=new List<double>(report.events);
            foreach (var e in map.elements.Skip(1))
            {
                if (e.kind!="Jump" && e.kind!="BigJump" && e.kind!="Hold" && e.kind!="FinishJump")
                    throw new InvalidDataException("Apply contact timing before creating Follow paths or additional markers.");
                owners.Add(e);
                delays.Add(e.kind=="Hold"?HoldLag:e.kind=="BigJump"?BigJumpLag:JumpLag);
                if (e.kind=="Hold")
                    for (int j=1;j<e.holdTicks.Length;j++) { owners.Add(e); delays.Add(TickLag); }
            }
            if (owners.Count!=report.events || map.elements.Length!=map.segments.Length)
                throw new InvalidDataException("Missing one-to-one correspondence between the score and its cue points.");
            var samples=map.events.Select(e=>e.mStartSample).ToArray();
            int check=0;
            foreach (var e in map.elements.Skip(1))
            {
                void Check(double time)
                {
                    if (Math.Abs(time*rate-samples[check])>.51 || map.events[check].mEndSample!=samples[check])
                        throw new InvalidDataException("Contact time does not match the scored attack.");
                    check++;
                }
                Check(e.audioTime);
                if (e.kind=="Hold") foreach (var tick in e.holdTicks.Skip(1)) Check(tick.audioTime);
            }

            // Always retain a feasible solution. An accepted edit must leave
            // both its adjusted predecessor and untouched successor playable.
            for (int i=0;i<samples.Length-1;i++)
            {
                double old=samples[i]/(double)rate, lag=delays[i];
                var edge=Choose(edges,old,lag,report);
                if (edge==null) continue;
                if ((i>0 && Math.Abs(samples[i-1]/(double)rate-edge.time)<Math.Abs(old-edge.time)) ||
                    Math.Abs(samples[i+1]/(double)rate-edge.time)<Math.Abs(old-edge.time)) continue;
                double ideal=edge.time-lag;
                double before=old+lag-edge.time;
                if (Math.Abs(before)>.032 && lag>0 && edge.strength<1.4) continue;
                if (Math.Abs(before)>.009 && !confirmation.Confirmed(old+lag,edge.time)) continue;
                int next=samples[i+1];
                int low=0, high=next-1;
                if (i>0)
                {
                    int prev=samples[i-1];
                    low=prev+Required(i-1);
                    high=Math.Min(high,prev+(int)Math.Floor(1.963*rate));
                }
                high=Math.Min(high,next-Required(i));
                if (i+1<samples.Length-1) low=Math.Max(low,next-(int)Math.Floor(1.963*rate));
                int target=(int)Math.Round(ideal*rate);
                int candidate=Math.Min(high,Math.Max(low,target));
                if (candidate!=target) report.constrained++;
                if (low<=high && Math.Abs(before)>=.003 && Math.Abs(before)<=Limit &&
                    Math.Abs(candidate-target)/(double)rate<Math.Abs(before)-.002)
                    samples[i]=candidate;
                double adjusted=samples[i]/(double)rate;
                if (Math.Abs(old-adjusted)>Limit+1.0/rate)
                    throw new InvalidDataException("A contact correction exceeded the allowed window.");
                if (samples[i]!=map.events[i].mStartSample) report.shifted++;
                report.maxMoveMs=Math.Max(report.maxMoveMs,1000*Math.Abs(old-adjusted));
                double gridError=BeatError(edge.time,report,1);
                if (gridError<.031) report.quarter++;
                else if (BeatError(edge.time,report,2)<.031) report.eighth++;
                else report.offbeat++;
                report.contacts.Add(new Observation { index=i,kind=lag==TickLag?"HoldTick":owners[i].kind,
                    original=old, adjusted=adjusted, lag=lag, attack=edge.time, strength=edge.strength,
                    beforeMs=1000*before, afterMs=1000*(adjusted+lag-edge.time) });
            }
            int Required(int i)
            {
                int gap=map.events[i+1].mStartSample-map.events[i].mStartSample;
                bool same=owners[i]==owners[i+1];
                double horizontal=Math.Abs(ChartRouteComposer.LandingX(owners[i])-ChartRouteComposer.LandingX(owners[i+1]));
                double reserve=same?.110:horizontal>1.001?.300:.180;
                return Math.Min(gap,(int)Math.Ceiling(rate*reserve));
            }
            if (report.contacts.Count==0) throw new InvalidDataException("No verified pulse attacks in the source.");
            report.matched=report.contacts.Count;
            double Quantile(bool after,double q)
            {
                var values=report.contacts.Select(c=>Math.Abs(after?c.afterMs:c.beforeMs)).OrderBy(v=>v).ToArray();
                return values[(int)Math.Round((values.Length-1)*q)];
            }
            report.medianBeforeMs=Quantile(false,.5);
            report.medianAfterMs=Quantile(true,.5);
            report.p90BeforeMs=Quantile(false,.90);
            report.p90AfterMs=Quantile(true,.90);
            if (report.concentration>=.32)
            {
                section.samplesPerBeat=rate*60/report.bpm;
                section.startSample=(int)Math.Round(report.phaseSeconds*rate);
            }
            WriteGraph(map,samples);
            AudioChartGeneratorValidation.ValidateMap(map);
            map.normalizationNotes=(map.normalizationNotes??Array.Empty<string>()).Concat(new[] {
                FormattableString.Invariant($"{Version}: {report.shifted} of {report.events} scored contacts refined against decoded multiband transients. Pulse {report.bpm:F3} BPM, phase {report.phaseSeconds:F6}s. Preserved phrase and event order.")
            }).ToArray();
            return report;
        }

        static void WriteGraph(Beatmap map,int[] samples)
        {
            int cursor=0;
            double EventTime()
            {
                int index=cursor++;
                int sample=samples[index];
                var hit=map.events[index];
                hit.mStartSample=hit.mEndSample=sample;
                hit.audioTime=hit.endAudioTime=sample/(double)map.sampleRate;
                hit.gameTime=hit.endGameTime=hit.audioTime+map.delayTime;
                return hit.audioTime;
            }
            foreach (var segment in map.segments.Skip(1))
            {
                var e=map.elements[segment.sourceIndex];
                // Preserve exact authored sub-sample coordinates at the two
                // fixed boundaries. The native finish is a five-unit jump.
                if (e.kind=="FinishJump") { cursor++; continue; }
                double time=EventTime();
                e.audioTime=segment.audioTime=segment.endAudioTime=time;
                e.gameTime=segment.gameTime=segment.endGameTime=time+map.delayTime;
                e.audioSampleFromPosition=samples[cursor-1];
                segment.endZ=segment.z=e.pos.z=(float)(e.gameTime*map.forwardSpeed);
                if (e.kind=="Hold")
                {
                    for (int j=0;j<e.holdTicks.Length;j++)
                    {
                        var tick=e.holdTicks[j];
                        tick.audioTime=j==0?time:EventTime();
                        tick.gameTime=tick.audioTime+map.delayTime;
                        tick.z=(float)(tick.gameTime*map.forwardSpeed);
                    }
                    var end=e.holdTicks.Last();
                    segment.endAudioTime=end.audioTime;
                    segment.endGameTime=end.gameTime;
                    segment.endZ=end.z;
                    segment.holdTicks=e.holdTicks;
                    e.se.y=e.pos.z-end.z;
                    segment.motion.se=e.se;
                    e.ext=segment.motion.ext=string.Join(",",e.holdTicks.Select(t=>t.z.ToString("R",CultureInfo.InvariantCulture)));
                }
                segment.duration=segment.endAudioTime-time;
            }
            for (int i=0;i<map.segments.Length-1;i++)
            {
                var s=map.segments[i];
                s.motion.jumpDistance=map.elements[s.sourceIndex].jumpDistance=map.segments[i+1].z-s.endZ;
            }
            if (cursor!=samples.Length) throw new InvalidDataException("Lost a scored contact while synchronizing the graph.");
        }

        internal sealed class Edge { public double time,strength; }

        static double BeatError(double time,Report report,int division)
        {
            double period=60/(report.bpm*division);
            double distance=time-report.phaseSeconds;
            return Math.Abs(distance-Math.Round(distance/period)*period);
        }

        static Edge Choose(List<Edge> edges,double time,double lag,Report report)
        {
            Edge best=null;
            double score=0;
            foreach (var e in edges)
            {
                double dt=e.time-time-lag;
                if (dt < -Limit) continue;
                if (dt > Limit) break;
                double grid=BeatError(e.time,report,2);
                bool onPulse=report.concentration>=.32 && grid<=.021;
                if (onPulse ? e.strength<.62 : e.strength<1.12 || Math.Abs(dt)>.020) continue;
                double weight=e.strength*(onPulse?1.35:1)/(1+Math.Abs(dt)*19);
                if (weight>score) { score=weight; best=e; }
            }
            return best;
        }

        // Sum stereo power independently in five bands. Compare the immediate
        // energy on either side of a millisecond, not the later RMS maximum.
        static List<Edge> Measure(float[] pcm,int rate,int channels,Report report)
        {
            int ms=(int)((long)pcm.Length*1000/(channels*rate));
            var energy=new double[5,ms+1];
            double[] bands={130,500,1800,5700};
            var coeff=bands.Select(f=>1-Math.Exp(-2*Math.PI*f/rate)).ToArray();
            var state=new double[channels,4];
            for(int frame=0;frame<pcm.Length/channels;frame++)
            {
                int t=1+(int)(((long)frame*1000+499)/rate);
                if(t>ms) break;
                for(int channel=0;channel<channels;channel++)
                {
                    double x=pcm[frame*channels+channel],prior=0;
                    for(int j=0;j<4;j++)
                    {
                        double low=state[channel,j]+=coeff[j]*(x-state[channel,j]);
                        double band=low-prior;
                        energy[j,t]+=band*band;
                        prior=low;
                    }
                    energy[4,t]+=(x-prior)*(x-prior);
                }
            }
            for(int band=0;band<5;band++) for(int t=1;t<=ms;t++)
                energy[band,t]+=energy[band,t-1];
            var strength=new double[ms];
            // Bright, short attacks win over a later low-frequency swell.
            // Two independent bands must rise together even for a snare.
            double[] weights={.11,.08,.105,.305,.40};
            for(int t=10;t<ms-10;t++)
            {
                int active=0;
                for(int j=0;j<5;j++)
                {
                    double floor=.04*energy[j,ms]/ms+1e-14;
                    double Growth(int width)
                    {
                        double after=energy[j,t+width]-energy[j,t]+floor*width;
                        double before=energy[j,t]-energy[j,t-width]+floor*width;
                        return Math.Max(0,Math.Log(after/before));
                    }
                    double rise=.68*Growth(5)+.32*Growth(10);
                    if (rise>.38) active++;
                    strength[t]+=weights[j]*rise;
                }
                if(active<2) strength[t]=0;
            }
            var edges=new List<Edge>();
            var covered=new bool[ms];
            foreach(int i in Enumerable.Range(10,ms-20).Where(i=>strength[i]>=.48 &&
                strength[i]>strength[i-1] && strength[i]>=strength[i+1]).OrderByDescending(i=>strength[i]))
            {
                if(covered[i]) continue;
                for(int j=Math.Max(0,i-52);j<=Math.Min(ms-1,i+52);j++) covered[j]=true;
                // Refine to the sharp leading edge, never the later crest.
                int start=i;
                while(start>i-4 && strength[start-1]>=.54*strength[i]) start--;
                edges.Add(new Edge { time=start*.001, strength=strength[i] });
            }
            edges.Sort((a,b)=>a.time.CompareTo(b.time));
            if(edges.Count<8) throw new InvalidDataException("Insufficient independent attacks for contact refinement.");

            // Coherent eighth-note energy distinguishes the real beat from a
            // strong syncopated bass pattern. Never quantize notes to this grid.
            for(int step=900;step<=1700;step++)
            {
                double real=0,imag=0,mass=0;
                foreach(var e in edges)
                {
                    double arg=2*Math.PI*e.time*step/300;
                    double w=e.strength*Math.Sqrt(e.strength);
                    real+=Math.Cos(arg)*w;
                    imag+=Math.Sin(arg)*w;
                    mass+=w;
                }
                double concentration=Math.Sqrt(real*real+imag*imag)/mass;
                if (concentration<=report.concentration) continue;
                report.bpm=step*.1;
                report.concentration=concentration;
                double angle=Math.Atan2(imag,real);
                if(angle<0) angle+=2*Math.PI;
                report.phaseSeconds=angle/(2*Math.PI)*30/report.bpm;
            }
            double even=0,odd=0;
            for(int k=0;;k++)
            {
                int t=(int)Math.Round(1000*(report.phaseSeconds+k*30/report.bpm));
                if(t+59>ms) break;
                double bass=energy[0,t+59]-energy[0,t+5];
                if(k%2==0) even+=bass; else odd+=bass;
            }
            if(odd>even) report.phaseSeconds+=30/report.bpm;
            return edges;
        }

        // A narrow amplitude rise can belong to a secondary drum stroke
        // inside a syllable. For larger moves, confirm that harmonic energy
        // also starts there using short, centred Hann windows. This independent
        // test can veto a change but cannot draw a note to a different peak.
        sealed class SpectralCheck
        {
            readonly int rate, channels;
            readonly float[] pcm;
            readonly double[] window, coefficient;
            readonly int halfHop;

            public SpectralCheck(float[] samples,int sampleRate,int count)
            {
                rate=sampleRate; channels=count; pcm=samples;
                int width=(int)Math.Round(.031*rate);
                window=Enumerable.Range(0,width).Select(i=>.5-.5*Math.Cos(2*Math.PI*i/(width-1))).ToArray();
                halfHop=(int)Math.Round(.004*rate);
                int[] bands={73,118,182,251,347,477,621,811,1013,1291,1613,1995,2531,3115,3923,4661,5623,6893,8301,9931,11833,13901};
                coefficient=bands.Where(hz=>hz<rate*.47).Select(hz=>2*Math.Cos(2*Math.PI*hz/rate)).ToArray();
            }

            public bool Confirmed(double predicted,double attack)
            {
                double onEdge=Flux(attack);
                if (onEdge<Flux(predicted)*1.14) return false;
                for(int j=-3;j<=3;j++)
                {
                    if (j==0) continue;
                    double near=predicted+.011*j;
                    if (Math.Abs(near-attack)>.009 && Flux(near)>onEdge*1.14) return false;
                }
                return true;
            }

            double Flux(double time)
            {
                int start=(int)Math.Round(rate*time)-window.Length/2;
                double total=0;
                foreach(double c in coefficient)
                {
                    double before=0,after=0;
                    for(int ch=0;ch<channels;ch++)
                    {
                        double u=0,v=0,w=0,z=0;
                        for(int j=0;j<window.Length;j++)
                        {
                            int left=(start+j-halfHop)*channels+ch,right=left+2*halfHop*channels;
                            double a=(uint)left<(uint)pcm.Length?pcm[left]:0;
                            double b=(uint)right<(uint)pcm.Length?pcm[right]:0;
                            double x=u*c-v+window[j]*a, y=w*c-z+window[j]*b;
                            v=u;u=x;z=w;w=y;
                        }
                        before+=Math.Sqrt(Math.Max(0,u*u+v*v-c*u*v));
                        after+=Math.Sqrt(Math.Max(0,w*w+z*z-c*w*z));
                    }
                    total+=Math.Max(0,Math.Log((.55+after)/(.55+before)));
                }
                return total;
            }
        }

        static string Digest(float[] pcm)
        {
            using var sha=SHA256.Create();
            byte[] block=new byte[32768];
            for(int i=0;i<pcm.Length;i+=block.Length/sizeof(float))
            {
                int n=Math.Min(block.Length,(pcm.Length-i)*sizeof(float));
                Buffer.BlockCopy(pcm,i*sizeof(float),block,0,n);
                if(!BitConverter.IsLittleEndian) for(int j=0;j<n;j+=4) Array.Reverse(block,j,4);
                sha.TransformBlock(block,0,n,block,0);
            }
            sha.TransformFinalBlock(Array.Empty<byte>(),0,0);
            return BitConverter.ToString(sha.Hash).Replace("-","").ToLowerInvariant();
        }
    }
}
