using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RadioArchipelago.World
{
    /// <summary>One island-local mesh for light through the canopy and slow drifting seeds.</summary>
    internal sealed class IslandAirLight : IDisposable
    {
        private readonly Mesh mesh;
        private readonly Material material;
        private readonly GameObject node;

        public IslandAirLight(Transform parent, IslandRoute route, IslandFinishTheme theme)
        {
            var random = new System.Random(18492 + (int)theme);
            float Range(float lower, float upper) => Mathf.Lerp(lower, upper, (float)random.NextDouble());

            int groups = Mathf.CeilToInt(route.Length / 28f);
            int motes = Application.isMobilePlatform ? 15 : 25;
            int faces = groups * (motes + 3) + 1;
            var anchors = new Vector3[faces * 4];
            var attributes = new Vector4[anchors.Length];
            var triangles = new int[faces * 6];
            int face = 0;
            void Quad(Vector3 center, float width, float seed)
            {
                int first = face * 4;
                for (int i = 0; i < 4; i++)
                {
                    anchors[first + i] = center;
                    attributes[first + i] = new Vector4(i == 1 || i == 2 ? 1 : -1, i < 2 ? 0 : 1, width, seed);
                }
                int t = face++ * 6;
                triangles[t] = first;
                triangles[t + 1] = first + 1;
                triangles[t + 2] = first + 2;
                triangles[t + 3] = first;
                triangles[t + 4] = first + 2;
                triangles[t + 5] = first + 3;
            }

            // A single solar halo, projected and depth-filtered in the shader.
            Quad(Vector3.zero, -2, 0);
            for (int group = 0; group < groups; group++)
            {
                float station = (group + .48f) * route.Length / groups;
                var frame = route.Evaluate(station);
                float side = (group & 1) == 0 ? 1 : -1;
                Vector3 glade = frame.Position + frame.Right * (side * Range(4.5f, 9.5f));
                Quad(glade, Range(2.4f, 3.8f), Range(.1f, 6));
                Quad(glade + frame.Right * side * 2.4f, Range(.42f, .8f), Range(.1f, 6));
                Quad(glade - frame.Right * side * 2.1f, Range(.75f, 1.4f), Range(.1f, 6));

                for (int i = 0; i < motes; i++)
                {
                    var meadow = route.Evaluate(station + Range(-14, 14));
                    var center = meadow.Position + meadow.Right * Range(2.6f, 8.6f) * (i % 2 == 0 ? 1 : -1);
                    center.y += Range(.7f, 5.3f);
                    Quad(center, -Range(.045f, .132f), Range(.1f, 6));
                }
            }

            mesh = new Mesh { name = "Drifting seed and skylight anchors", hideFlags = HideFlags.DontSave };
            mesh.vertices = anchors;
            mesh.SetUVs(0, attributes);
            mesh.triangles = triangles;
            var bounds = mesh.bounds;
            bounds.Expand(42);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
            material = new Material(Resources.Load<Shader>("RadioArchipelago/FilteredSun"))
                { name = "Filtered sunlight", hideFlags = HideFlags.DontSave };
            node = new GameObject("Light in the air", typeof(MeshFilter), typeof(MeshRenderer));
            node.transform.SetParent(parent, false);
            node.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        public void Dispose()
        {
            if (node != null) node.SetActive(false);
            if (Application.isPlaying)
            {
                Object.Destroy(node);
                Object.Destroy(mesh);
                Object.Destroy(material);
            }
            else
            {
                Object.DestroyImmediate(node);
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(material);
            }
        }
    }
}
