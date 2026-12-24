using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RadioArchipelago.World
{
    /// <summary>Layered palm crowns anchored to the final Coral FBX by bake_coral_palms.py.</summary>
    public sealed class IslandPalmCanopies : IDisposable
    {
        private readonly List<Mesh> batches = new List<Mesh>();
        private readonly List<MeshRenderer> renderers = new List<MeshRenderer>();
        private readonly float range = Application.isMobilePlatform ? 82 : 113;
        private Transform root;
        private Material leaves;

        public IslandPalmCanopies(Transform parent, IslandStageDefinition definition, Material vertexMaterial, Material bark)
        {
            if (definition.FinishTheme != IslandFinishTheme.CoralShore || vertexMaterial == null) return;
            var anchors = Resources.Load<TextAsset>("RadioArchipelago/CoralPalmCrowns");
            if (anchors == null) return;
            byte[] data = anchors.bytes;
            if (data.Length < 4 || (data.Length-4) % 28 != 0) throw new InvalidDataException("Invalid palm sites.");

            var shader = Shader.Find("RadioArchipelago/Island Tree Leaves");
            leaves = shader != null ? new Material(shader) : new Material(vertexMaterial);
            leaves.name = "Palm fronds in the trade winds";
            leaves.hideFlags = HideFlags.DontSave;
            leaves.SetFloat("_Cull", 0);
            leaves.SetColor("_BaseColor", Color.white);
            leaves.SetFloat("_Smoothness", .062f);
            if (shader != null)
            {
                leaves.SetFloat("_WindStrength", .38f);
                leaves.SetFloat("_WindSpeed", 1.78f);
                leaves.SetFloat("_WindScale", 1.64f);
                leaves.SetFloat("_VeinStrength", .53f);
                leaves.SetFloat("_TransmissionStrength", .20f);
            }

            root = new GameObject("Coral palm groves").transform;
            root.SetParent(parent, false);
            var variants = new Mesh[13];
            var group = new List<CombineInstance>(20);
            var trunks = new Trunks();
            var cell = new Vector2Int(int.MinValue, int.MinValue);
            var random = new System.Random(23448);
            using var stream = new MemoryStream(data, false);
            using var reader = new BinaryReader(stream);
            if (reader.ReadInt32() != 2) throw new InvalidDataException("Unsupported palm layout.");
            int vertices = 0;
            try
            {
                while (stream.Position < stream.Length)
                {
                    Vector3 foot = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    float scale = reader.ReadSingle();
                    Vector3 tip = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    var key = new Vector2Int(Mathf.FloorToInt(foot.x / 42), Mathf.FloorToInt(foot.z / 42));
                    int variant = random.Next(variants.Length);
                    if (variants[variant] == null) variants[variant] = new Palm(variant).Build();
                    Mesh mesh = variants[variant];
                    if (group.Count > 0 && (key != cell || vertices + mesh.vertexCount > 60000))
                    {
                        AddGrove(group, trunks, bark);
                        group.Clear();
                        vertices = 0;
                    }
                    cell = key;
                    trunks.Add(foot,tip,scale);
                    vertices += mesh.vertexCount;
                    var yaw = Quaternion.Euler((float)random.NextDouble()*16-8,
                        (float)random.NextDouble()*360, (float)random.NextDouble()*19-9);
                    var stretch = new Vector3(1, .92f + (float)random.NextDouble() * .18f, 1);
                    group.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(tip, yaw, stretch * scale) });
                }
                if (group.Count > 0) AddGrove(group, trunks, bark);
            }
            finally
            {
                foreach (var mesh in variants) Release(mesh);
            }
        }

        private void AddGrove(List<CombineInstance> group, Trunks trunks, Material bark)
        {
            var mesh = new Mesh { name = "Coconut palms", hideFlags = HideFlags.DontSave };
            mesh.CombineMeshes(group.ToArray(), true, true, false);
            AddBatch(mesh, leaves);
            AddBatch(trunks.Finish(), bark);
        }

        private void AddBatch(Mesh mesh, Material material)
        {
            var bounds = mesh.bounds;
            bounds.Expand(1.15f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
            batches.Add(mesh);
            var patch = new GameObject("Palm grove " + batches.Count, typeof(MeshFilter), typeof(MeshRenderer));
            patch.transform.SetParent(root, false);
            patch.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = patch.GetComponent<MeshRenderer>();
            renderers.Add(renderer);
            renderer.sharedMaterial = material;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.shadowCastingMode = ShadowCastingMode.On;
        }

        public void Tick(Vector3 observer)
        {
            foreach (var renderer in renderers)
            {
                bool visible = renderer.bounds.SqrDistance(observer) < range * range;
                if (visible != renderer.enabled) renderer.enabled = visible;
            }
        }

        public void Dispose()
        {
            if (root != null)
            {
                root.gameObject.SetActive(false);
                Release(root.gameObject);
                root = null;
            }
            foreach (var mesh in batches) Release(mesh);
            batches.Clear();
            Release(leaves);
            leaves = null;
        }

        private static void Release(Object item)
        {
            if (item == null) return;
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }

        private sealed class Trunks
        {
            private readonly List<Vector3> points = new List<Vector3>();
            private readonly List<Color32> colours = new List<Color32>();
            private readonly List<int> indices = new List<int>();

            public void Add(Vector3 root, Vector3 crown, float scale)
            {
                // Lean toward open light, rising upright again at the crown.
                Vector3 delta = crown-root;
                Vector3 lean = new Vector3(delta.x,0,delta.z);
                int rings = Mathf.CeilToInt(delta.y/.48f);
                float seed = root.x*3.47f+root.z;
                float thickness = Mathf.Clamp(.143f*scale,.205f,.36f);
                const int sides = 10;
                int previous = -1;
                for (int row=0; row<=rings*2; row++)
                {
                    float t = (row/2+(row%2)*.79f)/rings;
                    Vector3 centre = root+delta*t+lean*(t*(1-t));
                    if (row==0) centre.y-=.49f;
                    float flare = Mathf.Pow(1-t,12);
                    float radius = thickness*(1.05f-.49f*t+.52f*flare+.20f*Mathf.Pow(t,14));
                    radius *= row%2==0 ? 1 : 1.095f;
                    float light = (row%2==0 ? .59f : 1.07f)*(.94f+.14f*Mathf.Sin(seed+row*1.7f));
                    Color colour = Color.Lerp(new Color(.159f,.099f,.064f),
                        new Color(.422f,.291f,.168f), .36f+.31f*Mathf.Sin(seed+t*7))*light;
                    if (t>.87f) colour = Color.Lerp(colour,new Color(.162f,.202f,.049f), (t-.87f)*6.5f);
                    int start = points.Count;
                    for (int k=0; k<sides; k++)
                    {
                        float angle = Mathf.PI*2*k/sides;
                        float r = radius*(1+.058f*Mathf.Cos(3*angle+t*14+seed));
                        points.Add(centre+new Vector3(Mathf.Cos(angle)*r, .047f*Mathf.Cos(angle*2+seed+row*.27f),
                            Mathf.Sin(angle)*r));
                        colours.Add(colour*(.85f+.22f*Mathf.Sin(4*angle+seed+t*8)));
                        if (previous<0) continue;
                        int n=(k+1)%sides;
                        indices.Add(previous+k); indices.Add(start+k); indices.Add(start+n);
                        indices.Add(previous+k); indices.Add(start+n); indices.Add(previous+n);
                    }
                    previous=start;
                }
            }

            public Mesh Finish()
            {
                var mesh = new Mesh {name="Bowed palm trunks",hideFlags=HideFlags.DontSave};
                mesh.SetVertices(points); mesh.SetColors(colours); mesh.SetTriangles(indices,0);
                mesh.RecalculateNormals();
                points.Clear(); colours.Clear(); indices.Clear();
                return mesh;
            }
        }

        private sealed class Palm
        {
            private readonly System.Random random;
            private readonly List<Vector3> vertices = new List<Vector3>(1450);
            private readonly List<Color32> colors = new List<Color32>(1450);
            private readonly List<Vector2> uv = new List<Vector2>(1450);
            private readonly List<int> indices = new List<int>(4500);
            private readonly Color shade, middle, sun;
            private const float GoldenAngle = 2.399963f;

            internal Palm(int variant)
            {
                random = new System.Random(4916 + variant * 47);
                shade = new Color(.006f, .054f, .032f);
                middle = Color.Lerp(new Color(.009f, .158f, .078f), new Color(.062f, .252f, .029f), Rand(0, 1));
                sun = Color.Lerp(new Color(.126f, .382f, .039f), new Color(.35f, .51f, .063f), Rand(0, 1));
            }

            private float Rand(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());

            internal Mesh Build()
            {
                int outer = random.Next(8, 12);
                int inner = random.Next(5, 9);
                for (int i = 0; i < outer; i++)
                    Frond(i * Mathf.PI * 2 / outer, Rand(2.04f, 2.96f), Rand(.47f, .72f),
                        Rand(.47f, .84f), Rand(-1.57f, -.54f), Color.Lerp(shade, middle, Rand(.26f, .88f)), 16);
                for (int i = 0; i < inner; i++)
                    Frond(.36f + i * Mathf.PI * 2 / inner, Rand(1.83f, 2.66f), Rand(.41f, .73f),
                        Rand(.82f, 1.36f), Rand(-.31f, .89f), Color.Lerp(middle, sun, Rand(.05f, .42f)), 14);
                for (int i = 0; i < 3; i++)
                    Frond(i * GoldenAngle, Rand(.68f, 1.36f), Rand(.22f, .36f), Rand(.21f, .52f),
                        Rand(1.03f, 1.92f), Color.Lerp(middle, sun, Rand(.42f, .91f)), 10);
                for (int i = 0; i < 5; i++)
                    Coconut(i * GoldenAngle, Rand(.151f, .209f), Rand(-.42f, -.18f));
                var mesh = new Mesh { name = "Palm silhouette", hideFlags = HideFlags.DontSave };
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
                return mesh;
            }

            // The broad folded blade stays continuous along the spine. Paired, separated outer
            // leaflets lean towards the tip, leaving triangular slits that read against the sky.
            private void Frond(float angle, float length, float width, float arch, float droop, Color tint, int steps)
            {
                float yaw = angle + Rand(-.17f, .17f);
                var along = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));
                var across = Vector3.Cross(Vector3.up, along);
                float lean = Rand(-.52f, .52f);
                float twist = Rand(-.44f, .44f);
                float ripple = Rand(0,6.28f);
                int previous = 0;
                for (int i = 0; i <= steps; i++)
                {
                    float t = (float)i / steps;
                    float curve = Mathf.Sin(t * Mathf.PI);
                    float radius = width * (.035f + .965f * Mathf.Sqrt(Mathf.Max(0, curve))) * (1.17f - .42f * t);
                    Vector3 mid = along * (length * t) + across * (t * t * lean)
                        + Vector3.up * (arch * curve + droop * t * t + Mathf.Sin(t*9+ripple)*curve*.066f);
                    Vector3 lateral = across + Vector3.up * (twist * t);
                    Color green = Color.Lerp(shade, tint, Mathf.SmoothStep(0, 1, t * 2.6f));
                    green = Color.Lerp(green, sun, t * t * .34f);
                    int row = vertices.Count;
                    Vector3 off = lateral * (radius * .105f);
                    Point(mid - off, green * .81f, .26f, t);
                    Point(mid + Vector3.up * (.08f * radius), Color.Lerp(green, sun, .24f), .5f, t);
                    Point(mid + off, green, .74f, t);
                    if (i > 0)
                    {
                        for (int k = 0; k < 2; k++)
                        {
                            Triangle(previous + k, row + k, previous + k + 1);
                            Triangle(row + k, row + k + 1, previous + k + 1);
                        }
                        float sweep = radius * Rand(.48f, .86f);
                        for (int sign = -1; sign <= 1; sign += 2)
                        {
                            int a = previous + 1 + sign, b = row + 1 + sign;
                            float reach = Mathf.Max(radius,.063f) * Rand(.82f, 1.16f);
                            Vector3 blade = across * (sign * reach) + along * sweep +
                                Vector3.up * (reach * (-.72f + sign * twist * t));
                            Vector3 midBlade = Vector3.Lerp(mid, vertices[previous + 1], Rand(.54f, .82f));
                            float u = sign == 1 ? 1 : 0;
                            Color edge = Color.Lerp(green, sun, Rand(.025f, .22f));
                            Vector3 curveUp = Vector3.up*(reach*.106f);
                            int left = Point(midBlade + blade*.51f+curveUp,green*.65f,u,t-.62f/steps);
                            int right = Point(Vector3.Lerp(mid,midBlade,.16f)+blade*.47f+curveUp,edge,u,t);
                            int end = Point(Vector3.Lerp(mid,midBlade,.36f)+blade,edge*.74f,u,Mathf.Min(1,t+.11f));
                            if (sign > 0)
                            {
                                Triangle(a,b,left);
                                Triangle(left,b,right);
                                Triangle(left,right,end);
                            }
                            else
                            {
                                Triangle(a,left,b);
                                Triangle(left,right,b);
                                Triangle(left,end,right);
                            }
                        }
                    }
                    previous = row;
                }
            }

            private void Coconut(float angle, float radius, float height)
            {
                var center = new Vector3(Mathf.Cos(angle) * .287f, height, Mathf.Sin(angle) * .287f);
                Color husk = Color.Lerp(new Color(.339f, .102f, .015f), new Color(.832f, .432f, .066f), Rand(0, 1));
                const int segments = 7;
                for (int band = 0; band <= 4; band++)
                {
                    float latitude = Mathf.PI * (.012f + .244f * band);
                    float y = Mathf.Cos(latitude);
                    float ring = Mathf.Sin(latitude);
                    for (int i = 0; i < segments; i++)
                    {
                        float lon = i * Mathf.PI * 2 / segments;
                        Vector3 point = new Vector3(Mathf.Cos(lon) * ring, y * 1.22f, Mathf.Sin(lon) * ring);
                        int current = Point(center + point * radius, husk * (.82f - .18f * y), .24f, 0);
                        if (band == 0) continue;
                        int next = i == segments - 1 ? current - i : current + 1;
                        Triangle(current - segments, next - segments, current);
                        Triangle(next - segments, next, current);
                    }
                }
            }

            private int Point(Vector3 position, Color color, float across, float weight)
            {
                color.a = weight;
                colors.Add(color);
                uv.Add(new Vector2(across, weight));
                vertices.Add(position);
                return vertices.Count - 1;
            }

            private void Triangle(int a, int b, int c)
            {
                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
            }
        }
    }
}
