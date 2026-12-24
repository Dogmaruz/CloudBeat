using System;
using RadioArchipelago.World;
using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    public static class FirebloomIslandJobs
    {
        public const string Folder = "Assets/RadioArchipelago/Content/Islands/Firebloom";
        public const string DefinitionPath = Folder + "/Firebloom.asset";
        public const string SkyPath = Folder + "/FirebloomSky.mat";

        [MenuItem("Radio Archipelago/Firebloom/Prepare fifth island")]
        public static void Prepare()
        {
            IslandReliefJobs.RequireEditMode();
            const string modelPath = Folder + "/Gardens.firebloom";
            AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null || model.GetComponentsInChildren<Renderer>().Length < 40)
                throw new InvalidOperationException("Cannot install Firebloom before importing the garden geometry.");
            var definition = AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(DefinitionPath);
            if (definition == null)
            {
                // Inherit the shared readable effect meshes, glazes, movement and camera tuning.
                definition = UnityEngine.Object.Instantiate(AmberWindsIslandJobs.LoadDefinition());
                definition.name = "Firebloom";
                AssetDatabase.CreateAsset(definition, DefinitionPath);
            }
            definition.SongId = "FiraRa";
            definition.Prefab = model;
            definition.RooftopMotionJson = null;
            definition.RouteJson = AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/Route.json");
            definition.ElevationJson = AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/Elevation.json");
            definition.Chart = AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/FiraRaFirebloom.timeline.json");
            definition.FinishTheme = IslandFinishTheme.Firebloom;
            definition.FinishExitYaw = 0;
            definition.LivingNatureEnabled = true;
            definition.SparseCloudSteps = false;
            definition.CloudStepRanges = Array.Empty<Vector2>();
            definition.SkyColor = new Color(1,.74f,.64f);
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssetIfDirty(definition);

            var sky = AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
            if (sky == null)
            {
                sky = new Material(Shader.Find("RadioArchipelago/Archipelago Sky")) {name="FirebloomSky"};
                AssetDatabase.CreateAsset(sky,SkyPath);
            }
            sky.SetColor("_ZenithColor",new Color(.48f,.42f,.77f));
            sky.SetColor("_HorizonColor",new Color(1,.735f,.62f));
            sky.SetColor("_AbyssColor",new Color(.88f,.6f,.7f));
            sky.SetColor("_CloudColor",new Color(1,.89f,.71f));
            sky.SetFloat("_CloudStrength",.42f);
            sky.SetFloat("_HazeStrength",.45f);
            EditorUtility.SetDirty(sky);
            AssetDatabase.SaveAssetIfDirty(sky);
            RadioIslandMenuJobs.Prepare();
            IslandMenuArtBake.Bake("Firebloom");
        }
    }
}
