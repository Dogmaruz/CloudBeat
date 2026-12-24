using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    /// <summary>Measures the actual deformed skins. No changes to scenes, source assets or the saved outfit.</summary>
    public static class CourierMotionReview20261216
    {
        const string Folder = "Library/RadioArchipelago/CourierMotion20261216";
        const int W = 220, H = 250, Columns = 8, Hz = 60;

        [MenuItem("Radio Archipelago/Animations/Review skinned feet and shoulders")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Run the review in Edit mode.");
            var catalog = AssetDatabase.LoadAssetAtPath<CourierCatalog>("Assets/RadioArchipelago/Content/CourierCatalog.asset");
            if (!catalog || catalog.entries.Length < 10) throw new InvalidOperationException("Incomplete courier catalog.");
            foreach (var hero in catalog.entries) RefreshLegacySkin(hero);
            Directory.CreateDirectory(Folder);
            var scene = EditorSceneManager.NewPreviewScene();
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32);
            var sheet = new Texture2D(W * Columns, H * catalog.entries.Length, TextureFormat.RGB24, false);
            var scratch = new Mesh();
            var failures = new List<string>();
            var report = new StringBuilder("hero,phase,frames,footCoreMin,footCoreMax,ankleMin,ankleMax,pawCoreMin,pawCoreMax,shoulderMin,shoulderMax,lowestSole,leftLift,rightLift\n");
            try
            {
                GameObject Node(string name)
                {
                    var item = new GameObject(name);
                    SceneManager.MoveGameObjectToScene(item, scene);
                    return item;
                }
                void LightAt(Vector3 rotation, float intensity)
                {
                    var light = Node("Review light").AddComponent<Light>();
                    light.type = LightType.Directional;
                    light.transform.eulerAngles = rotation;
                    light.intensity = intensity;
                }
                LightAt(new Vector3(35, 145, 0), 1.5f);
                LightAt(new Vector3(25, -25, 0), 1.05f);
                LightAt(new Vector3(-12, 0, 0), .3f);
                var camera = Node("Review camera").AddComponent<Camera>();
                camera.enabled = false;
                camera.scene = scene;
                camera.backgroundColor = new Color(.92f, .94f, .95f);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.targetTexture = target;
                camera.orthographic = true;
                camera.orthographicSize = 1.42f;
                camera.transform.position = new Vector3(0, 1.12f, 8);
                camera.transform.LookAt(new Vector3(0, 1.12f, 0));
                for (int i = 0; i < catalog.entries.Length; i++)
                {
                    var hero = catalog.entries[i];
                    var actor = Object.Instantiate(hero.prefab);
                    SceneManager.MoveGameObjectToScene(actor, scene);
                    actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    var rig = actor.GetComponent<CourierWardrobeRig>().bodyRig;
                    var motion = actor.GetComponent<CourierMotion>();
                    motion.ManualSimulation = true;
                    motion.ResetMotion();
                    var measure = new SkinProbe(rig, scratch);
                    using (var bake = new CourierPreviewSkinBake(actor))
                    {
                        void Capture(int column)
                        {
                            bake.Refresh();
                            camera.Render();
                            RenderTexture.active = target;
                            sheet.ReadPixels(new Rect(0, 0, W, H), column * W, sheet.height - (i + 1) * H, false);
                        }
                        void Phase(string name, int frames, int captureAt = 0, int column = 0, bool flight = false)
                        {
                            measure.Begin();
                            for (int frame = 1; frame <= frames; frame++)
                            {
                                if (flight) motion.SetFlightProgress((float)frame / frames);
                                motion.SimulateSprings(1f / Hz);
                                measure.Sample(motion);
                                if (frame == captureAt) Capture(column);
                            }
                            measure.Log(report, hero.assetId, name, frames, failures);
                        }
                        Capture(0);
                        motion.PlayIdle(); Phase("dance", 72, 20, 1);
                        motion.PlayJump(.30f); Phase("hop", 18, 10, 2, true);
                        motion.PlayLanding(); motion.PlayJump(1.2f); Phase("turn", 72, 38, 3, true);
                        motion.PlayLanding(1.5f); motion.PlaySupportedRide(.6f); Phase("right", 36, 2, 4);
                        motion.PlaySupportedRide(.6f); Phase("left", 36, 10, 5);
                        motion.PlayHold(false, .3f, false); Phase("hold", 18);
                        motion.PlayFinishHover(); Phase("coins", 30, 30, 6);
                        motion.PlayIdle(); Phase("finish", 72, 45, 7);
                        motion.PlayEnd(); Phase("celebrate", 24);
                        motion.PlayFinishDeparture(); Phase("legacy", 24);
                        motion.SetPaused(true);
                        motion.SimulateSprings(.1f);
                        measure.CheckPauseAndReset(motion);
                    }
                    Object.DestroyImmediate(actor);
                }
                File.WriteAllText(Path.Combine(Folder, "lengths.csv"), report.ToString());
                File.WriteAllBytes(Path.Combine(Folder, "poses.png"), sheet.EncodeToPNG());
                if (failures.Count > 0)
                    throw new InvalidOperationException("Review " + Folder + "/lengths.csv. " + string.Join(", ", failures));
                Debug.Log("Courier motion passed for " + catalog.entries.Length + " heroes at " + Hz + " Hz. " + Folder);
            }
            finally
            {
                RenderTexture.active = previous;
                EditorSceneManager.ClosePreviewScene(scene);
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(scratch);
                Object.DestroyImmediate(sheet);
            }
        }

        // A pre-existing Library can still hold an older FBX import when the
        // postprocessor is first installed. Rebuild only those cached imports.
        static void RefreshLegacySkin(CourierDefinition hero)
        {
            var rig = hero.prefab.GetComponent<CourierWardrobeRig>().bodyRig;
            var skin = rig.blinkRenderer;
            var mesh = skin.sharedMesh;
            string path = AssetDatabase.GetAssetPath(mesh);
            if (path != "Assets/RadioArchipelago/Imported/Modular/Characters/" + hero.assetId + "/Model.fbx") return;
            if (CourierLimbWeights.HasOriginalSeams(path, mesh))
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                return;
            }
            int foot = Array.IndexOf(skin.bones, rig.leftFoot);
            var weights = mesh.boneWeights;
            var vertices = mesh.vertices;
            var matrix = rig.visualPivot.worldToLocalMatrix * skin.transform.localToWorldMatrix;
            for (int i = 0; i < vertices.Length; i++)
            {
                if (weights[i].boneIndex0 != foot || weights[i].weight0 < .995f ||
                    matrix.MultiplyPoint3x4(vertices[i]).y <= .14f) continue;
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                break;
            }
        }

        static void CheckSurface(Mesh source, string id)
        {
            // Unity duplicates vertices to represent UV seams. Count geometric
            // edges by exact bind position instead of counting those duplicates.
            var vertices = source.vertices;
            var ids = new int[vertices.Length];
            var unique = new Dictionary<Vector3, int>();
            for (int i = 0; i < vertices.Length; i++)
            {
                if (!unique.TryGetValue(vertices[i], out int key))
                    unique.Add(vertices[i], key = unique.Count);
                ids[i] = key;
            }
            var edges = new Dictionary<ulong, int>();
            void Register(int a, int b)
            {
                int lo = Mathf.Min(a, b), hi = Mathf.Max(a, b);
                ulong key = ((ulong)lo << 32) | (uint)hi;
                edges.TryGetValue(key, out int used);
                edges[key] = used + (a < b ? 1 : 65536);
            }
            var tris = source.triangles;
            for (int i = 0; i < tris.Length; i += 3)
            {
                int a = ids[tris[i]], b = ids[tris[i + 1]], c = ids[tris[i + 2]];
                Register(a, b); Register(b, c); Register(c, a);
            }
            int errors = 0;
            foreach (int used in edges.Values) if (used != 65537) errors++;
            if (errors > 0) throw new InvalidOperationException(id + ": unmatched or nonmanifold edges: " + errors);
        }

        sealed class SkinProbe
        {
            struct Edge { public int a, b, region; public float inverseLengthSquared; }
            readonly List<Edge> edges = new List<Edge>();
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly SkinnedMeshRenderer skin;
            readonly Mesh buffer;
            readonly Transform root;
            readonly Vector3[] rest;
            readonly float[] low = new float[4], high = new float[4];
            float sole, liftL, liftR;

            public SkinProbe(CourierRigBinding rig, Mesh mesh)
            {
                skin = rig.blinkRenderer;
                root = rig.visualPivot.parent;
                buffer = mesh;
                buffer.indexFormat = skin.sharedMesh.indexFormat;
                Bake();
                rest = vertices.ToArray();
                var bones = skin.bones;
                var source = skin.sharedMesh;
                CheckSurface(source, root.name);
                var counts = source.GetBonesPerVertex();
                var weights = source.GetAllBoneWeights();
                var foot = new float[rest.Length];
                var paw = new float[rest.Length];
                int at = 0;
                for (int i = 0; i < rest.Length; i++)
                    for (int j = 0; j < counts[i]; j++)
                    {
                        var weight = weights[at++];
                        var bone = bones[weight.boneIndex];
                        if (bone == rig.leftFoot || bone == rig.rightFoot) foot[i] += weight.weight;
                        if (bone == rig.leftArm || bone == rig.rightArm) paw[i] += weight.weight;
                    }
                var tris = buffer.triangles;
                var regions = new int[4];
                void Add(int a, int b)
                {
                    int region = foot[a] + foot[b] > .01f ? (Mathf.Min(foot[a], foot[b]) > .99f ? 0 : 1)
                        : paw[a] + paw[b] > .01f ? (Mathf.Min(paw[a], paw[b]) > .99f ? 2 : 3) : -1;
                    float sqr = (rest[a] - rest[b]).sqrMagnitude;
                    if (region < 0 || sqr < .000001f) return;
                    edges.Add(new Edge { a = a, b = b, region = region, inverseLengthSquared = 1 / sqr });
                    regions[region]++;
                }
                for (int i = 0; i < tris.Length; i += 3)
                {
                    Add(tris[i], tris[i + 1]); Add(tris[i + 1], tris[i + 2]); Add(tris[i + 2], tris[i]);
                }
                foreach (int count in regions)
                    if (count < 3) throw new InvalidOperationException("Missing limb skin weights in " + root.name);
            }

            void Bake()
            {
                // The authored renderer has a 100x FBX conversion. Match CourierVisualBounds.
                skin.BakeMesh(buffer, true);
                buffer.GetVertices(vertices);
                var matrix = root.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                for (int i = 0; i < vertices.Count; i++) vertices[i] = matrix.MultiplyPoint3x4(vertices[i]);
            }

            public void Begin()
            {
                for (int j = 0; j < 4; j++) { low[j] = float.PositiveInfinity; high[j] = 0; }
                sole = float.PositiveInfinity; liftL = liftR = 0;
            }

            public void Sample(CourierMotion motion)
            {
                if (root.position != Vector3.zero || root.rotation != Quaternion.identity)
                    throw new InvalidOperationException("The pose displaced the gameplay root.");
                Bake();
                foreach (var e in edges)
                {
                    float ratio = (vertices[e.a] - vertices[e.b]).sqrMagnitude * e.inverseLengthSquared;
                    if (!(ratio >= 0 && ratio < float.PositiveInfinity)) throw new InvalidOperationException("Invalid skinned vertex.");
                    if (ratio < low[e.region]) low[e.region] = ratio;
                    if (ratio > high[e.region]) high[e.region] = ratio;
                    if (e.region == 0 && vertices[e.a].y < sole) sole = vertices[e.a].y;
                }
                var pose = motion.ReadEditorTimingPose();
                liftL = Mathf.Max(liftL, pose.leftFootLift);
                liftR = Mathf.Max(liftR, pose.rightFootLift);
            }

            public void Log(StringBuilder report, string id, string phase, int frames, List<string> failures)
            {
                void Value(float v) => report.Append(',').Append(v.ToString("F5", CultureInfo.InvariantCulture));
                report.Append(id).Append(',').Append(phase).Append(',').Append(frames);
                for (int i = 0; i < 4; i++) { Value(Mathf.Sqrt(low[i])); Value(Mathf.Sqrt(high[i])); }
                Value(sole); Value(liftL); Value(liftR); report.AppendLine();
                // Per-edge limits are tighter for the rigid extremities than the blended joints.
                // Include the triangle edges near UV splits, omitting only rest lengths < 1 mm.
                bool InRange(int region, float min, float max) =>
                    low[region] >= min * min && high[region] <= max * max;
                string label = id + "/" + phase;
                if (!InRange(0, .90f, 1.10f) || !InRange(2, .90f, 1.10f)) failures.Add(label + " distorted paw");
                if (!InRange(1, .50f, 1.50f)) failures.Add(label + " pinched ankle");
                if (!InRange(3, .40f, 3.0f)) failures.Add(label + " pinched shoulder");
                if ((phase == "dance" || phase == "finish") && Mathf.Min(liftL, liftR) < .025f)
                    failures.Add(label + " missing left or right step");
            }

            public void CheckPauseAndReset(CourierMotion motion)
            {
                void Check(Vector3[] expected)
                {
                    Bake();
                    for (int i = 0; i < vertices.Count; i++)
                        if ((vertices[i] - expected[i]).sqrMagnitude > .00000001f)
                            throw new InvalidOperationException("Paused or reset skin drifted in " + root.name);
                }
                Check(vertices.ToArray());
                motion.ResetMotion();
                Check(rest);
            }
        }
    }
}
