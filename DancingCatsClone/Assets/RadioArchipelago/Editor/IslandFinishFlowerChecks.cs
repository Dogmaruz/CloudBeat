using System;
using System.IO;
using RadioArchipelago.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    /// <summary>Checks the generated finale meadow's real meshes and safe collection corridor.</summary>
    public static class IslandFinishFlowerChecks
    {
        [Serializable] private sealed class Report
        {
            public bool passed;
            public int cornflowers, daisies, dandelions, lowCorridorFlowers, wildflowers, butterflies;
            public int renderers, triangles, vertices, flatSamples;
            public float maxCorridorPlantHeight, maxGroundError, butterflyMotion;
            public bool noColliders, completeDisposal;
            public string scope = "Generated flowers and butterflies along the real curved Emerald finish. Check ground support across the reward path, low plants in the running lane, bounded batched geometry and cleanup.";
        }

        [MenuItem("Radio Archipelago/Floating archipelago/Check finish flower meadow")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Flower meadow checks need stable Edit Mode.");
            var definition = AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(IslandAbyssJobs.DefinitionPath);
            if (definition == null || definition.Prefab == null)
                throw new InvalidOperationException("The current island definition is unavailable.");
            var scene = EditorSceneManager.NewPreviewScene();
            var node = new GameObject("Finish flower meadow validation");
            SceneManager.MoveGameObjectToScene(node, scene);
            var report = new Report();
            try
            {
                var glade = node.AddComponent<IslandFinishGlade>();
                var path = IslandFinishPresentationChecks.ReadPath(definition, out var route, out _);
                var landing = path.LandingFrame;
                glade.Configure(landing.Position, landing.Tangent, path.GroundHeight, path.CoinRunLength, 14,
                    Borrow(definition.Prefab, "Terrain"), Borrow(definition.Prefab, "Cliffs"),
                    Borrow(definition.Prefab, "Grass"), Borrow(definition.Prefab, "Foliage"), 71237,
                    definition.FinishTheme, null, path);
                report.cornflowers = glade.CornflowerCount;
                report.daisies = glade.DaisyCount;
                report.dandelions = glade.DandelionCount;
                report.lowCorridorFlowers = glade.LowCorridorFlowerCount;
                report.wildflowers = glade.WildflowerCount;
                report.butterflies = glade.ButterflyCount;
                report.maxCorridorPlantHeight = glade.MaxCorridorPlantHeight;
                report.renderers = glade.GeneratedRendererCount;
                report.triangles = glade.GeneratedTriangleCount;
                report.noColliders = node.GetComponentsInChildren<Collider>(true).Length == 0;
                Require(report.cornflowers >= 35 && report.daisies >= 35 && report.dandelions >= 35,
                    "The finale needs all three readable flower species, including visible side beds.");
                Require(report.wildflowers >= 105 && report.lowCorridorFlowers >= 50 &&
                    report.butterflies > 0 && report.maxCorridorPlantHeight <= .30f,
                    "The running lane must remain clear between the flower beds and butterflies.");
                Require(report.renderers == 4 && report.triangles < 180000 && report.noColliders,
                    "The meadow must keep four shared renderers, no colliders and a bounded geometry cost.");
                foreach (Mesh mesh in glade.OwnedMeshes)
                {
                    report.vertices += mesh.vertexCount;
                    foreach (Vector3 vertex in mesh.vertices)
                        Require(Finite(vertex), "A flower or meadow mesh contains a nonfinite vertex.");
                    for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
                    {
                        int[] indices = mesh.GetIndices(submesh);
                        for (int i = 0; i < indices.Length; i++)
                            Require(indices[i] >= 0 && indices[i] < mesh.vertexCount,
                                "The generated mesh contains an invalid triangle index.");
                    }
                }
                foreach (var filter in glade.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.name.IndexOf("butterfl", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    var mesh = filter.sharedMesh;
                    var before = mesh.vertices;
                    glade.TickButterflies(.25f);
                    var after = mesh.vertices;
                    Require(filter.sharedMesh == mesh && before.Length == after.Length,
                        "Butterfly animation should reuse its mesh.");
                    for (int i = 0; i < before.Length; i++)
                    {
                        Require(Finite(after[i]), "Butterfly motion contains a nonfinite point.");
                        report.butterflyMotion = Mathf.Max(report.butterflyMotion, Vector3.Distance(before[i], after[i]));
                    }
                }
                Require(report.butterflyMotion > .01f, "The butterfly batch stayed still.");
                var support = new IslandTerrainClearanceDiagnostics.HeightIndex(node,
                    new IslandTerrainClearanceDiagnostics.Report());
                float start = definition.StartDistance + path.LandingChartZ * definition.DistanceScale;
                int stations = Mathf.CeilToInt(path.CoinRunLength * 2);
                for (int zi = 0; zi <= stations; zi++)
                {
                    var frame = route.Evaluate(start + path.CoinRunLength * zi / stations);
                    for (int xi = -8; xi <= 8; xi++)
                    {
                        var point = frame.Position + frame.Right * (xi * .5f);
                        Require(glade.TrySampleGround(point, out float height),
                            "The complete collection corridor must be present on the curved finish.");
                        float error = Mathf.Abs(height - path.GroundHeight);
                        report.maxGroundError = Mathf.Max(report.maxGroundError, error);
                        Require(error < .0001f, "The running surface must remain level at the authored ground height.");
                        if (Mathf.Abs(xi) <= 5)
                            Require(support.TryHeight(point, false, out float actual, out _, out _) &&
                                Mathf.Abs(actual - height) < .02f, "A gap in the generated Emerald bank exposes the void.");
                        report.flatSamples++;
                    }
                }
                var owned = new Mesh[glade.OwnedMeshes.Count];
                for (int i = 0; i < owned.Length; i++) owned[i] = glade.OwnedMeshes[i];
                glade.Dispose();
                report.completeDisposal = glade.GeneratedRoot == null && glade.OwnedMeshes.Count == 0 &&
                    glade.ButterflyCount == 0 && glade.WildflowerCount == 0;
                foreach (Mesh mesh in owned) report.completeDisposal &= mesh == null;
                Require(report.completeDisposal, "All generated meadow meshes must be disposed on scene cleanup.");
                report.passed = true;
            }
            finally
            {
                Object.DestroyImmediate(node);
                EditorSceneManager.ClosePreviewScene(scene);
                Directory.CreateDirectory("Library/IslandPilotReview");
                File.WriteAllText("Library/IslandPilotReview/finish-flower-meadow.json", JsonUtility.ToJson(report, true));
            }
            Debug.Log("FINISH_FLOWER_MEADOW PASS: " + report.wildflowers + " wildflowers, " + report.butterflies
                + " butterflies, " + report.triangles + " triangles, " + report.flatSamples + " ground samples.");
        }

        private static Material Borrow(GameObject prefab, string suffix)
        {
            foreach (Renderer renderer in prefab.GetComponentsInChildren<Renderer>(true))
                foreach (Material material in renderer.sharedMaterials)
                    if (material != null && material.name.IndexOf("_" + suffix, StringComparison.Ordinal) >= 0)
                        return material;
            throw new InvalidOperationException("Missing borrowed meadow material: " + suffix);
        }

        private static bool Finite(Vector3 value) =>
            !float.IsNaN(value.x) && !float.IsInfinity(value.x) && !float.IsNaN(value.y) &&
            !float.IsInfinity(value.y) && !float.IsNaN(value.z) && !float.IsInfinity(value.z);

        private static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }
    }
}
