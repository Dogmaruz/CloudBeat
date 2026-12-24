using System;
using System.Collections.Generic;
using System.IO;
using RadioArchipelago.World;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    // One imported landscape, with local material batches for camera culling.
    // The player receives ordinary meshes and never runs the vegetation builders.
    [ScriptedImporter(3, "drumvalley")]
    public sealed partial class DrumValleyImporter : ScriptedImporter
    {
        [Serializable] sealed class PathData { public Vector3[] points = null; }
        [Serializable] sealed class Grove
        {
            public int seed = 1207;
            public float length = 750;
            public float[] arches = null;
            public float[] drums = null;
        }

        sealed class Batch
        {
            public readonly List<Vector3> vertices = new();
            public readonly List<Color32> colors = new();
            readonly List<int> indices = new();
            readonly List<Vector2> uv = new();
            public Material material;

            public int Vertex(Vector3 p, Color c, float u = 0, float v = 0)
            {
                vertices.Add(p);
                colors.Add(c);
                uv.Add(new Vector2(u,v));
                return vertices.Count - 1;
            }

            public void Tri(int a, int b, int c)
            {
                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
            }

            public void Quad(int a, int b, int c, int d)
            {
                Tri(a,b,c);
                Tri(a,c,d);
            }

            public Mesh Build(string label, float motion)
            {
                var mesh = new Mesh {
                    name = label + " " + material.name,
                    indexFormat = vertices.Count > 65534 ? IndexFormat.UInt32 : IndexFormat.UInt16
                };
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetUVs(0,uv);
                mesh.SetTriangles(indices,0);
                mesh.RecalculateNormals();
                var bounds = mesh.bounds;
                bounds.Expand(motion);
                mesh.bounds = bounds;
                vertices.Clear();
                indices.Clear();
                colors.Clear();
                uv.Clear();
                return mesh;
            }
        }

        readonly Batch barkMesh = new(), terrain = new(), cliffs = new(), grass = new(), foliage = new(), wood = new(),
            drums = new(), water = new(), waterfall = new(), mist = new(), notes = new();
        static readonly Vector3 Up = Vector3.up;
        const float Tau = 2 * PI;
        const string Art = "Assets/RadioArchipelago/Art/";
        Grove grove;
        IslandRoute route;
        float length;
        System.Random random;
        AssetImportContext context;
        Transform parent;
        Batch[] batches;

        static Color C(int rgb) => ((Color)new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255)).linear;
        static Vector3 Radial(float a) => new Vector3(Cos(a),0,Sin(a));
        static float Ease(float a, float b, float v) => SmoothStep(0,1,InverseLerp(a,b,v));
        float R(float a, float b) => Lerp(a,b,(float)random.NextDouble());

        public override void OnImportAsset(AssetImportContext ctx)
        {
            context = ctx;
            string folder = Path.GetDirectoryName(ctx.assetPath).Replace('\\','/') + "/";
            string Read(string file)
            {
                ctx.DependsOnSourceAsset(folder + file);
                return File.ReadAllText(folder + file);
            }
            foreach (var script in new[] {"Importer","Land","Plants","Drums","Waters","Details"})
                ctx.DependsOnSourceAsset("Assets/RadioArchipelago/Editor/DrumValley" + script + ".cs");
            grove = JsonUtility.FromJson<Grove>(File.ReadAllText(ctx.assetPath));
            length = grove.length;
            route = new IslandRoute(JsonUtility.FromJson<PathData>(Read("Route.json")).points,
                IslandElevationProfile.FromJson(Read("Elevation.json")));
            if (length <= 0 || length >= route.Length || grove.arches == null || grove.drums == null)
                throw new InvalidDataException("Drum Valley needs a complete route, arch stations and drum stations.");
            parent = new GameObject("DrumValley").transform;
            ctx.AddObjectToAsset("Valley",parent.gameObject);
            ctx.SetMainObject(parent.gameObject);
            batches = new[] {terrain,cliffs,grass,foliage,wood,drums,water,waterfall,mist,notes,barkMesh};
            void Bind(Batch batch, string name, string shader = "IslandSurface", int treatment = 0)
            {
                string file = Art + shader + ".shader";
                var material = new Material(IslandMaterialBindings.RequireShader(ctx,file)) {name = "Drum_" + name};
                if (material.HasProperty("_Cull")) material.BindValue("_Cull",0);
                if (treatment > 0) material.BindValue("_SurfaceKind",treatment);
                batch.material = material;
            }
            Bind(terrain,"Terrain",treatment:1);
            terrain.material.BindValue("_ProtectGameplaySurface",1);
            Bind(cliffs,"Cliffs",treatment:2);
            Bind(grass,"Grass","IslandGrass");
            grass.material.BindValue("_WindStrength",.115f);
            Bind(foliage,"Foliage","IslandTreeLeaves");
            foliage.material.BindValue("_WindStrength",.085f);
            foliage.material.BindValue("_Smoothness",.27f);
            foliage.material.BindValue("_VeinStrength",.83f);
            Bind(wood,"Wood",treatment:3);
            Bind(drums,"Architecture");
            barkMesh.material=SkyTrailBark.Create(ctx,"Drum_TreeBark");
            IslandJoinery.Apply(ctx,drums.material,wood.material,cliffs.material,true);
            Bind(water,"Water","DrumValleyWater");
            Bind(waterfall,"Waterfall","FirebloomWater");
            Bind(mist,"Mist","DrumValleySpray");
            Bind(notes,"Fireflies","DrumValleyNotes");
            const string ripple = Art + "WaterRippleNormal.png";
            ctx.DependsOnArtifact(ripple);
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(ripple);
            water.material.BindMap("_RippleNormal",normal);
            waterfall.material.BindMap("_RippleNormal",normal);

            foreach(var batch in batches)
                ctx.AddObjectToAsset(batch.material.name,batch.material);
            for (int i = 0; i*32 < length; i++)
            {
                float start = i*32, end = Min(length,start+32);
                random = new System.Random(grove.seed + i*7351);
                Land(start,end);
                Forest(start,end);
                WaterGardens(start,end);
                Flush("Grove " + i);
            }
            random = new System.Random(grove.seed ^ 91741);
            SkyIslets();
            Flush("Cloud forest");
            context = null;
            parent = null;
        }

        partial void WaterGardens(float start, float end);
        partial void Basin(float s, float x, ref float depth);
        partial void SkyIslets();

        void Flush(string label)
        {
            foreach (var batch in batches)
            {
                if (batch.vertices.Count == 0) continue;
                float expansion = batch == mist ? 15 : batch == notes ? 9 : .65f;
                var mesh = batch.Build(label,expansion);
                // Quantizing adjacent ground sections independently leaves cracks at their seams.
                if (batch!=terrain && batch!=cliffs && batch!=water && batch!=waterfall && batch!=mist && batch!=notes)
                    MeshUtility.SetMeshCompression(mesh,ModelImporterMeshCompression.Medium);
                context.AddObjectToAsset(mesh.name,mesh);
                var node = new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
                node.transform.SetParent(parent,false);
                node.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = node.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = batch.material;
                if (batch == water || batch == waterfall || batch == mist || batch == notes || batch == grass)
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, float t)
            => Vector3.Lerp(Vector3.Lerp(a,b,t),Vector3.Lerp(b,c,t),t);

        // A transported frame keeps the bark ridges continuous around a root.
        static void Tube(Batch mesh, Vector3 a, Vector3 b, Vector3 c, float bottom, float top,
            Color dark, Color light, int steps, int sides, bool bark = false)
        {
            var axis = (b-a).normalized;
            var x = Vector3.Cross(axis,Abs(axis.z)<.87f ? Vector3.forward : Vector3.right).normalized;
            for (int i=0;i<=steps;i++)
            {
                float t = i/(float)steps;
                var p = Curve(a,b,c,t);
                axis = Vector3.Lerp(b-a,c-b,t).normalized;
                var z = Vector3.Cross(x,axis).normalized;
                x = Vector3.Cross(axis,z).normalized;
                float width = Lerp(bottom,top,bark ? Pow(t,.73f) : t);
                int ring = mesh.vertices.Count;
                for (int j=0;j<sides;j++)
                {
                    float angle = j*Tau/sides;
                    var d = x*Cos(angle) + z*Sin(angle);
                    float groove = bark ? .12f*Sin(3*angle+2*t)+.06f*Sin(7*angle-t) : 0;
                    var tint = Color.Lerp(dark,light,t+.18f*d.y+groove*1.7f);
                    if (bark)
                    {
                        float grain=Cos(9*angle+2*t+Sin(9*t+2*angle));
                        float split=Pow(Max(0,grain),4);
                        float moss=Sin(angle*4-7*t)+.47f*Sin(angle*7+18*t);
                        groove+=.041f*grain-.024f*split;
                        tint*=1+.20f*grain-.58f*split;
                        float growth=.55f*Ease(.21f,.9f,d.y)+.61f*Ease(.9f,1.48f,moss);
                        tint=Color.Lerp(tint,C(0x698235),growth);
                    }
                    mesh.Vertex(p+d*width*(1+groove),tint);
                    if (i==0) continue;
                    int next = ring+(j+1)%sides;
                    mesh.Quad(ring+j-sides,ring+j,next,next-sides);
                }
            }
        }

        static void Rod(Batch mesh, Vector3 a, Vector3 b, float r, Color tint, int sides = 6)
            => Tube(mesh,a,(a+b)*.5f,b,r,r,tint*.8f,tint,1,sides);

        static void Bead(Batch mesh, Vector3 p, float r, Color tint, int sides = 7)
        {
            int top = mesh.Vertex(p+Up*r,tint*1.15f), bottom = mesh.Vertex(p-Up*r,tint*.6f);
            for (int j=0;j<sides;j++)
            {
                var ray = Radial(j*Tau/sides)*r*.84f;
                int at = mesh.Vertex(p+ray-Up*r*.46f,tint*.76f);
                mesh.Vertex(p+ray+Up*r*.48f,tint);
                int next=top+2+2*((j+1)%sides);
                mesh.Quad(at,at+1,next+1,next);
                mesh.Tri(top,next+1,at+1);
                mesh.Tri(bottom,at,next);
            }
        }
    }
}
