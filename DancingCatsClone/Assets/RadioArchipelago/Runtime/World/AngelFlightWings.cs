using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RadioArchipelago.World
{
    /// <summary>
    /// A pair of translucent wings following the courier's moving shoulders.
    /// A separate renderer keeps their span out of the rig and camera bounds.
    /// </summary>
    internal sealed class AngelFlightWings : IDisposable
    {
        static readonly int Flight = Shader.PropertyToID("_Flight");
        readonly Transform mount;
        readonly MeshRenderer renderer;
        readonly Material material;
        readonly Mesh pair;
        public bool Visible => renderer && renderer.enabled && renderer.gameObject.activeInHierarchy;
        public float Stroke { get; private set; }
#if UNITY_EDITOR
        internal Transform EditorMount => mount;
#endif

        internal AngelFlightWings(Transform parent)
        {
            var shader = Resources.Load<Shader>("CloudBeat/AngelPlumes");
            if (!shader) throw new InvalidOperationException("Missing Cloud Beat angel plume shader.");
            mount = new GameObject("Angel wings").transform;
            mount.SetParent(parent, false);
            pair = CreatePair();
            mount.gameObject.AddComponent<MeshFilter>().sharedMesh = pair;
            renderer = mount.gameObject.AddComponent<MeshRenderer>();
            renderer.enabled = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            material = new Material(shader) { name = "Pearl feathers", hideFlags = HideFlags.DontSave };
            renderer.sharedMaterial = material;
        }

        internal void Present(CourierMotion motion, float progress)
        {
            // The same chart progress drives the turn and both strokes. Pausing
            // holds the pose, and two long jumps in a row each start folded.
            Transform pivot = motion.WingFrame;
            if (!pivot || progress <= 0f || progress >= 1f) { Hide(); return; }
            float size = motion.transform.localScale.y / .64f;
            float spread = Mathf.SmoothStep(0, 1, Mathf.Clamp01(progress / .125f)) *
                Mathf.SmoothStep(0, 1, Mathf.Clamp01((1 - progress) / .115f));
            float phase = 2 * Mathf.PI * (progress * Mathf.Max(2, motion.AirTime * 2.6f) - .09f);
            Stroke = Mathf.Sin(phase);
            float sweep = Mathf.Cos(phase);
            // Exact socket pose after CourierMotion.LateUpdate. Do not smooth
            // it: interpolation would detach the wing roots during a spin.
            mount.SetPositionAndRotation(pivot.TransformPoint(motion.WingSocket), pivot.rotation);
            mount.localScale = Vector3.one * size;
            material.SetVector(Flight, new Vector4(spread, Stroke, sweep, progress));
            renderer.enabled = true;
        }

        internal void Hide()
        {
            if (renderer && renderer.enabled) renderer.enabled = false;
            Stroke = 0;
        }

        // One draw call. Each feather is a separate closed, tapered volume
        // swept along a quadratic spine. Later rows overlap like soft coverts.
        static Mesh CreatePair()
        {
            const int rings = 12, sides = 10;
            var vertices = new List<Vector3>(2400);
            var uv = new List<Vector2>(2400);
            var triangles = new List<int>(12800);
            foreach (int sign in new[] { -1, 1 })
            {
                // Long outer primaries, descending in length towards the body.
                Plume(.20f,-.06f, .44f,-.27f, .79f,-.255f, .131f, .07f, .10f);
                Plume(.20f,-.04f, .58f,-.13f, 1.05f,-.085f, .151f, .03f, .31f);
                Plume(.21f, .00f, .65f,-.05f, 1.24f, .185f, .161f,-.01f, .54f);
                Plume(.21f, .02f, .72f, .12f, 1.35f, .535f, .185f,-.05f, .79f);
                // A second, rounder fan catches the light at the shoulder.
                Plume(.16f,-.09f, .35f,-.18f, .60f,-.13f, .135f,-.092f,.35f);
                Plume(.17f,-.05f, .40f,-.03f, .81f, .045f,.147f,-.127f,.58f);
                Plume(.18f, .00f, .52f, .10f, .94f, .306f,.158f,-.161f,.79f);
                Plume(.19f, .01f, .32f, .40f, .74f, .338f,.188f,-.195f,.97f);

                void Plume(float x0,float y0,float xm,float ym,float x1,float y1,
                    float radius,float depth,float tier)
                {
                    var a = new Vector2(x0,y0);
                    var b = new Vector2(xm,ym);
                    var c = new Vector2(x1,y1);
                    int start = vertices.Count;
                    for (int i=0; i<=rings; i++)
                    {
                        float u = Mathf.PI * i / rings;
                        float t = .5f - .5f * Mathf.Cos(u);
                        var left = Vector2.Lerp(a,b,t);
                        var right = Vector2.Lerp(b,c,t);
                        var p = Vector2.Lerp(left,right,t);
                        var normal = Vector2.Perpendicular(right-left).normalized;
                        float width = Mathf.Sin(u) * radius * (.72f + .52f * t);
                        float z = depth + (.17f - .14f * tier) * t * t;
                        int count = i==0 || i==rings ? 1 : sides;
                        for (int j=0; j<count; j++)
                        {
                            float angle = 2 * Mathf.PI * j / sides;
                            var v = p + normal * (width * Mathf.Cos(angle));
                            vertices.Add(new Vector3(sign * v.x,v.y,z + width * .54f * Mathf.Sin(angle)));
                            uv.Add(new Vector2(t,tier));
                        }
                    }

                    void Triangle(int x,int y,int z)
                    {
                        triangles.Add(x);
                        triangles.Add(sign>0 ? y : z);
                        triangles.Add(sign>0 ? z : y);
                    }
                    int tip = vertices.Count-1;
                    for (int j=0; j<sides; j++)
                    {
                        int a0=start+1+j, b0=start+1+(j+1)%sides;
                        Triangle(start,b0,a0);
                        for (int i=1; i<rings-1; i++,a0+=sides,b0+=sides)
                        {
                            Triangle(a0,b0,a0+sides);
                            Triangle(a0+sides,b0,b0+sides);
                        }
                        Triangle(a0,b0,tip);
                    }
                }
            }
            var mesh = new Mesh { name="Cloud Beat angel feathers", hideFlags=HideFlags.DontSave };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            // Cover the full range of the shader's shoulder and tip rotation.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(3.4f, 3f, 2.2f));
            mesh.UploadMeshData(true);
            return mesh;
        }

        public void Dispose()
        {
            Hide();
            if (Application.isPlaying)
            {
                Object.Destroy(pair);
                Object.Destroy(material);
            }
            else
            {
                Object.DestroyImmediate(pair);
                Object.DestroyImmediate(material);
            }
            // The owning island removes the mount together with its view root.
        }
    }
}
