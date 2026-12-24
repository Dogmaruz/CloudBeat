using System;
using System.Collections.Generic;
using System.IO;
using CloudBeat.Game;
using RadioArchipelago.UI;
using RadioArchipelago.World;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    // Sample the *visible* perimeter, including places where land crosses the
    // sheet. Mesh borders alone also include buried edges and FBX chunk seams.
    internal static class IslandBankAuthoring
    {
        private const float Step = .16f;
        [Serializable] private sealed class PathData { public Vector3[] points = null; }
        private static readonly Vector2Int[] Cross =
            { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        [MenuItem("Radio Archipelago/Nature/Bake river and pool banks")]
        public static void Bake()
        {
            foreach (var entry in Resources.Load<RadioIslandMenuCatalog>(RadioIslandMenuCatalog.ResourcePath).Islands)
                Bake(entry.Definition);
            AssetDatabase.Refresh();
        }

        private static void Bake(IslandStageDefinition def)
        {
            var water = new Dictionary<Vector2Int, float>();
            var flow = new Dictionary<Vector2Int, Vector2>();
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(def.Prefab, preview);
                using var surface = new IslandWaterDynamics(model.transform, def);
                Sample(model, water, flow);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
            WriteBanks(def, water, flow);
        }

        private static void Sample(GameObject model, Dictionary<Vector2Int, float> water, Dictionary<Vector2Int, Vector2> flow)
        {
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                if (!renderer || !renderer.sharedMaterial || !renderer.sharedMaterial.shader.name.Contains("Water")) continue;
                if (!filter.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord2)) continue;
                using var meshes = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh);
                var mesh = meshes[0];
                using var current = new NativeArray<Vector3>(mesh.vertexCount, Allocator.Temp);
                mesh.GetUVs(2, current);
                using var source = new NativeArray<Vector3>(mesh.vertexCount, Allocator.Temp);
                mesh.GetVertices(source);
                var vertices = new Vector3[mesh.vertexCount];
                for (int i = 0; i < vertices.Length; i++) vertices[i] = filter.transform.TransformPoint(source[i]);
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    using var indices = new NativeArray<int>(mesh.GetSubMesh(sub).indexCount, Allocator.Temp);
                    mesh.GetIndices(indices, sub);
                    for (int i = 0; i < indices.Length; i += 3)
                    {
                        int a = indices[i], b = indices[i+1], c = indices[i+2];
                        if (current[a].z > 0 || current[b].z > 0 || current[c].z > 0) continue;
                        Raster(water, flow, current[a], vertices[a], vertices[b], vertices[c]);
                    }
                }
            }

        }

        private static void WriteBanks(IslandStageDefinition def, Dictionary<Vector2Int, float> water,
            Dictionary<Vector2Int, Vector2> flow)
        {
            var index = new IslandTerrainClearanceDiagnostics.HeightIndex(def.Prefab, new IslandTerrainClearanceDiagnostics.Report());
            var route = new IslandRoute(JsonUtility.FromJson<PathData>(def.RouteJson.text).points,
                IslandElevationProfile.FromJson(def.ElevationJson.text));
            var path = new List<Vector3>();
            for (float d = 0; d < route.Length; d += .45f) path.Add(route.Evaluate(d).Position);
            var wet = new HashSet<Vector2Int>();
            foreach (var pair in water)
            {
                var p = new Vector3(pair.Key.x * Step, pair.Value, pair.Key.y * Step);
                if (!index.TryHeight(p, false, out float y, out _, out _) || y < p.y) wet.Add(pair.Key);
            }
            var edges = new List<Vector2Int>();
            foreach (var key in wet)
            {
                foreach (var offset in Cross)
                    if (!wet.Contains(key+offset)) { edges.Add(key); break; }
            }
            // Stable shuffle before thinning avoids a bias to one side of the grid.
            edges.Sort((a,b) => a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            var random = new System.Random(2871);
            for (int i = edges.Count-1; i > 0; i--)
            {
                int j = random.Next(i+1);
                (edges[i], edges[j]) = (edges[j], edges[i]);
            }
            var taken = new HashSet<Vector2Int>();
            string output = "Assets/Resources/RadioArchipelago/" + def.Prefab.name + "Banks.bytes";
            using var writer = new BinaryWriter(File.Create(output));
            writer.Write(2);
            int count = 0;
            foreach (var key in edges)
            {
                if (taken.Contains(key)) continue;
                Vector3 p = new Vector3(key.x * Step, water[key], key.y * Step);
                Vector3 land = Vector3.zero;
                for (int x = -4; x <= 4; x++)
                for (int z = -4; z <= 4; z++)
                    if (!wet.Contains(key + new Vector2Int(x,z))) land += new Vector3(x,0,z);
                if (land.sqrMagnitude < 64) continue;
                land.Normalize();
                // Reject exposed waterfall lips and bridges. A rock must have
                // real soil behind it and must stay below nearby tile bottoms.
                if (!index.TryHeight(p + land * .37f, false, out float bank, out string mat, out _)
                    || mat.Contains("Bridge") || bank < p.y - .85f || bank > p.y + .87f) continue;
                if (index.TryHeight(p, true, out float existing, out _, out _) && existing > p.y+.19f) continue;
                float headroom = 2;
                float limit = def.LateralScale * JumpPhysics.HorizontalLimit + 1.7f;
                foreach (Vector3 v in path)
                {
                    if ((v.x-p.x)*(v.x-p.x)+(v.z-p.z)*(v.z-p.z) > limit*limit) continue;
                    headroom = Mathf.Min(headroom, v.y + def.TileElevation - .53f - p.y);
                }
                if (headroom < .09f) continue;
                writer.Write(p.x); writer.Write(p.y); writer.Write(p.z);
                writer.Write(Mathf.Atan2(land.z, land.x));
                writer.Write(bank-p.y); writer.Write(headroom);
                var lily = p-land*.83f;
                bool deep = wet.Contains(new Vector2Int(Mathf.RoundToInt(lily.x/Step),Mathf.RoundToInt(lily.z/Step)));
                var direction = deep ? flow[key] : Vector2.zero;
                writer.Write(direction.x); writer.Write(direction.y);
                count++;
                for (int x = -3; x <= 3; x++)
                for (int z = -3; z <= 3; z++)
                    if (x*x+z*z <= 9) taken.Add(key + new Vector2Int(x,z));
            }
            Debug.Log($"{def.name}: {count} bank sites from {edges.Count} shoreline cells.");
        }

        private static void Raster(Dictionary<Vector2Int,float> water, Dictionary<Vector2Int, Vector2> flow,
            Vector3 direction, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 normal = Vector3.Cross(b-a,c-a);
            if (Mathf.Abs(normal.y) < .000001f || Mathf.Abs(normal.y) < .88f * normal.magnitude) return;
            Vector3 min = Vector3.Min(a, Vector3.Min(b,c));
            Vector3 max = Vector3.Max(a, Vector3.Max(b,c));
            for (int x = Mathf.CeilToInt(min.x/Step); x <= max.x/Step; x++)
            for (int z = Mathf.CeilToInt(min.z/Step); z <= max.z/Step; z++)
            {
                float dx = x*Step-a.x, dz = z*Step-a.z;
                float u = ((c.x-a.x)*dz - (c.z-a.z)*dx) / normal.y;
                float v = ((b.z-a.z)*dx - (b.x-a.x)*dz) / normal.y;
                if (u < -.0001f || v < -.0001f || u+v > 1.0001f) continue;
                float y = a.y + u*(b.y-a.y) + v*(c.y-a.y);
                var cell = new Vector2Int(x,z);
                if (water.TryGetValue(cell, out float current) && y <= current) continue;
                water[cell] = y;
                flow[cell] = direction;
            }
        }
    }
}
