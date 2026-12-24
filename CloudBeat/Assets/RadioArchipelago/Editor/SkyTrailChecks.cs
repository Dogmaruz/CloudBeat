using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CloudBeat.Game;
using CloudBeat.Game.Editor;
using RadioArchipelago.World;
using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    // Probe the playable corridor on the imported triangles, independently of
    // the height functions that generated the five procedural islands.
    internal static class SkyTrailChecks
    {
        [Serializable] sealed class RouteDocument { public Vector3[] points = null; }
        [Serializable] sealed class Report
        {
            public string song, stage;
            public int samples, cloudSamples, missing, blocked, shaders, events, approachRims;
            public int rides, sideStars;
            public int snowFlakes, sixArmFlakes;
            public int barkRenderers, barkWidth, barkHeight;
            public int regattaCourses, regattaResolution, regattaMipLevels;
            public string barkTexture, detailTexture;
            public float leastRimGap=float.PositiveInfinity;
            public float leastGap=float.PositiveInfinity, minY=float.PositiveInfinity, maxY=float.NegativeInfinity;
            public Vector3 nearest;
            public bool passed;
        }

        [MenuItem("Radio Archipelago/Contour/Check the last five islands")]
        public static void Run()
        {
            IslandReliefJobs.RequireEditMode();
            var folder="Library/RadioArchipelago/Contours";
            Directory.CreateDirectory(folder);
            foreach(string stagePath in IslandFinishPresentationChecks.Stages.Skip(6))
            {
                var stage=AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(stagePath);
                var report=new Report { song=stage.SongId, stage=stage.name };
                var route=new IslandRoute(JsonUtility.FromJson<RouteDocument>(stage.RouteJson.text).points,
                    IslandElevationProfile.FromJson(stage.ElevationJson.text));
                var map=JsonUtility.FromJson<Beatmap>(stage.Chart.text);
                var score=JsonUtility.FromJson<Beatmap>(File.ReadAllText("Assets/Resources/CustomData/Maps/"+stage.SongId+".timeline.json"));
                AudioChartGeneratorValidation.ValidateMap(map);
                AudioChartGeneratorValidation.ValidateMap(score);
                report.events=map.events.Length;
                foreach (var ride in map.segments.Where(s=>s.kind=="Follow"))
                {
                    if (ride.path==null || ride.path.Length<2 || !stage.FinishCurrencyPrefab)
                        throw new InvalidDataException("Missing slide path or star art in "+report.song);
                    var stars = new IslandGlideStars(ride, report.rides++);
                    if (stars.Count<1 || stars.Count>3) throw new InvalidDataException("Unexpected glide reward count.");
                    for (int i=0; i<stars.Count; i++)
                    {
                        var pick = stars[i];
                        bool Hit(float x) => stars.Collect(x,pick.z,stage.LateralScale,stage.DistanceScale);
                        if (pick.z<=ride.z || pick.z>=ride.endZ || Mathf.Abs(pick.x)>JumpPhysics.HorizontalLimit ||
                            Hit(pick.x<0 ? 1f : -1f) || !Hit(pick.x) || Hit(pick.x) || !stars[i].collected)
                            throw new InvalidDataException("Glide pickup missed, duplicated, or outside ride on "+report.song);
                        report.sideStars++;
                    }
                }
                if(map.id!=report.song || score.id!=map.id || map.sourceMapBundleSha256!=score.sourceMapBundleSha256 ||
                    !map.events.Select(t=>t.mStartSample).SequenceEqual(score.events.Select(t=>t.mStartSample)))
                    throw new InvalidDataException("Score changed on "+report.song);
                var materials=stage.Prefab.GetComponentsInChildren<Renderer>(true)
                    .SelectMany(renderer=>renderer.sharedMaterials).ToArray();
                if (stage.FinishTheme==IslandFinishTheme.SnowChimes)
                {
                    foreach(var filter in stage.Prefab.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (!filter.sharedMesh.name.EndsWith("_Fireflies",StringComparison.Ordinal)) continue;
                        var vertices=filter.sharedMesh.colors32;
                        for (int i=0;i<vertices.Length;i+=4)
                        {
                            int kind=vertices[i].r;
                            if (kind<=140 || kind>=191) continue;
                            report.snowFlakes++;
                            if (kind>=174) report.sixArmFlakes++;
                        }
                    }
                    if (report.snowFlakes<10000 || report.sixArmFlakes<2000)
                        throw new InvalidDataException("Winter snowfall layers missing after import.");
                }
                if(stage.FinishTheme!=IslandFinishTheme.CloudRegatta)
                {
                    // A valid shader alone cannot catch an unbound or default
                    // grey texture after the scripted importer rebuilds a tree.
                    foreach(var material in materials.Where(m=>m.name.EndsWith("_TreeBark",StringComparison.Ordinal)))
                    {
                        var grain=material.GetTexture("_DetailMap") as Texture2D;
                        if(!grain || grain.width<256 || grain.height<512 || grain.mipmapCount<=1 ||
                            material.shader.name!="RadioArchipelago/Sky Trail Surface")
                            throw new InvalidDataException($"Missing bark texture in {stage.name}, {material.shader.name}, " +
                                (grain ? $"{grain.name} {grain.width}x{grain.height}, mip levels {grain.mipmapCount}" : "unbound"));
                        report.barkWidth=grain.width;
                        report.barkHeight=grain.height;
                        report.barkRenderers++;
                        report.barkTexture=grain.name;
                    }
                    if(report.barkRenderers==0) throw new InvalidDataException("No textured trees in "+stage.name);
                    bool smooth=stage.FinishTheme==IslandFinishTheme.StarGrove || stage.FinishTheme==IslandFinishTheme.SnowChimes;
                    var surface=materials.First(m=>m.name.EndsWith(smooth ? "_Terrain" : "_Architecture",StringComparison.Ordinal));
                    var detail=surface.GetTexture(smooth ? "_DetailMap" : "_Grain");
                    if(!detail || detail.width<256 || detail.height<256)
                        throw new InvalidDataException("Missing finish texture on "+stage.name+" "+surface.name);
                    report.detailTexture=detail.name;
                    if(stage.FinishTheme==IslandFinishTheme.SunHarbor)
                    {
                        var road=materials.First(m=>m.name.EndsWith("_Terrain",StringComparison.Ordinal));
                        var sand=road.GetTexture("_DetailMap") as Texture2D;
                        if(!sand || sand.width<1024 || sand.mipmapCount<=1 || road.GetFloat("_DetailStrength")<.9f)
                            throw new InvalidDataException("Missing sandstone promenade detail in "+stage.name);
                    }
                }
                else
                {
                    var road=materials.First(m=>m.name.EndsWith("_Terrain",StringComparison.Ordinal));
                    var paving=road.GetTexture("_DetailMap") as Texture2D;
                    if(road.shader.name!="RadioArchipelago/Regatta Paving" ||
                        !paving || paving.width<1024 || paving.height<1024 || paving.mipmapCount<=1 ||
                        paving.wrapMode!=TextureWrapMode.Repeat || paving.filterMode!=FilterMode.Trilinear ||
                        road.GetFloat("_DetailStrength")<.9f)
                        throw new InvalidDataException($"Cloud Regatta paving, material {road.name}: {road.shader.name}, " +
                            (paving ? $"{paving.name} {paving.width}x{paving.height}, mips {paving.mipmapCount}, {paving.wrapMode}, {paving.filterMode}" : "unbound") +
                            $", strength {road.GetFloat("_DetailStrength")}.");
                    report.detailTexture=paving.name;
                    report.regattaResolution=paving.width;
                    report.regattaMipLevels=paving.mipmapCount;
                    foreach(var renderer in stage.Prefab.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if(renderer.sharedMaterial!=road) continue;
                        var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
                        var uv=mesh.uv;
                        if(uv.Length!=mesh.vertexCount || uv.Max(v=>v.y)-uv.Min(v=>v.y)<.2f ||
                            uv.Max(v=>v.x)-uv.Min(v=>v.x)<7 || !mesh.colors32.Any(t=>t.a<32))
                            throw new InvalidDataException("Missing lane or verge coordinates in "+mesh.name);
                        report.regattaCourses++;
                    }
                    if(report.regattaCourses==0) throw new InvalidDataException("Missing Regatta road.");
                }
                foreach(var shader in materials.Select(m=>m.shader).Distinct())
                {
                    if(!shader || ShaderUtil.ShaderHasError(shader))
                        throw new InvalidDataException("Broken shader on "+report.song+": "+shader);
                    report.shaders++;
                }
                var index=new IslandTerrainClearanceDiagnostics.HeightIndex(stage.Prefab,
                    new IslandTerrainClearanceDiagnostics.Report());
                var finish=map.elements.Single(t=>t.kind=="FinishJump");
                var path=IslandFinishPresentationChecks.ReadPath(stage,out _,out _);
                float end=stage.StartDistance+finish.pos.z*stage.DistanceScale;
                for(float s=stage.StartDistance;s<end;s+=.25f)
                {
                    var f=route.Evaluate(s);
                    report.minY=Mathf.Min(report.minY,f.Position.y);
                    report.maxY=Mathf.Max(report.maxY,f.Position.y);
                    bool cloud=false;
                    if(stage.FinishTheme==IslandFinishTheme.CloudRegatta)
                        foreach(var g in RegattaLayout.Crossings)
                            if(s>=g.x-.25f && s<=g.y+.25f) {cloud=true;break;}
                    for(int i=-10;i<=10;i++)
                    {
                        Vector3 p=f.Position+f.Right*(i*.34f);
                        if(!index.TryHeight(p,false,out float y,out _,out _))
                        {
                            if(cloud) report.cloudSamples++;
                            else report.missing++;
                            continue;
                        }
                        float gap=path.Evaluate(s).Position.y+stage.TileElevation-stage.TileThickness-y;
                        if(gap<report.leastGap) {report.leastGap=gap;report.nearest=p;}
                        if(gap<(s>end-29 ? .03f : .15f)) report.blocked++;
                        report.samples++;
                    }
                }
                // Rims are horizontal even on sloped ground. Check the actual
                // world footprint on the last hill, including moving positions.
                foreach(var tile in map.elements)
                {
                    if(!path.OnApproach(tile.pos.z) || (tile.id!=0 && tile.id!=1)) continue;
                    float at=stage.StartDistance+tile.pos.z*stage.DistanceScale;
                    var f=path.Evaluate(at);
                    int steps=tile.updateType==3 ? 17 : 1;
                    for(int i=0;i<steps;i++)
                    {
                        float lane=steps==1 ? tile.pos.x : Mathf.Lerp(-1,1,i/16f);
                        var center=f.Position+f.Right*(lane*stage.LateralScale);
                        for(int j=0;j<24;j++)
                        {
                            float a=j*Mathf.PI/12;
                            var p=center+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*IslandSupportSpacing.NativeJumpRadius;
                            if(!index.TryHeight(p,false,out float y,out _,out _)) {report.missing++;continue;}
                            float gap=center.y+stage.TileElevation-stage.TileThickness-y;
                            report.leastRimGap=Mathf.Min(report.leastRimGap,gap);
                            report.approachRims++;
                            if(gap<.01f) report.blocked++;
                        }
                    }
                }
                report.passed=report.missing==0 && report.blocked==0 && report.maxY-report.minY>6 &&
                    (stage.FinishTheme!=IslandFinishTheme.CloudRegatta || report.cloudSamples>0);
                File.WriteAllText(folder+"/"+stage.name+"-ground.json",JsonUtility.ToJson(report,true));
                if(!report.passed) throw new InvalidDataException("Check the island route: "+JsonUtility.ToJson(report));
            }
        }
    }
}
