using System.Collections.Generic;
using System.IO;
using CloudBeat.Game;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    public sealed partial class SkyTrailImporter
    {
        // A single extra batch per occupied 32 m sector. The shared shader
        // bends the stems and carries the caps, spots and sparks with them.
        readonly Batch springs=new();
        readonly List<Vector4> springAnchors=new();
        readonly List<Vector2> springTiming=new();
        readonly List<Mushroom> largeMushrooms=new();
        int lastMushroomBeat, lastMushroomSide;
        float mushroomPeriod, mushroomOrigin, mushroomDelay, mushroomSpeed;

        sealed class Mushroom
        {
            public float distance, height;
            public int side;
            public Vector3 foot;
            public Color hue;
            public readonly float[] spots=new float[18];
        }

        void BeginMushrooms()
        {
            const string file=Art+"StarGroveSpring.shader";
            context.DependsOnSourceAsset("Assets/RadioArchipelago/Editor/SkyTrailSprings.cs");
            var shader=IslandMaterialBindings.RequireShader(context,file);
            if(!shader) throw new InvalidDataException("Missing Star Grove mushroom material.");
            springs.material=new Material(shader) {name="StarGrove_Springs"};
            context.AddObjectToAsset(springs.material.name,springs.material);

            // Match the real chart clock and the distance conversion used
            // by FinaleIslandJobs. The chart is read-only during art import.
            var folder=Path.GetDirectoryName(context.assetPath).Replace('\\','/');
            string chart=folder+"/PikoSelaStarGrove.timeline.json";
            context.DependsOnSourceAsset(chart);
            var song=JsonUtility.FromJson<Beatmap>(File.ReadAllText(chart));
            var pulse=song.tempoSections[0];
            mushroomPeriod=(float)(pulse.samplesPerBeat/song.sampleRate);
            mushroomOrigin=(float)pulse.startSample/song.sampleRate;
            mushroomDelay=song.delayTime;
            mushroomSpeed=song.forwardSpeed*1.2f;
            lastMushroomBeat=-4;
            lastMushroomSide=0;
            largeMushrooms.Clear();
            springAnchors.Clear();
            springTiming.Clear();
        }

        void QueueMushroom(float distance,int side,Vector3 foot,float height,Color hue)
        {
            var item=new Mushroom {distance=distance,side=side,foot=foot,height=height,hue=hue};
            // Reserve exactly the original random draws before sorting both
            // banks together. Neighbouring scenery must not move on reimport.
            for(int j=0;j<item.spots.Length;j++) item.spots[j]=R(.029f,.061f);
            largeMushrooms.Add(item);
        }

        void FinishMushrooms(float start)
        {
            largeMushrooms.Sort((a,b)=>a.distance.CompareTo(b.distance));
            for(int i=0;i<largeMushrooms.Count;i++)
            {
                var item=largeMushrooms[i];
                // Peak about 12 m ahead, while the whole mushroom and its
                // neighbours are still visible on a narrow portrait screen.
                float seconds=(item.distance-10f-12f)/mushroomSpeed-mushroomDelay;
                int beat=RoundToInt((seconds-mushroomOrigin)/mushroomPeriod);
                float peak=-1;
                if (beat>=1 && beat-lastMushroomBeat>=3 && item.distance<676 &&
                    (item.side!=lastMushroomSide || beat-lastMushroomBeat>=6))
                {
                    peak=beat+mushroomOrigin/mushroomPeriod;
                    lastMushroomBeat=beat;
                    lastMushroomSide=item.side;
                }
                StarToadstool(item.foot,item.height,item.hue,item.spots,peak);
            }
            largeMushrooms.Clear();
            if(springs.vertices.Count==0)return;
            var mesh=springs.Build("Stars "+(int)(start/32),0);
            mesh.SetUVs(1,springAnchors);
            mesh.SetUVs(2,springTiming);
            springAnchors.Clear();
            springTiming.Clear();
            // The fan can reach about four metres above the normal crown.
            var bounds=mesh.bounds;
            bounds.Expand(new Vector3(3,5,3));
            bounds.center+=Up*2.35f;
            mesh.bounds=bounds;
            context.AddObjectToAsset(mesh.name,mesh);
            var node=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
            node.transform.SetParent(parent,false);
            node.GetComponent<MeshFilter>().sharedMesh=mesh;
            node.GetComponent<MeshRenderer>().sharedMaterial=springs.material;
        }

        void BindMushroom(Vector3 foot,float height,float beat,float part)
        {
            var anchor=new Vector4(foot.x,foot.y,foot.z,height);
            var timing=new Vector2(beat,part);
            while(springAnchors.Count<springs.vertices.Count)
            {
                springAnchors.Add(anchor);
                springTiming.Add(timing);
            }
        }

        void MushroomBurst(Vector3 foot,float height,float beat,Color hue)
        {
            var centre=foot+Up*height*1.183f;
            for(int i=0;i<9;i++)
            {
                var tint=i%3==0 ? StarGold : Color.Lerp(hue,Color.white,.61f);
                int hub=springs.Vertex(centre,tint);
                for(int j=0;j<8;j++)
                {
                    float a=Tau*j/8;
                    float r=j%2==0?1:.27f;
                    springs.Vertex(centre,tint,Cos(a)*r,Sin(a)*r);
                    springs.Tri(hub,hub+1+j,hub+1+(j+1)%8);
                }
                BindMushroom(foot,height,beat,3+i);
            }
        }
    }
}
