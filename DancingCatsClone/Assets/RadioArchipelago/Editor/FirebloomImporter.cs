using System;
using System.Collections.Generic;
using System.IO;
using RadioArchipelago.World;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    // A small source asset bakes into a static model. Nothing is generated on the phone.
    [ScriptedImporter(6,"firebloom")]
    public sealed partial class FirebloomImporter : ScriptedImporter
    {
        [Serializable] private sealed class PathData { public Vector3[] points = null; }
        [Serializable] private sealed class Garden { public int seed = 572; public float[] beacons = null; public bool singing = false; }
        private bool singing;

        private sealed class Batch
        {
            public readonly List<Vector3> vertices = new();
            public readonly List<Color32> colors = new();
            public readonly List<Vector2> uv = new();
            public readonly List<int> triangles = new();

            public int Vertex(Vector3 point, Color color, float u=0, float v=0)
            {
                vertices.Add(point);
                colors.Add(color);
                uv.Add(new Vector2(u,v));
                return vertices.Count - 1;
            }
            public void Tri(int a, int b, int c)
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
            }
            public void Quad(int a, int b, int c, int d)
            {
                Tri(a,b,c); Tri(a,c,d);
            }
            public void Flush(string label, Material mat, Transform parent, Action<Object> save)
            {
                if (vertices.Count == 0) return;
                var mesh = new Mesh { name = label, indexFormat = vertices.Count > 65534 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0,uv);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles,0);
                mesh.RecalculateNormals();
                if (mat.name.EndsWith("_Mist",StringComparison.Ordinal))
                {
                    var bounds = mesh.bounds;
                    bounds.Expand(18);
                    mesh.bounds = bounds;
                }
                // Adjacent ground sections must retain identical seam coordinates.
                if (mat.renderQueue<3000 && !mat.name.EndsWith("_Water",StringComparison.Ordinal)
                    && !mat.name.EndsWith("_Terrain",StringComparison.Ordinal)
                    && !mat.name.EndsWith("_Cliffs",StringComparison.Ordinal)
                    && !mat.name.EndsWith("_BridgeDeck",StringComparison.Ordinal))
                    MeshUtility.SetMeshCompression(mesh,ModelImporterMeshCompression.Medium);
                save(mesh);
                var node = new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
                node.transform.SetParent(parent,false);
                node.GetComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=node.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=mat;
                if (mat.renderQueue >= 3000 || mat.name.EndsWith("_Water",StringComparison.Ordinal))
                    renderer.shadowCastingMode=ShadowCastingMode.Off;
                vertices.Clear(); colors.Clear(); uv.Clear(); triangles.Clear();
            }
        }

        private IslandRoute route;
        private System.Random random;
        private readonly Batch terrain = new(), cliffs = new(), grass = new(), foliage = new(), water = new(), air = new();
        private float R(float lo,float hi) => Lerp(lo,hi,(float)random.NextDouble());
        private static Color C(int hex) => new Color((hex>>16)/255f,((hex>>8)&255)/255f,(hex&255)/255f).linear;
        private static Vector3 Radial(float a) => new Vector3(Cos(a),0,Sin(a));
        private static readonly Vector3 Up = Vector3.up;

        public override void OnImportAsset(AssetImportContext ctx)
        {
            var source=JsonUtility.FromJson<Garden>(File.ReadAllText(ctx.assetPath));
            string folder=Path.GetDirectoryName(ctx.assetPath).Replace('\\','/')+"/";
            string Read(string file)
            {
                ctx.DependsOnSourceAsset(folder+file);
                return File.ReadAllText(folder+file);
            }
            route=new IslandRoute(JsonUtility.FromJson<PathData>(Read("Route.json")).points, IslandElevationProfile.FromJson(Read("Elevation.json")));
            random=new System.Random(source.seed);
            singing=source.singing;
            var model = new GameObject(singing?"SingingCliffs":"Firebloom");
            ctx.AddObjectToAsset("Terraces",model);
            ctx.SetMainObject(model);
            int assetId=0;
            void Store(Object obj) => ctx.AddObjectToAsset((assetId++)+"-"+obj.name,obj);
            Material MaterialFor(string name,string shaderFile="IslandSurface")
            {
                string path="Assets/RadioArchipelago/Art/"+shaderFile+".shader";
                ctx.DependsOnArtifact(path);
                var mat=new Material(AssetDatabase.LoadAssetAtPath<Shader>(path)) {name="Bloom_"+name};
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull",0);
                Store(mat);
                return mat;
            }
            var stone=MaterialFor("Cliffs");
            stone.SetFloat("_SurfaceKind",2);
            var earth=MaterialFor("Terrain");
            earth.SetFloat("_SurfaceKind",1);
            earth.SetFloat("_ProtectGameplaySurface",1);
            var moss=MaterialFor("Grass");
            var leaves=MaterialFor("Foliage");
            ConfigureCanopy(leaves,ctx);
            var springs=MaterialFor("Water","FirebloomWater");
            var steam=MaterialFor("Mist","FirebloomMist");
            var glow=MaterialFor("Light","FirebloomLight");
            var porcelain=MaterialFor("Radio");
            void Flush(string label)
            {
                foreach(var pair in new[]{(terrain,earth),(cliffs,stone),(grass,moss),(foliage,leaves),(water,springs),(air,steam)})
                    pair.Item1.Flush(label+" "+pair.Item2.name,pair.Item2,model.transform,Store);
            }

            ctx.DependsOnSourceAsset("Assets/RadioArchipelago/Editor/FirebloomGroves.cs");
            BuildLandscape(Flush, source.seed);
            if(singing)
            {
                foreach(string file in new[]{"SingingHighlands","SingingTrees","SingingBridges","SingingWindmills","FirebloomImporter",
                    "FirebloomTerrain","FirebloomFalls"})
                    ctx.DependsOnSourceAsset("Assets/RadioArchipelago/Editor/"+file+".cs");
                ctx.DependsOnArtifact("Assets/RadioArchipelago/Art/SignalSparkGlow.shader");
                BuildSingingPass(Flush);
                // Keep the walkable meadow opaque when the camera drops to the runner.
                meadow.Flush("Meadow Bloom_Terrain",earth,model.transform,Store);
                SingingBridges();
                Flush("Singing bridges");
                SingingWindmills(model.transform,porcelain,Store);
                Flush("Windmill crags");
                BuildFalls(ctx,model.transform,springs,MaterialFor("Spindrift_Mist", "FirebloomSpray"),Store,Flush);
                BakeWetlands(ctx,model.transform,MaterialFor("Wetland","FirebloomWetland"),Store,source.seed);
                return;
            }
            for (int sector=0;sector<15;sector++)
            {
                float start=sector*50;
                Banks(start);
                foreach (int side in new[]{-1,1})
                {
                    for(float s=start;s<start+50;s+=R(1.4f,3.8f))
                        if (!NearFalls(s,side,7)) GardenEdge(s,side);
                    for (float s=start+3;s<start+50;s+=R(7,18))
                    {
                        if (NearFalls(s,side,12) || s>700 || Array.Exists(source.beacons,b=>Abs(b-s)<10)) continue;
                        float offset=R(3.75f,5.25f);
                        float x=Width(s,side)+offset;
                        var frame=route.Evaluate(s);
                        var root=frame.Position + side*x*frame.Right + Up*(BankRise(s,side,offset)-.12f);
                        Tree(root,Min(R(3.9f,6.3f),(x-3.85f)*.76f),frame.Right*(-side));
                    }
                    for(float s=start+R(3,10);s<start+50;s+=R(14,32))
                        if (s<692 && !NearFalls(s,side,13) && !Array.Exists(source.beacons,b=>Abs(b-s)<11))
                            BankSpur(s,side);
                }
                Flush("Terrace "+sector);
            }
            var spray = MaterialFor("Spindrift_Mist", "FirebloomSpray");
            BuildFalls(ctx,model.transform,springs,spray,Store,Flush);
            for(int i=0;i<source.beacons.Length;i++)
            {
                float s=source.beacons[i];
                var frame=route.Evaluate(s);
                int side=i%2==0 ? 1:-1;
                float x=s>720 ? 12 : Max(8.7f,Width(s,side)+1.3f)*side;
                var mount=frame.Position + frame.Right*x + Up*1.45f;
                Pillar(mount,4.85f,12,C(0x755b5e));
                var orient=new GameObject("Flower station "+i).transform;
                orient.SetParent(model.transform,false);
                orient.localPosition=mount;
                orient.localRotation=frame.Rotation*Quaternion.Euler(0,Mathf.Sign(x)*19,0);
                orient.localScale=Vector3.one*(s>720 ? 2.25f:1.1f);
                MakeReceiver(orient,porcelain,glow,Store);
            }
            Flush("Signal foundations");
            BakeWetlands(ctx,model.transform,MaterialFor("Wetland","FirebloomWetland"),Store,source.seed);
        }

        private static float Width(float s,int side)
        {
            float width=5.6f + 1.05f*Sin(.094f*s+side*2.4f) + .28f*Sin(s*.51f);
            float d=Min(Abs(s-104),Min(Abs(s-341),Abs(s-569)));
            return Max(3.95f,width+4.25f*(1-SmoothStep(0,1,InverseLerp(8,52,d)))+side*1.35f*Sin(.121f*s));
        }

        private void Banks(float start)
        {
            const int steps=64;
            for (int i=0;i<=steps;i++)
            {
                float s=start+50*i/steps;
                var f=route.Evaluate(s);
                float left=Width(s,-1),right=Width(s,1);
                // UV.y follows musical distance. The water ribbon shares every seam with its neighbour.
                for(int k=0;k<=20;k++)
                {
                    float u=k/10f-1;
                    float x=u*(u>0?right:left);
                    int id=water.Vertex(f.Position+f.Right*x-Up*.19f,ShoreContact(s,u,u>0?right:left),u,s);
                    if(i>0 && k>0) water.Quad(id-22,id-1,id,id-21);
                }
                foreach(int side in new[]{-1,1})
                {
                    float w=side>0?right:left;
                    int stride=2*BankOffsets.Length;
                    for(int k=0;k<BankOffsets.Length;k++)
                    {
                        float x=BankOffsets[k];
                        float y=ForeshoreHeight(s,side,x);
                        float moss=PerlinNoise(s*.084f+3*side,x*.37f+7);
                        var col=k<2?ForeshoreTint(s,side,k):Color.Lerp(C(0x567348),C(0xb99f42),moss);
                        int id=terrain.Vertex(f.Position+side*(w+ForeshoreOffset(s,side,x,w))*f.Right+Up*y,col);
                        if (i>0 && k>0) {
                            if (side>0) terrain.Quad(id-stride-1,id-1,id,id-stride);
                            else terrain.Quad(id-stride-1,id-stride,id,id-1);
                        }
                    }
                }
            }
        }
        private void Pillar(Vector3 top,float radius,float height,Color stone)
        {
            int originalSides=random.Next(5,9);
            var noise=DetailStream(1+originalSides);
            // Both the station plinth and the row beneath each spillway need level seats.
            var axis=Radial(noise.Range(0,2*PI));
            WeatheredStone(top-Up*height,axis,radius,radius*.98f,height,.08f,
                stone,false,true,true,ref noise);
        }

        private void Cloud(Batch b,Vector3 p,Vector3 size,Color c,int count)
        {
            float angle=R(0,2*PI);
            int start=b.vertices.Count;
            for(int j=0;j<3;j++)
            for(int k=0;k<count;k++)
            {
                var radial=Radial(angle+2*PI*k/count+.2f*j);
                var v=Vector3.Scale(size,radial*((j==1?1:.61f)*R(.84f,1.16f))+Up*((j-1)*.72f+R(-.12f,.12f)));
                int n=b.Vertex(p+v,c*(.47f+j*.43f)*R(.87f,1.22f));
                if (j>0)
                {
                    int next=(k+1)%count+start+j*count;
                    b.Quad(n-count,n,next,next-count);
                }
            }
            int top=b.Vertex(p+Up*size.y,c*1.35f),bottom=b.Vertex(p-Up*size.y,c*.55f);
            for(int k=0;k<count;k++)
            {
                int next=(k+1)%count;
                b.Tri(top,start+count*2+next,start+count*2+k);
                b.Tri(bottom,start+k,start+next);
            }
        }

        private void Tree(Vector3 root,float size,Vector3 lean)
        {
            var noise=DetailStream(RiverSamples);
            Maple(root,size,lean,false,ref noise);
        }

        private void GardenEdge(float s,int side)
        {
            var f=route.Evaluate(s);
            float width=Width(s,side);
            Vector3 At(float x,float y) => f.Position+f.Right*side*(width+x)+Up*y;
            if (s<697 && R(0,1)<.64f)
            {
                var boulder=At(R(.92f,2.1f),.1f);
                float h=R(.38f,1.4f);
                Crag(boulder, f.Tangent, h*1.23f, h*.86f, h, C(0x716472));
                Crag(boulder+f.Tangent*h, f.Tangent, h*.77f, h*.75f, h*.52f,C(0x8c7977));
            }
            for(int i=0;i<4;i++)
            {
                float offset=R(.2f,2.9f);
                Vector3 foot=At(offset,BankRise(s,side,offset)-.08f)+f.Tangent*R(-.68f,.68f);
                var baseCol=Color.Lerp(C(0x426331),C(0x9ca332),R(0,1));
                for (int k=0;k<8;k++)
                {
                    Vector3 dir=Radial(k*2.39f);
                    float r=R(.21f,.66f);
                    Vector3 bud=foot+dir*r+Up*R(.23f,.72f);
                    Vector3 delta=Vector3.Cross(Up,dir)*r*.27f;
                    Vector3 mid=Vector3.Lerp(foot,bud,.49f)+Up*.15f;
                    int idx=grass.Vertex(foot,baseCol*.43f);
                    grass.Vertex(mid-delta,baseCol);
                    grass.Vertex(bud,baseCol*1.56f);
                    grass.Vertex(mid+delta,baseCol);
                    grass.Quad(idx,idx+1,idx+2,idx+3);
                }
                var head=foot+Up*R(.52f,.8f);
                var color=singing ? Color.Lerp(C(0x875bfa),C(0xffbee3),R(.02f,.97f)) : Color.Lerp(C(0xf6382c),C(0xffbd36),R(.02f,.7f));
                for(int k=0;k<5;k++)
                {
                    var d=Radial(k*1.2566f);
                    Vector3 tip=head+d*.215f+Up*.156f;
                    var delta=Vector3.Cross(d,Up)*.096f;
                    int j=grass.Vertex(head,C(0xffb72e));
                    grass.Vertex((tip+head)*.5f-delta,color);
                    grass.Vertex(tip,color*1.39f);
                    grass.Vertex((tip+head)*.5f+delta,color);
                    grass.Quad(j,j+1,j+2,j+3);
                }
            }
            if(R(0,1)<.37f) Billboard(At(-.97f,.1f),new Color(1,.93f,.89f,.21f));
        }

        private void Billboard(Vector3 p,Color c)
        {
            // Blue > .6 denotes large steam puffs in the shared shader.
            // Keep the lilac canopy's falling petals at their intended size.
            if(singing && c.a>.6f) c.b=Min(c.b,.57f);
            int k=air.Vertex(p,c,-1,-1);
            air.Vertex(p,c,-1,1); air.Vertex(p,c,1,1); air.Vertex(p,c,1,-1);
            air.Quad(k,k+1,k+2,k+3);
        }

    }
}
