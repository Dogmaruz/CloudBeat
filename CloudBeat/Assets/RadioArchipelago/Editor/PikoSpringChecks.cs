using System;
using System.Collections.Generic;
using System.IO;
using CloudBeat.Game;
using RadioArchipelago.World;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    internal static class PikoSpringChecks
    {
        [Serializable] sealed class PathData { public Vector3[] points=null; }
        [Serializable] sealed class Pulse
        {
            public float seconds, distance, height, lane;
            public int beat, frame, spores;
        }
        [Serializable] sealed class Report
        {
            public bool passed;
            public int batches, left, right;
            public float minClearance=100;
            public List<Pulse> shots=new();
        }

        // Inspect the actual reimported mesh and source clock. This also
        // provides reproducible shot times for a real-time camera review.
        [MenuItem("Ритм облаков/Звёздная роща/Проверить прыгающие грибы")]
        public static void Run()
        {
            var stage=AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(FinaleIslandJobs.DefinitionPath("StarGrove"));
            var route=new IslandRoute(JsonUtility.FromJson<PathData>(stage.RouteJson.text).points);
            var map=JsonUtility.FromJson<Beatmap>(stage.Chart.text);
            var pulse=map.tempoSections[0];
            float period=(float)(pulse.samplesPerBeat/map.sampleRate);
            float origin=(float)pulse.startSample/map.sampleRate;
            if(Abs(135*period-60)>.001f)
                throw new InvalidDataException("Mushroom shader and song pulse diverged.");
            var report=new Report();
            var anchors=new List<Vector4>();
            var timing=new List<Vector2>();
            foreach(var filter in stage.Prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh=filter.sharedMesh;
                if(!mesh.name.EndsWith("StarGrove_Springs",StringComparison.Ordinal))continue;
                report.batches++;
                var material=filter.GetComponent<MeshRenderer>().sharedMaterial;
                if(!material || !material.shader || material.shader.name!="RadioArchipelago/Star Grove Spring" ||
                    ShaderUtil.ShaderHasError(material.shader))throw new InvalidDataException("Broken spring shader.");
                mesh.GetUVs(1,anchors);
                mesh.GetUVs(2,timing);
                if(anchors.Count!=mesh.vertexCount || timing.Count!=mesh.vertexCount)
                    throw new InvalidDataException("Missing mushroom pivots or timing.");
                var vertices=mesh.vertices;
                Pulse shot=null;
                for(int i=0;i<anchors.Count;i++)
                {
                    Vector4 pivot=anchors[i];
                    var note=timing[i];
                    if(i==0 || anchors[i-1]!=pivot)
                    {
                        float sec=note.x*period;
                        float pos=stage.StartDistance+(sec+map.delayTime)*map.forwardSpeed*stage.DistanceScale+12;
                        var f=route.Evaluate(pos);
                        pos+=Vector3.Dot((Vector3)pivot-f.Position,f.Tangent);
                        f=route.Evaluate(pos);
                        shot=new Pulse{seconds=sec,distance=pos,height=pivot.w,frame=RoundToInt(sec*24),
                            lane=Vector3.Dot((Vector3)pivot-f.Position,f.Right),beat=RoundToInt((sec-origin)/period)};
                        if(shot.lane<0) report.left++; else report.right++;
                        if(Abs(shot.beat*period+origin-sec)>.001 || sec<=0 || sec>=map.audio.declaredLengthSeconds)
                            throw new InvalidDataException("Mushroom does not peak on a playable beat.");
                        report.shots.Add(shot);
                    }
                    if(note.y>=3) { shot.spores++; continue; }
                    Vector3 delta=vertices[i]-(Vector3)pivot;
                    // Including the adaptive lane width, each cap has 14%
                    // radial growth at the crest and must stay off the road.
                    float gap=Abs(shot.lane)-new Vector2(delta.x,delta.z).magnitude*1.14f-stage.RoadWidth*.5f;
                    report.minClearance=Min(report.minClearance,gap);
                }
            }
            report.shots.Sort((a,b)=>a.beat.CompareTo(b.beat));
            int last=-4;
            foreach(var shot in report.shots)
            {
                if(shot.beat-last<3 || shot.spores!=9*9) throw new InvalidDataException("Synchronous or incomplete mushroom burst.");
                shot.spores/=9;
                last=shot.beat;
            }
            report.passed=report.minClearance>0 && report.left>0 && report.right>0 && report.batches<=24;
            const string folder="Library/RadioArchipelago/StarGrove";
            Directory.CreateDirectory(folder);
            File.WriteAllText(folder+"/springs.json",JsonUtility.ToJson(report,true));
            if(!report.passed) throw new InvalidDataException("Missing mushroom banks or insufficient track clearance.");
        }
    }
}
