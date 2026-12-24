using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RadioArchipelago.World
{
    /// <summary>Route-bound meadow plants and shoreline transitions at the final pickups.</summary>
    [DisallowMultipleComponent]
    public sealed partial class IslandFinishGlade : MonoBehaviour
    {
        private const float FlatHalfWidth = 4.5f;
        private readonly List<Mesh> meshes = new List<Mesh>(4);
        private Transform generatedRoot;
        private IslandGroundFinishPath path;

        public bool IsConfigured => generatedRoot != null;
        public float Length { get; private set; }
        public float Width { get; private set; }
        public float GroundHeight { get; private set; }
        public float ClearHalfWidth => FlatHalfWidth;
        public float Depth { get; private set; }
        public int GeneratedTriangleCount { get; private set; }
        public int GeneratedRendererCount { get; private set; }
        public int CornflowerCount { get; private set; }
        public int DaisyCount { get; private set; }
        public int DandelionCount { get; private set; }
        public int LowCorridorFlowerCount { get; private set; }
        public float MaxCorridorPlantHeight { get; private set; }
        public IReadOnlyList<Mesh> OwnedMeshes => meshes;
        public Transform GeneratedRoot => generatedRoot;

        // Ground is in world space. Keep the existing island surface wherever it
        // covers the collection route. All meshes borrow the island materials.
        public void Configure(Vector3 anchor, Vector3 forward, float groundHeight,
            float length, float width, Material ground, Material cliffs, Material grass,
            Material flowers, int seed, IslandFinishTheme theme = IslandFinishTheme.EmeraldMeadow,
            Material accent = null, IslandGroundFinishPath path = null)
        {
            if (!Finite(anchor) || !Finite(forward) || !Finite(groundHeight) ||
                !Finite(length) || !Finite(width) || length <= 0)
                throw new ArgumentException("Finish glade dimensions and frame must be finite.");
            forward.y = 0;
            if (forward.sqrMagnitude < .0001f) throw new ArgumentException("Finish glade needs a horizontal heading.");
            if (ground == null || cliffs == null || grass == null || flowers == null)
                throw new ArgumentNullException(nameof(ground), "Finish glade needs four borrowed island materials.");
            if (!Enum.IsDefined(typeof(IslandFinishTheme),theme)) throw new ArgumentOutOfRangeException(nameof(theme));
            Dispose();
            Theme = theme;
            Length = Mathf.Clamp(length, 4, 120);
            Width = Mathf.Clamp(width, 12, 32);
            GroundHeight = groundHeight;
            this.path = path;
            var random = new System.Random(seed + 83 * (int)theme);
            generatedRoot = new GameObject(theme + " / wildflowers").transform;
            generatedRoot.SetParent(transform, false);
            generatedRoot.SetPositionAndRotation(new Vector3(anchor.x, groundHeight, anchor.z),
                Quaternion.LookRotation(forward.normalized, Vector3.up));
            if (path != null && (theme == IslandFinishTheme.EmeraldMeadow ||
                theme == IslandFinishTheme.Firebloom || theme == IslandFinishTheme.CoralShore))
                AddMesh("Island shoreline", ExtendShore(), new[] {ground});
            var blades = new MeshData(1);
            var blooms = new MeshData(1);
            BuildWildflowers(blades, blooms, random);
            if (blades.Vertices.Count > 0) AddMesh("Meadow grass", blades, new[] {grass});
            if (blooms.Vertices.Count > 0) AddMesh("Wildflowers", blooms, new[] {flowers});
            BuildButterflies(flowers);
        }

        // Sample along the curved route, including the first island's hairpin.
        // Generated meshes are children of the landing frame.
        private Vector3 GroundPoint(float x, float z)
        {
            if (path == null) return new Vector3(x,0,z);
            var frame = path.GroundFrame(z);
            Vector3 world = frame.Position + frame.Right*x;
            world.y = GroundHeight;
            if (Theme == IslandFinishTheme.SingingCliffs)
            {
                float u = Mathf.InverseLerp(3.35f, 5.45f, Mathf.Abs(x));
                world.y += .20f*u*u*(3-2*u);
            }
            return generatedRoot.InverseTransformPoint(world);
        }

        public bool CanPlant(float x, float z) => Mathf.Abs(x) < 5.65f &&
            z >= (Theme == IslandFinishTheme.SingingCliffs ? 0 : -3.2f) && z < Length + 2.8f;

        public bool TrySampleGround(Vector3 world, out float height)
        {
            height = GroundHeight;
            if (!IsConfigured) return false;
            if (path == null)
            {
                var p = generatedRoot.InverseTransformPoint(world);
                return Mathf.Abs(p.x) <= FlatHalfWidth && p.z >= -3.5f && p.z <= Length+4;
            }
            float nearest = float.PositiveInfinity;
            for (float z=-3.5f;z<=Length+4;z+=.5f)
            {
                Vector3 v = world-path.GroundFrame(z).Position;
                nearest = Mathf.Min(nearest,v.x*v.x+v.z*v.z);
            }
            return nearest <= FlatHalfWidth*FlatHalfWidth + .08f;
        }

        // Only fill missing ground. Slope the irregular outer margins into the
        // neighbouring rock and riverbed. No vertical rim, steps or end walls.
        private MeshData ExtendShore()
        {
            bool beach = Theme == IslandFinishTheme.CoralShore;
            bool stream = Theme == IslandFinishTheme.Firebloom;
            float begin = beach ? Length - 10 : stream ? -14 : -16;
            const int columns = 41;
            float limit = Length + (stream ? 5 : 12);
            var data = new MeshData(1);
            for (float z=begin;z<=limit;z+=.5f)
            {
                for (int j=0;j<columns;j++)
                {
                    float q = (j-20)/20f;
                    float side = Mathf.Sign(q);
                    float noise = Mathf.PerlinNoise(.14f*z+18, 8+side*2);
                    float radius = stream ? 8.5f + 1.7f*noise : 9.5f + 3.6f*noise;
                    float x = Mathf.Abs(q) <= .6f ? q*10 : side*Mathf.Lerp(6,radius,(Mathf.Abs(q)-.6f)/.4f);
                    float margin = Mathf.InverseLerp(.6f,1,Mathf.Abs(q));
                    float end = Mathf.Max(Mathf.InverseLerp(begin + (beach ? 6 : 7),begin,z),
                        Mathf.InverseLerp(Length+3,limit,z));
                    float edge = Mathf.Clamp01(margin+end);
                    float ripple = Mathf.PerlinNoise(x*.35f+17,z*.23f+31);
                    float y = edge*edge*(stream ? -1.08f+.16f*ripple : -7.5f+.68f*ripple);
                    if (stream) y -= Mathf.SmoothStep(0,.27f,Mathf.InverseLerp(-7,-12,z + 1.35f*Mathf.Cos(x*.52f)));
                    if (beach) y -= .012f;
                    var point = GroundPoint(x,z) + Vector3.up*y;
                    float tint = .17f + .55f*ripple + .24f*noise;
                    Color c = ThemeGround(Color.Lerp(new Color(.29f,.52f,.18f),new Color(.49f,.73f,.23f),tint),tint);
                    c = Color.Lerp(c,ThemeRock(new Color(.37f,.42f,.36f)),edge*edge);
                    int n = data.Vertex(point, Linear(c), new Vector2(x,z));
                    if (j>0 && z>begin) data.Quad(n-columns-1,n-1,n,n-columns,0);
                }
            }
            return data;
        }

        private static void AddPetalRing(MeshData data, Vector3 centre, int petals,
            float radius, float width, float crown, float spin, Color root, Color tip)
        {
            for (int i = 0; i < petals; i++)
            {
                float angle = spin + i * Mathf.PI * 2 / petals;
                Vector3 outward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                AddPetal(data, centre + outward * radius * .11f, outward,
                    radius * (.89f + .045f * Mathf.Sin(i * 2.7f)), width, crown, root, tip);
            }
        }

        /// <summary>A closed, gently cupped petal, with a curved crown and shaded underside.</summary>
        private static void AddPetal(MeshData data, Vector3 root, Vector3 direction,
            float length, float width, float crown, Color baseColor, Color tipColor)
        {
            Vector3 side = Vector3.Cross(Vector3.up, direction).normalized;
            Vector3 normal = Vector3.Cross(direction, side).normalized;
            int first = data.Vertices.Count;
            data.Vertex(root, baseColor, new Vector2(.5f, 0));
            data.Vertex(root + direction * length * .36f + side * width * .74f + normal * crown * .22f,
                tipColor, new Vector2(0, .36f));
            data.Vertex(root + direction * length * .76f + side * width + normal * crown * .68f,
                tipColor, new Vector2(0, .76f));
            data.Vertex(root + direction * length + normal * crown,
                tipColor, new Vector2(.5f, 1));
            data.Vertex(root + direction * length * .76f - side * width + normal * crown * .68f,
                tipColor, new Vector2(1, .76f));
            data.Vertex(root + direction * length * .36f - side * width * .74f + normal * crown * .22f,
                tipColor, new Vector2(1, .36f));
            int ridge = data.Vertex(root + direction * length * .50f + normal * (crown * .80f + width * .18f),
                tipColor, new Vector2(.5f, .5f));
            Color underside = Color.Lerp(baseColor, tipColor, .35f);
            int bottom = data.Vertex(root + direction * length * .49f - normal * width * .08f,
                underside, new Vector2(.5f, .5f));
            for (int i = 0; i < 6; i++)
            {
                int a = first + i, b = first + (i + 1) % 6;
                data.Triangle(ridge, b, a, 0);
                data.Triangle(bottom, a, b, 0);
            }
        }

        /// <summary>Small raised flower disc; no billboard or transparent card is used.</summary>
        private static void AddFlowerCentre(MeshData data, Vector3 centre, float radius,
            float height, Color rim, Color crown)
        {
            const int sides = 10;
            int first = data.Vertices.Count;
            for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2 / sides;
                    float r = ring == 0 ? radius : radius * .70f;
                    data.Vertex(centre + new Vector3(Mathf.Cos(a) * r, ring * height * .65f,
                        Mathf.Sin(a) * r), ring == 0 ? rim : crown, new Vector2((float)i / sides, ring));
                }
            int top = data.Vertex(centre + Vector3.up * height, crown, new Vector2(.5f, 1));
            int bottom = data.Vertex(centre - Vector3.up * height * .15f, rim, new Vector2(.5f, 0));
            for (int i = 0; i < sides; i++)
            {
                int a = first + i, b = first + (i + 1) % sides;
                data.Quad(a, a + sides, b + sides, b, 0);
                data.Triangle(top, b + sides, a + sides, 0);
                data.Triangle(bottom, a, b, 0);
            }
        }

        private static void AddStem(MeshData data, Vector3 root, Vector3 tip, float radius, Color color)
        {
            const int sides = 5;
            int first = data.Vertices.Count;
            for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2 / sides;
                    data.Vertex((ring == 0 ? root : tip) + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius * (ring == 0 ? 1 : .6f), color, new Vector2((float)i / sides, ring));
                }
            for (int i = 0; i < sides; i++)
                data.Quad(first + i, first + sides + i, first + sides + (i + 1) % sides, first + (i + 1) % sides, 0);
            for (int i = 1; i < sides - 1; i++)
            {
                data.Triangle(first, first + i, first + i + 1, 0);
                data.Triangle(first + sides, first + sides + i + 1, first + sides + i, 0);
            }
        }

        private void AddMesh(string label, MeshData data, Material[] materials)
        {
            var mesh = new Mesh { name = "Finish glade / " + label, hideFlags = HideFlags.DontSave,
                indexFormat = data.Vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(data.Vertices); mesh.SetColors(data.Colors); mesh.SetUVs(0, data.Uv);
            mesh.subMeshCount = data.Indices.Length;
            for (int i = 0; i < data.Indices.Length; i++)
            { mesh.SetTriangles(data.Indices[i], i); GeneratedTriangleCount += data.Indices[i].Count / 3; }
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); meshes.Add(mesh);
            var node = new GameObject(label); node.layer = gameObject.layer; node.transform.SetParent(generatedRoot, false);
            node.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.AddComponent<MeshRenderer>(); renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.On; renderer.receiveShadows = true;
            GeneratedRendererCount++;
        }

        public void Dispose()
        {
            if (generatedRoot != null) { generatedRoot.gameObject.SetActive(false); Release(generatedRoot.gameObject); }
            generatedRoot = null;
            for (int i = 0; i < meshes.Count; i++) Release(meshes[i]);
            meshes.Clear(); path = null;
            ClearButterflies();
            GeneratedTriangleCount = GeneratedRendererCount = 0;
            CornflowerCount = DaisyCount = DandelionCount = LowCorridorFlowerCount = 0;
            CoralClusterCount = ShellCount = CrystalClusterCount = CrystalCount = AutumnFlowerCount = FallenLeafCount = 0;
            Theme = IslandFinishTheme.EmeraldMeadow;
            MaxCorridorPlantHeight = 0;
            Length = Width = Depth = GroundHeight = 0;
        }

        private void OnDestroy() => Dispose();
        private static void Release(UnityEngine.Object value)
        { if (value == null) return; if (Application.isPlaying) Destroy(value); else DestroyImmediate(value); }
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);
        private static float Range(System.Random random, float low, float high) => low + (high - low) * (float)random.NextDouble();
        private static Color Linear(Color color) => new Color(Gamma(color.r), Gamma(color.g), Gamma(color.b), color.a);
        private static float Gamma(float value) => value <= .04045f ? value / 12.92f : Mathf.Pow((value + .055f) / 1.055f, 2.4f);

        private sealed class MeshData
        {
            internal readonly List<Vector3> Vertices = new List<Vector3>();
            internal readonly List<Color> Colors = new List<Color>();
            internal readonly List<Vector2> Uv = new List<Vector2>();
            internal readonly List<int>[] Indices;
            internal MeshData(int submeshes)
            { Indices = new List<int>[submeshes]; for (int i = 0; i < submeshes; i++) Indices[i] = new List<int>(); }
            internal int Vertex(Vector3 v, Color color, Vector2 uv)
            { int index = Vertices.Count; Vertices.Add(v); Colors.Add(color); Uv.Add(uv); return index; }
            internal void Triangle(int a, int b, int c, int submesh)
            { Indices[submesh].Add(a); Indices[submesh].Add(b); Indices[submesh].Add(c); }
            internal void Quad(int a, int b, int c, int d, int submesh)
            { Triangle(a, b, c, submesh); Triangle(a, c, d, submesh); }
        }
    }
}
