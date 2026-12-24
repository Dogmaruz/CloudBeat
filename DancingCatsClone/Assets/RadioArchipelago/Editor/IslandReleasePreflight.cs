using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CloudBeat.Game;
using RadioArchipelago.UI;
using RadioArchipelago.World;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    // Missing generated prefabs are fatal to the menu, but Unity can otherwise
    // finish a player build without them. Never silently publish such a player.
    public sealed class IslandReleasePreflight : IPreprocessBuildWithReport
    {
        public int callbackOrder => -100;
        public void OnPreprocessBuild(BuildReport report) => Run();

        [MenuItem("Ритм облаков/Проверки/Каталог и материалы перед сборкой")]
        public static void Run()
        {
            try
            {
                var menu=AssetDatabase.LoadAssetAtPath<RadioIslandMenuCatalog>(RadioIslandMenuJobs.AssetPath);
                if (!menu) throw new InvalidDataException("Missing public island menu catalog.");
                var songs=RadioIslandMenuPolicy.VisibleSongs(MusicLibrary.Load());
                var checkedShaders=new HashSet<Shader>();
                var materials=new HashSet<Material>();
                void CheckMaterial(Material material,string owner)
                {
                    if(!material || !material.shader || material.shader.name=="Hidden/InternalErrorShader")
                        throw new InvalidDataException("Missing material or shader on "+owner);
                    if(checkedShaders.Add(material.shader) && ShaderUtil.ShaderHasError(material.shader))
                        throw new InvalidDataException("Failed shader "+material.shader.name+" on "+owner);
                    if(!materials.Add(material))return;
                    if (material.shader.name=="RadioArchipelago/Island Joinery")
                        RequireMap(material,"_Grain",256);
                    if (material.name=="Bloom_Foliage")
                        RequireMap(material,"_DetailMap",256);
                    if(material.HasProperty("_RippleNormal") &&
                        (material.name.StartsWith("Drum_",StringComparison.Ordinal) ||
                         material.name.StartsWith("Bloom_",StringComparison.Ordinal) ||
                         material.name.StartsWith("SunHarbor_",StringComparison.Ordinal) ||
                         material.name.StartsWith("CloudRegatta_",StringComparison.Ordinal)) &&
                        !material.GetTexture("_RippleNormal"))
                        throw new InvalidDataException("Missing water normal on "+material.name);
                }
                foreach(var song in songs)
                {
                    var entry=menu.ForSong(song.id);
                    var stage=entry?.Definition;
                    if(!stage || !stage.Prefab || !stage.Chart || !stage.RouteJson || !stage.ElevationJson)
                        throw new InvalidDataException($"Missing model, chart or route for {song.id}.");
                    if(!Resources.Load<AudioClip>(song.audioResource) ||
                        !Resources.Load<TextAsset>(song.timelineResource))
                        throw new InvalidDataException($"Missing music or source chart for {song.id}.");
                    var map=JsonUtility.FromJson<Beatmap>(stage.Chart.text);
                    if(map==null || map.id!=song.id || map.events==null || map.events.Length==0)
                        throw new InvalidDataException($"Playable chart does not match {song.id}.");
                    CheckMaterial(entry.Skybox,song.id);
                    var renderers=stage.Prefab.GetComponentsInChildren<MeshRenderer>(true);
                    if(renderers.Length==0) throw new InvalidDataException("Missing island meshes: "+song.id);
                    foreach(var renderer in renderers)
                        foreach(var material in renderer.sharedMaterials)
                            CheckMaterial(material,renderer.name);
                    if(stage.FinishTheme>=IslandFinishTheme.DrumValley)
                        CheckSurface(stage.FinishTheme,renderers.SelectMany(r=>r.sharedMaterials).Distinct().ToArray());
                }
                menu.Validate();
                Debug.Log($"ISLAND_PREFLIGHT PASS: {songs.Length} islands, {materials.Count} materials, {checkedShaders.Count} shaders.");
            }
            catch(Exception e)
            {
                throw new BuildFailedException("Island catalog preflight failed: "+e.Message);
            }
        }

        static void CheckSurface(IslandFinishTheme theme, Material[] materials)
        {
            Material Surface(string label)
            {
                var m=materials.FirstOrDefault(x=>x.name.EndsWith("_"+label,StringComparison.Ordinal));
                if(!m) throw new InvalidDataException($"{theme} has no {label} material.");
                return m;
            }
            if(theme!=IslandFinishTheme.CloudRegatta) RequireMap(Surface("TreeBark"),"_DetailMap",256);
            if(theme==IslandFinishTheme.DrumValley || theme==IslandFinishTheme.SunHarbor)
            {
                RequireMap(Surface("Architecture"),"_Grain",256);
                RequireMap(Surface("Wood"),"_Grain",256);
            }
            if(theme==IslandFinishTheme.DrumValley)return;
            var road=Surface("Terrain");
            bool paved=theme==IslandFinishTheme.CloudRegatta || theme==IslandFinishTheme.SunHarbor;
            RequireMap(road,"_DetailMap",paved?1024:256);
            if (paved && road.GetFloat("_DetailStrength")<.9f)
                throw new InvalidDataException("Missing paving strength on "+road.name);
            if(theme==IslandFinishTheme.CloudRegatta && road.shader.name!="RadioArchipelago/Regatta Paving")
                throw new InvalidDataException("Incorrect CloudRegatta paving shader.");
        }

        static void RequireMap(Material material,string key,int minSize)
        {
            var t=material.HasProperty(key) ? material.GetTexture(key) as Texture2D : null;
            if(!t || t.width<minSize || t.height<minSize || t.mipmapCount<2)
                throw new InvalidDataException($"Invalid texture {material.name}.{key} on {material.shader.name}.");
        }
    }
}
