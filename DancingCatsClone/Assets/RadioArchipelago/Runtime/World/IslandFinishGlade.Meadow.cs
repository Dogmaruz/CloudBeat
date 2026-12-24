using System.Collections.Generic;
using UnityEngine;

namespace RadioArchipelago.World
{
    public sealed partial class IslandFinishGlade
    {
        private readonly struct MeadowPalette
        {
            public readonly Color leaf, tip, cornflower, daisy, dandelion, wing;

            public MeadowPalette(int leaf, int tip, int cornflower, int daisy, int dandelion, int wing)
            {
                this.leaf = Tint(leaf);
                this.tip = Tint(tip);
                this.cornflower = Tint(cornflower);
                this.daisy = Tint(daisy);
                this.dandelion = Tint(dandelion);
                this.wing = Tint(wing);
            }
        }

        private static Color Tint(int rgb) => Linear(new Color(
            (rgb >> 16) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f));

        private MeadowPalette MeadowColors() => Theme switch
        {
            IslandFinishTheme.CoralShore => new MeadowPalette(0x107668, 0x97e287, 0xf53968, 0xfff0cc, 0xff8834, 0x15c4e7),
            IslandFinishTheme.MoonCrystalGarden => new MeadowPalette(0x36587f, 0x8adde2, 0xa664ff, 0xdcfaff, 0x35deeb, 0xff85c4),
            IslandFinishTheme.AmberAutumn => new MeadowPalette(0x7d621b, 0xf3be46, 0xd33823, 0xffcf75, 0xff8717, 0x6a68ff),
            IslandFinishTheme.Firebloom => new MeadowPalette(0x4a692b, 0xb7d847, 0xe22350, 0xff9a78, 0xffb019, 0xf345a2),
            IslandFinishTheme.SingingCliffs => new MeadowPalette(0x157c57, 0xc2e466, 0x9567ff, 0xffc7e4, 0xffca41, 0x1085ec),
            IslandFinishTheme.DrumValley => new MeadowPalette(0x136b44, 0x9fda53, 0xff3f36, 0xfff0cc, 0xffae22, 0xffca18),
            IslandFinishTheme.StarGrove => new MeadowPalette(0x106168, 0x79ffd4, 0x7b9fff, 0xffebaa, 0xff9d56, 0x56fff9),
            IslandFinishTheme.SnowChimes => new MeadowPalette(0x6191b5, 0xf0fbff, 0x7d8aff, 0xeeeaff, 0x90eafd, 0xba80ff),
            IslandFinishTheme.SunHarbor => new MeadowPalette(0x297633, 0xc8ee41, 0x218de9, 0xffeba8, 0xff911b, 0xff7157),
            IslandFinishTheme.CloudRegatta => new MeadowPalette(0x3c7771, 0x95fff8, 0x885bdf, 0xfff4dc, 0xff7045, 0x14effa),
            _ => new MeadowPalette(0x297531, 0x95d34a, 0x396bfa, 0xfffcea, 0xffd21a, 0xff751c)
        };

        public int WildflowerCount => CornflowerCount + DaisyCount + DandelionCount;
        public int ButterflyCount => perches.Count;

        private void BuildWildflowers(MeshData blades, MeshData flowers, System.Random random)
        {
            var palette = MeadowColors();
            float spin = Range(random, 0, 6.283f);
            // The outer Moon lanes reach 3.6 m. Even bent stems and their petals
            // should leave the full reward line readable on the wide turns.
            bool wide = Theme == IslandFinishTheme.MoonCrystalGarden;
            // Distances are offsets along the native route. Check each root separately
            // so that a patch can taper off at a bridge, a wet edge or the end of land.
            int patches = Mathf.Clamp(Mathf.CeilToInt((Length + 4) / 1.86f), 5, 28);
            for (int patch = 0; patch < patches; patch++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = Mathf.Lerp(-2, Length + 2, (patch + .5f) / patches) + Range(random, -.35f, .35f);
                    float offset = Mathf.Cos(spin + patch * 1.3f + side);
                    float x = side * (wide ? 5.11f + .16f * offset : 4.39f + .29f * offset);
                    int main = (patch + (side < 0 ? 1 : 0)) % 3;
                    bool perch = (patch & 1) == (side < 0 ? 0 : 1);
                    for (int i = 0; i < 7; i++)
                    {
                        float a = i * 2.4f + spin + patch;
                        float rx = x + Mathf.Sin(a) * (wide ? .086f : .13f) * i;
                        float rz = z + Mathf.Cos(a) * (.18f * i);
                        if (!CanPlant(rx, rz)) continue;
                        var root = GroundPoint(rx, rz);
                        float height = Range(random, .42f, .78f);
                        int species = i < 4 ? main : (main + i) % 3;
                        var top = Wildflower(flowers, root, species, height, Range(random, .19f, .31f),
                            a, palette, false);
                        MeadowTuft(blades, root, height * .71f, a, palette, false);
                        if (perch && Mathf.Abs(rx) >= (wide ? 4.92f : 4.1f))
                        {
                            var along = GroundPoint(rx, rz + .24f) - root;
                            along.y = 0;
                            if (along.sqrMagnitude < .00001f) continue;
                            perches.Add(new Perch(top, along.normalized, spin + patch * 2.39f + side));
                            perch = false;
                        }
                    }
                }
            }

