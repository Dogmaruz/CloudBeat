using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CloudBeat.Game.Editor
{
    /// <summary>Pulse estimation and measured attack selection for the island generator.
    /// This is a relative accent model. It never schedules a landing on an empty grid point.</summary>
    internal static class PcmPulsePhrases
    {
        internal readonly struct Pulse
        {
            public readonly double period,phase,strength;
            public readonly bool reliable;
            public Pulse(double beat,double origin,double focus,bool locked)
            { period=beat;phase=origin;strength=focus;reliable=locked; }

            public double Residual(double time)
            {
                double position=(time-phase)/period;
                return Math.Abs(position-Math.Round(position));
            }
        }

        // A single-lag autocorrelation often locks onto every other step. Measure
        // how consistently the energy rises line up over the entire recording.
        // Clipping the loudest 2% prevents a single crash from setting the tempo.
        public static Pulse Measure(double[] novelty,double hop,double fallback)
        {
            var uncertain=new Pulse(fallback,0,0,false);
            if(novelty==null || hop<=0 || novelty.Length*hop<8) return uncertain;
            var sorted=novelty.Where(v=>v>0).OrderBy(v=>v).ToArray();
            if(sorted.Length<12) return uncertain;
            var cap=sorted[Math.Max(0,sorted.Length-1-(int)(novelty.Length*.02))];
            var w=novelty.Select(v=>Math.Max(0,Math.Min(v,cap))).ToArray();
            double total=w.Sum();
            if(total<=1e-8||total<cap*9) return uncertain;
            double Focus(double bpm,out double phase)
            {
                double a=2*Math.PI*hop*bpm/60;
                double c=Math.Cos(a),s=Math.Sin(a),x=1,y=0,re=0,im=0;
                for(int i=0;i<w.Length;i++)
                {
                    re+=w[i]*x; im+=w[i]*y;
                    double nx=c*x-s*y;
                    y=s*x+c*y;x=nx;
                }
                // The RMS frame represents a two-hop window centred at i+1.
                double turns=Math.Atan2(im,re)/(2*Math.PI)+hop*bpm/60;
                phase=(turns-Math.Floor(turns))*60/bpm;
                return Math.Sqrt(re*re+im*im)/total;
            }

            // Resolve frequencies finer than one Fourier bin, then refine only
            // the strongest lobe. Limit the frequency step for very long tracks.
            double step=Math.Max(.045,Math.Min(.5,12/(hop*w.Length)));
            double best=0,bestTempo=0;
            for(double bpm=55;bpm<=180;bpm+=step)
            {
                double score=Focus(bpm,out _);
                if(score>best) { best=score;bestTempo=bpm; }
            }
            double centre=bestTempo;
            for(int i=-12;i<=12;i++)
            {
                double bpm=centre+step*i/12;
                if(bpm<55||bpm>180)continue;
                double score=Focus(bpm,out _);
                if(score>best){best=score;bestTempo=bpm;}
            }
            if(best<.10) return uncertain;
            // Keep the conservative meter for sparse click tracks whose double
            // frequency is an equally good harmonic. Require an actual backbeat.
            if(bestTempo>=110 && Focus(bestTempo*.5,out _)>=best*.92) bestTempo*=.5;
            if(bestTempo<90 && Focus(bestTempo*2,out _)>=best*.94 &&
                Math.Abs(60/fallback-bestTempo*2)<2) bestTempo*=2;
            double strength=Focus(bestTempo,out double origin);
            int supported=0;
            double last=-2;
            for(int i=1;i<w.Length-1;i++)
            {
                if(w[i]<cap*.13 || w[i]<w[i-1] || w[i]<w[i+1]) continue;
                double beat=((i+1)*hop-origin)*bestTempo/60;
                if(Math.Abs(beat-Math.Round(beat))>.16 || beat-last<.6)continue;
                supported++;last=beat;
            }
            if(supported<Math.Max(6,w.Length*hop*bestTempo/60*.25)) return uncertain;
            return new Pulse(60/bestTempo,origin,strength,true);
        }

        // The envelope can peak late on swelling bass. Choose the closest
        // phase cluster of real attacks, keeping the pulse on its original half.
        public static Pulse RefinePhase(Pulse pulse,double[] accents)
        {
            double beat=pulse.period;
            var offsets=accents.Select(t=>(t-pulse.phase)/beat)
                .Select(p=>p-Math.Round(p)).Where(x=>Math.Abs(x)<.23).OrderBy(x=>x).ToArray();
            if(offsets.Length<8)return pulse;
            double centre=offsets[offsets.Length/2];
            if(offsets.Count(x=>Math.Abs(x-centre)<.075)*2<offsets.Length)return pulse;
            double phase=(pulse.phase+centre*beat+beat)%beat;
            return new Pulse(beat,phase,pulse.strength,true);
        }

        // Even a piano track may have hundreds of apparent syllables from
        // separator bleed. Test energy relative to the mix, not the file gain.
        public static bool HasVocalLead(PcmVocalAnalysis.Evidence voice,double mixRms)
        {
            if(voice?.rms==null || voice.rms.Length==0 || mixRms<=0)return false;
            return voice.rms.Count(value=>value>.15*mixRms)>=voice.rms.Length*.20;
        }

        // An apparent long syllable in the pitch tracker can be several
        // re-articulations of the same note. If the singer and mix agree,
        // decline that flight before it can consume the intervening attacks.
        public static PcmFlightAnalysis.Flight[] ProtectArticulation(PcmFlightAnalysis.Flight[] flights,
            PcmVocalAnalysis.Evidence voice,PcmSpectralAnalysis.Result mix)
        {
            if(voice==null || flights.Length==0)return flights;
            bool Repeats(PcmFlightAnalysis.Flight f)
            {
                var attacks=voice.vocalAttackTimes;
                for(int i=AtOrAfter(attacks,f.time+.15); i<attacks.Length && attacks[i]<f.landingTime-.105; i++)
                {
                    if(voice.vocalAttackConfidence[i]<.50)continue;
                    double t=Nearest(mix.broadAttacks,attacks[i]);
                    if(t>f.time+.145 && t<f.landingTime-.125 && Math.Abs(t-attacks[i])<.078) return true;
                }
                return false;
            }
            return flights.Where(f=>!Repeats(f)).ToArray();
        }

        private static int AtOrAfter(double[] values,double time)
        {
            int n=Array.BinarySearch(values,time);
            return n<0?~n:n;
        }
        private static double Nearest(double[] values,double t)
        {
            if(values.Length==0)return double.PositiveInfinity;
            int k=AtOrAfter(values,t);
            if(k==values.Length || k>0 && t-values[k-1]<=values[k]-t) k--;
            return values[k];
        }

        public static List<MusicalCue> Select(List<MusicalCue> input,PcmSpectralAnalysis.Result mix,Pulse pulse,
            PcmVocalAnalysis.Evidence voice,PcmInstrumentalEvidence.Evidence instruments,
            double finish,bool holds,bool glides,bool leaps,out string report)
        {
            var attacks=voice?.vocalAttackTimes??Array.Empty<double>();
            var voices=Enumerable.Range(0,attacks.Length).Where(i=>voice.vocalAttackConfidence[i]>=.36)
                .Select(i=>attacks[i]).ToArray();
            var notes=instruments?.events??Array.Empty<PcmInstrumentalEvidence.NoteEvent>();
            // Use this recording's upper register, not a particular instrument's
            // absolute pitch. Frequent chord overtones are poor melody cues.
            var clear=notes.Where(n=>n.features[0]>=.45 && n.features[1]>=.19).ToArray();
            var register=clear.Select(n=>n.midi).OrderBy(n=>n).ToArray();
            int floor=register.Length<16 ? 0 : register[(register.Length-1)*9/10]+1;
            var melody=clear.Where(n=>n.midi>=floor).OrderBy(n=>n.time).ToArray();
            var high=melody.Select(n=>n.time).ToArray();
            bool Voice(double t)=>Math.Abs(Nearest(voices,t)-t)<=.09;
            bool Lead(double t)=>Voice(t)||Math.Abs(Nearest(high,t)-t)<=.076;
            int restored=0,removed=0,held=0;
            var cues=new List<MusicalCue>(input);
            // Recover an ordinary syllable between two established landings only
            // when the mixed signal *also* has an onset. A silent space, a flight
            // and the interior or boundary of a sustained note are never filled.
            if(pulse.reliable && voices.Length>0)
            {
                var physical=mix.broadAttacks.Concat(mix.accents).Distinct().OrderBy(x=>x).ToArray();
                var candidates=new List<MusicalCue>();
                for(int i=0;i+1<cues.Count;i++)
                {
                    var a=cues[i];var b=cues[i+1];
                    double gap=b.time-a.time;
                    if(a.kind!="Jump" || b.kind!="Jump" || gap<.36 || gap>1.3*pulse.period) continue;
                    double centre=(a.time+b.time)/2;
                    double t=Nearest(physical,centre);
                    if(Math.Abs(t-centre)>.044 || !Voice(t) || t-a.time<.18 || b.time-t<.18 || t>finish-.18)continue;
                    if(Math.Abs(gap-pulse.period)>.08) continue;
                    candidates.Add(new MusicalCue{time=t,endTime=t,kind="Jump",confidence=.7,
                        reason="A separate vocal articulation corroborated by a mixed attack."});
                }
                restored=candidates.Count;
                cues.AddRange(candidates);cues.Sort((a,b)=>a.time.CompareTo(b.time));
            }

            // For a busy strum or hi-hat ostinato keep the audible pulse, leaving
            // offbeat landings for the lead. Isolated syncopation is left alone.
            var result=new List<MusicalCue>();
            for(int i=0;i<cues.Count;i++)
            {
                var c=cues[i];
                if(pulse.reliable && voices.Length>0 && pulse.period<.58 && i>0 && i+1<cues.Count &&
                   c.kind=="Jump" && cues[i-1].kind=="Jump" && cues[i+1].kind=="Jump" &&
                   pulse.Residual(c.time)>.29 && !Lead(c.time))
                {
                    bool Subdivision(int n)=>n>0 && n<cues.Count &&
                        Math.Abs(cues[n].time-cues[n-1].time-pulse.period*.5)<pulse.period*.125;
                    if(Subdivision(i) && Subdivision(i+1) && (Subdivision(i-1)||Subdivision(i+2)) &&
                       c.time-result.Last().endTime<pulse.period*.75)
                    {removed++;continue;}
                }
                result.Add(c);
            }

            int rides=0,launches=0;
            if(pulse.reliable && melody.Length>0 && (glides || leaps))
            {
                int Note(double time)
                {
                    int best=-1;
                    for(int j=AtOrAfter(high,time-.05);j<high.Length&&high[j]<=time+.075;j++)
                        if(best<0 || melody[j].features[1]>melody[best].features[1]) best=j;
                    return best;
                }
                double freeAt=0;
                for(int i=1;i+3<result.Count;i++)
                {
                    var a=result[i];var b=result[i+1];var c=result[i+2];
                    if(a.kind!="Jump" || a.time<freeAt || result[i-1].kind!="Jump" || b.kind!="Jump") continue;
                    int u=Note(a.time);
                    double first=b.time-a.time, second=c.time-b.time;
                    // A connected three-note run is one ride with three native
                    // contacts. Keep all timestamps and the two surrounding arcs.
                    if(glides && u>=0 && c.kind=="Jump" &&
                       result[i+3].kind=="Jump" &&
                       first>=.18 && second>=.18 && first<.31 && second<.31 &&
                       Math.Abs(first-second)<.048 && a.time-result[i-1].endTime>=.19 &&
                       result[i+3].time-c.time>=.19 && !Voice(a.time) && !Voice(b.time) && !Voice(c.time))
                    {
                        int v=Note(b.time),w=Note(c.time);
                        if(v>=0 && w>=0)
                        {
                            int d1=melody[v].midi-melody[u].midi, d2=melody[w].midi-melody[v].midi;
                            if(d1*d2>0 && Math.Abs(d1+d2)<=7)
                            {
                                float direction=.28f*Math.Sign(d1);
                                result[i]=new MusicalCue{kind="Follow",time=a.time,endTime=c.time,lane=-direction,
                                    confidence=.74,reason="Measured ascending or descending upper-register phrase",
                                    points=new[]{new MusicalPoint{time=a.time,lane=-direction},new MusicalPoint{time=b.time,lane=0},
                                        new MusicalPoint{time=c.time,lane=direction}}};
                                result.RemoveRange(i+1,2);
                                rides++;freeAt=c.time+4*pulse.period;
                                continue;
                            }
                        }
                    }
                    // Give a melodic leap its own arc if it actually has room.
                    // No intermediate attacks are deleted to make it fit.
                    if(!leaps || first<Math.Max(.395,.90*pulse.period) || first>.86 ||
                       a.time-result[i-1].endTime<.18) continue;
                    int prev=Note(result[i-1].time);
                    bool pitchLeap=u>=0 && melody[u].features[1]>=.37 &&
                        (prev>=0 ? melody[u].midi-melody[prev].midi>=3 : Voice(a.time));
                    // A clipped call at the end of a quick run is a natural
                    // takeoff. Require both the vocal and a measured longer gap.
                    bool cadence=false;
                    if(voice!=null && a.time-result[i-1].time<.68*pulse.period)
                    {
                        for(int k=AtOrAfter(attacks,a.time-.05);k<attacks.Length && attacks[k]<=a.time+.08;k++)
                            if(voice.vocalAttackConfidence[k]>=.65) {cadence=true;break;}
                    }
                    if(!pitchLeap && !cadence)continue;
                    result[i]=new MusicalCue{kind="BigJump",time=a.time,endTime=a.time,confidence=.73,
                        reason=cadence?"Vocal cadence with room for an arc":"Upper-register entry with an unobstructed following beat"};
                    launches++;freeAt=a.time+4*pulse.period;
                }
            }
            // A stable melodic tone can continue over a quieter strum. Use the
            // measured decay and keep a full flight to the next independent note.
            if(holds && pulse.reliable && voices.Length>0)
            {
                for(int i=1;i+1<result.Count;i++)
                {
                    var c=result[i];
                    if(c.kind!="Jump" || result[i-1].kind!="Jump" || result[i+1].kind!="Jump" || result[i+1].time-c.time<.42) continue;
                    int first=AtOrAfter(high,c.time-.055);
                    for(int j=first;j<high.Length && high[j]<c.time+.080;j++)
                    {
                        var n=melody[j];
                        if(n.features[1]<.37 || n.features[6]<2 || n.endTime-n.time<.24) continue;
                        double end=Math.Min(n.endTime,result[i+1].time-.20);
                        if(end-c.time<.215||end-c.time>1.1)continue;
                        int k=AtOrAfter(voices,c.time+.12);
                        if(k<voices.Length && voices[k]<end-.05)continue;
                        result[i]=new MusicalCue{time=c.time,endTime=end,kind="Hold",confidence=.72,
                            reason="Foreground harmonic tail, clear of the next voiced attack."};
                        held++;break;
                    }
                }
            }
            report=string.Format(CultureInfo.InvariantCulture,
                "Island phrasing v13. Pulse locked {0}, concentration {1:F3}. Restored {2} independent attacks, omitted {3} backing subdivisions, sustained {4} melodic tones, connected {5} glides, accented {6} jumps.",
                pulse.reliable,pulse.strength,restored,removed,held,rides,launches);
            return result;
        }
    }
}
