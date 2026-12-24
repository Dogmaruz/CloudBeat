using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RadioArchipelago.World
{
    /// <summary>
    /// Continue the actual terrain boundary down into a broken rock shelf.
    /// Authored loops include internal chasms and detached stepping islands.
    /// The source FBX stays intact. See bake_cliff_margins.py.
    /// </summary>
    internal sealed class IslandCliffMargins : IDisposable
    {
        private readonly GameObject root;
        private readonly Material stone;
        private readonly List<MeshRenderer> sectors = new List<MeshRenderer>();
        private readonly float range = Application.isMobilePlatform ? 78 : 110;
        private const int Rows = 9;
        private readonly struct Rim
        {
            public readonly Vector3 point, outward;
            public readonly float distance, cap, water;
            public Rim(BinaryReader reader)
            {
                point = new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                outward = new Vector3(reader.ReadSingle(),0,reader.ReadSingle());
                distance = reader.ReadSingle();
                cap = reader.ReadSingle();
                water = reader.ReadSingle();
            }
        }

        public IslandCliffMargins(Transform parent, IslandStageDefinition stage, Material material,
            IslandGroundFinishPath finish = null)
        {
            var source = Resources.Load<TextAsset>("RadioArchipelago/" + stage.Prefab.name + "Margins");
            if (!source) return;
            using var stream = new MemoryStream(source.bytes, false);
            using var reader = new BinaryReader(stream);
            if (reader.ReadInt32() != 1) throw new InvalidDataException("Unknown rocky shore profile.");
            root = new GameObject("Island rock shelves");
            root.transform.SetParent(parent,false);
            stone = material;
            int loops = reader.ReadInt32();
            var sculpt = new Sculpture(stage.FinishTheme);
            for (int i = 0; i < loops; i++)
            {
                float length = reader.ReadSingle();
                int count = reader.ReadInt32();
                var rim = new Rim[count];
                for (int j = 0; j < count; j++) rim[j] = new Rim(reader);
                sculpt.BeginLoop(length);
                for (int j = 0; j < count; j++)
                {
                    sculpt.Roll(rim[j],rim[(j+1)%count]);
                    if (sculpt.SectorLength < 44 && j+1 < count) continue;
                    if (finish != null)
                    {
                        // The extended Coral beach crosses the old rim at the dance.
                        // Tuck just that part of its rock lip under the new sand.
                        var end = finish.GroundFrame(finish.CoinRunLength - 2);
                        for (int k = 0; k < sculpt.vertices.Count; k++)
                        {
                            var v = sculpt.vertices[k];
                            if (v.y < finish.GroundHeight - .15f) continue;
                            var delta = v - end.Position;
                            float x = Mathf.Abs(Vector3.Dot(delta, end.Right));
                            float z = Mathf.Abs(Vector3.Dot(delta, end.Tangent));
                            float mask = Mathf.InverseLerp(6.6f, 3.9f, x) * Mathf.InverseLerp(8, 5, z);
                            v.y = Mathf.Lerp(v.y, finish.GroundHeight - .15f, mask);
                            sculpt.vertices[k] = v;
                        }
                    }
                    Batch(sculpt);
                    sculpt.Clear();
                }
            }
        }

        private void Batch(Sculpture group)
        {
            var mesh = new Mesh { name = "Weathered ledges", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(group.vertices);
            mesh.SetColors(group.colours);
            mesh.SetTriangles(group.triangles,0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(!Application.isEditor);
            var node = new GameObject("Shore slope " + sectors.Count, typeof(MeshFilter),typeof(MeshRenderer));
            node.transform.SetParent(root.transform,false);
            node.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = stone;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            sectors.Add(renderer);
        }

        public void Tick(Vector3 observer)
        {
            foreach (var renderer in sectors)
            {
                bool near = renderer.bounds.SqrDistance(observer) < range*range;
                if (renderer.enabled != near) renderer.enabled = near;
            }
        }

        public void Dispose()
        {
            if (!root) return;
            root.SetActive(false);
            foreach (var renderer in sectors) Release(renderer.GetComponent<MeshFilter>().sharedMesh);
            Release(root);
        }

        private static void Release(Object item)
        {
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }

        private sealed class Sculpture
        {
            public readonly List<Vector3> vertices = new List<Vector3>(4096);
            public readonly List<Color32> colours = new List<Color32>(4096);
            public readonly List<int> triangles = new List<int>(12288);
            public float SectorLength { get; private set; }
            private readonly System.Random random;
            private readonly Color stone, soil, accent;
            private float width, nextBlock, nextShelf, nextFlake;
            private int previous = -1;

            public Sculpture(IslandFinishTheme theme)
            {
                random = new System.Random(4129+(int)theme);
                (int rocks,int turf,int light) = theme switch
                {
                    IslandFinishTheme.CoralShore => (0xb76a4d,0xe29d6e,0xefaf73),
                    IslandFinishTheme.MoonCrystalGarden => (0x9683ad,0x9664a3,0xcebbe1),
                    IslandFinishTheme.AmberAutumn => (0x786355,0xc38941,0xb69b77),
                    _ => (0x606465,0x617937,0x979e87)
                };
                stone = Linear(rocks); soil = Linear(turf); accent = Linear(light);
            }

            private static Color Linear(int rgb)
            {
                Color colour = new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
                return colour.linear;
            }

            public void BeginLoop(float length)
            {
                width = Mathf.Lerp(.52f,.96f,Mathf.InverseLerp(30,170,length));
                nextBlock = .21f;
                nextShelf = 1.15f;
                nextFlake = .07f;
            }

            public void Clear()
            {
                vertices.Clear(); colours.Clear(); triangles.Clear();
                previous = -1;
                SectorLength = 0;
            }

            private float Range(float min,float max) => Mathf.Lerp(min,max,(float)random.NextDouble());

            private int Add(Vector3 position, Color colour)
            {
                vertices.Add(position); colours.Add(colour);
                return vertices.Count-1;
            }

            private void Tri(int a, int b, int c)
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
            }

            private static float Noise(Vector3 p, float frequency)
                => Mathf.PerlinNoise(177.3f+p.x*frequency,92.4f+p.z*frequency);

            // Compute each shared column from position alone, including
            // duplicated vertices where the renderer splits into sectors.
            private int Column(Rim r)
            {
                int start = vertices.Count;
                Vector3 p = r.point;
                float slow = Noise(p,.112f), chips = Noise(p,.81f), cut = Noise(p,.33f);
                float dry = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.2f,1.72f,r.water));
                float reach = width*(.46f+slow*.83f+chips*.4f)*Mathf.Lerp(.21f,1,dry);
                float depth = width*(.62f+cut*.85f+slow*.48f);
                float crown = Mathf.Min(r.cap, (.04f+.21f*cut+.06f*chips)*dry-(1-dry)*.55f);
                Color face = Color.Lerp(stone,accent,Mathf.Clamp01((cut-.36f)*.76f))*(.71f+chips*.5f);
                Color top = Color.Lerp(soil,face,Mathf.SmoothStep(0,.84f,chips));
                void Row(float radius, float height, Color color)
                {
                    Add(p + r.outward*(reach*radius) + Vector3.up*(crown+height*depth),color);
                }
                Row(-.86f-.62f*chips,-.58f,soil*.50f);
                Row(-.22f-.57f*cut,-.10f,top*.89f);
                Row(.05f+.29f*chips,0,top);
                Row(.56f+.38f*cut,-.28f,face*1.10f);
                Row(.82f+.51f*slow,-.95f-.44f*cut,face*.76f);
                Row(1.31f+.46f*chips,-1.47f-.46f*cut,face*.93f);
                Row(1.48f+.73f*chips,-2.62f-.54f*slow,face*.67f);
                Row(1.23f+.31f*cut,-4.13f-.82f*slow,face*.51f);
                Row(-.98f,-6.2f,face*.41f);
                return start;
            }

            public void Roll(Rim a, Rim b)
            {
                SectorLength += Vector3.Distance(a.point,b.point);
                if (previous < 0) previous = Column(a);
                int column = Column(b);
                for (int j = 0; j < Rows-1; j++)
                {
                    int u = previous+j, v = column+j;
                    Tri(u,v,v+1);
                    Tri(u,v+1,u+1);
                }
                previous = column;
                // Break up the silhouette at independent intervals. Leave the
                // waterfall opening clear from the crest down through the wall.
                if (a.water < 1.22f) return;
                float clearance = Mathf.Min(a.cap,b.cap);
                float scale = width * Mathf.Clamp01((a.water-.55f)/1.8f);
                if (a.distance >= nextBlock)
                {
                    float size = Range(.42f,1.32f)*scale;
                    Block(a, size*.54f, Mathf.Min(clearance,Range(.06f,.55f)*size),
                        size*Range(.81f,1.45f),size*Range(.7f,1.17f),size*Range(1.32f,2.4f));
                    nextBlock = a.distance + Range(.88f,2.20f)*size;
                }
                if (a.distance >= nextShelf)
                {
                    float size = Range(1.13f,2.18f)*scale;
                    Block(a, size*.62f, Range(-2.58f,-.98f)*scale, size*Range(1,1.38f),
                        size*Range(1.08f,1.72f),size*Range(1.31f,2.36f));
                    nextShelf = a.distance + Range(1.93f,3.9f)*width;
                }
                if (a.distance >= nextFlake)
                {
                    float size = Range(.16f,.48f)*scale;
                    Block(a, Range(-.6f,.63f)*scale, Mathf.Min(clearance,.11f+size*.55f),
                        size*Range(.81f,1.29f),size,size*1.95f);
                    nextFlake = a.distance + Range(.55f,1.48f)*width;
                }
            }

            // Slanted bedding, chipped corners and a darker embedded base.
            private void Block(Rim r, float offset, float top, float radius, float span, float height)
            {
                int n = random.Next(5,9), start = vertices.Count;
                var origin = r.point+r.outward*offset+Vector3.up*top;
                Vector3 axis = Quaternion.AngleAxis(Range(-39,39),Vector3.up)*r.outward;
                Vector3 side = Vector3.Cross(axis,Vector3.up);
                var lean = axis*Range(-.32f,.16f)*radius+side*Range(-.26f,.26f)*span;
                var tone = Color.Lerp(stone,accent,Range(.015f,.32f))*Range(.62f,1.17f);
                var phase = Range(0,6.28f);
                for (int i=0; i<n; i++)
                {
                    float angle = phase+(i+Range(-.19f,.19f))*2*Mathf.PI/n;
                    float x = Mathf.Cos(angle), z = Mathf.Sin(angle);
                    Vector3 delta = axis*(radius*x)+side*(span*z);
                    Add(origin + delta*Range(.64f,.98f) - Vector3.up*(height*Range(.92f,1.16f)),tone*.36f);
                    var ridge = origin + delta*Range(.88f,1.10f) - Vector3.up*(height*Range(.26f,.48f));
                    var cap = origin + delta*Range(.71f,.94f) + lean - Vector3.up*(height*(.094f+.053f*x+Range(-.02f,.03f)));
                    Add(ridge,tone*Range(.56f,.78f));
                    Add(cap,tone*Range(.72f,.91f));
                    // A distinct normal on the bedding plane leaves a crisp weathered lip.
                    Add(cap,tone*Range(.86f,1.12f));
                }
                int peak = Add(origin+lean,tone*1.05f);
                int basePoint = Add(origin-Vector3.up*height,tone*.28f);
                for (int i=0; i<n; i++)
                {
                    int a = start+i*4, b = start+((i+1)%n)*4;
                    Tri(basePoint,a,b);
                    Tri(a,a+1,b+1); Tri(a,b+1,b);
                    Tri(a+1,a+2,b+2); Tri(a+1,b+2,b+1);
                    Tri(peak,b+3,a+3);
                }
            }
        }
    }
}
