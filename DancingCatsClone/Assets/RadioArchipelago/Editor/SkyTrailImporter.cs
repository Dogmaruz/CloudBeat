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
    [ScriptedImporter(3, "skytrail")]
    public sealed partial class SkyTrailImporter : ScriptedImporter
    {
        [Serializable] sealed class PathData { public Vector3[] points = null; }
        [Serializable] sealed class Recipe
        {
            public int seed = 1207;
            public float length = 765;
            public string island = null;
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

        readonly Batch terrain = new(), cliffs = new(), grass = new(), foliage = new(), wood = new(),
            architecture = new(), water = new(), waterfall = new(), mist = new(), metal = new(), light = new(), fx = new();
        readonly Batch barkMesh = new(), snowPrisms = new();
        static readonly Vector3 Up = Vector3.up;
        const float Tau = 2 * PI;
        const string Art = "Assets/RadioArchipelago/Art/";
        string island;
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
            var recipe = JsonUtility.FromJson<Recipe>(File.ReadAllText(ctx.assetPath));
            island = recipe.island;
            length = recipe.length;
            string folder = Path.GetDirectoryName(ctx.assetPath).Replace('\\','/') + "/";
            string Read(string name)
            {
                ctx.DependsOnSourceAsset(folder+name);
                return File.ReadAllText(folder+name);
            }
            string theme = island switch {
                "StarGrove" => "Stars", "SnowChimes" => "Snow",
                "SunHarbor" => "Harbor", "CloudRegatta" => "Regatta",
                _ => throw new InvalidDataException("Unknown sky trail " + island)
            };
            bool marine = island=="SunHarbor" || island=="CloudRegatta";
            const string code = "Assets/RadioArchipelago/Editor/SkyTrail";
            ctx.DependsOnSourceAsset(code+"Importer.cs");
            ctx.DependsOnSourceAsset(code+theme+".cs");
            ctx.DependsOnSourceAsset(code+(marine ? "Marine.cs" : "Ridges.cs"));
            route = new IslandRoute(JsonUtility.FromJson<PathData>(Read("Route.json")).points,
                IslandElevationProfile.FromJson(Read("Elevation.json")));
            if (length <= 0 || length >= route.Length || length != Floor(length))
                throw new InvalidDataException("The playable length must be whole metres within the authored trajectory.");
            parent = new GameObject(island).transform;
            ctx.AddObjectToAsset("Island",parent.gameObject);
            ctx.SetMainObject(parent.gameObject);

            batches = new[] {terrain,cliffs,grass,foliage,wood,architecture,metal,light,water,waterfall,mist,fx,barkMesh,snowPrisms};
            void Bind(Batch batch, string name, string shader = "IslandSurface")
            {
                string file = Art + shader + ".shader";
                var material = new Material(IslandMaterialBindings.RequireShader(ctx,file)) { name = island + "_" + name };
                if (material.HasProperty("_Cull")) material.BindValue("_Cull",0);
                batch.material = material;
                if (batch==terrain && island=="CloudRegatta") BakeRegattaPaving();
            }
            bool winter=island=="SnowChimes";
            Bind(terrain,"Terrain",winter ? "SkyTrailSurface" :
                island=="CloudRegatta" ? "RegattaPaving" : "IslandSurface");
            terrain.material.BindValue("_ProtectGameplaySurface",1);
            Bind(cliffs,"Cliffs");
            Bind(grass,"Grass",winter ? "SkyTrailSurface" : "IslandSurface");
            Bind(foliage,"Foliage",island=="StarGrove" ? "SkyTrailSurface" : "IslandSurface");
            if (island!="CloudRegatta")
            {
                barkMesh.material=SkyTrailBark.Create(ctx,island+"_TreeBark");
            }
            Bind(wood,"Wood");
            Bind(architecture,"Architecture");
            Bind(metal,"Metal");
            metal.material.BindValue("_Metallic",.38f);
            metal.material.BindValue("_Smoothness",.46f);
            Bind(light,"Light", marine ? "FirebloomLight" : "SkyTrailLantern");
            if (marine)
            {
                Bind(water,"Water","FirebloomWater");
                Bind(waterfall,"Waterfall","FirebloomWater");
                Bind(mist,"Mist","FirebloomMist");
                Bind(fx,"Fireflies","SkyTrailBeacon");
                fx.material.SetColor("_BaseColor",new Color(.95f,.72f,.28f,.96f));
                const string ripple=Art+"WaterRippleNormal.png";
                ctx.DependsOnArtifact(ripple);
                var normal=AssetDatabase.LoadAssetAtPath<Texture2D>(ripple);
                water.material.BindMap("_RippleNormal",normal);
                waterfall.material.BindMap("_RippleNormal",normal);
            }
            else
            {
                Bind(fx,"Fireflies","SkyTrailWeather");
                if (winter)
                {
                    Bind(water,"Water","SkyTrailIce");
                    Bind(snowPrisms,"Crystal","SkyTrailSurface");
                    snowPrisms.material.BindValue("_SurfaceKind",2);
                    terrain.material.BindValue("_SurfaceKind",1);
                    grass.material.BindValue("_SurfaceKind",1);
                }
                else foliage.material.BindValue("_SurfaceKind",3);
                wood.material.BindValue("_SurfaceKind",3);
                cliffs.material.BindValue("_SurfaceKind",2);
                TerrainBrush(ctx);
            }
            for (int i=0;i*32<length;i++)
            {
                float start=i*32, end=Min(length,start+32);
                random=new System.Random(recipe.seed+i*7351);
                switch (island)
                {
                    case "SunHarbor": HarborSector(start,end); break;
                    case "CloudRegatta": RegattaSector(start,end); break;
                    case "StarGrove": Ridge(start,end,false); StarSector(start,end); break;
                    case "SnowChimes": Ridge(start,end,true); SnowSector(start,end); break;
                }
                Flush(theme+" "+i);
            }
            // All generated maps and shader changes must precede registration.
            foreach(var batch in batches)
                if(batch.material) ctx.AddObjectToAsset(batch.material.name,batch.material);
            if (parent.childCount == 0) throw new InvalidDataException("No generated geometry for " + island);
            context = null;
            parent = null;
        }

        partial void HarborSector(float start, float end);
        partial void RegattaSector(float start, float end);
        partial void StarSector(float start, float end);
        partial void SnowSector(float start, float end);
        partial void Ridge(float start, float end, bool winter);
        partial void TerrainBrush(AssetImportContext ctx);

        void Flush(string label)
        {
            foreach (var batch in batches)
            {
                if (batch.vertices.Count == 0) continue;
                float expansion = batch == mist ? 15 : batch == fx ? 28 : .65f;
                var mesh = batch.Build(label,expansion);
                // Static sections have short local bounds. Preserve the exact
                // packed coordinates on water, spray and animated billboards.
                // Quantizing adjacent ground sections independently leaves cracks at their seams.
                if (batch!=terrain && batch!=cliffs && batch!=water && batch!=waterfall && batch!=mist && batch!=fx)
                    MeshUtility.SetMeshCompression(mesh,ModelImporterMeshCompression.Medium);
                context.AddObjectToAsset(mesh.name,mesh);
                var node = new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
                node.transform.SetParent(parent,false);
                node.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = node.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = batch.material;
                if (batch == water || batch == waterfall || batch == mist || batch == fx || batch == light ||
                    (batch == grass && island!="SnowChimes"))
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

        static void Ellipsoid(Batch b, Vector3 center, Vector3 radii, Color baseColor, int segments=12, int rings=8)
        {
            int first=b.vertices.Count;
            for (int i=1;i<rings;i++)
            {
                float lat=PI*(i/(float)rings-.5f);
                float y=Sin(lat);
                var tint=baseColor*(.86f+.25f*y);
                int row=b.vertices.Count;
                for (int j=0;j<segments;j++)
                {
                    var dir=Radial(Tau*j/segments)*Cos(lat)+Up*y;
                    int n=b.Vertex(center+Vector3.Scale(dir,radii),tint,j/(float)segments,i/(float)rings);
                    if (i<2) continue;
                    int next=row+(j+1)%segments;
                    b.Quad(n-segments,n,next,next-segments);
                }
            }
            int last=b.vertices.Count-segments;
            int top=b.Vertex(center+Up*radii.y,baseColor*1.14f,.5f,1);
            int bottom=b.Vertex(center-Up*radii.y,baseColor*.65f,.5f,0);
            for (int j=0;j<segments;j++)
            {
                int k=(j+1)%segments;
                b.Tri(top,last+k,last+j);
                b.Tri(bottom,first+j,first+k);
            }
        }

        void Blade(Vector3 start, Vector3 reach, Vector3 width, Color baseTint, Color tipTint)
        {
            var mid=start+reach*.46f;
            var shade=Color.Lerp(baseTint,tipTint,.56f);
            int k=foliage.Vertex(start,baseTint,.5f,0);
            foliage.Vertex(mid-width,shade,0,.46f);
            foliage.Vertex(mid+Up*(width.magnitude*.41f),tipTint,.5f,.46f);
            foliage.Vertex(mid+width,shade*.82f,1,.46f);
            foliage.Vertex(start+reach,tipTint,.5f,1);
            foliage.Tri(k,k+1,k+2); foliage.Tri(k,k+2,k+3);
            foliage.Tri(k+1,k+4,k+2); foliage.Tri(k+2,k+4,k+3);
        }

        void HeartLeaf(Vector3 p, Vector3 facing, float length, int side)
        {
            var right=Vector3.Cross(Up,facing);
            var d=(right*side*.53f-Up).normalized;
            var wing=Vector3.Cross(facing,d);
            const int rows=7;
            for (int i=0;i<rows;i++)
            {
                float t=i/(rows-1f);
                var middle=p+length*(d*t+facing*(.27f*Sin(t*PI)+.17f*t));
                float width=.021f+.36f*Pow(Max(0,Sin(PI*Pow(t,.7f))),.64f);
                var hue=Color.Lerp(C(0x187550),C(0xa9e44a),.14f+.74f*t);
                for (int k=-1;k<=1;k++)
                {
                    var point=middle;
                    if (k!=0) point+=length*width*(wing*k-facing*.28f-d*.18f);
                    int n=foliage.Vertex(point,hue*(k==0?1.24f:.91f),k*.5f+.5f,t);
                    if (i>0 && k>-1) foliage.Quad(n-4,n-1,n,n-3);
                }
            }
        }

    }
}

