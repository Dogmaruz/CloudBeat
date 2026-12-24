using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using RadioArchipelago.World;
using RadioArchipelago.UI;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    public static class IslandMenuArtBake
    {
        const string Output = "Assets/Resources/RadioArchipelago/MenuIslands";
        const int Layer = 29;

        [MenuItem("Radio Archipelago/Art/Bake island menu previews")]
        public static void Bake() => Bake(null);

        public static void Bake(string definitionName)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run the island bake outside Play Mode.");
            var previews = new Dictionary<string, MenuIslandModel>();
            var catalog = Resources.Load<RadioIslandMenuCatalog>(RadioIslandMenuCatalog.ResourcePath);
            catalog.Validate();

            var active = RenderTexture.active;
            var weather = Shader.GetGlobalVector("_RA_WeatherParams");
            var clear = Shader.GetGlobalVector("_RA_ClearViewCamera");
            var map = Shader.GetGlobalTexture("_RA_WeatherMap");
            var clouds = Shader.GetGlobalTexture("_RA_CloudSea");
            bool fog = RenderSettings.fog;
            var urp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            var distanceSaved = urp.shadowDistance;
            var cascadeSaved = urp.shadowCascadeCount;
            var resolutionSaved = urp.mainLightShadowmapResolution;
            try
            {
                RenderSettings.fog = false;
                urp.shadowDistance = 820;
                urp.shadowCascadeCount = 1;
                urp.mainLightShadowmapResolution = 4096;
                foreach (var entry in catalog.Islands)
                {
                    var name = entry.Definition.name;
                    if (definitionName != null && definitionName != name) continue;
                    var scene = EditorSceneManager.NewPreviewScene();
                    try { previews.Add(name, Capture(scene, entry)); }
                    finally { EditorSceneManager.ClosePreviewScene(scene); }
                }
            }
            finally
            {
                RenderTexture.active = active;
                RenderSettings.fog = fog;
                urp.shadowDistance = distanceSaved;
                urp.shadowCascadeCount = cascadeSaved;
                urp.mainLightShadowmapResolution = resolutionSaved;
                Shader.SetGlobalVector("_RA_WeatherParams", weather);
                Shader.SetGlobalVector("_RA_ClearViewCamera", clear);
                Shader.SetGlobalTexture("_RA_WeatherMap", map);
                Shader.SetGlobalTexture("_RA_CloudSea", clouds);
            }

            if (previews.Count == 0) throw new InvalidOperationException("No matching island in menu catalog.");
            Directory.CreateDirectory(Output);
            foreach (var pair in previews)
            {
                string path = $"{Output}/{pair.Key}.png";
                File.WriteAllBytes(path, pair.Value.map);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Default;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Trilinear;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
                var meshPath=$"{Output}/{pair.Key}_Model.asset";
                Mesh existing=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if (existing == null) AssetDatabase.CreateAsset(pair.Value.mesh,meshPath);
                else
                {
                    EditorUtility.CopySerialized(pair.Value.mesh,existing);
                    EditorUtility.SetDirty(existing);
                    AssetDatabase.SaveAssetIfDirty(existing);
                    Object.DestroyImmediate(pair.Value.mesh);
                }
            }
        }

        // Light the surface from its hero angle for the orthographic survey.
        static (float yaw, float intensity) View(string island) => island switch
        {
            "EmeraldAbyss" => (61, 2.26f),
            "CoralOasis" => (177, 1.65f),
            "MoonResonance" => (284, 1.65f),
            "AmberWinds" => (240, 1.72f),
            "Firebloom" => (92, 1.83f),
            "SingingCliffs" => (78, 1.91f),
            "DrumValley" => (32, 1.96f),
            "StarGrove" => (65, 1.82f),
            "SnowChimes" => (296, 1.56f),
            "SunHarbor" => (128, 1.97f),
            "CloudRegatta" => (50, 1.86f),
            _ => (25, 1.8f)
        };

        static MenuIslandModel Capture(Scene scene, RadioIslandMenuCatalog.Entry entry)
        {
            GameObject Node(string name)
            {
                var obj = new GameObject(name);
                SceneManager.MoveGameObjectToScene(obj, scene);
                return obj;
            }
            var (yaw, intensity) = View(entry.Definition.name);
            // Reuse the complete world presentation, including its procedural banks, trees
            // and water. Avoid starting a gameplay controller or changing the current scene.
            var root = Node("Menu scenery");
            var stage = root.AddComponent<IslandStagePresentation>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof(IslandStagePresentation);
            type.GetField("definition", flags).SetValue(stage, entry.Definition);
            type.GetMethod("LoadRoute", flags).Invoke(stage, null);
            type.GetMethod("EnsureView", flags).Invoke(stage, null);
            var model = (Transform)type.GetField("islandModel", flags).GetValue(stage);
            var terrain = model.GetComponentsInChildren<MeshRenderer>();
            var bounds = terrain[0].bounds;
            foreach (var part in terrain)
            {
                // SkyTrail particles use oversized animated bounds. They are
                // invisible in the bake and should not shrink the real island.
                string material = part.sharedMaterial ? part.sharedMaterial.name : "";
                if (material.StartsWith(entry.Definition.name+"_") &&
                    (material.EndsWith("_Fireflies") || material.EndsWith("_Mist") || material.EndsWith("_Waterfall"))) continue;
                bounds.Encapsulate(part.bounds);
            }

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.gameObject.layer = Layer;
                // The sky is composited separately. Show distant gardens normally culled by the route camera.
                var mat = r.sharedMaterial;
                if (mat == null) continue;
                if (mat.name is "Sunlit water vapour" or "RA_Moon_Mist" or "Filtered sunlight" or "Island wildlife shared")
                    r.enabled = false;
                if (mat.name is "Wild gardens and plumage" or "Palm fronds in the trade winds" or "Trade wind gardens" or "Water garden")
                    r.enabled = true;
            }

            var camera = Node("Preview camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.scene = scene;
            camera.cullingMask = 1 << Layer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            float distance = Mathf.Max(bounds.extents.x, bounds.extents.z) * 2.36f;
            var center = bounds.center - Vector3.up * 5;

            camera.transform.SetPositionAndRotation(center+Vector3.up*distance, Quaternion.Euler(90,0,0));
            camera.nearClipPlane = .1f;
            camera.farClipPlane = distance*2;
            camera.orthographic = true;
            camera.orthographicSize = bounds.extents.z*1.04f;
            camera.aspect = bounds.extents.x/bounds.extents.z;
            camera.allowHDR = false;
            var data = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.renderShadows = true;
            data.allowXRRendering = false;
            var sun = Node("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.cullingMask = 1 << Layer;
            sun.transform.rotation = Quaternion.Euler(43, yaw - 50, 0);
            sun.intensity = intensity;
            sun.color = entry.SunColor;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .91f;
            Shader.SetGlobalVector("_RA_ClearViewCamera", Vector4.zero);
            try { return MenuIslandModel.Build(entry.Definition.name, root, camera, bounds); }
            finally { stage.Deactivate(); }
        }
    }
}
