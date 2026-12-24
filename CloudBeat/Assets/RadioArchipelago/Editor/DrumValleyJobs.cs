using System;
using System.IO;
using CloudBeat.Game;
using CloudBeat.Game.Editor;
using RadioArchipelago.World;
using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    public static class DrumValleyJobs
    {
        public const string Folder="Assets/RadioArchipelago/Content/Islands/DrumValley";
        public const string DefinitionPath=Folder+"/DrumValley.asset";
        public const string SkyPath=Folder+"/DrumValleySky.mat";
        const string Id="BoroToke";
        const string MasterHash="7ad6cf3455ae092d5561b4882547789969fb6ba39475113ddbcf8291eac0a47b";
        const string PcmHash="c6675a5affb4f86f95c9ae9e8d8672cf80c67010fc2d12ded367ca25bf0d5562";
        static readonly IslandChartRelease Release=new IslandChartRelease(Id,20008,"Boro Toke","DrumValley",MasterHash);

        [MenuItem("Ритм облаков/Долина барабанов/Собрать партитуру")]
        public static void BuildScore()
        {
            IslandReliefJobs.RequireEditMode();
            var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(Release.Master);
            if(!clip || clip.frequency!=44100 || clip.channels!=2)
                throw new InvalidDataException("Boro Toke must be 44.1 kHz stereo.");
            var voice=PcmVocalAnalysis.LoadForClip(clip);
            var notes=PcmInstrumentalEvidence.LoadForClip(clip);
            if(voice==null || notes==null || voice.sourceFileSha256!=MasterHash || notes.sourceFileSha256!=MasterHash ||
                voice.sourcePcmSha256!=PcmHash || notes.sourcePcmSha256!=PcmHash)
                throw new InvalidDataException("Re-export the Boro Toke PCM and its matching voice and note evidence.");
            var settings=AudioChartGenerator.IslandOptions();
            settings.title="Boro Toke";
            settings.catalogId=20008;
            settings.preferAuthoredScore=false;
            settings.releaseOnAccents=true;
            var map=AudioChartGenerator.Generate(clip,Id,settings);
            PcmContactTiming.Align(map,clip);
            Directory.CreateDirectory(Path.GetDirectoryName(Release.Candidate));
            File.WriteAllText(Release.Candidate,JsonUtility.ToJson(map,true));
            AudioChartGeneratorValidation.ValidateMap(map);
            if (!File.Exists(DefinitionPath)) Release.Publish(prepare:true);
        }

        [MenuItem("Ритм облаков/Долина барабанов/Подготовить остров")]
        public static void Prepare()
        {
            IslandReliefJobs.RequireEditMode();
            var score=JsonUtility.FromJson<Beatmap>(File.ReadAllText(Release.Candidate));
            IslandChartRelease.PrepareGestures(score);
            IslandContourAuthoring.Write(Folder,score,10,1.2f,Folder+"/Elevation.json");
            const string modelPath=Folder+"/Valley.drumvalley";
            AssetDatabase.ImportAsset(modelPath,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var chart=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/BoroTokeDrumValley.timeline.json");
            var elevation=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/Elevation.json");
            var route=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/Route.json");
            if(!model || !chart || !elevation || !route || model.GetComponentsInChildren<MeshRenderer>().Length<60)
                throw new InvalidDataException("Drum Valley model, vegetation, route, chart or elevation missing.");
            var stage=AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(DefinitionPath);
            if(!stage)
            {
                stage=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(SingingCliffsJobs.DefinitionPath));
                stage.name="DrumValley";
                AssetDatabase.CreateAsset(stage,DefinitionPath);
            }
            stage.SongId=Id;
            stage.Prefab=model;
            stage.RouteJson=route;
            stage.ElevationJson=elevation;
            stage.Chart=chart;
            stage.TileElevation=.72f;
            stage.FinishTheme=IslandFinishTheme.DrumValley;
            stage.SkyColor=new Color(.70f,.89f,1);
            stage.SparseCloudSteps=true;
            stage.CloudStepRanges=Array.Empty<Vector2>();
            stage.CameraHeight=7.6f;
            stage.CameraFocusHeight=3.36f;
            EditorUtility.SetDirty(stage);
            AssetDatabase.SaveAssetIfDirty(stage);

            var sky=AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
            if(!sky)
            {
                sky=new Material(Shader.Find("RadioArchipelago/Archipelago Sky")) {name="DrumValleySky"};
                AssetDatabase.CreateAsset(sky,SkyPath);
            }
            sky.SetColor("_ZenithColor",new Color(.14f,.58f,.96f));
            sky.SetColor("_HorizonColor",new Color(.99f,.94f,.78f));
            sky.SetColor("_AbyssColor",new Color(.48f,.78f,.94f));
            sky.SetColor("_CloudColor",new Color(1,.97f,.88f));
            sky.SetFloat("_CloudStrength",.52f);
            sky.SetFloat("_HazeStrength",.38f);
            EditorUtility.SetDirty(sky);
            AssetDatabase.SaveAssetIfDirty(sky);
            Release.Publish();
            RadioIslandMenuJobs.Prepare();
            IslandMenuArtBake.Bake("DrumValley");
        }
    }
}
