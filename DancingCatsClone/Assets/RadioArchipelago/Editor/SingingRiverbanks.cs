using System;
using UnityEngine;
using static UnityEngine.Mathf;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    public sealed partial class FirebloomImporter
    {
        // Dark, damp earth at the water, with lighter sand between the green points.
        static Color SingingShoreTint(float s, int side, int row)
        {
            float moss = Scallop(s, side);
            return row == 0 ? Color.Lerp(C(0xa97f65), C(0x356b54), moss)
                            : Color.Lerp(C(0xf7d6a0), C(0x78b450), moss);
        }

        void BakeSingingRiverbanks(Transform parent, Material material, Action<Object> store, int seed)
        {
            // Independent of the layout random stream used for trees, bridges and spray.
            var rng = new System.Random(seed ^ 0x7EEDD);
            float Pick(float min, float max) => Lerp(min, max, (float)rng.NextDouble());
            // The shallows disappear under the rising trail before and after the gorges.
            bool Pool(float s, int side) => s > .2f && WetPocket(s) && Trail(s) < .01f
                && !NearFalls(s, side, 5) && !NearFalls(s - 2, side, 4.5f);

            var batch = new Batch();
            float[] gardens = { .7f, 1.6f }, pads = { 2.8f, 4.3f };
            for (int section = 0; section * 25 < 698; section++)
            {
                float stop = (section + 1) * 25;
                for (int k = 0; k < 2; k++)
                {
                    int side = 2 * k - 1;
                    for (; gardens[k] < stop; gardens[k] += Pick(1.35f, 2.36f))
                    {
                        float s = gardens[k];
                        // The three gorges already have large limestone bowls on either side.
                        if (!Pool(s, side) || BedDepth(s) > .1f) continue;
                        var margin = new Margin(this, s, side);
                        float green = Scallop(s, side);
                        float size = Pick(.84f, 1.18f) + green * .31f;
                        float phase = Pick(0, 2 * PI);
                        bool rock = Pick(0, 1) < .5f;
                        if (rock)
                        {
                            float radius = Pick(.38f, .86f);
                            margin.RiverStone(batch, radius, phase, Pick(-.16f, .16f));
                            for (int j = 0; j < 2; j++)
                            {
                                float t = s + (j == 0 ? -1 : 1) * radius * Pick(.85f, 1.25f);
                                if (Pool(t, side))
                                    new Margin(this, t, side).RiverStone(batch, radius * Pick(.34f, .66f),
                                        phase + j + 1.7f, Pick(-.32f, .08f));
                            }
                        }

                        // Broad, arcing leaves along the lip. Group rushes and irises in drifts
                        // amongst them rather than alternating the same plant down both banks.
                        int count = 1 + (green > .28f ? 1 : 0) + (green > .69f ? 1 : 0);
                        bool iris = Pick(0, 1) < .36f;
                        for (int j = 0; j < count; j++)
                        {
                            float t = s + (rock ? .65f : -.22f) + j * Pick(.39f, .58f);
                            if (!Pool(t, side)) continue;
                            var bank = new Margin(this, t, side);
                            bank.LeafFan(batch, size * (j == 0 ? 1 : Pick(.57f, .91f)),
                                phase + j * 2.4f, iris && j == 0, Pick(.04f, .44f));
                        }
                        if (Pick(0, 1) < .35f + .27f * green)
                        {
                            float t = s - (rock ? .78f : .45f);
                            if (!Pool(t, side)) continue;
                            var bank = new Margin(this, t, side);
                            bank.Bulrush(batch, Max(OpenLane + .44f, bank.edge - Pick(.02f, .27f)), size, rng);
                        }
                    }

                    for (; pads[k] < stop; pads[k] += Pick(3.35f, 5.85f))
                    {
                        float s = pads[k];
                        if (!Pool(s, side) || NearFalls(s, side, 7.3f)) continue;
                        var margin = new Margin(this, s, side);
                        // Keep the broadest drifts in bays. Leave the centre of the river clear
                        // even where a bank pinches in or the road bends away from the pool.
                        float edge = Min(margin.edge - .48f, 7.5f);
                        float room = edge - OpenLane;
                        float r = Min(Pick(.44f, .64f), room * .39f);
                        if (r < .255f) continue;
                        float x = Lerp(OpenLane + 1.25f * r, edge - 1.25f * r, Pick(.08f, .78f));
                        float angle = Pick(0, PI * 2);
                        margin.Lily(batch, x, r, angle, false, true);
                        margin.WaterLily(batch, x, r, angle);
                        int leaves = room > 2.1f ? 5 : 3;
                        for (int j = 0; j < leaves; j++)
                        {
                            float t = s + (j % 2 == 0 ? 1 : -1) * (1.84f + (j / 2) * 1.25f) * r;
                            if (!Pool(t, side) || NearFalls(t, side, 6.7f)) continue;
                            var near = new Margin(this, t, side);
                            float radius = r * Pick(.42f, .71f);
                            float minX = OpenLane + radius + .11f, maxX = near.edge - radius - .42f;
                            float drift = Pick(-.78f, .78f);
                            if (maxX < minX) continue;
                            float at = Clamp(x + drift, minX, maxX);
                            near.Lily(batch, at, radius, angle + (j + 1) * 2.39f, j == 1 && radius > .29f, false);
                        }
                    }
                }
                batch.Flush("Reed pools " + section, material, parent, store);
            }
        }

        readonly partial struct Margin
        {
            public void RiverStone(Batch b, float radius, float phase, float offset)
            {
                // Smooth shared rings with a flattened, asymmetric crown. Bury the base
                // and darken the actual waterline, even on the sloping exit of the lake.
                float x = Max(OpenLane + .92f * radius, edge + offset);
                var p = centre + across * x;
                var along = (forward + turn * x).normalized;
                float height = radius * (.61f + .18f * Sin(phase)) + Max(0, x - edge) * .44f;
                var shade = Color.Lerp(C(0x718694), C(0xd0b8a0), .5f + .42f * Cos(phase + s));
                var cool = Color.Lerp(shade, C(0x245764), .64f);
                var top = Color.Lerp(shade, C(0xffefd0), .35f);
                var moss = Color.Lerp(C(0x468246), C(0x97c54c), .5f + .42f * Sin(phase * 2));
                float growth = radius > .36f ? .49f + .48f * Cos(phase * 3) : 0;
                int first = b.vertices.Count;
                int count = radius > .36f ? 14 : 9;
                for (int j = 0; j < count; j++)
                {
                    float a = phase + 2 * PI * j / count;
                    var ray = (across * (.72f * Cos(a)) + along * Sin(a)) * radius *
                              (1 + .073f * Sin(3 * a + phase) + .048f * Cos(4 * a));
                    float h = height * (1 + .14f * Cos(a + phase) + .08f * Sin(2 * a));
                    var light = Color.Lerp(top, moss, growth * Soft(-.55f, .9f, Sin(3 * a) + .4f * Cos(a)));
                    int n = b.Vertex(p + ray * .86f - Up * .34f, cool * .37f, 0, -1);
                    b.Vertex(p + ray, cool * .76f, 0, -1);
                    b.Vertex(p + ray * .97f + Up * (h * .33f), shade, 0, -1);
                    b.Vertex(p + ray * .78f + Up * (h * .74f), Color.Lerp(shade, light, .53f), 0, -1);
                    b.Vertex(p + ray * .42f + Up * (h * .95f), light, 0, -1);
                    int next = first + 5 * ((j + 1) % count);
                    for (int k = 0; k < 4; k++) b.Quad(n + k, n + k + 1, next + k + 1, next + k);
                }
                int cap = b.Vertex(p + Up * height + along * (.12f * radius), Color.Lerp(top, moss, growth), 0, -1);
                for (int j = 0; j < count; j++)
                    b.Tri(first + 5 * j + 4, cap, first + 5 * ((j + 1) % count) + 4);
            }

            public void LeafFan(Batch b, float size, float angle, bool flowers, float offset)
            {
                float x = Max(OpenLane + .84f, edge + offset);
                var p = centre + across * x + Up * Min(.31f, (x - edge) * .51f);
                var along = (forward + turn * x).normalized;
                float phase = -2 - angle;
                var root = C(0x103f40);
                var green = Color.Lerp(C(0x078971), C(0x7ab839), .49f + .46f * Cos(angle));
                var light = Color.Lerp(C(0x82e796), C(0xe4ee76), .48f + .48f * Cos(angle));
                for (int i = 0; i < 10; i++)
                {
                    float a = angle + i * 2.39996f;
                    var axis = along * Sin(a) + across * Cos(a);
                    float spread = i < 6 ? .67f : .33f;
                    float reach = Min(x - OpenLane - .14f, size * spread * (.9f + .17f * Cos(3 * a)));
                    float h = size * (1.16f - spread + .14f * Sin(a * 5));
                    var wing = Vector3.Cross(Up, axis).normalized * (size * (i < 6 ? .131f : .087f));
                    var rib = p + axis * (.42f * reach) + Up * (.76f * h);
                    var shoulder = p + axis * (.76f * reach) + Up * h;
                    int n = b.Vertex(p - Up * .18f, root, 0, phase);
                    b.Vertex(rib - wing, green * .65f, .5f * h, phase);
                    b.Vertex(rib + Up * .06f, green * 1.35f, .5f * h, phase);
                    b.Vertex(rib + wing, green * .91f, .5f * h, phase);
                    b.Vertex(shoulder - wing * .72f, green * .94f, .86f * h, phase);
                    b.Vertex(shoulder + Up * .033f, Color.Lerp(green, light, .62f), .86f * h, phase);
                    b.Vertex(shoulder + wing * .72f, green * 1.19f, .86f * h, phase);
                    b.Vertex(p + axis * reach + Up * (h * (i < 6 ? .72f : 1.12f)), light, h, phase);
                    b.Tri(n, n + 1, n + 2); b.Tri(n, n + 2, n + 3);
                    b.Quad(n + 1, n + 4, n + 5, n + 2); b.Quad(n + 2, n + 5, n + 6, n + 3);
                    b.Tri(n + 4, n + 7, n + 5); b.Tri(n + 5, n + 7, n + 6);
                }
                if (!flowers) return;
                var petal = Sin(angle) > -.2f ? C(0x9151f5) : C(0xff9023);
                var tip = Color.Lerp(petal, C(0xfff0cc), .64f);
                for (int i = 0; i < 2; i++)
                {
                    float h = size * (i == 0 ? 1.24f : .96f);
                    var head = p + Up * h + along * ((i == 0 ? .22f : -.22f) * size);
                    int start = b.Vertex(p - across * .025f, root, 0, phase);
                    b.Vertex(p + across * .025f, root, 0, phase);
                    b.Vertex(head + across * .015f, light, h, phase);
                    b.Vertex(head - across * .015f, green, h, phase);
                    b.Quad(start, start + 1, start + 2, start + 3);
                    for (int j = 0; j < 6; j++)
                    {
                        var ray = Radial(angle + j * PI / 3);
                        var wing = Vector3.Cross(Up, ray) * (.108f * size);
                        var mid = head + (ray * .14f + Up * .1f) * size;
                        var end = head + (j % 2 == 0 ? ray * .27f - Up * .04f : ray * .09f + Up * .28f) * size;
                        int n = b.Vertex(head, C(0xffac20), h, phase);
                        b.Vertex(mid - wing, petal, h, phase);
                        b.Vertex(mid + Up * .031f, j % 2 == 0 ? C(0xffeb73) : tip, h, phase);
                        b.Vertex(mid + wing, petal, h, phase);
                        b.Vertex(end, tip, h, phase);
                        b.Tri(n, n + 1, n + 2); b.Tri(n, n + 2, n + 3);
                        b.Tri(n + 1, n + 4, n + 2); b.Tri(n + 2, n + 4, n + 3);
                    }
                }
            }

            public void WaterLily(Batch b, float x, float r, float angle)
            {
                // All petals share the floating pad centre's wave and landing response.
                var p = centre + across * x + Up * .047f;
                float u = side * x / width, station = s;
                int V(Vector3 local, Color color) => b.Vertex(p + local * r, color, u, station);
                var baseColor = Sin(angle) < -.29f ? C(0xff983a) : C(0xd5196a);
                var rim = Sin(angle) < -.29f ? C(0xfff8d3) : C(0xff98c3);
                for (int i = 0; i < 17; i++)
                {
                    bool inner = i >= 10;
                    float a = angle + (inner ? (i - 10) * 2 * PI / 7 + .28f : i * PI * .2f);
                    var ray = Radial(a);
                    var wing = Vector3.Cross(Up, ray) * (inner ? .148f : .202f);
                    var bend = ray * (inner ? .29f : .48f) + Up * (inner ? .31f : .17f);
                    var end = ray * (inner ? .43f : .77f) + Up * ((inner ? .69f : .38f) + .08f * Cos(4 * a));
                    int n = V(ray * .031f, baseColor * .7f);
                    V(bend - wing, baseColor);
                    V(bend - Up * .072f, Color.Lerp(baseColor, rim, .59f));
                    V(bend + wing, baseColor);
                    V(Vector3.Lerp(bend, end, .59f) - wing * .67f, rim);
                    V(Vector3.Lerp(bend, end, .59f) + wing * .67f, rim);
                    V(end, Color.Lerp(rim, Color.white, .75f));
                    b.Tri(n, n + 1, n + 2); b.Tri(n, n + 2, n + 3);
                    b.Tri(n + 1, n + 4, n + 2); b.Tri(n + 2, n + 5, n + 3);
                    b.Tri(n + 2, n + 4, n + 5); b.Tri(n + 4, n + 6, n + 5);
                }
                int heart = V(Up * .64f, C(0xfffa86));
                for (int i = 0; i < 9; i++)
                {
                    int n = V(Radial(i * 2 * PI / 9) * .23f + Up * .46f, C(0xff9f16));
                    b.Tri(n, heart, heart + 1 + (i + 1) % 9);
                }
            }
        }
    }
}
