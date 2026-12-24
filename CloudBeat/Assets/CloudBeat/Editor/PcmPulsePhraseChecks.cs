using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CloudBeat.Game.Editor
{
    internal static class PcmPulsePhraseChecks
    {
        [MenuItem("Ритм облаков/Проверить определение ритма")]
        public static void Run()
        {
            AudioChartGeneratorValidation.RunChecks();
            foreach(double bpm in new[]{80,112,128,132,144.9})
            {
                var peaks=new double[5000];
                for(int n=0;;n++)
                {
                    int frame=(int)Math.Round((.12+n*60/bpm)*100)-1;
                    if(frame>=peaks.Length)break;
                    peaks[frame]=n%2==0?1:.64;
                }
                var detected=PcmPulsePhrases.Measure(peaks,.01,120/bpm);
                Require(detected.reliable && Math.Abs(60/detected.period-bpm)<.15,"Wrong tempo "+bpm+" -> "+60/detected.period);
                Require(Math.Abs(detected.phase-.12)<.02,"Wrong phase");
            }
            Require(!PcmPulsePhrases.Measure(new double[2100],.01,.5).reliable,"A rest generated a pulse");
            var pulse=new PcmPulsePhrases.Pulse(.5,0,.4,true);
            var voice=new PcmVocalAnalysis.Evidence{rms=Enumerable.Repeat(.07,100).ToArray(),
                vocalAttackTimes=new[]{.254},vocalAttackConfidence=new[]{.88}};
            Require(PcmPulsePhrases.HasVocalLead(voice,.2) && !PcmPulsePhrases.HasVocalLead(voice,.6),"Stem bleed");
            MusicalCue Hit(double t,string kind="Jump")=>new MusicalCue{time=t,endTime=t,kind=kind};
            var input=new List<MusicalCue>{Hit(0),Hit(.5),Hit(1)};
            var mix=new PcmSpectralAnalysis.Result();
            List<MusicalCue> Select()=>PcmPulsePhrases.Select(input,mix,pulse,voice,null,2,true,true,true,out _);
            Require(Select().Count==3,"Unconfirmed voice inserted in silence");
            mix.broadAttacks=new[]{.247};
            var revised=Select();
            Require(revised.Count==4 && revised[1].time==.247 && input.Count==3,"Exact measured pickup must survive");
            input[0]=Hit(0,"BigJump");
            Require(Select().Count==3,"Protected flight was split");
            input[0]=Hit(0,"Hold");input[0].endTime=.3;
            Require(Select().Count==3,"Protected hold was split");
            var flights=new[]{new PcmFlightAnalysis.Flight {time=0,landingTime=.5}};
            Require(PcmPulsePhrases.ProtectArticulation(flights,voice,mix).Length==0,"Flight consumed a sung reattack");
            Require(PcmPulsePhrases.ProtectArticulation(flights,null,mix).Length==1,"Unconfirmed reattack");
            input=new List<MusicalCue>{Hit(0),Hit(.25),Hit(.5),Hit(.75),Hit(1)};
            Require(Select().Select(c=>c.time).SequenceEqual(new[]{0,.25,.5,1}),"Keep the vocal, omit the unvoiced subdivision");
            voice=null;
            Require(Select().Count==input.Count,"Solo instrumental sequence was thinned");
            CheckHoldReleases();
            Debug.Log("CLOUD_BEAT_PULSE_PASS tempo, phase, silence, separation, articulation, holds and flights.");
        }

        internal static void CheckHoldReleases()
        {
            var pulse=new PcmContactTiming.Report{bpm=120,phaseSeconds=0,concentration=.7};
            var held=new MusicalCue{kind="Hold",time=1,endTime=2,confidence=.8};
            var input=new List<MusicalCue>{held};
            var edges=new List<PcmContactTiming.Edge>();
            var restored=new List<double>();
            var voice=new PcmVocalAnalysis.Evidence{vocalAttackTimes=new[]{1.248},vocalAttackConfidence=new[]{.89}};
            List<MusicalCue> Select()=>PcmContactTiming.Separate(input,edges,pulse,voice,restored);
            Require(Select().Single()==held,"A vocal estimate alone split an uninterrupted hold.");
            edges.Add(new PcmContactTiming.Edge{time=1.747,strength=.75});
            Require(Select().Single()==held,"A background subdivision split a sustained vowel.");
            edges.Add(new PcmContactTiming.Edge{time=1.251,strength=.82});
            edges.Add(new PcmContactTiming.Edge{time=1.504,strength=1.8});
            edges.Add(new PcmContactTiming.Edge{time=1.96,strength=3});
            var notes=Select();
            Require(notes.All(c=>c.kind=="Jump" && c.endTime==c.time) &&
                notes.Select(c=>c.time).SequenceEqual(new[]{1,1.251,1.504,2}) &&
                restored.SequenceEqual(new[]{1.251,1.504}),"A reattack was lost or snapped away from its measured time.");
            Require(held.endTime==2 && held.kind=="Hold","Rephrasing mutated the original cue.");
            pulse.concentration=.1;
            Require(Select().Single()==held,"An unreliable pulse forced a new landing.");
        }

        static void Require(bool good,string message)
        {
            if(!good)throw new InvalidOperationException(message);
        }
    }
}
