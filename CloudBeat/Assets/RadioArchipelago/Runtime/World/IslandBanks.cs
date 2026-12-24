using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RadioArchipelago.World
{
    /// <summary>Shore clusters baked against the actual waterline, independent of the playable route.</summary>
    internal sealed class IslandBanks : IDisposable
    {
        private readonly GameObject root;
        private readonly List<MeshRenderer> batches = new List<MeshRenderer>();
        private readonly Material wetland;
        private readonly float range = Application.isMobilePlatform ? 55 : 78;

        public IslandBanks(Transform parent, IslandStageDefinition stage, Material rocks, Material plants)
        {
            var sites = Resources.Load<TextAsset>("RadioArchipelago/" + stage.Prefab.name + "Banks");
            if (!sites) return;
            using var stream = new MemoryStream(sites.bytes, false);
            using var reader = new BinaryReader(stream);
            if (reader.ReadInt32() != 2 || (stream.Length - 4) % 32 != 0)
                throw new InvalidDataException("Invalid shoreline samples for " + stage.name);
            root = new GameObject("Rock pools and reed beds");
            root.transform.SetParent(parent, false);
            wetland = new Material(plants) { name = "Water garden", hideFlags = HideFlags.DontSave };
            wetland.SetFloat("_Cull", (int)CullMode.Off);
            wetland.SetFloat("_SurfaceKind", 6);
            var patches = new Dictionary<Vector2Int, Patch>();
            while (stream.Position < stream.Length)
            {
                var point = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                var key = new Vector2Int(Mathf.FloorToInt(point.x / 28), Mathf.FloorToInt(point.z / 28));
                if (!patches.TryGetValue(key, out var patch))
                    patches.Add(key, patch = new Patch(stage.FinishTheme, key.x*739 + key.y*19));
                patch.Grow(point, reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(),
                    new Vector2(reader.ReadSingle(),reader.ReadSingle()));
            }
            foreach (var patch in patches.Values)
            {
                Batch(patch.rocks, rocks, "Waterline boulders");
                Batch(patch.plants, wetland, "Bulrushes and pond lilies");
            }
        }

        private void Batch(Geometry geometry, Material material, string label)
        {
            if (geometry.vertices.Count == 0) return;
            var mesh = new Mesh { name = label, hideFlags = HideFlags.DontSave };
            if (geometry.vertices.Count > 65534) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(geometry.vertices);
            mesh.SetColors(geometry.colours);
            mesh.SetUVs(0, geometry.motion);
            mesh.SetTriangles(geometry.triangles, 0);
            mesh.RecalculateNormals();
            var bounds = mesh.bounds;
            bounds.Expand(.55f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(!Application.isEditor);
            var node = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            node.transform.SetParent(root.transform, false);
            node.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            batches.Add(renderer);
        }

        public void Tick(Vector3 observer)
        {
            foreach (var renderer in batches)
            {
                bool near = renderer.bounds.SqrDistance(observer) < range * range;
                if (near != renderer.enabled) renderer.enabled = near;
            }
        }

        public void Dispose()
        {
            if (!root) return;
            root.SetActive(false);
            foreach (var renderer in batches) Release(renderer.GetComponent<MeshFilter>().sharedMesh);
            Release(root);
            Release(wetland);
        }

        private static void Release(Object value)
        {
            if (Application.isPlaying) Object.Destroy(value);
            else Object.DestroyImmediate(value);
        }

        private sealed class Geometry
        {
            public readonly List<Vector3> vertices = new List<Vector3>();
            public readonly List<Color32> colours = new List<Color32>();
            public readonly List<Vector2> motion = new List<Vector2>();
            public readonly List<int> triangles = new List<int>();
            public Vector2 flow;

            public int Add(Vector3 position, Color colour)
            {
                vertices.Add(position);
                colours.Add(colour);
                motion.Add(flow);
                return vertices.Count-1;
            }

            public void Tri(int a, int b, int c)
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
            }

            public void Quad(int a, int b, int c, int d)
            {
                Tri(a,b,c);
                Tri(a,c,d);
            }
        }

        private sealed class Patch
        {
            public readonly Geometry rocks = new Geometry(), plants = new Geometry();
            private readonly System.Random random;
            private readonly Color stone, leaf, reed, petal;
            private static readonly Vector3 Up = Vector3.up;
            private float Range(float a, float b) => Mathf.Lerp(a,b,(float)random.NextDouble());
            private static Vector3 Radial(float angle) => new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            private static Color Tint(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);

            public Patch(IslandFinishTheme theme, int seed)
            {
                random = new System.Random(12739 + seed);
                (int rock, int green, int tips, int bloom) = theme switch
                {
                    IslandFinishTheme.CoralShore => (0xc58361,0x297852,0xaec453,0xff68a4),
                    IslandFinishTheme.MoonCrystalGarden => (0x8e79b1,0x336381,0x74dcbd,0x9eefff),
                    IslandFinishTheme.AmberAutumn => (0x867468,0x727028,0xefaf48,0xffcf73),
                    _ => (0x798479,0x327335,0xb7d855,0xffc7de)
                };
                stone = Tint(rock).linear;
                leaf = Tint(green).linear;
                reed = Tint(tips).linear;
                petal = Tint(bloom).linear;
            }

            public void Grow(Vector3 p, float angle, float bank, float clearance, Vector2 current)
            {
                Vector3 land = Radial(angle), along = Vector3.Cross(land,Up);
                float clump = Mathf.PerlinNoise(p.x*.31f+171, p.z*.31f+61);
                float height = Mathf.Min(clearance, Mathf.Max(.12f, bank+.09f, Range(.12f,.53f)*(.38f+clump)));
                if (clump > .41f || bank < -.12f)
                {
                    // Anchor below the river bed and taper up onto dry ground.
                    Boulder(p + land*Range(-.08f,.23f), angle, Range(.24f,.59f), Range(.22f,.62f),
                        height, Mathf.Min(-.47f,bank-.23f));
                    for (int j=0; j<2; j++)
                    {
                        float size = Range(.07f,.24f);
                        Boulder(p + along*Range(-.49f,.49f) - land*Range(.14f,.46f),
                            angle+Range(-1,1), size, size*Range(.72f,1.46f), Mathf.Min(height,size*.77f), -.28f);
                    }
                }
                float lush = Mathf.PerlinNoise(p.x*.43f+75, p.z*.43f+241);
                if (lush > .40f && clearance > .32f && Range(0,1)<.70f)
                {
                    float scale = Mathf.Min(clearance*.83f, Range(.54f,1.22f));
                    Reeds(p + along*Range(-.36f,.36f) - land*Range(.11f,.29f), scale);
                }
                if (current.sqrMagnitude > .5f && lush > .35f && clearance > .35f && Range(0,1)<.17f)
                {
                    plants.flow = current;
                    var pad = p - land*Range(.64f,.95f) + Up*.027f;
                    Lily(pad, Range(.22f,.33f), Range(0,1)>.38f);
                    Lily(pad + along*.45f - land*.1f, Range(.13f,.21f), false);
                    plants.flow = Vector2.zero;
                }
            }

            private void Boulder(Vector3 p, float angle, float rx, float rz, float height, float floor)
            {
                var x = Radial(angle)*rx;
                var z = Vector3.Cross(x.normalized,Up)*rz;
                Color tone = Color.Lerp(stone, Tint(0x697077).linear, Range(0,.41f))*Range(.58f,1.14f);
                int n = random.Next(5,9), start = rocks.vertices.Count;
                var lean = x*Range(-.27f,.47f)+z*Range(-.29f,.29f);
                for (int i=0; i<n; i++)
                {
                    float a = (i+Range(-.21f,.21f))*Mathf.PI*2/n;
                    var radial = x*Mathf.Cos(a)+z*Mathf.Sin(a);
                    rocks.Add(p + radial*.91f + Up*floor, tone*.33f);
                    rocks.Add(p + radial*Range(.83f,1.15f) + Up*height*Range(-.25f,.31f), tone*Range(.50f,.78f));
                    rocks.Add(p + radial*Range(.49f,.83f) + lean + Up*height*Range(.56f,.99f), tone*Range(.88f,1.13f));
                }
                int centre = rocks.Add(p+lean+Up*height,tone*1.07f);
                for (int i=0; i<n; i++)
                {
                    int a = start+3*i, b = start+3*((i+1)%n);
                    rocks.Quad(a,a+1,b+1,b);
                    rocks.Quad(a+1,a+2,b+2,b+1);
                    rocks.Tri(centre,b+2,a+2);
                }
            }

            private void Reeds(Vector3 p, float scale)
            {
                int blades = random.Next(13,25);
                for (int i=0; i<blades; i++)
                {
                    Vector3 outwards = Radial(i*2.40f);
                    Vector3 start = p + outwards*Range(.01f,.22f)*scale - Up*.15f;
                    float rise = scale*Range(.37f,1.02f);
                    Color colour = Color.Lerp(leaf,reed,Range(0,.52f));
                    Blade(start, Up*(rise*.58f+.14f)+outwards*scale*.14f,
                        Up*(rise+.15f)+outwards*Range(.2f,.55f)*scale, outwards, scale*Range(.03f,.075f), leaf*.51f,colour);
                }
                int stems = random.Next(1,5);
                for (int i=0; i<stems; i++)
                {
                    var dir = Radial(i*2.4f);
                    Vector3 start = p + dir*Range(.02f,.23f)*scale - Up*.14f;
                    var tip = start + Up*(scale*Range(.62f,.98f)+.14f)+dir*scale*.11f;
                    Stem(start, tip, .018f*scale, leaf);
                    Stem(tip,tip+Up*.19f*scale,.047f*scale,Tint(0x8d4023).linear);
                    Stem(tip+Up*.19f*scale,tip+Up*.23f*scale,.017f*scale,Tint(0xffcb70).linear);
                }
            }

            private void Stem(Vector3 p, Vector3 q, float radius, Color c)
            {
                int start = plants.vertices.Count;
                for (int i=0; i<5; i++)
                {
                    Vector3 delta = Radial(i*1.256637f)*radius;
                    plants.Add(p+delta, c*.54f);
                    plants.Add(q+delta, c);
                }
                for (int i=0; i<5; i++)
                {
                    int a = start+i*2, b = start+((i+1)%5)*2;
                    plants.Quad(a,a+1,b+1,b);
                    if (i > 0 && i < 4) plants.Tri(start+1,b+1,a+1);
                }
            }

            private void Blade(Vector3 p, Vector3 mid, Vector3 tip, Vector3 dir, float width, Color bottom, Color top)
            {
                var side = Vector3.Cross(dir,Up)*width;
                int a = plants.Add(p,bottom);
                int b = plants.Add(p+mid-side,Color.Lerp(bottom,top,.64f));
                int c = plants.Add(p+mid+side,Color.Lerp(bottom,top,.75f));
                int d = plants.Add(p+tip,top);
                plants.Tri(a,c,b);
                plants.Tri(b,c,d);
            }

            private void Lily(Vector3 p, float size, bool bloom)
            {
                float offset = Range(0,6.28f);
                var tone = Color.Lerp(leaf,reed,Range(.13f,.49f));
                int start = plants.Add(p,tone*.62f);
                for (int i=0; i<=14; i++)
                {
                    var edge = p+Radial(offset+i*.412f)*size*Range(.93f,1.07f)+Up*Range(.004f,.027f);
                    int n = plants.Add(edge,tone*Range(.79f,1.18f));
                    if (i>0) plants.Tri(start,n,n-1);
                }
                if (!bloom) return;
                for (int i=0; i<14; i++)
                {
                    var dir = Radial(i*2.4f);
                    float radius = i<8 ? .71f : .45f;
                    Blade(p, (dir*radius*.63f+Up*.24f)*size,
                        (dir*radius+Up*(i<8?.43f:.68f))*size,dir,size*.21f,petal*.48f,
                        Color.Lerp(petal,Color.white,Range(.31f,.9f)));
                }
                Stem(p,p+Up*.42f*size,.13f*size,Tint(0xffc539).linear);
            }
        }
    }
}
