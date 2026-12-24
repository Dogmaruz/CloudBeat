using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using CloudBeat.Game;
using RadioArchipelago.UI;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    /// <summary>Compare the actual menu mix with the decoded level master. Previews are compressed in memory.</summary>
    internal static class IslandMenuAudioCheck
    {
        const string Recording="RadioArchipelago.MenuPreviewAudio";
        const int Seconds=8;

        [Serializable] sealed class Result
        {
            public string preview,master;
            public int sampleRate,seconds,offsetSamples;
            public double correlation;
            public bool passed;
        }

        internal static IEnumerator RecordPreviews(IslandRun game,RadioMenuPresenter menu)
        {
            foreach(var id in new[]{"MiroRaka","BoroToke","PikoSela","RumiNeli","SoliSuni","VelaPela"})
            {
                var preview=RecordPreview(game,menu,id);
                while(preview.MoveNext()) yield return preview.Current;
            }
        }

        static IEnumerator RecordPreview(IslandRun game,RadioMenuPresenter menu,string id)
        {
            string output=RadioIslandMenuJobs.ReviewFolder+"/"+id+"-menu";
            var song=menu.VisibleSongs.Single(s=>s.id==id);
            var master=song.LoadAudio();
            Require(master && master.LoadAudioData(),"Cannot decode the level master for "+id);
            while(master.loadState==AudioDataLoadState.Loading) yield return null;
            Require(master.loadState==AudioDataLoadState.Loaded,"Level master did not load for "+id);
            Require(menu.SelectSong(menu.VisibleSongs.First(s=>s.id!=id).catalogId),"Cannot leave the current preview.");
            yield return null;

            int hz=AudioSettings.outputSampleRate;
            Require(hz>0 && AudioSettings.speakerMode==AudioSpeakerMode.Stereo,"Expected stereo Game View output.");
            var pcm=new float[Seconds*hz];
            var source=game.Music;
            float savedVolume=source.volume;
            SessionState.SetFloat(Recording+".delta",Time.captureDeltaTime);
            Require(AudioRenderer.Start(),"Unity audio capture is already in use.");
            SessionState.SetBool(Recording,true);
            try
            {
                Time.captureFramerate=24;
                Require(menu.SelectSong(song.catalogId) && game.Selected==song && source.loop &&
                    source.clip && source.clip!=master && source.clip.loadType==AudioClipLoadType.CompressedInMemory &&
                    AssetDatabase.GetAssetPath(source.clip)=="Assets/Resources/CustomAudio/Previews/"+id+".ogg",
                    "Menu did not start the separate compressed preview for "+id);
                // Render offline. No change to the saved sound preference or system volume.
                source.volume=1;
                int at=0;
                while(at<pcm.Length)
                {
                    yield return null;
                    int frames=AudioRenderer.GetSampleCountForCaptureFrame();
                    if(frames<1) continue;
                    using var block=new NativeArray<float>(frames*2,Allocator.Temp,NativeArrayOptions.UninitializedMemory);
                    Require(AudioRenderer.Render(block),"Cannot record the menu mix.");
                    for(int i=0;i<frames && at<pcm.Length;i++)
                        pcm[at++]=(block[2*i]+block[2*i+1])*.5f;
                }
            }
            finally
            {
                if(source) source.volume=savedVolume;
                StopCapture();
            }
            WriteWave(output,pcm,hz);
            var result=new Result {preview=AssetDatabase.GetAssetPath(source.clip),master=AssetDatabase.GetAssetPath(master),
                sampleRate=hz,seconds=Seconds};
            result.correlation=Compare(pcm,hz,master,out result.offsetSamples);
            result.passed=result.correlation>.8;
            File.WriteAllText(output+".json",JsonUtility.ToJson(result,true));
            Require(result.passed,id+" menu audio differs from its level. PCM correlation: "+result.correlation);
        }

        internal static void StopCapture()
        {
            if(!SessionState.GetBool(Recording,false)) return;
            SessionState.SetBool(Recording,false);
            Time.captureDeltaTime=SessionState.GetFloat(Recording+".delta",0);
            AudioRenderer.Stop();
        }

        static double Compare(float[] mix,int hz,AudioClip master,out int offset)
        {
            var samples=new float[(Seconds*master.frequency+2)*master.channels];
            Require(master.channels==2 && master.GetData(samples,0),"Cannot read the stereo level master.");
            var reference=new float[mix.Length];
            for(int i=0;i<reference.Length;i++)
            {
                double at=i*(double)master.frequency/hz;
                int frame=(int)at,k=frame*2;
                reference[i]=.5f*Mathf.Lerp(samples[k]+samples[k+1],samples[k+2]+samples[k+3],(float)(at-frame));
            }
            // MP3 and Vorbis decoder priming and mixer buffering can differ. Find the
            // lag on a sparse grid, then verify every sample in the aligned interior.
            int pad=hz/4;
            double Correlation(int lag,int stride)
            {
                double dot=0,a=0,b=0;
                for(int i=pad;i<mix.Length-pad;i+=stride)
                {
                    float x=mix[i],y=reference[i+lag];
                    dot+=x*y; a+=x*x; b+=y*y;
                }
                return a*b>1e-15 ? dot/Math.Sqrt(a*b) : 0;
            }
            offset=0;
            double best=-1;
            for(int lag=-pad;lag<=pad;lag++)
            {
                double candidate=Correlation(lag,257);
                if(candidate>best) {best=candidate;offset=lag;}
            }
            return Correlation(offset,1);
        }

        static void WriteWave(string output,float[] pcm,int hz)
        {
            using var writer=new BinaryWriter(File.Create(output+".wav"));
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+2*pcm.Length);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);
            writer.Write((short)1);writer.Write((short)1);writer.Write(hz);writer.Write(hz*2);
            writer.Write((short)2);writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));writer.Write(2*pcm.Length);
            foreach(float x in pcm) writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(x,-1,1)*32767));
        }

        static void Require(bool pass,string message) { if(!pass) throw new InvalidOperationException(message); }
    }
}