            // Fill the gaps between patches with arching leaves. The middle stays
            // short enough to see the running feet and the entire reward trail.
            int tufts = Mathf.Min(700, Mathf.CeilToInt((Length + 4) * 13));
            for (int i = 0; i < tufts; i++)
            {
                bool low = i % 3 == 0;
                float x = low ? Range(random, -3.2f, 3.2f) : (i % 2 == 0 ? 1 : -1) * Range(random, wide ? 4.66f : 3.48f, 5.57f);
                float z = Range(random, -2.4f, Length + 2.5f);
                if (!CanPlant(x, z)) continue;
                float h = low ? Range(random, .042f, .085f) : Range(random, .21f, .59f);
                MeadowTuft(blades, GroundPoint(x, z), h, Range(random, 0, 6.283f), palette, low);
                if (low) MaxCorridorPlantHeight = Mathf.Max(MaxCorridorPlantHeight, h);
            }
            int lawn = Mathf.Min(110, Mathf.CeilToInt((Length + 3) * 1.88f));
            for (int i = 0; i < lawn; i++)
            {
                float x = Range(random, -2.92f, 2.92f);
                float z = Range(random, -1.6f, Length + 2.3f);
                if (!CanPlant(x, z)) continue;
                float edge = wide ? 0 : Mathf.InverseLerp(1.7f, 2.92f, Mathf.Abs(x));
                Wildflower(flowers, GroundPoint(x, z), i % 3, Range(random, .038f, .052f) + .08f * edge,
                    Range(random, .075f, .12f) + .047f * edge, Range(random, 0, 6.283f), palette, true);
            }

