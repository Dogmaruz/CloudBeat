using System;
using System.IO;
using System.Linq;
using RadioArchipelago.World;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    public static class SingingCliffsJobs
    {
        public const string Folder="Assets/RadioArchipelago/Content/Islands/SingingCliffs";
        public const string DefinitionPath=Folder+"/SingingCliffs.asset";
        public const string SkyPath=Folder+"/SingingCliffsSky.mat";

        [MenuItem("Ритм облаков/Поющие утёсы/Подготовить остров")]
        public static void Prepare()
        {
            IslandReliefJobs.RequireEditMode();
            const string modelPath=Folder+"/Pass.firebloom";
            AssetDatabase.ImportAsset(modelPath,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var chart=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/MiroRakaSingingCliffs.timeline.json");
            var elevation=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/Elevation.json");
            var route=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/Route.json");
            if(!model || !chart || !elevation || !route || model.GetComponentsInChildren<SingingWindmill>(true).Length!=7 ||
               !model.GetComponentsInChildren<MeshFilter>(true).Any(m=>m.name.StartsWith("Singing bridges")))
                throw new InvalidDataException("Singing Cliffs requires the chart, path, seven mills and bridge geometry.");
            var stage=AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(DefinitionPath);
            if(!stage)
            {
                stage=Object.Instantiate(AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(FirebloomIslandJobs.DefinitionPath));
                stage.name="SingingCliffs";
                AssetDatabase.CreateAsset(stage,DefinitionPath);
            }
            stage.SongId="MiroRaka";
            stage.Prefab=model;
            stage.RouteJson=route;
            stage.RoadWidth=7.6f;
            stage.ElevationJson=elevation;
            stage.Chart=chart;
            stage.FinishTheme=IslandFinishTheme.SingingCliffs;
            stage.FinishExitYaw=0;
            stage.SkyColor=new Color(.65f,.89f,1);
            stage.LivingNatureEnabled=true;
            stage.SparseCloudSteps=false;
            stage.CloudStepRanges=Array.Empty<Vector2>();
            EditorUtility.SetDirty(stage);
            AssetDatabase.SaveAssetIfDirty(stage);

            var sky=AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
            if(!sky)
            {
                sky=new Material(Shader.Find("RadioArchipelago/Archipelago Sky")) {name="SingingCliffsSky"};
                AssetDatabase.CreateAsset(sky,SkyPath);
            }
            sky.SetColor("_ZenithColor",new Color(.14f,.51f,.98f));
            sky.SetColor("_HorizonColor",new Color(.77f,.935f,1));
            sky.SetColor("_AbyssColor",new Color(.36f,.81f,.96f));
            sky.SetColor("_CloudColor",new Color(1,.94f,.83f));
            sky.SetFloat("_CloudStrength",.59f);
            sky.SetFloat("_HazeStrength",.36f);
            EditorUtility.SetDirty(sky);AssetDatabase.SaveAssetIfDirty(sky);
            RadioIslandMenuJobs.Prepare();
            IslandMenuArtBake.Bake("SingingCliffs");
        }
    }
}
