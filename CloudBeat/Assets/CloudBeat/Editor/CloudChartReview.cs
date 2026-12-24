using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CloudBeat.Game.Editor
{
    // Review output is never part of the song library. No reference maps are
    // loaded here. A separate offline evaluation compares the saved candidates.
    public static class CloudChartReview
    {
        public const string Root="Library/CloudBeatCharts";
        public const string Master="Assets/Resources/CustomAudio/Music/FiraRa.mp3";

        public static AudioChartGenerator.Options IslandOptions(bool improved)
        {
            var options=AudioChartGenerator.IslandOptions();
            options.includePulsePhrases=improved;
            options.preferAuthoredScore=false;
            return options;
        }
        public static void Compare(bool improved)
        {
            var folder=Root+(improved?"/current/":"/v12/");
            Directory.CreateDirectory(folder);
            foreach(string id in new[]{"FiraRa","LumiLai","TikoTa","NoriNo","RadioTrio"})
            {
                var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(id=="FiraRa" ? Master :
                    "Assets/Resources/CustomAudio/Music/"+id+".mp3");
                var o=IslandOptions(improved);
                o.title=id=="FiraRa"?"Fira Taka":clip.name;
                o.catalogId=id=="FiraRa"?20006:20001;
                var map=AudioChartGenerator.Generate(clip,id,o);
                File.WriteAllText(folder+id+".json",JsonUtility.ToJson(map,true));
                AudioChartGeneratorValidation.ValidateMap(map);
                Debug.Log($"CLOUD_CHART {id} {map.sourceMapBundle} {map.segments.Length} segments, {map.events.Length} events");
            }
        }
    }
}