            // Curve low clusters around the far side of the dance. Leave the
            // centre clear when the camera drops to the courier's eye level.
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 17; i++)
                {
                    float angle = spin + i * 2.4f, spread = .24f * Mathf.Sqrt(i);
                    float x = side * (1.84f + spread * Mathf.Sin(angle));
                    float z = Length + 1.48f + spread * Mathf.Cos(angle) + .2f * side;
                    if (!CanPlant(x, z)) continue;
                    var root = GroundPoint(x, z);
                    var top = Wildflower(flowers, root, (i + 1 - side) % 3,
                        Range(random,.12f,.22f),Range(random,.115f,.20f),angle,palette,true);
                    MeadowTuft(blades, root, Range(random,.13f,.24f),angle,palette,true);
                    if (i == 0)
                    {
                        var along = GroundPoint(x,z+.24f) - root;
                        perches.Add(new Perch(top,along.normalized,spin+side*2.15f));
                    }
                }
            }
        }

        private static void MeadowTuft(MeshData data, Vector3 root, float h, float angle,
            MeadowPalette palette, bool low)
        {
            Color baseColor = palette.leaf * .46f;
            baseColor.a = 0;
            for (int j = 0; j < (low ? 4 : 7); j++)
            {
                float a = angle + j * 2.4f;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var wing = Vector3.Cross(Vector3.up, dir) * (h * .115f);
                var reach = dir * (h * (.53f + .29f * Mathf.Cos(a * 2)));
                float height = h * (.76f + .24f * Mathf.Sin(a * 3));
                var shoulder = root + reach * .35f + Vector3.up * (height * .64f);
                Color shade = Color.Lerp(palette.leaf, palette.tip, .15f + .11f * Mathf.Sin(a));
                Color tip = Color.Lerp(palette.leaf, palette.tip, .68f + .31f * Mathf.Cos(a));
                tip.a = low ? .28f : .89f;
                shade.a = tip.a * .51f;
                int n = data.Vertex(root - Vector3.up * .026f, baseColor, Vector2.zero);
                data.Vertex(shoulder - wing, shade, new Vector2(0, .52f));
                data.Vertex(shoulder + Vector3.up * (.09f * h), Color.Lerp(shade, tip, .42f), new Vector2(.5f, .52f));
                data.Vertex(shoulder + wing, shade, new Vector2(1, .52f));
                data.Vertex(root + reach + Vector3.up * height, tip, new Vector2(.5f, 1));
                data.Triangle(n, n + 1, n + 2, 0); data.Triangle(n, n + 2, n + 3, 0);
                data.Triangle(n + 1, n + 4, n + 2, 0); data.Triangle(n + 2, n + 4, n + 3, 0);
            }
        }

        private Vector3 Wildflower(MeshData data, Vector3 root, int species, float h, float r,
            float spin, MeadowPalette palette, bool low)
        {
            var dir = new Vector3(Mathf.Cos(spin), 0, Mathf.Sin(spin));
            var top = root + (Vector3.up + dir * .12f) * h;
            AddStem(data, root - Vector3.up * .024f, top, low ? .009f : .016f, palette.leaf);
            if (!low)
            {
                for (int i = -1; i <= 1; i += 2)
                    AddPetal(data, Vector3.Lerp(root, top, .5f + .15f * i), (dir * i + Vector3.up * .46f).normalized,
                        .94f * r, .21f * r, .18f * r, palette.leaf, palette.tip);
            }

            Color tint;
            if (species == 0) { CornflowerCount++; tint = palette.cornflower; }
            else if (species == 1) { DaisyCount++; tint = palette.daisy; }
            else { DandelionCount++; tint = palette.dandelion; }
            int count = low ? 6 : species == 0 ? 8 : species == 1 ? 10 : 13;
            float crown = species == 0 ? .24f : species == 1 ? .085f : .17f;
            if (!low && Theme == IslandFinishTheme.CoralShore) { count = 6; crown = .32f; }
            if (!low && Theme == IslandFinishTheme.MoonCrystalGarden) { count = 7; crown = .45f; }
            AddPetalRing(data, top, count, r, r * (low ? .31f : 2.35f / count), crown * r,
                spin, tint * .6f, Color.Lerp(tint, Color.white, .094f));
            if (!low && species != 1)
                AddPetalRing(data, top + Vector3.up * (.094f * r), count - 2, .71f * r, .168f * r, .24f * r,
                    spin + .34f, tint, Color.Lerp(tint, Color.white, .19f));
            Color eye = species == 0 ? Tint(0x503284) : Tint(0xf28a14);
            Color pollen = species == 0 ? Color.Lerp(tint, Color.white, .46f) : Tint(0xffed63);
            if (Theme == IslandFinishTheme.AmberAutumn) { eye = Tint(0x632c1b); pollen = Tint(0x9e4814); }
            var centre = top + Vector3.up * (.068f * r);
            AddFlowerCentre(data, centre, .27f * r, .23f * r, eye, pollen);
            if (low)
            {
                LowCorridorFlowerCount++;
                MaxCorridorPlantHeight = Mathf.Max(MaxCorridorPlantHeight, h + .30f * r);
            }
            return centre + Vector3.up * (.23f * r);
        }

        private readonly struct Perch
        {
            public readonly Vector3 flower, forward, right;
            public readonly float phase;
            public Perch(Vector3 flower, Vector3 forward, float phase)
            {
                this.flower = flower;
                this.forward = forward;
                this.right = Vector3.Cross(Vector3.up, forward);
                this.phase = phase;
            }
        }

        private readonly List<Perch> perches = new List<Perch>(28);
        private Mesh butterflyMesh;
        private Vector3[] butterflyRest, butterflyPositions, butterflyNormals;
        private int wingVertices;

        private void BuildButterflies(Material material)
        {
            if (perches.Count == 0) return;
            var data = new MeshData(1);
            var palette = MeadowColors();
            Color edge = Tint(0x241539);
            edge.a = 0;
            for (int i = 0; i < perches.Count; i++)
            {
                int start = data.Vertices.Count;
                Color pigment = i % 3 == 1 ? palette.cornflower : palette.wing;
                Color light = Color.Lerp(i % 3 == 1 ? palette.daisy : palette.dandelion, Color.white, .41f);
                pigment.a = light.a = 0;
                for (int side = -1; side <= 1; side += 2)
                {
                    ButterflyWing(data, side, true, pigment, light, edge);
                    ButterflyWing(data, side, false, pigment, light, edge);
                }
                wingVertices = data.Vertices.Count - start;
                // The thorax and antennae are rigid. Both pairs of wings fold around the body.
                int head = data.Vertex(new Vector3(0, 0, .133f), edge, Vector2.zero);
                data.Vertex(new Vector3(-.03f, 0, 0), edge, Vector2.zero);
                data.Vertex(new Vector3(0, -.01f, -.16f), edge, Vector2.zero);
                data.Vertex(new Vector3(.03f, 0, 0), edge, Vector2.zero);
                data.Quad(head, head + 3, head + 2, head + 1, 0);
                for (int side = -1; side <= 1; side += 2)
                {
                    int n = data.Vertex(new Vector3(side * .012f, 0, .083f), edge, Vector2.zero);
                    data.Vertex(new Vector3(side * .084f, .053f, .199f), edge, Vector2.zero);
                    data.Triangle(head, n, n + 1, 0);
                }
            }
            int stride = data.Vertices.Count / perches.Count;
            butterflyRest = data.Vertices.GetRange(0, stride).ToArray();
            butterflyPositions = new Vector3[data.Vertices.Count];
            butterflyNormals = new Vector3[data.Vertices.Count];
            AddMesh("Butterflies over wildflowers", data, new[] { material });
            butterflyMesh = meshes[meshes.Count - 1];
            butterflyMesh.MarkDynamic();
            PoseButterflies(0);
        }

        private static void ButterflyWing(MeshData data, int side, bool fore, Color pigment, Color light, Color edge)
        {
            // Forewings sweep forward, while the smaller, rounded hindwings trail behind.
            // A band of light cells just inside the dark scalloped hem catches the sun.
            int hub = data.Vertex(new Vector3(0, 0, fore ? .045f : -.073f), pigment, Vector2.zero);
            for (int j = 0; j <= 10; j++)
            {
                float t = j * .1f;
                float a = Mathf.PI * t;
                float radius = Mathf.Pow(Mathf.Max(0, Mathf.Sin(a)), .58f);
                float span = (fore ? .35f : .256f) * radius * (1 + .057f * Mathf.Cos(a * 8));
                float z = fore ? .082f + .125f * Mathf.Cos(a) + .103f * radius :
                    -.157f + .124f * Mathf.Cos(a) - .074f * radius;
                var tip = new Vector3(side * span, 0, z);
                int n = data.Vertex(Vector3.Lerp(data.Vertices[hub], tip, .71f), j % 2 == 0 ? light : pigment, Vector2.zero);
                data.Vertex(Vector3.Lerp(data.Vertices[hub], tip, .88f), j % 3 == 1 ? light : edge, Vector2.zero);
                data.Vertex(tip, edge, Vector2.zero);
                if (j == 0) continue;
                if (side > 0)
                {
                    data.Triangle(hub, n - 3, n, 0);
                    data.Quad(n - 3, n - 2, n + 1, n, 0);
                    data.Quad(n - 2, n - 1, n + 2, n + 1, 0);
                }
                else
                {
                    data.Triangle(hub, n, n - 3, 0);
                    data.Quad(n, n + 1, n - 2, n - 3, 0);
                    data.Quad(n + 1, n + 2, n - 1, n - 2, 0);
                }
            }
        }

        public void TickButterflies(float time)
        {
            if (butterflyMesh && gameObject.activeInHierarchy) PoseButterflies(time);
        }

        private void PoseButterflies(float time)
        {
            int stride = butterflyRest.Length;
            for (int i = 0; i < perches.Count; i++)
            {
                var perch = perches[i];
                float t = time * (1.21f + .19f * Mathf.Sin(perch.phase)) + perch.phase;
                float lift = Mathf.SmoothStep(0, 1, .55f + .67f * Mathf.Sin(t));
                // Integrating 1 + sin(t) slows the orbit as the butterfly settles.
                float wave = 2 * (t - Mathf.Cos(t));
                float flap = .55f + (.19f + .61f * lift) * Mathf.Sin(28 * time + perch.phase + Mathf.Sin(wave));
                var position = perch.flower + Vector3.up * (.04f + lift * (1.04f + .24f * Mathf.Cos(wave))) +
                    lift * (.39f * Mathf.Sin(wave) * perch.right + .83f * Mathf.Cos(wave) * perch.forward);
                var forward = (.39f * Mathf.Cos(wave) * perch.right - .83f * Mathf.Sin(wave) * perch.forward).normalized;
                var right = Vector3.Cross(Vector3.up, forward);
                float scale = .87f + .17f * Mathf.Sin(perch.phase * 4);
                float cos = Mathf.Cos(flap), sin = Mathf.Sin(flap);
                Vector3 rightNormal = Vector3.up * cos - right * sin, leftNormal = Vector3.up * cos + right * sin;
                for (int j = 0; j < stride; j++)
                {
                    var v = butterflyRest[j];
                    bool wing = j < wingVertices;
                    int at = i * stride + j;
                    butterflyPositions[at] = position + scale * (forward * v.z + right * (wing ? v.x * cos : v.x) +
                        Vector3.up * (wing ? Mathf.Abs(v.x) * sin : v.y));
                    butterflyNormals[at] = wing ? (j < wingVertices / 2 ? leftNormal : rightNormal) : Vector3.up;
                }
            }
            butterflyMesh.SetVertices(butterflyPositions);
            butterflyMesh.SetNormals(butterflyNormals);
        }

        private void ClearButterflies()
        {
            perches.Clear();
            butterflyMesh = null;
            butterflyPositions = butterflyNormals = butterflyRest = null;
            wingVertices = 0;
        }
    }
}

