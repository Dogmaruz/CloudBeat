using System;
using System.IO;
using CloudBeat.Game;
using RadioArchipelago.World;
using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    /// <summary>Keep measured ground contours distinct from straight Hold chords.
    /// The chart, lateral lanes, terrain models and audio clock remain unchanged.</summary>
    public static class IslandContourAuthoring
    {
        [MenuItem("Radio Archipelago/Contour/Moon Resonance")]
        public static void Moon() => Apply(MoonResonanceIslandJobs.DefinitionPath,
            MoonResonanceRouteChecks.RunChecks,MoonResonanceTerrainChecks.RunChecks);
        [MenuItem("Radio Archipelago/Contour/Amber Winds")]
        public static void Amber() => Apply(AmberWindsIslandJobs.DefinitionPath,
            AmberWindsRouteChecks.RunChecks,AmberWindsTerrainChecks.RunChecks);

        static void Apply(string asset,Action checkPath,Action checkGround)
        {
            IslandReliefJobs.RequireEditMode();
            var stage=AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(asset);
            string target=AssetDatabase.GetAssetPath(stage.ElevationJson);
            var before=File.ReadAllBytes(target);
            try
            {
                Write(asset.Substring(0,asset.LastIndexOf('/')),JsonUtility.FromJson<Beatmap>(stage.Chart.text),
                    stage.StartDistance,stage.DistanceScale,target);
                checkPath();
                checkGround();
            }
            catch
            {
                File.WriteAllBytes(target,before);
                AssetDatabase.ImportAsset(target,ImportAssetOptions.ForceSynchronousImport);
                throw;
            }
        }

        internal static void Write(string folder,Beatmap map,float start,float scale,string target)
        {
            var report=new IslandAbyssChartAuthoring.Report();
            var fitted=Fit(folder,map,start,scale,report);
            string json=JsonUtility.ToJson(fitted,true);
            if(File.ReadAllText(target)!=json)
            {
                File.WriteAllText(target,json);
                AssetDatabase.ImportAsset(target,ImportAssetOptions.ForceSynchronousImport);
            }
            Directory.CreateDirectory("Library/RadioArchipelago/Contours");
            File.WriteAllText("Library/RadioArchipelago/Contours/"+map.id+".json",JsonUtility.ToJson(report,true));
        }

        internal static IslandElevationProfile.Document Fit(string folder,Beatmap map,float start,float scale,
            IslandAbyssChartAuthoring.Report report)
        {
            var original=JsonUtility.FromJson<IslandElevationProfile.Document>(File.ReadAllText(folder+"/ValleyContour.json"));
            var fitted=IslandAbyssChartAuthoring.FlattenSpansWithConditioning(map,original,start,scale,report,.71f,.005f);
            // The smoothed maximum used at Hold ends adds a centimetre even
            // when both surfaces are the very same plane. Keep the final flat
            // reserve exactly level on a chart that ends with several Holds.
            int tail=original.keys.Length-1;
            while(tail>0 && original.keys[tail-1].height==original.keys[tail].height) tail--;
            float flat=original.keys[tail].distance;
            for(int i=0;i<fitted.keys.Length;i++)
                if(fitted.keys[i].distance>=flat)
                    fitted.keys[i].height=Mathf.SmoothStep(fitted.keys[i].height,original.keys[tail].height,
                        (fitted.keys[i].distance-flat)/10f);
            if(report.maxProfileGrade>.75f)
                throw new InvalidDataException("Steep approach at "+report.maxProfileGradeDistance+" m: "+report.maxProfileGrade);
            return fitted;
        }
    }
}
