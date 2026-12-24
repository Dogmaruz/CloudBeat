using System;
using RadioArchipelago.World;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    public sealed partial class FirebloomImporter
    {
        private void SingingWindmills(Transform parent, Material material, Action<Object> store)
        {
            var light = new Material(AssetDatabase.LoadAssetAtPath<Shader>(
                "Assets/RadioArchipelago/Art/SignalSparkGlow.shader")) { name = "Cliffs lantern lens" };
            light.SetColor("_BaseColor", new Color(1.5f, .97f, .33f, .57f));
            store(light);
            int[] stations = { 47, 171, 283, 398, 494, 623, 692 };
            int[] enamel = { 0xf35435, 0x09adab, 0xff932d, 0xd93639, 0x0b9cc9, 0xf45160, 0x18ad90 };
            for (int i = 0; i < stations.Length; ++i)
            {
                int s = stations[i], side = i % 2 == 0 ? 1 : -1;
                var f = route.Evaluate(s);
                var tower = new GameObject("Singing windmill " + s).transform;
                tower.SetParent(parent, false);
                tower.localPosition = f.Position + side * (Width(s, side) + 4.4f) * f.Right + 1.55f * Up;
                // Aim the face at the approaching camera, keeping the plane of the
                // sails nearly parallel to the bank normal even around tight curves.
                Vector3 look = route.Evaluate(s - 20).Position - tower.localPosition;
                float yaw = Clamp(Vector3.Dot(look, f.Right) / Max(8, -Vector3.Dot(look, f.Tangent)), -.64f, .64f);
                tower.localRotation = Quaternion.LookRotation(-f.Tangent + yaw * f.Right, Up);
                new BellMill(tower, material, light, store, C(enamel[i]), i, s == 398).Build();
            }
        }

        private sealed class BellMill
        {
            const float Tau = 2 * PI;
            static readonly Vector3 X = Vector3.right, Z = Vector3.forward;
            static readonly Color Limewash = C(0xfff4da), Stone = C(0xe4c49d), Ochre = C(0xb58257),
                Cobalt = C(0x1851b8), Azure = C(0x278ce0), Navy = C(0x153768), Ink = C(0x182b48),
                Gold = C(0xffb534), Shine = C(0xffeb93), Bronze = C(0xb26121), Cedar = C(0x873a1f);
            readonly Batch mesh = new Batch();
            readonly Transform tower;
            readonly Material porcelain, glow;
            readonly Action<Object> save;
            readonly Color accent;
            readonly int index;
            readonly bool lighthouse;
            readonly float shaft;

            public BellMill(Transform parent, Material clay, Material light, Action<Object> store, Color enamel,
                int number, bool tall)
            {
                tower = parent; porcelain = clay; glow = light; save = store;
                index = number; accent = enamel; lighthouse = tall;
                shaft = tall ? 9.55f : 6.85f + .38f * (number % 3);
            }

            Transform Pivot(string name, Vector3 position)
            {
                var joint = new GameObject(name).transform;
                joint.SetParent(tower, false);
                joint.localPosition = position;
                return joint;
            }

            public void Build()
            {
                Foundation();
                Masonry();
                Gallery();
                float finial = Dome();
                var motion = tower.gameObject.AddComponent<SingingWindmill>();
                motion.startingAngle = 22 + (index * 37) % 54;
                motion.beatsPerTurn = lighthouse ? 32 : 20 + 4 * (index % 3);
                if (lighthouse)
                {
                    finial = Lantern(finial);
                    motion.beacon = Pivot("Beacon", Up * (finial - 1.10f));
                }
                Rod(Up * finial, Up * (finial + 1.42f), .047f, Bronze);
                Tier(finial + 1.38f, .105f, .14f, .045f, Gold, Shine, 10);
                mesh.Flush("Bell house " + index, porcelain, tower, save);

                motion.rotor = Pivot("Sails", Up * shaft + Z * 2.69f);
                motion.rotor.localRotation = Quaternion.AngleAxis(motion.startingAngle, Z);
                Sails();
                mesh.Flush("Linen sails " + index, porcelain, motion.rotor, save);
                motion.pennant = Pivot("Pennant", Up * (finial + 1.24f));
                Pennant(index % 2 == 0 ? 1 : -1);
                mesh.Flush("Swallowtail " + index, porcelain, motion.pennant, save);
                if (lighthouse) Lens(motion.beacon);
            }

            // A single mesh for the entire static tower. Radial vertex normals are
            // shared around glazing and separated at each change of material.
            void Turn(Vector3 a, Vector3 b, float bottom, float top, Color low, Color high,
                int sides, bool caps = false)
            {
                Vector3 axis = (b - a).normalized;
                var right = Abs(axis.y) > .9999f ? X : Vector3.Cross(Up, axis).normalized;
                var forward = Vector3.Cross(axis, right);
                int first = mesh.vertices.Count;
                for (int j = 0; j < sides; ++j)
                {
                    float angle = j * Tau / sides;
                    var d = Cos(angle) * right + Sin(angle) * forward;
                    mesh.Vertex(a + d * bottom, low);
                    mesh.Vertex(b + d * top, high);
                }
                for (int j = 0; j < sides; ++j)
                {
                    int k = first + 2 * j, next = first + 2 * ((j + 1) % sides);
                    mesh.Quad(k, next, next + 1, k + 1);
                }
                if (!caps) return;
                // Cap vertices are separate from the curved side to keep a crisp lip.
                int baseCenter = mesh.Vertex(a, low), topCenter = mesh.Vertex(b, high);
                for (int j = 0; j < sides; ++j)
                {
                    mesh.Vertex(mesh.vertices[first + j * 2], low);
                    mesh.Vertex(mesh.vertices[first + j * 2 + 1], high);
                }
                for (int j = 0; j < sides; ++j)
                {
                    int k = baseCenter + 2 + 2 * j, next = baseCenter + 2 + 2 * ((j + 1) % sides);
                    mesh.Tri(baseCenter, next, k);
                    mesh.Tri(topCenter, k + 1, next + 1);
                }
            }

            void Rod(Vector3 start, Vector3 end, float radius, Color c) =>
                Turn(start, end, radius, radius, c * .77f, c, 5);

            void Tier(float y, float width, float height, float end, Color bottom, Color top, int sides = 26) =>
                Turn(Up * y, Up * (y + height), width, end, bottom, top, sides, true);

            void Foundation()
            {
                var grey = C(0x727489); var chalk = C(0xdac6a7);
                // Piedmont broken into a central sandstone plug and seven tilted
                // joint blocks. The drum settles into the topmost level ledge.
                Tier(-12, 1.02f, 9.3f, 2.56f, C(0x474965), grey, 9);
                for (int j = 0; j < 7; ++j)
                {
                    float p = (j * 17 + index * 3) * .73f;
                    Vector3 d = Radial(j * Tau / 7 + .13f * index);
                    var foot = d * (1.1f + .22f * Cos(p)) - Up * (9.9f + 1.88f * Sin(p));
                    var knee = d * 1.93f - Up * (2.9f + .81f * Cos(p));
                    var top = d * 2.07f - Up * (.34f + .45f * (1 + Cos(p)));
                    Color rock = Color.Lerp(grey, Stone, .26f + .15f * Sin(p));
                    Turn(foot, knee, .36f, 1.05f, grey * .47f, rock, 6);
                    Turn(knee, top, 1.05f, .84f, rock * .86f, chalk, 6, true);
                }
                Tier(-2.8f, 2.44f, 2.15f, 2.81f, grey, chalk, 12);
                Tier(-.65f, 2.81f, .38f, 2.93f, Ochre, Stone, 12);
                Tier(-.27f, 2.93f, .27f, 2.73f, Stone, Limewash, 12);
                Tier(0, 2.44f, .18f, 2.38f, Ochre, Stone);
                Tier(.18f, 2.26f, .21f, 2.18f, Stone, Limewash);
            }

            void Masonry()
            {
                Tier(.39f, 2.07f, shaft + .31f, 1.49f, Stone, Limewash, 32);
                Tier(.4f, 2.11f, .26f, 2.1f, Navy, Cobalt);
                Tier(.66f, 2.10f, .08f, 2.04f, Gold, Shine);
                Tier(shaft + .27f, 1.60f, .12f, 1.68f, Cobalt, Azure);
                Tier(shaft + .39f, 1.68f, .16f, 1.79f, Stone, Limewash);
                Tier(shaft + .55f, 1.79f, .11f, 1.83f, Bronze, Gold);
                // Recessed doors, a bright painted rail and a small brass handle.
                Arch(0, .39f, 2.08f, .64f, 1.34f, Limewash, true);
                Arch(0, .4f, 2.105f, .52f, 1.31f, Navy);
                Arch(0, .42f, 2.126f, .44f, 1.26f, accent);
                for (int i = -2; i <= 2; ++i)
                {
                    float x = i * .157f;
                    Rod(new Vector3(x, .44f, 2.136f),
                        new Vector3(x, 1.68f + Sqrt(.1936f - x * x), 2.136f), .011f, accent * .52f);
                }
                Turn(new Vector3(.26f, 1.13f, 2.13f), new Vector3(.26f, 1.13f, 2.23f), .043f, .085f, Bronze, Gold, 8, true);
                for (int i = 1; i < 6; ++i)
                {
                    float a = i * Tau / 6;
                    Arch(a, 1.20f, 2.012f, .35f, .65f, Limewash, true);
                    Arch(a, 1.28f, 2.03f, .26f, .56f, Cobalt);
                    Arch(a, 1.34f, 2.047f, .19f, .47f, Ink);
                }
                if (lighthouse)
                {
                    Tier(5.72f, 1.80f, .28f, 1.78f, Navy, Azure);
                    Tier(6, 1.78f, .08f, 1.77f, Gold, Shine);
                    for (int j = 0; j < 7; ++j)
                    {
                        Arch(j * Tau / 7, 6.65f, 1.72f, .31f, .67f, Cobalt, true);
                        Arch(j * Tau / 7, 6.72f, 1.74f, .22f, .59f, Ink);
                    }
                }
                Turn(Up * shaft + Z, Up * shaft + 2.55f * Z, .52f, .29f, Cobalt, Navy, 18);
                Turn(Up * shaft + 2.35f * Z, Up * shaft + 2.76f * Z, .38f, .24f, Bronze, Gold, 18, true);
            }

            void Arch(float angle, float bottom, float depth, float r, float straight, Color c, bool surround = false)
            {
                var front = Sin(angle) * X + Cos(angle) * Z;
                var side = Vector3.Cross(Up, front);
                var center = front * depth + Up * (bottom + straight);
                int first = mesh.Vertex(center - side * r - Up * straight, c * .76f);
                mesh.Vertex(center + side * r - Up * straight, c * .76f);
                int mid = mesh.Vertex(center, c);
                for (int j = 0; j <= 10; ++j)
                {
                    var p = center + (Cos(j * PI / 10) * side + Sin(j * PI / 10) * Up) * r;
                    int k = mesh.Vertex(p, c);
                    if (j > 0) mesh.Tri(mid, k - 1, k);
                }
                mesh.Tri(first, first + 1, mid);
                mesh.Tri(first + 1, mid + 1, mid);
                mesh.Tri(first, mid, mid + 11);
                if (!surround) return;
                // Stone returns run into the tapered drum even at the upper jamb.
                for (int j = 0; j < 13; ++j)
                {
                    int next = (j + 1) % 13;
                    Vector3 a = mesh.vertices[first + (j < 2 ? j : j + 1)];
                    Vector3 b = mesh.vertices[first + (next < 2 ? next : next + 1)];
                    int k = mesh.Vertex(a, c);
                    mesh.Vertex(a - .39f * front, c * .62f);
                    mesh.Vertex(b - .39f * front, c * .62f);
                    mesh.Vertex(b, c);
                    mesh.Quad(k, k + 1, k + 2, k + 3);
                }
            }

            void Gallery()
            {
                Tier(2.84f, 1.98f, .22f, 2.29f, Stone, Limewash);
                Tier(3.06f, 2.31f, .16f, 2.31f, Navy, Azure);
                Tier(3.22f, 2.31f, .09f, 2.26f, Gold, Shine);
                for (int j = 0; j < 24; ++j)
                {
                    Vector3 d = Radial((j + .5f) * Tau / 24);
                    var foot = 2.21f * d + Up * 3.30f;
                    Rod(foot, foot + .60f * Up, .036f, Limewash);
                    Rod(foot + .58f * Up, 2.21f * Radial((j + 1.5f) * Tau / 24) + 3.88f * Up, .049f, Cobalt);
                    if (j % 3 == 0) Rod(1.85f * d + 2.45f * Up, 2.18f * d + 3.02f * Up, .09f, Ochre);
                }
                for (int j = 0; j < 4; ++j)
                {
                    float a = j * PI * .5f;
                    float depth = lighthouse ? 1.91f : 1.85f;
                    Arch(a, 3.77f, depth, .57f, 1.01f, Limewash, true);
                    Arch(a, 3.85f, depth + .02f, .46f, .92f, Cobalt);
                    Arch(a, 3.9f, depth + .04f, .38f, .85f, Ink);
                    var p = (Sin(a) * X + Cos(a) * Z) * (depth + .09f) + Up * 4.27f;
                    Rod(p + Up * .37f, p + Up * .8f, .035f, Gold);
                    Turn(p, p + Up * .09f, .32f, .27f, Bronze, Shine, 12, true);
                    Turn(p + Up * .09f, p + Up * .37f, .27f, .19f, Gold, Shine, 12);
                    Turn(p + Up * .37f, p + Up * .48f, .19f, .08f, Gold, Shine, 12, true);
                    Turn(p - Up * .14f, p, .052f, .11f, Bronze, Gold, 8, true);
                }
            }

            float Dome()
            {
                float y = shaft + .66f;
                Tier(y, 1.88f, .15f, 1.86f, Navy, Cobalt, 32);
                y += .15f;
                // Overlapping ceramic courses create thin dark reveals in silhouette.
                for (int k = 0; k < 7; ++k)
                {
                    float a = k * .21f, b = a + .21f;
                    float r = Cos(a) * 1.82f;
                    float next = Cos(b) * 1.82f;
                    float level = y + Sin(a) * 1.61f;
                    var under = Color.Lerp(Navy, Cobalt, k / 7f);
                    var glaze = Color.Lerp(Cobalt, Azure, k / 6f);
                    Turn(Up * (level - .015f), Up * level, r, r + .067f, under, glaze, 32);
                    Turn(Up * level, Up * (y + Sin(b) * 1.61f), r + .067f, next, glaze * .83f, glaze, 32);
                }
                Tier(y + 1.57f, .26f, .14f, .16f, Bronze, Shine, 14);
                return y + 1.71f;
            }

            float Lantern(float peak)
            {
                float y = peak - .35f;
                Tier(y - .14f, .87f, .25f, 1.1f, Navy, Azure);
                Tier(y + .11f, 1.1f, .13f, 1.04f, Gold, Shine);
                Tier(y + .24f, .56f, 1.18f, .56f, Gold, Shine, 16);
                for (int k = 0; k < 8; ++k)
                {
                    var post = .86f * Radial((k + .5f) * Tau / 8) + Up * (y + .24f);
                    Rod(post, post + 1.18f * Up, .052f, Navy);
                }
                Tier(y + 1.42f, 1.09f, .12f, 1.12f, Bronze, Shine);
                Tier(y + 1.54f, 1.12f, .52f, .11f, Cobalt, Azure);
                Tier(y + 2.06f, .17f, .17f, .09f, Gold, Shine, 12);
                return y + 2.23f;
            }

            void Lens(Transform beacon)
            {
                // A moving brass Fresnel lens and two short crossed, feathered strips.
                Turn(.49f * Z, .79f * Z, .47f, .4f, Bronze, Gold, 18, true);
                Turn(.79f * Z, .85f * Z, .33f, .3f, Gold, Shine, 18, true);
                mesh.Flush("Rotating fresnel", porcelain, beacon, save);
                foreach (var axis in new[] { X, Up })
                {
                    int k = mesh.Vertex(.85f * Z - .42f * axis, Shine, 0, .5f);
                    mesh.Vertex(.85f * Z + .42f * axis, Shine, 1, .5f);
                    mesh.Vertex(3.95f * Z + .96f * axis, Shine, 1, 1);
                    mesh.Vertex(3.95f * Z - .96f * axis, Shine, 0, 1);
                    mesh.Quad(k, k + 1, k + 2, k + 3);
                }
                int face = mesh.Vertex(.86f * Z - .56f * (X + Up), Shine, 0, 0);
                mesh.Vertex(.86f * Z + .56f * (X - Up), Shine, 1, 0);
                mesh.Vertex(.86f * Z + .56f * (X + Up), Shine, 1, 1);
                mesh.Vertex(.86f * Z + .56f * (Up - X), Shine, 0, 1);
                mesh.Quad(face, face + 1, face + 2, face + 3);
                mesh.Flush("Narrow rotating lantern light", glow, beacon, save);
            }

            void Sails()
            {
                float radius = lighthouse ? 3.67f : 3.04f + .105f * (index % 3);
                for (int arm = 0; arm < 4; ++arm)
                {
                    float a = arm * PI * .5f;
                    var radial = Up * Cos(a) + X * Sin(a);
                    var across = X * Cos(a) - Up * Sin(a);
                    Vector3 Edge(float t, float side) => radial * Lerp(.73f, radius, t) +
                        across * (side * Lerp(.51f, 1.03f, t)) + Z * (side * .14f);
                    Turn(radial * .12f, radial * (radius + .13f), .092f, .042f, Cedar, Gold, 7, true);
                    Rod(Edge(0, -.77f), Edge(1, -.77f), .032f, Bronze);
                    Rod(Edge(0, .34f), Edge(1, .34f), .026f, Cedar);
                    for (int row = 0; row <= 6; ++row)
                    {
                        float t = row / 6f;
                        Rod(Edge(t, -.8f), Edge(t, .37f), .025f, row % 3 == 0 ? Gold : Cedar);
                        if (row > 0) Rod(Edge(t - 1f / 6, row % 2 == 0 ? .34f : 0),
                            Edge(t, row % 2 == 0 ? 0 : .34f), .017f, Bronze);
                    }
                    for (int row = 0; row < 8; ++row)
                    {
                        var band = row == 6 ? accent : row == 7 || row == 0 ? Cobalt : Limewash;
                        for (int col = 0; col <= 4; ++col)
                        for (int end = 0; end < 2; ++end)
                        {
                            float u = col / 4f, t = (row + end) / 8f;
                            Vector3 v = Edge(t, Lerp(-.76f, -.028f, u)) +
                                Z * (.028f + Sin(PI * u) * (.07f + .12f * Sin(PI * t)));
                            int k = mesh.Vertex(v, band * Lerp(.79f, 1, Sin(PI * u)));
                            if (col > 0 && end == 1) mesh.Quad(k - 3, k - 1, k, k - 2);
                        }
                    }
                }
                Turn(-Z * .15f, Z * .12f, .36f, .42f, Navy, Cobalt, 20, true);
                Turn(.12f * Z, .21f * Z, .41f, .34f, Bronze, Gold, 20, true);
                Turn(.21f * Z, .29f * Z, .26f, .17f, Cobalt, Azure, 16, true);
                Turn(.29f * Z, .36f * Z, .15f, .075f, Gold, Shine, 14, true);
            }

            void Pennant(int side)
            {
                for (int i = 0; i <= 12; ++i)
                for (int j = 0; j < 3; ++j)
                {
                    float u = i / 12f;
                    float length = j == 1 ? 1.27f : 1.76f;
                    Vector3 p = X * (length * u * side) + Up * ((j - 1) * (.30f - .09f * u) +
                        .095f * Sin(6 * u) - .08f * u) - Z * (.21f * Sin(7 * u) + .25f * u);
                    int k = mesh.Vertex(p, j == 1 ? accent : j == 2 ? Gold : accent * .66f);
                    if (i > 0 && j > 0) mesh.Quad(k - 4, k - 1, k, k - 3);
                }
            }
        }
    }
}
