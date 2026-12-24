using System;
using System.IO;
using CloudBeat.Game;
using CloudBeat.Game.Editor;
using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    /// <summary>Build the first playable map before the stage asset exists, then fit its generated lanes to the imported island.</summary>
    public static class MiroRakaRelease
    {
        const string Id = "MiroRaka";
        const string MasterHash = "5c0b9cc11a880850759747d264ddebea80d4ca5337509fbb6bf4e6937f2d96b8";
        const string PcmHash = "536f94cadd97473832251b9adf47c0e19fe8263cd965a6342f669deabc5d546d";
        static readonly IslandChartRelease Release = new IslandChartRelease(Id,20007,"Miro Raka","SingingCliffs",MasterHash);

        [MenuItem("Radio Archipelago/Miro Raka/Prepare playable base")]
        public static void PrepareBase()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Run the chart generator in compiled Edit Mode.");
            AssetDatabase.ImportAsset(Release.Master,ImportAssetOptions.ForceSynchronousImport);
            var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(Release.Master);
            if(clip==null || clip.frequency!=44100 || clip.channels!=2)
                throw new InvalidDataException("Import MiroRaka.mp3 at 44.1 kHz stereo first.");
            var voice=PcmVocalAnalysis.LoadForClip(clip);
            var notes=PcmInstrumentalEvidence.LoadForClip(clip);
            if(voice==null || notes==null || voice.sourceFileSha256!=MasterHash || notes.sourceFileSha256!=MasterHash ||
                voice.sourcePcmSha256!=PcmHash || notes.sourcePcmSha256!=PcmHash)
                throw new InvalidDataException("Miro Raka requires matching Unity PCM vocal and instrumental measurements.");
            var options=AudioChartGenerator.IslandOptions();
            options.title="Miro Raka";
            options.catalogId=20007;
            options.preferAuthoredScore=false;
            var map=AudioChartGenerator.Generate(clip,Id,options);
            Directory.CreateDirectory(Path.GetDirectoryName(Release.Candidate));
            File.WriteAllText(Release.Candidate,JsonUtility.ToJson(map,true));
            AudioChartGeneratorValidation.ValidateMap(map);
            Release.Publish(prepare:true);
        }

        [MenuItem("Radio Archipelago/Miro Raka/Publish Singing Cliffs")]
        public static void Publish() => Release.Publish();
    }
}
