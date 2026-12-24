using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RadioArchipelago.World
{
    /// <summary>
    /// Planting points are baked from the final island FBXs with bake_route_gardens.py.
    /// Each patch shares the island material. Only nearby patches submit geometry.
    /// </summary>
    public sealed class IslandRouteGardens : IDisposable
    {
        private readonly List<MeshRenderer> patches = new List<MeshRenderer>();
        private readonly List<Mesh> batches = new List<Mesh>();
        private readonly IslandRoute route;
        private readonly float drawDistance = Application.isMobilePlatform ? 48f : 70f;
        private static readonly int ContactMap = Shader.PropertyToID("_RA_GardenShade");
        private static readonly int ContactUV = Shader.PropertyToID("_RA_GardenUV");
        private Texture2D groundShade;
        private Transform root;
        private const int Variations = 4;
        private enum Plant { Flower, Spike, Accent, Foliage, Groundcover }

        public IslandRouteGardens(Transform parent, IslandStageDefinition definition, IslandRoute route,
            Material vertexMaterial)
        {
            this.route = route;
            if (vertexMaterial == null || definition.Prefab == null) return;
            var source = Resources.Load<TextAsset>("RadioArchipelago/" + definition.Prefab.name + "Gardens");
            if (source == null) return;
            using var stream = new MemoryStream(source.bytes, false);
            using var reader = new BinaryReader(stream);
            if (reader.ReadInt32() != 1 || Mathf.Abs(reader.ReadSingle() - route.Length) > .05f) return;
            int count = reader.ReadInt32();
            if (count < 1 || stream.Length != 12 + count * 21L) return;
            root = new GameObject("Island wild gardens").transform;
            root.SetParent(parent, false);
            var templates = new Mesh[5 * Variations];
            var group = new List<CombineInstance>(100);
            var random = new System.Random(2473 + (int)definition.FinishTheme);
            int section = -1;
            int vertices = 0;
            try
            {
                for (int i = 0; i < count; i++)
                {
                    float distance = reader.ReadSingle();
                    var position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    float size = reader.ReadSingle();
                    var kind = (Plant)reader.ReadByte();
                    int variation = random.Next(Variations);
                    int key = (int)kind * Variations + variation;
                    if (templates[key] == null)
                        templates[key] = new Sculpture(definition.FinishTheme, variation).Build(kind);
                    var mesh = templates[key];
                    int interval = Mathf.FloorToInt(distance / 23);
                    if ((interval != section || vertices + mesh.vertexCount > 61500) && group.Count != 0)
                    {
                        Batch(group, vertexMaterial);
                        group.Clear();
                        vertices = 0;
                    }
                    section = interval;
                    vertices += mesh.vertexCount;
                    var frame = route.Evaluate(distance);
                    float arc = kind == Plant.Flower || kind == Plant.Spike ? 78 : 360;
                    float yaw = ((float)random.NextDouble() - .5f) * arc;
                    float stretch = .85f + (float)random.NextDouble() * .28f;
                    group.Add(new CombineInstance
                    {
                        mesh = mesh,
                        transform = Matrix4x4.TRS(position, frame.Rotation * Quaternion.Euler(0, yaw, 0),
                            new Vector3(size, size * stretch, size))
                    });
                }
                if (group.Count > 0) Batch(group, vertexMaterial);
                CreateContactMap(reader, count, definition.FinishTheme == IslandFinishTheme.CoralShore);
            }
            finally
            {
                foreach (var template in templates) Release(template);
            }
            Tick(definition.StartDistance);
        }

        // One texture follows the terrain. R is contact shade, and only the
        // tropical island uses a second channel for the ground under its groves.
        private void CreateContactMap(BinaryReader reader, int count, bool tropical)
        {
            const int resolution = 1024;
            if (!SystemInfo.SupportsTextureFormat(TextureFormat.R8)) return;
            var bounds = batches[0].bounds;
            for (int i = 1; i < batches.Count; i++) bounds.Encapsulate(batches[i].bounds);
            float span = Mathf.Max(bounds.size.x, bounds.size.z) + 6;
            float density = resolution / span;
            Vector3 offset = new Vector3(.5f, 0, .5f) - bounds.center / span;
            bool green = tropical && SystemInfo.SupportsTextureFormat(TextureFormat.RG16);
            int channels = green ? 2 : 1;
            var format = green ? TextureFormat.RG16 : TextureFormat.R8;
            groundShade = new Texture2D(resolution, resolution, format, true, true)
            {
                name = "Wild garden contact shade",
                hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = groundShade.GetPixelData<byte>(0);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = 0;
            reader.BaseStream.Position = 12;
            for (int i = 0; i < count; i++)
            {
                reader.ReadSingle(); // route distance
                float x = reader.ReadSingle();
                reader.ReadSingle(); // ground Y
                float z = reader.ReadSingle();
                float size = reader.ReadSingle();
                var kind = (Plant)reader.ReadByte();
                float width = kind switch
                {
                    Plant.Foliage => .86f,
                    Plant.Accent => .80f,
                    Plant.Groundcover => .34f,
                    _ => .71f
                };
                Stamp(x, z, width * size, kind == Plant.Groundcover ? 140 : 248, 0);
            }
            if (tropical) IslandTropicalGardens.StampRoots(route, Stamp, green);

            void Stamp(float x, float z, float size, int opacity, int channel)
            {
                float cx = (x / span + offset.x) * resolution - .5f;
                float cz = (z / span + offset.z) * resolution - .5f;
                float radius = Mathf.Max(1.45f, density * size);
                int minX = Mathf.Max(0, Mathf.FloorToInt(cx - radius));
                int maxX = Mathf.Min(resolution - 1, Mathf.CeilToInt(cx + radius));
                int minZ = Mathf.Max(0, Mathf.FloorToInt(cz - radius));
                int maxZ = Mathf.Min(resolution - 1, Mathf.CeilToInt(cz + radius));
                for (int v = minZ; v <= maxZ; v++)
                for (int u = minX; u <= maxX; u++)
                {
                    float dx = u - cx, dz = v - cz;
                    float weight = Mathf.Max(0, 1 - (dx * dx + dz * dz) / (radius * radius));
                    int pixel = (v * resolution + u) * channels + channel;
                    pixels[pixel] = (byte)Mathf.Max(pixels[pixel], opacity * weight * weight);
                }
            }
            groundShade.Apply(true, true);
            Shader.SetGlobalTexture(ContactMap, groundShade);
            Shader.SetGlobalVector(ContactUV, new Vector4(1 / span, 1 / span, offset.x, offset.z));
        }

        private void Batch(List<CombineInstance> group, Material material)
        {
            var mesh = new Mesh { name = "Wild garden patch", hideFlags = HideFlags.DontSave };
            mesh.CombineMeshes(group.ToArray(), true, true, false);
            mesh.UploadMeshData(true);
            batches.Add(mesh);
            var node = new GameObject("Flower bank " + patches.Count);
            node.transform.SetParent(root, false);
            node.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.enabled = false;
            patches.Add(renderer);
        }

        public void Tick(float routeDistance)
        {
            if (root == null) return;
            Vector3 center = route.Evaluate(routeDistance).Position;
            for (int i = 0; i < patches.Count; i++)
            {
                var renderer = patches[i];
                // Neighbouring parcels enter at slightly different distances.
                // A wider exit radius prevents flicker near a hairpin turn.
                float radius = drawDistance + (i * 3 % 5) - 2 + (renderer.enabled ? 5 : 0);
                bool visible = batches[i].bounds.SqrDistance(center) < radius * radius;
                if (renderer.enabled != visible) renderer.enabled = visible;
            }
        }

        public void Dispose()
        {
            if (groundShade != null)
            {
                if (Shader.GetGlobalTexture(ContactMap) == groundShade)
                {
                    Shader.SetGlobalVector(ContactUV, Vector4.zero);
                    Shader.SetGlobalTexture(ContactMap, Texture2D.blackTexture);
                }
                Release(groundShade);
                groundShade = null;
            }
            if (root != null)
            {
                root.gameObject.SetActive(false);
                Release(root.gameObject);
                root = null;
            }
            foreach (var mesh in batches) Release(mesh);
            batches.Clear();
            patches.Clear();
        }

        private static void Release(Object item)
        {
            if (item == null) return;
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }

        private sealed class Sculpture
        {
            private readonly List<Vector3> points = new List<Vector3>(400);
            private readonly List<Color32> colors = new List<Color32>(400);
            private readonly List<int> indices = new List<int>(1600);
            private readonly IslandFinishTheme theme;
            private readonly int variation;
            private readonly Color leaf, tip, bloom, throat;
            private static readonly Vector3 Up = Vector3.up;
            private static readonly Vector3 Face = new Vector3(0, .76f, -.65f).normalized;
            private static readonly Color Honey = Paint(0xffc333);
            private static readonly Color Cream = Paint(0xfff6d4);
            private const float Tau = Mathf.PI * 2;

            public Sculpture(IslandFinishTheme theme, int variation)
            {
                this.theme = theme;
                this.variation = variation;
                switch (theme)
                {
                    case IslandFinishTheme.CoralShore:
                        leaf = Paint(0x087d78);
                        tip = Paint(variation % 2 == 0 ? 0x7be5b9 : 0xb9e843);
                        bloom = Paint(variation switch { 0 => 0xff244c, 1 => 0xff7655, 2 => 0xff4c95, _ => 0xffaf45 });
                        throat = Paint(0x970b46);
                        break;
                    case IslandFinishTheme.MoonCrystalGarden:
                        leaf = Paint(0x265892);
                        tip = Paint(variation % 2 == 0 ? 0x52ead3 : 0x89bfff);
                        bloom = Paint(variation switch { 0 => 0xff9aff, 1 => 0x88faff, 2 => 0xf6d8ff, _ => 0xb798ff });
                        throat = Paint(0x7743cf);
                        break;
                    case IslandFinishTheme.AmberAutumn:
                        leaf = Paint(0x718238);
                        tip = Paint(variation % 2 == 0 ? 0xe9b936 : 0xf57b2c);
                        bloom = Paint(variation switch { 0 => 0xff9322, 1 => 0xffc419, 2 => 0xff6332, _ => 0xffde37 });
                        throat = Paint(0xb22f09);
                        break;
                    default:
                        leaf = Paint(0x136b53);
                        tip = Paint(variation % 2 == 0 ? 0xb2e541 : 0x64d96d);
                        bloom = Paint(variation switch { 0 => 0xfffcec, 1 => 0xff6497, 2 => 0xffdb53, _ => 0xfffdf3 });
                        throat = Paint(0xff9734);
                        break;
                }
            }

            public Mesh Build(Plant kind)
            {
                if (kind == Plant.Flower || kind == Plant.Spike || kind == Plant.Foliage)
                    BasalLeaves(kind == Plant.Foliage ? .64f : .45f, 5);
                else if (kind == Plant.Groundcover && theme != IslandFinishTheme.AmberAutumn)
                    BasalLeaves(.20f, 3);
                switch (kind)
                {
                    case Plant.Flower: Flower(); break;
                    case Plant.Spike: Spire(); break;
                    case Plant.Accent: Accent(); break;
                    case Plant.Foliage: Rosette(); break;
                    case Plant.Groundcover: Groundcover(); break;
                }
                var mesh = new Mesh { name = kind.ToString(), hideFlags = HideFlags.DontSave };
                mesh.SetVertices(points);
                mesh.SetColors(colors);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
                return mesh;
            }

            private void BasalLeaves(float radius, int count)
            {
                for (int i = 0; i < count; i++)
                {
                    float angle = Tau * i / count + variation * .79f;
                    float length = radius * (.86f + .14f * Mathf.Cos(i * 7.3f + variation));
                    Blade(-Up * .024f, Polar(angle), Up, length, radius * .32f,
                        .084f + .028f * (i % 3), radius * .108f,
                        leaf * .25f, Color.Lerp(leaf, tip, .16f + .11f * (i % 2)), true, true);
                }
            }

            private void Flower()
            {
                bool coral = theme == IslandFinishTheme.CoralShore;
                bool autumn = theme == IslandFinishTheme.AmberAutumn;
                bool moon = theme == IslandFinishTheme.MoonCrystalGarden;
                float height = (autumn ? 1f : .71f) + variation * .079f;
                Vector3 stem = new Vector3(.045f * (variation - 1), height, -.075f);
                Tube(-Up * .13f, stem, .049f, .026f, leaf * .64f, leaf, 6);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 direction = Polar(i * 2.4f);
                    Blade(stem * (.16f + .135f * i), direction, Up, .40f - .04f * i, .115f,
                        .17f, .10f, leaf, Color.Lerp(leaf, tip, .63f), false);
                }
                int count = autumn ? 13 : coral ? 5 : moon ? 7 : 9;
                float radius = autumn ? .41f : coral ? .46f : moon ? .37f : .312f;
                for (int i = 0; i < count; i++)
                {
                    Vector3 dir = OnCircle(Face, Tau * i / count + .275f * variation);
                    Blade(stem, dir, Face, radius * (1 + Mathf.Sin(i * 9.2f) * .067f),
                        coral ? .194f : moon ? .107f : .084f, moon ? .194f : coral ? .11f : .055f,
                        coral ? -.047f : .038f, throat, bloom, !moon && !autumn);
                }
                Color center = autumn ? Paint(0x7a3418) : moon ? Paint(0xfff5bc) : coral ? throat : Honey;
                float hub = autumn ? .16f : .102f;
                Bulb(stem + Face * .035f, Face, hub, .082f, center * .68f, center, 10);
                if (coral)
                {
                    Vector3 stamen = stem + Face * .22f + Up * .13f;
                    Tube(stem, stamen, .035f, .024f, throat, Honey, 5);
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 pollen = stamen - Face * (i * .027f) + OnCircle(Face, i * 2.4f) * .024f;
                        Bulb(pollen, Up, .031f, .032f, Honey, Cream, 5);
                    }
                }
                else if (autumn || moon)
                {
                    for (int i = 0; i < 7; i++)
                    {
                        Vector3 dir = OnCircle(Face, Tau * i / 7);
                        Bulb(stem + dir * (hub * .74f) + Face * .101f, Face, .019f, .022f,
                            autumn ? Paint(0xe2832d) : tip, Cream, 4);
                    }
                }
            }

            private void Rosette()
            {
                bool desert = theme == IslandFinishTheme.CoralShore;
                int count = desert ? 11 : 8;
                for (int i = 0; i < count; i++)
                {
                    float t = (float)i / count;
                    Vector3 direction = Polar(2.4f * i + variation);
                    float length = (.87f - t * .47f) * (.8f + .2f * Mathf.Cos(i * 4.7f + variation));
                    float lift = (desert ? .32f : .14f) + t * .62f;
                    Color tone = Color.Lerp(leaf, tip, .48f + t * .52f);
                    Blade(-Up * .068f, direction, Up, length, desert ? .139f : .117f, lift,
                        desert ? .043f : .18f, leaf * .54f, tone, false);
                    if (i % 3 == 0)
                        Blade(-Up * .056f, direction, Up, length, .012f, lift,
                            desert ? .043f : .18f, leaf, Color.Lerp(tone, Cream, .2f), false);
                }
            }

            private void Spire()
            {
                if (theme == IslandFinishTheme.CoralShore)
                {
                    for (int i = 0; i < 7; i++)
                    {
                        Vector3 dir = Polar(i * 2.4f);
                        float lift = .44f + .097f * i;
                        Vector3 start = dir * .118f - Up * .105f;
                        Vector3 joint = dir * .23f + Up * (lift * .49f);
                        Vector3 mouth = Up * lift + dir * (.38f - .042f * i) + Polar(i * 1.8f) * .073f;
                        Vector3 lip = (mouth - joint + Up * .16f).normalized;
                        int a = Ring(start, Up, .063f, throat, 7);
                        int b = Ring(joint, Up, .082f, bloom, 7);
                        int c = Ring(mouth - lip * .13f, lip, .065f, bloom, 7);
                        int d = Ring(mouth, lip, .117f, Color.Lerp(bloom, Cream, .6f), 7);
                        int e = Ring(mouth - lip * .024f, lip, .077f, bloom, 7);
                        int f = Ring(mouth - lip * .088f, lip, .031f, throat, 7);
                        Bridge(a, b, 7);
                        Bridge(b, c, 7);
                        Bridge(c, d, 7);
                        Bridge(d, e, 7);
                        Bridge(e, f, 7);
                        int floor = Add(mouth - lip * .12f, throat * .38f);
                        for (int j = 0; j < 7; j++) Triangle(floor, f + j, f + (j + 1) % 7);
                    }
                    return;
                }
                bool wheat = theme == IslandFinishTheme.AmberAutumn;
                bool moon = theme == IslandFinishTheme.MoonCrystalGarden;
                int stems = wheat ? 5 : 2;
                for (int j = 0; j < stems; j++)
                {
                    Vector3 spread = Polar(2.4f * j) * (.19f + .037f * j);
                    Vector3 start = spread * .4f - Up * .11f;
                    Vector3 end = spread + Up * (1.45f - j * .13f + .057f * variation);
                    Tube(start, end, .035f, .012f, leaf, wheat ? Honey : tip, 5);
                    for (int i = 0; i < 7; i++)
                    {
                        Vector3 basePoint = Vector3.Lerp(start, end, .50f + i * .073f);
                        Vector3 dir = Polar(i * (wheat ? 3.05f : 2.39f));
                        if (wheat)
                        {
                            Blade(basePoint, dir, Up, .106f, .049f, .236f, -.033f,
                                Paint(0xda7622), Paint(0xffed8b), false);
                            continue;
                        }
                        float scale = 1 - i * .067f;
                        Vector3 neck = dir * (.111f * scale) + Up * .039f;
                        Vector3 bell = basePoint + neck + (dir - Up) * (.097f * scale);
                        Color trumpet = moon ? bloom : Color.Lerp(Paint(0xbd2e92), Paint(0xffadbc), i / 7f);
                        Tube(basePoint, basePoint + neck, .028f, .066f * scale, leaf, trumpet, 5);
                        Tube(basePoint + neck, bell, .066f * scale, .126f * scale, trumpet,
                            Color.Lerp(trumpet, Cream, .47f), 7);
                        Bulb(bell, (dir - Up).normalized, .075f * scale, .035f, throat, moon ? Cream : Honey, 6);
                    }
                    Bulb(end, Up, .046f, .093f, tip, wheat ? Cream : bloom, 6);
                }
            }

            private void Accent()
            {
                if (theme == IslandFinishTheme.EmeraldMeadow)
                {
                    for (int j = 0; j < 2; j++)
                    {
                        float scale = j == 0 ? 1f : .62f;
                        Vector3 center = new Vector3(.44f * j, .42f * scale, -.16f * j);
                        Tube(center - Up * (.58f * scale), center, .13f * scale, .078f * scale,
                            Paint(0xd98451), Cream, 8);
                        Bulb(center, Up, .37f * scale, .21f * scale, Paint(0xb62428), Paint(0xff5142), 14);
                        for (int i = 0; i < 6; i++)
                        {
                            Vector3 radial = Polar(Tau * i / 5 + variation);
                            Vector3 spot = i == 5 ? Up * .207f : radial * .227f + Up * .163f;
                            Bulb(center + spot * scale, spot.normalized, .056f * scale, .017f * scale, Cream, Cream, 6);
                        }
                    }
                }
                else if (theme == IslandFinishTheme.AmberAutumn)
                {
                    Color rind = variation == 1 ? Paint(0xffc64a) : Paint(0xff7518);
                    for (int i = 0; i < 8; i++)
                        Bulb(Up * .255f + Polar(Tau * i / 8) * .207f, Up, .212f, .31f, throat, rind, 7);
                    Tube(Up * .44f, new Vector3(.085f, .69f, 0), .066f, .041f, leaf * .42f, leaf, 6);
                    Blade(Up * .56f, Vector3.left, Up, .33f, .14f, -.02f, .10f, leaf, tip, false);
                }
                else
                {
                    bool moon = theme == IslandFinishTheme.MoonCrystalGarden;
                    Vector3 middle = Up * (moon ? .42f : .08f);
                    if (moon) Tube(-Up * .08f, middle, .042f, .028f, leaf, tip, 6);
                    for (int i = 0; i < 5; i++)
                    {
                        Vector3 dir = OnCircle(moon ? Face : Up, Tau * i / 5);
                        Blade(middle, dir, moon ? Face : Up, .42f, .128f, moon ? .016f : -.09f, .063f,
                            moon ? Color.Lerp(bloom,Cream,.6f) : Paint(0xff9b37), moon ? tip : Paint(0xfa3a54), false);
                    }
                    Bulb(middle + Up * .04f, Up, .124f, .078f, Honey, Cream, 7);
                }
            }

            private void Groundcover()
            {
                bool maple = theme == IslandFinishTheme.AmberAutumn;
                Vector3 center = Up * (maple ? .012f : .18f);
                if (!maple) Tube(-Up * .105f, center, .022f, .016f, leaf * .55f, leaf, 4);
                for (int i = 0; i < 5; i++)
                {
                    Vector3 direction = Polar(maple ? (i - 2) * 1.1f : i * Tau / 5);
                    float length = maple ? .31f - Mathf.Abs(i - 2) * .061f : .139f;
                    Blade(center, direction, Up, length, maple ? .089f : .070f, .013f, .022f,
                        maple ? throat : Honey, bloom, !maple, true);
                }
                if (!maple) Bulb(center + Up * .033f, Up, .049f, .04f, throat, Honey, 5);
            }

            // A folded keel, curved profile and graded margins give both sides of
            // a petal volume without transparent leaf cards or a second material.
            private void Blade(Vector3 origin, Vector3 direction, Vector3 normal, float length, float halfWidth,
                float lift, float arch, Color start, Color finish, bool round, bool simple = false)
            {
                Vector3 across = Vector3.Cross(normal, direction).normalized;
                int first = Add(origin, start);
                int rows = simple ? 1 : 3;
                for (int i = 0; i < rows; i++)
                {
                    float t = simple ? .57f : .21f + .315f * i;
                    float width = halfWidth * (round && !simple ? i == 0 ? .43f : i == 1 ? .99f : .76f : Mathf.Sin(t * Mathf.PI));
                    Vector3 mid = origin + direction * (length * t) + normal * (lift * t + arch * 4 * t * (1 - t));
                    Color paint = Color.Lerp(start, finish, Mathf.Clamp01(t * 1.29f));
                    Vector3 margin = mid - normal * (width * .24f);
                    int a = Add(margin - across * width, paint * .88f);
                    Add(mid, Color.Lerp(paint, finish, .28f));
                    Add(margin + across * width, paint * .91f);
                    if (i == 0)
                    {
                        Triangle(first, a, a + 1);
                        Triangle(first, a + 1, a + 2);
                    }
                    else
                    {
                        Quad(a - 3, a, a + 1, a - 2);
                        Quad(a - 2, a + 1, a + 2, a - 1);
                    }
                }
                int end = Add(origin + direction * length + normal * lift, finish);
                Triangle(end - 3, end, end - 2);
                Triangle(end - 2, end, end - 1);
                // Folded underside, on separate vertices for the opposite normals.
                int bottom = Add(origin, start * .72f);
                int middle = first + 1 + 3 * (rows / 2);
                Add(points[middle], start);
                Add(points[middle + 2], finish * .65f);
                Add(points[end], finish * .79f);
                Quad(bottom, bottom + 2, bottom + 3, bottom + 1);
            }

            private void Tube(Vector3 from, Vector3 to, float baseRadius, float tipRadius, Color a, Color b, int sides)
            {
                Vector3 axis = (to - from).normalized;
                int lower = Ring(from, axis, baseRadius, a, sides);
                int upper = Ring(to, axis, tipRadius, b, sides);
                Bridge(lower, upper, sides);
                int cap = Add(to, b);
                for (int i = 0; i < sides; i++) Triangle(cap, upper + i, upper + (i + 1) % sides);
            }

            private void Bulb(Vector3 center, Vector3 axis, float radius, float height, Color a, Color b, int sides)
            {
                int bottom = Add(center - axis * height, a);
                int lower = Ring(center - axis * (.40f * height), axis, radius * .91f, Color.Lerp(a, b, .34f), sides);
                int upper = Ring(center + axis * (.55f * height), axis, radius * .84f, b, sides);
                Bridge(lower, upper, sides);
                int top = Add(center + axis * height, b);
                for (int i = 0; i < sides; i++)
                {
                    int next = (i + 1) % sides;
                    Triangle(bottom, lower + next, lower + i);
                    Triangle(top, upper + i, upper + next);
                }
            }

            private int Ring(Vector3 center, Vector3 axis, float radius, Color color, int sides)
            {
                int first = points.Count;
                for (int i = 0; i < sides; i++) Add(center + radius * OnCircle(axis, Tau * i / sides), color);
                return first;
            }

            private void Bridge(int lower, int upper, int sides)
            {
                for (int i = 0; i < sides; i++)
                {
                    int next = (i + 1) % sides;
                    Quad(lower + i, lower + next, upper + next, upper + i);
                }
            }

            private static Vector3 OnCircle(Vector3 normal, float angle)
            {
                Vector3 x = Vector3.Cross(normal, Mathf.Abs(normal.x) < .85f ? Vector3.right : Up).normalized;
                Vector3 y = Vector3.Cross(normal, x);
                return Mathf.Cos(angle) * x + Mathf.Sin(angle) * y;
            }

            private static Vector3 Polar(float angle) => new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            private static Color Paint(int rgb) => new Color((rgb >> 16) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f).linear;

            private int Add(Vector3 position, Color paint)
            {
                int index = points.Count;
                points.Add(position);
                paint.a = 1;
                colors.Add(paint);
                return index;
            }

            private void Triangle(int a, int b, int c)
            {
                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
            }

            private void Quad(int a, int b, int c, int d)
            {
                Triangle(a, b, c);
                Triangle(a, c, d);
            }
        }
    }
}
