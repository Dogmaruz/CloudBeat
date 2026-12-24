using System;
using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    // The exported planting beds predate the final shore route and finish grade.
    // Apply the landscape corrections at import, not in the phone's frame loop.
    sealed class IslandPlantClearanceImporter : AssetPostprocessor
    {
        const string Islands = "Assets/RadioArchipelago/Imported/Islands/";
        const string Moon = Islands+"MoonResonance/moon_resonance_island.fbx";
        const string Amber = Islands+"AmberWinds/amber_winds_island.fbx";

        public override uint GetVersion() => 2;

        void OnPostprocessModel(GameObject model)
        {
            if (assetPath!=Moon && assetPath!=Amber) return;
            context.DependsOnSourceAsset("Assets/RadioArchipelago/Editor/IslandPlantClearanceImporter.cs");
            bool moon=assetPath==Moon;
            foreach(var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                bool flower=moon && filter.name=="RA_Moon_Foliage_+01_+01_01";
                if(!flower && !filter.name.StartsWith(moon ? "RA_Moon_Grass_" : "RA_Amber_Grass_", StringComparison.Ordinal))
                    continue;
                var mesh=filter.sharedMesh;
                if(!mesh)continue;
                // Both island prefabs mirror the X axis of the FBX under their basis node.
                var toIsland=Matrix4x4.Scale(new Vector3(-1,1,1))*filter.transform.localToWorldMatrix;
                var inverse=toIsland.inverse;
                var vertices=mesh.vertices;
                var moved=flower ? new bool[vertices.Length] : null;
                int changed=0;
                for(int i=0;i<vertices.Length;i++)
                {
                    var p=toIsland.MultiplyPoint3x4(vertices[i]);
                    if(flower)
                    {
                        // Keep the two plants together on the neighbouring bank.
                        // The second one only clips the rim during compression.
                        if(IsPeriwinkle(p,new Vector3(77.467f,2.626f,-91.623f),3.326f))
                            p+=new Vector3(1.295f,.044f,-2.706f);
                        else if(IsPeriwinkle(p,new Vector3(78.131f,2.646f,-91.675f),3.169f))
                            p+=new Vector3(1.295f,.024f,-2.706f);
                        else continue;
                        moved[i]=true;
                    }
                    else
                    {
                        // Taper the outer edge, keep the roots fixed and leave enough
                        // space for the landing dip and full wind excursion.
                        float ground=moon ? 2.62f : 1.35f;
                        if(p.y<=ground)continue;
                        float edge=moon
                            ? new Vector2(p.x-77.312f,p.z+91.754f).magnitude-1.10f
                            : Mathf.Max(Mathf.Abs(p.z)-2.15f,Mathf.Abs(p.x+108f)-9.6f);
                        if(edge>=.7f)continue;
                        float height=p.y-ground;
                        float cap=moon ? .40f : .15f;
                        float clipped=height*cap/(height+cap);
                        p.y=ground+Mathf.Lerp(clipped,height,Mathf.SmoothStep(0,1,edge/.7f));
                    }
                    vertices[i]=inverse.MultiplyPoint3x4(p);
                    changed++;
                }
                if(changed==0)continue;
                if(flower)
                {
                    var triangles=mesh.triangles;
                    for(int t=0;t<triangles.Length;t+=3)
                        if(moved[triangles[t]]!=moved[triangles[t+1]] || moved[triangles[t]]!=moved[triangles[t+2]])
                            throw new InvalidOperationException("The moon garden changed. Cannot move a partial flower face.");
                }
                mesh.vertices=vertices;
                mesh.RecalculateBounds();
                Debug.Log($"Island planting: {filter.name}, adjusted {changed} vertices.");
            }
        }

        // Periwinkles share a single FBX mesh. Identify the stem, the two
        // leaves (40%, 50%, 70% of the stem) and the five petals by geometry.
        // Vertex numbering changes with importer welding and normal splits.
        static bool IsPeriwinkle(Vector3 point, Vector3 root, float headY)
        {
            var delta=point-root;
            float r2=delta.x*delta.x+delta.z*delta.z;
            if(r2>.41f*.41f)return false;
            float h=headY-root.y;
            return (r2<.03f*.03f && (Mathf.Abs(delta.y)<.004f || Mathf.Abs(delta.y-.4f*h)<.004f)) ||
                   (r2<.24f*.24f && Mathf.Abs(delta.y-.5f*h)<.004f) ||
                   Mathf.Abs(delta.y-.7f*h)<.004f ||
                   (r2<.31f*.31f && Mathf.Abs(point.y-headY)<.045f);
        }
    }
}
