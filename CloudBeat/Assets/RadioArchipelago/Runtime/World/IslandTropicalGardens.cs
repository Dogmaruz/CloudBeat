using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RadioArchipelago.World
{
    /// <summary>
    /// Coral's low canopy. Roots follow the actual terrain and shoreline from
    /// bake_coral_understory.py. Wind and vein detail share the tree shader.
    /// </summary>
    public sealed class IslandTropicalGardens : IDisposable
    {
        private enum Species { Banana, Philodendron, Fern, Heliconia, Bromeliad }
        private const int Variations = 5;
        private readonly GameObject root;
        private readonly Material material;
        private readonly List<MeshRenderer> batches = new();
        private readonly float range = Application.isMobilePlatform ? 48 : 68;

        private static IEnumerable<(Vector3 p, float scale, Species species)> ReadSites(IslandRoute route)
        {
            var sites = Resources.Load<TextAsset>("RadioArchipelago/CoralUndergrowth");
            if (!sites) throw new InvalidDataException("Missing Coral undergrowth");
            using var stream = new MemoryStream(sites.bytes, false);
            using var reader = new BinaryReader(stream);
            if (reader.ReadInt32() != 1 || Mathf.Abs(reader.ReadSingle() - route.Length) > .05f)
                throw new InvalidDataException("Coral undergrowth is for a different route");
            int count = reader.ReadInt32();
            if (count < 1 || stream.Length != 12 + count * 17L) throw new InvalidDataException("Invalid plant sites");
            for (int i = 0; i < count; i++)
            {
                var point = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                yield return (point, reader.ReadSingle(), (Species)reader.ReadByte());
            }
        }

        // The extra channel in the existing shade map gives each grove a
        // soft, continuous skirt of greener ground between neighbouring roots.
        internal static void StampRoots(IslandRoute route, Action<float, float, float, int, int> stamp, bool green)
        {
            foreach (var (p, scale, species) in ReadSites(route))
            {
                float radius = scale * (species switch
                {
                    Species.Banana => 1.58f,
                    Species.Philodendron => 1.28f,
                    Species.Bromeliad => .73f,
                    _ => .96f
                });
                stamp(p.x, p.z, radius, 237, 0);
                if (green) stamp(p.x, p.z, radius * 2.26f + 1.13f, 233, 1);
            }
        }

        public IslandTropicalGardens(Transform parent, IslandStageDefinition definition, IslandRoute route,
            Material naturalColours)
        {
            if (definition.FinishTheme != IslandFinishTheme.CoralShore) return;
            root = new GameObject("Coral tropical gardens");
            root.transform.SetParent(parent, false);
            var shader = Shader.Find("RadioArchipelago/Island Tree Leaves");
            material = shader ? new Material(shader) : new Material(naturalColours);
            material.name = "Trade wind gardens";
            material.hideFlags = HideFlags.DontSave;
            material.SetFloat("_Cull", (int)CullMode.Off);
            material.SetFloat("_Smoothness", .17f);
            if (shader)
            {
                material.SetFloat("_WindStrength", .112f);
                material.SetFloat("_WindSpeed", 1.77f);
                material.SetFloat("_VeinStrength", .85f);
                material.SetFloat("_TransmissionStrength", .24f);
            }

            var random = new System.Random(80147);
            var templates = new Mesh[5 * Variations];
            var instances = new List<CombineInstance>(90);
            int vertices = 0;
            var cell = new Vector2Int(int.MinValue, int.MinValue);
            try
            {
                foreach (var (p, scale, species) in ReadSites(route))
                {
                    int key = (int)species * Variations + random.Next(Variations);
                    if (templates[key] == null) templates[key] = new Sculpture(key).Create(species);
                    var plant = templates[key];
                    var next = new Vector2Int(Mathf.FloorToInt(p.x / 24), Mathf.FloorToInt(p.z / 24));
                    if (instances.Count > 0 && (next != cell || vertices + plant.vertexCount > 61000))
                    {
                        AddGrove(instances);
                        instances.Clear();
                        vertices = 0;
                    }
                    cell = next;
                    var yaw = Quaternion.Euler(0, (float)random.NextDouble() * 360, 0);
                    var size = new Vector3(scale, scale * (.85f + (float)random.NextDouble() * .28f), scale);
                    instances.Add(new CombineInstance
                    {
                        mesh = plant, transform = Matrix4x4.TRS(p - Vector3.up * .065f, yaw, size)
                    });
                    vertices += plant.vertexCount;
                }
                if (instances.Count > 0) AddGrove(instances);
            }
            catch
            {
                Dispose();
                throw;
            }
            finally
            {
                foreach (var mesh in templates) Release(mesh);
            }
        }

        private void AddGrove(List<CombineInstance> group)
        {
            var mesh = new Mesh { name = "Oasis undergrowth", hideFlags = HideFlags.DontSave };
            mesh.CombineMeshes(group.ToArray(), true, true, false);
            var bounds = mesh.bounds;
            bounds.Expand(.32f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(!Application.isEditor);
            var grove = new GameObject("Bromeliads and broad leaves", typeof(MeshFilter), typeof(MeshRenderer));
            grove.transform.SetParent(root.transform, false);
            grove.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = grove.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            batches.Add(renderer);
        }

        public void Tick(Vector3 observer)
        {
            foreach (var batch in batches)
            {
                bool near = batch.bounds.SqrDistance(observer) < range * range;
                if (near != batch.enabled) batch.enabled = near;
            }
        }

        public void Dispose()
        {
            if (!root) return;
            root.SetActive(false);
            foreach (var batch in batches) Release(batch.GetComponent<MeshFilter>().sharedMesh);
            batches.Clear();
            Release(root);
            Release(material);
        }

        private static void Release(Object item)
        {
            if (!item) return;
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }

        private sealed class Sculpture
        {
            private static readonly Vector3 Up = Vector3.up;
            private static readonly Color Jade = new(.009f, .17f, .075f);
            private static readonly Color Sap = new(.18f, .54f, .038f);
            private static readonly Color Gold = new(1, .57f, .022f);
            private static readonly Color Scarlet = new(.88f, .052f, .012f);
            private static readonly Color Guava = new(.86f, .015f, .129f);
            private const float GoldenAngle = 2.399963f;
            private readonly System.Random random;
            private readonly List<Vector3> pos = new(256);
            private readonly List<Color32> colour = new(256);
            private readonly List<Vector2> uv = new(256);
            private readonly List<int> triangles = new(768);
            private readonly float tone;

            public Sculpture(int key)
            {
                random = new System.Random(7731 + key * 273);
                tone = Range(.78f, 1.11f);
            }

            public Mesh Create(Species species)
            {
                switch (species)
                {
                    case Species.Banana: BroadLeaves(false); break;
                    case Species.Philodendron: BroadLeaves(true); break;
                    case Species.Fern: Fern(); break;
                    case Species.Heliconia: Heliconia(); break;
                    case Species.Bromeliad: Bromeliad(); break;
                }
                var mesh = new Mesh { name = species.ToString(), hideFlags = HideFlags.DontSave };
                mesh.SetVertices(pos);
                mesh.SetColors(colour);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                return mesh;
            }

            private float Range(float lo, float hi) => Mathf.Lerp(lo, hi, (float)random.NextDouble());
            private static Vector3 Out(float angle) => new(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            private int Point(Vector3 p, Color c, float across, float along, float bend)
            {
                int i = pos.Count;
                pos.Add(p);
                c.a = bend;
                colour.Add(c);
                uv.Add(new Vector2(across, along));
                return i;
            }

            private void Tri(int a, int b, int c)
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
            }

            private void Strip(int a, int b, int columns)
            {
                for (int i = 0; i < columns - 1; i++)
                {
                    Tri(a+i, b+i, b+i+1);
                    Tri(a+i, b+i+1, a+i+1);
                }
            }

            // A triangular stem whose top shares the blade's wind weight.
            private void Stem(Vector3 p, Vector3 q, float radius, Color c, float low, float high)
            {
                int start = pos.Count;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 delta = Out(i * Mathf.PI * 2 / 3) * radius;
                    Point(p + delta, c * .38f, 0, 0, low);
                    Point(q + delta * .67f, c, .52f, 1, high);
                }
                for (int i = 0; i < 3; i++)
                    Strip(start + i * 2, start + (i + 1) % 3 * 2, 2);
            }

            // A rising petiole opens into a folded blade. The torn outer edges
            // of a banana and the paired, deep sinuses of a philodendron are
            // actual silhouettes, not opacity maps.
            private void BroadLeaves(bool split)
            {
                int count = split ? 5 : 6;
                for (int j = 0; j < count; j++)
                {
                    float age = j / (count - 1f);
                    Vector3 axis = Out(j * GoldenAngle + Range(-.28f, .28f));
                    Vector3 side = Vector3.Cross(Up, axis);
                    float spread = (split ? 1.04f : 1.46f) * Range(.80f, 1.05f) * (1 - age*.58f);
                    float crown = (split ? .56f : .91f) + age * (split ? .53f : .82f);
                    float rise = split ? -.20f + age*.54f : -.22f + age*1.1f;
                    float width = (split ? .39f : .34f) * Range(.79f, 1.08f) * (1 - age*.26f);
                    Vector3 shoulder = Up*crown + axis*(spread*.23f);
                    Color leaf = Color.Lerp(Jade, Sap, (split ? .08f : .21f) + age*.46f) * tone;
                    Stem(Vector3.zero, shoulder, split ? .029f : .046f, leaf, 0, .35f);
                    float tilt = Range(-.49f, .49f);
                    float arc = Range(-.16f, .16f);
                    int rows = split ? 9 : 7;
                    int cut = random.Next(2, 5);
                    for (int i = 0; i <= rows; i++)
                    {
                        float t = (float)i / rows;
                        float bend = .35f + .65f*t;
                        float curve = Mathf.Sin(t*Mathf.PI);
                        Vector3 mid = shoulder + axis*(t*spread*.77f) + side*(arc*t*t)
                                    + Up*(rise*t + curve*(split ? .20f : .42f));
                        float profile = split ? Mathf.Sqrt(1-t*t) * Mathf.Min(1, .45f+4*t)
                                              : Mathf.Pow(Mathf.Max(0, curve), .56f);
                        Color c = leaf * (.63f + .50f*t);
                        int idx = pos.Count;
                        for (int s = -1; s <= 1; s++)
                        {
                            float amount = .012f + profile*width;
                            if (s != 0 && i < rows)
                            {
                                if (split && i >= 2 && i % 2 == 0) amount *= Range(.25f, .49f);
                                if (!split && i == cut && s == (j % 2 == 0 ? 1 : -1)) amount *= .34f;
                            }
                            float swept = split && i < 2 ? -.125f : .07f;
                            Vector3 tip = mid + side*(amount*s) + Up*(s*tilt*amount);
                            if (s != 0) tip += (axis*swept + Up*.072f) * profile;
                            Point(tip, s == 0 ? c*1.18f : c, .5f+.5f*s, t, bend);
                        }
                        if (i > 0) Strip(idx-3, idx, 3);
                    }
                }
            }

            private void Fern()
            {
                for (int j = 0; j < 5; j++)
                {
                    Vector3 axis = Out(j*GoldenAngle + Range(-.32f, .32f));
                    Vector3 side = Vector3.Cross(Up, axis);
                    float span = Range(.64f, .94f);
                    float rise = Range(.18f, .71f);
                    Color c = Color.Lerp(Jade, Sap, Range(.33f, .74f)) * tone;
                    int last = -1;
                    for (int i = 0; i <= 6; i++)
                    {
                        float t = i/6f;
                        Vector3 mid = axis*(span*t) + Up*(t*rise + .35f*Mathf.Sin(t*Mathf.PI));
                        int stem = Point(mid-side*.014f, c, .43f, t, t);
                        Point(mid+side*.014f, c, .57f, t, t);
                        if (last >= 0) Strip(last, stem, 2);
                        if (i > 1)
                        {
                            float width = .20f * Mathf.Sin((t-.15f)*Mathf.PI);
                            for (int s = -1; s <= 1; s += 2)
                            {
                                Vector3 end = mid + side*(s*width) + axis*.105f;
                                int start = last + (s > 0 ? 1 : 0);
                                int edge = Point(end - axis*.075f + Up*.033f, c*.87f, .1f, .52f, t);
                                Point(end + side*(s*.035f), c*1.15f, 1, 1, t);
                                Tri(start, edge, edge+1);
                                Tri(start, edge+1, stem+(s > 0 ? 1 : 0));
                            }
                        }
                        last = stem;
                    }
                }
            }

            // Folded, tapered leaves also form the cups of the inflorescences.
            private void Lance(Vector3 basePoint, Vector3 axis, float span, float rise, float arc, float width,
                Color start, Color tip, float windBase, float windTip)
            {
                Vector3 side = Vector3.Cross(Up, axis);
                int startIndex = pos.Count;
                for (int i = 0; i <= 3; i++)
                {
                    float t = i/3f;
                    Vector3 mid = basePoint + axis*(span*t) + Up*(t*rise + Mathf.Sin(t*Mathf.PI)*arc);
                    float w = width * (i == 0 ? .19f : i == 1 ? 1 : i == 2 ? .74f : .026f);
                    float weight = Mathf.Lerp(windBase, windTip, t);
                    Color c = Color.Lerp(start, tip, t);
                    Point(mid-side*w + Up*(w*.43f), c, 0, t, weight);
                    Point(mid, c*1.08f, .5f, t, weight);
                    Point(mid+side*w + Up*(w*.37f), c*.87f, 1, t, weight);
                    if (i > 0) Strip(startIndex+(i-1)*3, startIndex+i*3, 3);
                }
            }

            private void Heliconia()
            {
                Color leaf = Color.Lerp(Jade, Sap, .39f) * tone;
                for (int i = 0; i < 5; i++)
                    Lance(Vector3.zero, Out(i*GoldenAngle), Range(.48f, .87f), Range(.36f, 1.07f),
                        .28f, Range(.115f, .19f), leaf*.34f, leaf*1.28f, 0, .85f);
                Vector3 axis = Out(Range(0, 6.28f));
                float h = Range(1.34f, 1.65f);
                Stem(Vector3.zero, Up*h, .027f, Sap, 0, .66f);
                Color bract = Color.Lerp(Scarlet, Guava, Range(0, .45f));
                for (int i = 0; i < 5; i++)
                {
                    float t = i * .25f;
                    float y = h-.44f + t*.44f;
                    Vector3 direction = axis * (i%2 == 0 ? 1 : -1);
                    Lance(Up*y, direction, .32f-t*.20f, .19f, -.035f, .083f-t*.035f,
                        bract, Gold, .66f*y/h, .73f);
                }
            }

            private void Bromeliad()
            {
                Color c = Color.Lerp(Jade, Sap, Range(.17f, .57f)) * tone;
                Color bloom = Color.Lerp(Scarlet, Guava, Range(.04f, .92f));
                for (int i = 0; i < 11; i++)
                {
                    float t = i*.1f;
                    bool centre = i > 6;
                    Lance(Vector3.zero, Out(i*GoldenAngle), .69f-.57f*t, .19f+t*.51f,
                        centre ? .028f : .18f, .14f-.066f*t,
                        centre ? bloom*.43f : c*.24f, centre ? bloom : c*1.16f, 0, .55f);
                }
                Lance(Up*.29f, Out(.42f), .04f, .46f, .01f, .052f, Scarlet, Gold, .18f, .55f);
            }
        }
    }
}
