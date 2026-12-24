using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RadioArchipelago.World
{
    /// <summary>
    /// Foam, spindrift and impact spray anchored to measured sections of the welded falls.
    /// Each waterfall is a single batch; the GPU animates its strands and ballistic drops.
    /// </summary>
    public sealed class IslandFallSpray : IDisposable
    {
        private const int SectionBytes = 10 * sizeof(float);
        private static readonly int Clock = Shader.PropertyToID("_SprayClock");
        private readonly List<MeshRenderer> curtains = new List<MeshRenderer>(3);
        private readonly List<Mesh> meshes = new List<Mesh>(3);
        private readonly Material material;
        private readonly GameObject root;
        private float clock;

        public IslandFallSpray(Transform viewRoot, IslandStageDefinition definition)
        {
            // The emerald river has no free-falling reach.
            if (definition.FinishTheme == IslandFinishTheme.EmeraldMeadow) return;
            var data = Resources.Load<TextAsset>("RadioArchipelago/WaterfallSections");
            var shader = Resources.Load<Shader>("RadioArchipelago/WaterfallSpindrift");
            if (data == null || shader == null)
                throw new InvalidOperationException("Missing the island waterfall profiles or spray shader.");

            using var stream = new MemoryStream(data.bytes, false);
            using var reader = new BinaryReader(stream);
            if (reader.ReadInt32() != 1) throw new InvalidDataException("Unsupported waterfall profile.");
            int count = reader.ReadInt32();
            material = new Material(shader) { name = "Aerated water and spray", hideFlags = HideFlags.DontSave };
            material.SetTexture("_Weather", Resources.Load<Texture2D>("RadioArchipelago/WeatherField"));
            root = new GameObject("Whitewater and spindrift");
            root.transform.SetParent(viewRoot, false);
            try
            {
                for (int site = 0; site < count; site++)
                {
                    var theme = (IslandFinishTheme)reader.ReadByte();
                    bool basin = reader.ReadBoolean();
                    int samples = reader.ReadUInt16();
                    if (samples < 3 || samples * SectionBytes > stream.Length - stream.Position)
                        throw new InvalidDataException("Truncated waterfall cross sections.");
                    if (theme != definition.FinishTheme)
                    {
                        stream.Position += samples * SectionBytes;
                        continue;
                    }
                    var rows = new Section[samples];
                    for (int k = 0; k < samples; k++) rows[k] = new Section(reader);
                    var batch = new Batch(rows, basin, site);
                    var mesh = batch.Create();
                    meshes.Add(mesh);
                    var node = new GameObject(basin ? "Plunge pool and shower" : "Crest and drifting water");
                    node.transform.SetParent(root.transform, false);
                    node.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = node.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    renderer.lightProbeUsage = LightProbeUsage.Off;
                    renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                    curtains.Add(renderer);
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Tick(Vector3 observer, float dt)
        {
            if (root == null) return;
            clock += Mathf.Clamp(dt, 0, .1f);
            material.SetFloat(Clock, clock);
            foreach (var curtain in curtains)
            {
                bool near = curtain.bounds.SqrDistance(observer) < 112 * 112;
                if (curtain.enabled != near) curtain.enabled = near;
            }
        }

        public void Dispose()
        {
            if (root != null) root.SetActive(false);
            Release(root);
            foreach (var mesh in meshes) Release(mesh);
            meshes.Clear();
            curtains.Clear();
            Release(material);
        }

        private static void Release(Object item)
        {
            if (item == null) return;
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }

        private readonly struct Section
        {
            public readonly float metres;
            public readonly Vector3 left, centre, right;

            public Section(BinaryReader reader)
            {
                metres = reader.ReadSingle();
                left = ReadPoint(reader);
                centre = ReadPoint(reader);
                right = ReadPoint(reader);
            }

            private static Vector3 ReadPoint(BinaryReader reader)
                => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

            public Vector3 Surface(float u) => Vector3.LerpUnclamped(centre, u < 0 ? left : right, Mathf.Abs(u));
        }

        private enum Mode { Strand, Droplet, Foam, Mist, Ripple, Jet, Bubble }

        private sealed class Batch
        {
            // The airborne curtain has a second face behind the sampled skin.
            // Match thicken() in bake_island_water.py so its spray clears depth.
            private const float CurtainDepth = .54f;
            private readonly List<Vector3> anchors = new List<Vector3>(5400);
            private readonly List<Vector4> motion = new List<Vector4>(5400);
            private readonly List<Vector4> shape = new List<Vector4>(5400);
            private readonly List<Vector2> life = new List<Vector2>(5400);
            private readonly List<int> indices = new List<int>(12000);
            private readonly System.Random random;
            private readonly Section[] rows;
            private readonly bool basin;
            private readonly int crest;
            private readonly float outwardSign;

            public Batch(Section[] samples, bool receivingPool, int seed)
            {
                rows = samples;
                basin = receivingPool;
                random = new System.Random(4637 + seed * 101);
                crest = Array.FindIndex(rows, row => row.metres >= 0);
                if (crest < 0 || crest == rows.Length - 1) throw new InvalidDataException("Waterfall crest missing.");
                outwardSign = Mathf.Sign(Vector3.Dot(Vector3.Cross(Tangent(crest), Across(crest)), Vector3.up));
            }

            private Vector3 Across(int i) => (rows[i].right - rows[i].left).normalized;
            private Vector3 Tangent(int i)
                => (rows[Mathf.Min(i + 1, rows.Length - 1)].centre - rows[Mathf.Max(0, i - 1)].centre).normalized;
            private Vector3 Normal(int i) => Vector3.Cross(Tangent(i), Across(i)).normalized * outwardSign;
            private float Range(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());

            public Mesh Create()
            {
                float width = Vector3.Distance(rows[crest].left, rows[crest].right);
                int filaments = Mathf.Clamp(Mathf.RoundToInt(width * 3.75f), 11, 34);
                for (int n = 0; n < filaments; n++)
                {
                    float u = Mathf.Lerp(-.96f, .96f, (n + Range(.02f, .98f)) / filaments);
                    Strand(u, n % 3 == 0 ? -1 : 1);
                }

                // Separate packets accelerate away from the curtain and dissolve
                // into a fine mist. Do not invent a splash at a free air outlet.
                float end = rows[rows.Length - 1].metres;
                for (int i = crest; i < rows.Length - 1; i++)
                {
                    if (rows[i].metres > end - 4.8f) break;
                    float station = rows[i].metres;
                    bool atLip = station < 3.5f;
                    int drops = atLip ? 4 : 2;
                    for (int j = 0; j < drops; j++)
                    {
                        float side = random.Next(2) == 0 ? -1 : 1;
                        float u = side * (j == 0 ? Range(.82f, .99f) : Range(.02f, .91f));
                        var normal = Normal(i);
                        bool rear = !atLip && (i + j) % 4 == 0;
                        var skin = rows[i].Surface(u);
                        if (rear)
                        {
                            skin -= normal * CurtainDepth;
                            normal = -normal;
                        }
                        var origin = skin + normal * Range(.08f, .27f) + Vector3.up * .09f;
                        var spray = Tangent(i) * Range(2.5f, 4.8f) + normal * Range(.32f, 1.65f)
                            + Across(i) * side * Range(.16f, .88f);
                        if (!atLip) spray.y = -Range(4, 7);
                        Particle(origin, spray, Range(.035f, .105f), Range(.36f, .65f), Mode.Droplet);
                        if (j == 0 || atLip && j == 2)
                        {
                            Particle(origin, spray * .61f, Range(.21f, .55f), Range(.38f, .7f), Mode.Foam);
                            if (i % 3 == 0)
                                Particle(origin, spray * .31f, Range(.52f, 1.16f), Range(.72f, 1.28f), Mode.Mist);
                        }
                    }
                }
                LipBubbles(width);
                if (basin) Impact();
                var mesh = new Mesh { name = "Waterfall spray ribbons", hideFlags = HideFlags.DontSave };
                mesh.SetVertices(anchors);
                mesh.SetUVs(0, shape);
                mesh.SetUVs(1, motion);
                mesh.SetUVs(2, life);
                mesh.SetTriangles(indices, 0);
                var bounds = mesh.bounds;
                bounds.Expand(new Vector3(12, 16, 12));
                mesh.bounds = bounds;
                mesh.UploadMeshData(true);
                return mesh;
            }

            private void Strand(float u, float face)
            {
                float phase = Range(.01f, 1);
                float radius = Range(.065f, .19f);
                float last = rows[rows.Length - 1].metres;
                for (int i = 0; i < rows.Length; i++)
                {
                    var row = rows[i];
                    float s = row.metres;
                    var normal = Normal(i);
                    float roll = Mathf.SmoothStep(0, 1, (s + .25f) * .32f);
                    float waviness = Mathf.Sin(phase * 51 + s * .69f) * .033f;
                    float reach = .25f + .13f * phase;
                    float offset = Mathf.Lerp(.11f, face < 0 ? -CurtainDepth - reach : reach, roll);
                    var center = row.Surface(u + waviness) + normal * offset + Vector3.up * (.055f * (1 - roll));
                    float fade = Mathf.SmoothStep(0, 1, (s + 1.45f) * .69f)
                        * Mathf.SmoothStep(0, 1, (last - s) / (basin ? .35f : 4.3f));
                    float span = radius * (.86f + .23f * Mathf.Cos(s * .92f + phase * 25));
                    var cross = Across(i);
                    int start = anchors.Count;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        anchors.Add(center + cross * (side * span));
                        motion.Add(new Vector4(cross.x, cross.y, cross.z, fade));
                        shape.Add(new Vector4(side, s, phase, (float)Mode.Strand));
                        life.Add(new Vector2(roll, 0));
                    }
                    if (i > 0) Quad(start - 2, start - 1, start + 1, start);
                }
            }

            // Beads detach along the curved lip, with enough initial forward
            // velocity to stay in front of the waterfall instead of inside it.
            private void LipBubbles(float width)
            {
                int count = Mathf.Clamp(Mathf.CeilToInt(width * 12), 28, 94);
                for (int i = 0; i < count; i++)
                {
                    int row = Mathf.Min(crest + i % 4, rows.Length - 1);
                    float u = Range(-.98f, .98f);
                    var origin = rows[row].Surface(u) + Normal(row) * Range(.16f, .39f);
                    var kick = Tangent(row) * Range(2.35f, 4.7f) + Normal(row) * Range(.56f, 1.15f)
                             + Across(row) * (u * .56f);
                    Particle(origin, kick, Range(.052f, .176f), Range(.43f, .81f), Mode.Bubble);
                }
            }

            private void Impact()
            {
                int foot = rows.Length - 1;
                Vector3 side = Across(foot);
                Vector3 normal = Vector3.ProjectOnPlane(Normal(foot), Vector3.up).normalized;
                float width = Vector3.Distance(rows[foot].left, rows[foot].right);
                int count = Mathf.Clamp(Mathf.CeilToInt(width * 39), 132, 248);
                for (int i = 0; i < count; i++)
                {
                    float u = Range(-.97f,.97f);
                    var outward = normal * Range(.51f, 2.42f) + side * (Range(-1.69f,1.69f) + .31f*u);
                    Vector3 center = rows[foot].Surface(u) + Vector3.up * .16f + normal * Range(.07f,.31f);
                    float lift = Range(3.88f, 8.82f);
                    var kick = outward + Vector3.up * lift;
                    Particle(center, kick, Range(.045f, .121f), lift * .202f, Mode.Droplet);
                    if (i % 3 == 0)
                        Particle(center, kick * .48f, Range(.39f, .96f), lift * .134f, Mode.Foam);
                    if (i % 4 == 0)
                    {
                        Jet(center, kick * .86f, Range(.064f, .157f));
                        Particle(center, kick*.58f, Range(.104f,.29f), lift*.118f, Mode.Bubble);
                    }
                    if (i % 5 == 0)
                        Particle(center, kick * .25f, Range(.78f, 1.78f), Range(1.05f, 2.35f), Mode.Mist);
                    if (i % 13 == 0)
                        Particle(center + side * Range(-.3f, .3f), Vector3.zero, Range(.9f, 1.93f), Range(1.1f, 2.1f), Mode.Ripple);
                }
            }

            // A whole ribbon is emitted on one trajectory. All rows carry
            // the same seed and move together, so no frame-time mesh updates.
            private void Jet(Vector3 center, Vector3 velocity, float radius)
            {
                float phase = Range(0, 1);
                float duration = velocity.y * (2f / 9.81f);
                const int segments = 6;
                for (int j = 0; j <= segments; j++)
                {
                    int start = anchors.Count;
                    for (int k = -1; k <= 1; k += 2)
                    {
                        anchors.Add(center);
                        shape.Add(new Vector4(k, j / (float)segments, phase, (float)Mode.Jet));
                        motion.Add(new Vector4(velocity.x, velocity.y, velocity.z, radius));
                        life.Add(new Vector2(duration, 1 / duration));
                    }
                    if (j != 0) Quad(start - 2, start - 1, start + 1, start);
                }
            }

            private void Particle(Vector3 center, Vector3 velocity, float radius, float duration, Mode kind)
            {
                int start = anchors.Count;
                float phase = Range(.003f, .997f);
                for (int i = 0; i < 4; i++)
                {
                    anchors.Add(center);
                    motion.Add(new Vector4(velocity.x, velocity.y, velocity.z, radius));
                    shape.Add(new Vector4(i == 1 || i == 2 ? 1 : -1, i < 2 ? -1 : 1, phase, (float)kind));
                    life.Add(new Vector2(duration, 1 / duration));
                }
                Quad(start, start + 1, start + 2, start + 3);
            }

            private void Quad(int a, int b, int c, int d)
            {
                indices.Add(a); indices.Add(b); indices.Add(c);
                indices.Add(a); indices.Add(c); indices.Add(d);
            }
        }
    }
}
