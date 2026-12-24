using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RadioArchipelago.World
{
    /// <summary>Route-side migration flights. All members share one set of feathered meshes per island.</summary>
    public sealed class IslandSkyParade : IDisposable
    {
        private const int MaxBirds = 5;
        private const float FlightSpacing = 87f;
        private const float FirstFlight = 6f;
        private const float Entry = -42f;
        private const float Exit = 25f;
        private static readonly Vector3 Shoulder = new Vector3(.145f, .068f, .04f);
        private static readonly Vector3 Wrist = new Vector3(.615f, .085f, .015f);

        private sealed class Bird
        {
            public Transform body;
            public Transform leftArm, rightArm, leftTips, rightTips;
            public Vector3 offset;
            public float phase, size, beatRate;
        }

        private readonly IslandRoute route;
        private readonly IslandStageDefinition stage;
        private readonly Func<float, float> heightAtDistance;
        private readonly Transform flock;
        private readonly Bird[] birds = new Bird[MaxBirds];
        private readonly Mesh bodyMesh, armMesh, tipMesh;
        private readonly Plumage plumage;
        private int currentPass = int.MinValue;
        private int count;
        private float direction, elevation, time, approachSpeed;
        private Vector3 center, forward, right;
        private bool disposed;

        public IslandSkyParade(Transform parent, IslandStageDefinition definition, IslandRoute route,
            Func<float, float> heightAtDistance, Material vertexMaterial)
        {
            stage = definition;
            this.route = route;
            this.heightAtDistance = heightAtDistance;
            plumage = Plumage.For(definition.FinishTheme);
            flock = new GameObject(plumage.name + " • migrating flock").transform;
            flock.SetParent(parent, false);
            flock.gameObject.SetActive(false);

            bodyMesh = BuildBird(plumage);
            armMesh = BuildWing(plumage);
            tipMesh = BuildPrimaries(plumage);
            for (int i = 0; i < birds.Length; i++)
            {
                var bird = new Bird();
                bird.body = Part(flock, bodyMesh, vertexMaterial, Vector3.zero);
                bird.leftArm = Part(bird.body, armMesh, vertexMaterial, Vector3.Reflect(Shoulder, Vector3.right));
                bird.leftArm.localScale = new Vector3(-1, 1, 1);
                bird.rightArm = Part(bird.body, armMesh, vertexMaterial, Shoulder);
                bird.leftTips = Part(bird.leftArm, tipMesh, vertexMaterial, Wrist);
                bird.rightTips = Part(bird.rightArm, tipMesh, vertexMaterial, Wrist);
                birds[i] = bird;
            }
        }

        private static Transform Part(Transform parent, Mesh mesh, Material material, Vector3 origin)
        {
            var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(parent, false);
            part.transform.localPosition = origin;
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return part.transform;
        }

        // The crossing point belongs to the island, independent of camera smoothing or lateral player input.
        // Spacing exceeds the entire crossing window, so there is never a visible pool reassignment.
        public void Tick(float routeDistance, float deltaTime)
        {
            if (disposed || flock == null) return;
            time += Mathf.Clamp(deltaTime, 0f, .1f);
            float relative = routeDistance - stage.StartDistance - FirstFlight;
            int pass = Mathf.FloorToInt((relative - Entry) / FlightSpacing);
            float progress = relative - pass * FlightSpacing;
            if (progress >= Exit)
            {
                if (flock.gameObject.activeSelf) flock.gameObject.SetActive(false);
                return;
            }

            if (pass != currentPass)
                BeginCrossing(pass, routeDistance - progress);
            if (!flock.gameObject.activeSelf) flock.gameObject.SetActive(true);

            // Approach from over the ridge, dip into a shallow glide, then pull up beyond the opposite edge.
            float phase = progress * .095f;
            float rise = 1.8f * (1 - Mathf.Cos(phase)) + .3f * Mathf.Sin(time * 1.1f);
            float sweep = progress * approachSpeed + Mathf.Sin(time * .77f + pass) * .85f;
            float drift = .34f * Mathf.Sin(time * .93f) - progress * .28f;
            float entrance = Ease(Entry, Entry + 14, progress) * (1 - Ease(Exit - 7, Exit, progress));
            float bank = 12 * Mathf.Sin(phase + pass) + 5 * Mathf.Sin(time * .92f);
            float lift = .17f * Mathf.Sin(phase);
            Vector3 velocity = right * (direction * approachSpeed) - forward * .28f + Vector3.up * lift;
            Quaternion facing = Quaternion.LookRotation(velocity);
            float flightFloor = Mathf.Max(elevation, heightAtDistance(routeDistance) + 8.9f);

            for (int i = 0; i < count; i++)
            {
                Bird bird = birds[i];
                float pulse = time * bird.beatRate + bird.phase;
                // Pause between short bursts of flapping. The wrist follows the shoulder on each stroke.
                float power = Mathf.Lerp(.14f, 1, Ease(-.65f, .32f, Mathf.Sin(time * 2.38f + bird.phase)));
                float stroke = Mathf.Sin(pulse) * power;
                float bend = Mathf.Sin(pulse - 1.12f) * power;
                float side = direction * (sweep + bird.offset.x + .32f * Mathf.Sin(time + bird.phase));
                float depth = drift + bird.offset.z + .5f * Mathf.Sin(phase + bird.phase);
                Vector3 position = center + right * side + forward * depth;
                position.y = flightFloor + rise + bird.offset.y + .32f * Mathf.Sin(phase + bird.phase) - .055f * stroke;
                var rotation = facing * Quaternion.Euler(2.3f * bend, 6 * Mathf.Cos(time + bird.phase),
                    bank + 5 * Mathf.Sin(time * .75f + bird.phase));
                bird.body.SetPositionAndRotation(position, rotation);
                bird.body.localScale = Vector3.one * (bird.size * Mathf.Max(.002f, entrance));
                float arm = 11 + 39 * stroke;
                float tip = -9 + 26 * bend - 12 * stroke;
                bird.leftArm.localRotation = Quaternion.AngleAxis(-arm, Vector3.forward);
                bird.rightArm.localRotation = Quaternion.AngleAxis(arm, Vector3.forward);
                bird.leftTips.localRotation = bird.rightTips.localRotation = Quaternion.AngleAxis(tip, Vector3.forward);
            }
        }

        private void BeginCrossing(int pass, float station)
        {
            currentPass = pass;
            var frame = route.Evaluate(station);
            var heading = route.Evaluate(station + Mathf.Max(0, stage.CameraHeadingLead - 1));
            right = heading.Right;
            forward = heading.Tangent;
            direction = ((pass + (int)stage.FinishTheme) & 1) == 0 ? 1 : -1;
            approachSpeed = .46f + .07f * Mathf.Cos(pass * 1.9f);
            center = frame.Position + forward * (13.5f + 1.8f * Mathf.Sin(pass * 2.31f));
            elevation = heightAtDistance(station) + 9.55f;
            // Adjacent high ground on a climb can otherwise swallow a bird when it crosses the route.
            for (int step = 1; step <= 5; step++)
                elevation = Mathf.Max(elevation, heightAtDistance(station + step * 4) + 6.25f);
            count = 3 + Mathf.Abs(pass + (int)stage.FinishTheme) % 3;
            for (int i = 0; i < birds.Length; i++)
            {
                Bird bird = birds[i];
                bird.body.gameObject.SetActive(i < count);
                float seed = i * 2.38f + pass * 3.19f;
                bird.phase = seed;
                bird.beatRate = plumage.speed * (1 + .1f * Mathf.Sin(seed));
                bird.size = (i == 0 ? 1.06f : .80f - .066f * i) * (1 + .07f * Mathf.Sin(seed));
                // A loose echelon with two deeper birds breaking the line, rather than a regular V.
                switch (i)
                {
                    case 0: bird.offset = new Vector3(1.8f, 0, -.8f); break;
                    case 1: bird.offset = new Vector3(-1.6f, 1.35f, 3); break;
                    case 2: bird.offset = new Vector3(-4.6f, .28f, 1.1f); break;
                    case 3: bird.offset = new Vector3(-7.5f, 2.05f, 5.8f); break;
                    default: bird.offset = new Vector3(5.8f, 2.2f, 8.2f); break;
                }
                bird.offset.y += .48f * Mathf.Sin(seed);
            }
        }

        private static float Ease(float min, float max, float value)
        {
            float t = Mathf.InverseLerp(min, max, value);
            return t * t * (3 - 2 * t);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (flock != null)
            {
                flock.gameObject.SetActive(false);
                Release(flock.gameObject);
            }
            Release(bodyMesh);
            Release(armMesh);
            Release(tipMesh);
        }

        private static void Release(UnityEngine.Object item)
        {
            if (item == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(item);
            else UnityEngine.Object.DestroyImmediate(item);
        }

        // Individual profiles combine a cap, eye mask, pale belly and a contrasting throat patch.
        private readonly struct Plumage
        {
            public readonly string name;
            public readonly Color back, belly, bib, crown, wing, quill, stripe, bill;
            public readonly float tail, fork, span, roundness, speed;
            public readonly bool tern;

            private Plumage(string name, int back, int belly, int bib, int crown, int wing, int quill, int stripe,
                int bill, float tail, float fork, float span, float roundness, float speed, bool tern = false)
            {
                this.name = name;
                this.back = Ink(back);
                this.belly = Ink(belly);
                this.bib = Ink(bib);
                this.crown = Ink(crown);
                this.wing = Ink(wing);
                this.quill = Ink(quill);
                this.stripe = Ink(stripe);
                this.bill = Ink(bill);
                this.tail = tail;
                this.fork = fork;
                this.span = span;
                this.roundness = roundness;
                this.speed = speed;
                this.tern = tern;
            }

            public static Plumage For(IslandFinishTheme theme)
            {
                switch (theme)
                {
                    case IslandFinishTheme.CoralShore:
                        return new Plumage("Reef tern", 0xC5EBEC, 0xFFFAE7, 0xFFFBEC, 0x173951,
                            0xC4E0E4, 0x365E73, 0xFFFFF7, 0xFF7145, 1.08f, .45f, 1.11f, .91f, 11.2f, true);
                    case IslandFinishTheme.MoonCrystalGarden:
                        return new Plumage("Moon flycatcher", 0x8DB8F4, 0xEDFCFF, 0xD1FFFF, 0x4D549E,
                            0x8EA9F1, 0x4A54A7, 0xACFFFF, 0xFFCE7B, 1.80f, .58f, 1.03f, .93f, 12.8f);
                    case IslandFinishTheme.AmberAutumn:
                        return new Plumage("Orchard robin", 0xA74622, 0xFFF2BF, 0xFF891F, 0x7C391F,
                            0xD97024, 0x693A39, 0xFFE777, 0xFFD95D, .76f, .04f, .78f, 1.13f, 17.8f);
                    default:
                        return new Plumage("Meadow swallow", 0x16718A, 0xFFF3D2, 0xFF612F, 0x114060,
                            0x258AA0, 0x193658, 0x8DEEDE, 0xF2A84E, 1.36f, .55f, 1, .92f, 16.5f);
                }
            }
        }

        private static Color Ink(int hex) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f,
            (hex & 255) / 255f).linear;

        private static Mesh BuildBird(Plumage p)
        {
            var form = new FeatherMesh();
            float r = p.roundness;
            form.Begin(Vector3.right, Vector3.up, 16);
            form.Ring(new Vector3(0, .045f, -.76f), .022f, .022f, p.back, p.belly);
            form.Ring(new Vector3(0, .025f, -.51f), .112f, .095f, p.back, p.belly);
            form.Ring(new Vector3(0, 0, -.29f), .198f * r, .165f * r, p.back, p.belly);
            form.Ring(Vector3.zero, .246f * r, .219f * r, p.back, p.belly);
            form.Ring(new Vector3(0, .02f, .18f), .233f * r, .218f * r, p.back, p.bib);
            form.Ring(new Vector3(0, .09f, .33f), .202f * r, .177f * r, p.crown, p.bib);
            form.Ring(new Vector3(0, .145f, .46f), .21f * r, .193f * r, p.crown, p.bib);
            form.Ring(new Vector3(0, .151f, .57f), .198f * r, .17f * r, p.crown, p.bib);
            form.Ring(new Vector3(0, .14f, .68f), .145f * r, .126f * r, p.crown, p.belly);
            form.Ring(new Vector3(0, .125f, .734f), .063f, .063f, p.crown, p.bib);
            form.End();

            Color dark = Ink(0x182239);
            float billEnd = p.tern ? 1.065f : .893f;
            form.Begin(Vector3.right, Vector3.up, 10);
            form.Ring(new Vector3(0, .114f, .642f), .106f, .059f, p.bill, dark);
            form.Ring(new Vector3(0, .108f, .734f), .091f, .050f, p.bill, p.bill * .68f);
            form.Ring(new Vector3(0, .092f, billEnd), .005f, .008f, p.bill, dark);
            form.End();

            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 eye = new Vector3(side * .165f * r, .157f, .603f);
                form.Plume(eye - Vector3.forward * .082f, eye + Vector3.forward * .082f, .037f, .084f, p.belly, p.belly);
                eye.x += side * .021f;
                form.Plume(eye - Vector3.forward * .062f, eye + Vector3.forward * .062f, .047f, .069f, dark, dark);
                var glint = eye + new Vector3(.041f * side, .025f, .015f);
                form.Plume(glint - Vector3.forward * .018f, glint + Vector3.forward * .018f, .015f, .017f, Color.white, Color.white);
            }

            // Rectrices overlap at their roots and splay at the tip. The inner fan is short on swallows.
            for (int i = -3; i <= 3; i++)
            {
                float edge = Mathf.Abs(i) / 3f;
                float length = p.tail * (1 - p.fork * (1 - edge * edge * edge));
                float width = i / 3f * (.25f + p.fork * .34f);
                Vector3 start = new Vector3(.019f * i, .021f, -.43f);
                Vector3 end = new Vector3(width, .108f + .085f * edge, -.43f - length);
                form.Plume(start, end, .092f - .027f * edge, .026f, p.back, edge > .9f ? p.stripe : p.quill);
            }
            return form.Bake(p.name);
        }

        private static Mesh BuildWing(Plumage p)
        {
            var form = new FeatherMesh();
            form.Begin(Vector3.back, Vector3.up, 10);
            form.Ring(new Vector3(-.065f, 0, 0), .16f, .063f, p.back, p.belly);
            form.Ring(new Vector3(.115f, .024f, -.022f), .30f, .071f, p.back, p.belly);
            form.Ring(new Vector3(.39f, .082f, .015f), .294f, .063f, p.wing, p.stripe);
            form.Ring(Wrist, .242f, .045f, p.wing, p.belly);
            form.Ring(Wrist + new Vector3(.075f, .001f, -.018f), .151f, .027f, p.stripe, p.belly);
            form.End();
            for (int i = 0; i < 6; i++)
            {
                float u = i / 5f;
                Vector3 start = new Vector3(.085f + u * .46f, .013f + u * .069f, .085f);
                Vector3 end = new Vector3(.04f + u * .66f, -.06f + u * .059f, -.374f - .085f * u);
                form.Plume(start, end, .096f, .027f, p.wing, i < 4 ? p.quill : p.stripe);
            }
            return form.Bake("Wing coverts");
        }

        private static Mesh BuildPrimaries(Plumage p)
        {
            var form = new FeatherMesh();
            form.Begin(Vector3.back, Vector3.up, 10);
            form.Ring(new Vector3(-.075f, 0, 0), .18f, .037f, p.wing, p.belly);
            form.Ring(Vector3.zero, .238f, .045f, p.wing, p.belly);
            form.Ring(new Vector3(.255f * p.span, -.016f, -.05f), .215f, .040f, p.stripe, p.belly);
            form.Ring(new Vector3(.62f * p.span, -.093f, -.232f), .143f, .030f, p.wing, p.stripe);
            form.Ring(new Vector3(.79f * p.span, -.109f, -.34f), .039f, .011f, p.quill, p.quill);
            form.End();
            for (int i = 0; i < 7; i++)
            {
                float u = i / 6f;
                float span = Mathf.Lerp(1.03f, .155f, u) * p.span;
                Vector3 start = new Vector3(.06f * (1 - u), 0, .17f - .32f * u);
                Vector3 end = new Vector3(span, -.12f - .075f * u, -.42f - .225f * Mathf.Sin(u * 2.53f));
                form.Plume(start, end, .083f + .035f * u, .023f, p.wing, i == 2 ? p.stripe : p.quill);
            }
            return form.Bake("Swept flight feathers");
        }

        // Loft closed sections in the span or body direction. No mesh uploads or allocations during play.
        private sealed class FeatherMesh
        {
            private readonly List<Vector3> vertices = new List<Vector3>(640);
            private readonly List<int> triangles = new List<int>(2800);
            private readonly List<Color> colors = new List<Color>(640);
            private Vector3 axisA, axisB;
            private int first, sides;

            public void Begin(Vector3 across, Vector3 up, int segments)
            {
                axisA = across;
                axisB = up;
                sides = segments;
                first = vertices.Count;
            }

            public void Ring(Vector3 center, float width, float thickness, Color upper, Color lower)
            {
                int start = vertices.Count;
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * Mathf.PI * 2 / sides;
                    float y = Mathf.Sin(angle);
                    vertices.Add(center + axisA * (width * Mathf.Cos(angle)) + axisB * (thickness * y));
                    colors.Add(Color.Lerp(lower, upper, Mathf.SmoothStep(0, 1, .5f + 1.65f * y)));
                    if (first == start) continue;
                    int a = start + i;
                    int b = start + (i + 1) % sides;
                    Triangle(a - sides, b - sides, a);
                    Triangle(a, b - sides, b);
                }
            }

            public void End()
            {
                int last = vertices.Count - sides;
                for (int i = 1; i < sides - 1; i++)
                {
                    Triangle(first, first + i + 1, first + i);
                    Triangle(last, last + i, last + i + 1);
                }
            }

            public void Plume(Vector3 start, Vector3 end, float width, float thickness, Color root, Color tip)
            {
                Vector3 along = (end - start).normalized;
                Vector3 across = Vector3.Cross(Vector3.up, along).normalized;
                Begin(across, Vector3.Cross(along, across), 6);
                Ring(start, width * .27f, thickness * .38f, root, root);
                Ring(Vector3.Lerp(start, end, .31f), width, thickness, root, root);
                Ring(Vector3.Lerp(start, end, .69f), width * .9f, thickness * .81f, tip, tip);
                Ring(Vector3.Lerp(start, end, .94f), width * .53f, thickness * .44f, tip, tip);
                Ring(end, width * .055f, thickness * .09f, tip, tip);
                End();
            }

            private void Triangle(int a, int b, int c)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }

            public Mesh Bake(string name)
            {
                var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
