using System;
using RadioArchipelago.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    /// <summary>Replace only the shared currency view. Pickable objects remain native.</summary>
    public static class WingedStarAuthoring
    {
        const string Folder = "Assets/RadioArchipelago/Content/Collectibles/WingedStar";
        const string Icon = "Assets/Resources/CloudBeat/Star.png";
        const string Prefab = SignalSparkAuthoring.PrefabPath;

        [MenuItem("Radio Archipelago/Winged star/Rebuild pickup")]
        static void Build() => EnsureAssets();

        public static SignalSparkVisual EnsureAssets()
        {
            Require(!EditorApplication.isPlaying, "Rebuild the pickup in Edit Mode.");
            var old = LoadVisual();
            Require(old != null, "The island currency prefab is missing.");
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(old, out string guid, out long componentId);
            var shader = Shader.Find("RadioArchipelago/Winged Star");
            Require(shader != null && shader.isSupported && !ShaderUtil.ShaderHasError(shader), "Winged star shader is unavailable.");
            Require(AssetDatabase.LoadAssetAtPath<Sprite>(Icon) != null, "CloudBeat/Star must be an imported sprite.");
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/RadioArchipelago/Content/Collectibles", "WingedStar");

            var parts = WingedStarModel.Create();
            var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Enamel.mat");
            if (material == null)
            {
                material = new Material(shader) { name = "Enamel" };
                AssetDatabase.CreateAsset(material, Folder + "/Enamel.mat");
            }
            material.shader = shader;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            var names = new [] { "Smiling star", "Left wing", "Right wing" };
            var meshes = new Mesh[3];
            for (int i=0; i<parts.Length; ++i)
                meshes[i] = MeshAsset(parts[i], names[i]);

            // Edit the existing root and MonoBehaviour in place. The five island
            // definitions point to that specific component's GUID and file ID.
            GameObject root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var visual = root.GetComponent<SignalSparkVisual>();
                for (int i=root.transform.childCount-1; i>=0; --i)
                    Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
                var model = Child("Winged star",root.transform);
                // Face the elevated chase camera, with enough tilt left for the bevel.
                model.localRotation = Quaternion.Euler(25,0,0);
                Renderer[] renderers = new Renderer[3];
                for (int i=0;i<parts.Length;++i)
                {
                    Transform child = Child(names[i],model);
                    var p = parts[i].Pivot;
                    child.localPosition = new Vector3(p.X,p.Y,p.Z);
                    child.gameObject.AddComponent<MeshFilter>().sharedMesh = meshes[i];
                    var view = child.gameObject.AddComponent<MeshRenderer>();
                    view.sharedMaterial = material;
                    view.shadowCastingMode = ShadowCastingMode.Off;
                    view.receiveShadows = false;
                    view.lightProbeUsage = LightProbeUsage.Off;
                    view.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    renderers[i] = view;
                }
                Bounds rest = renderers[0].bounds;
                for (int i=1;i<renderers.Length;++i) rest.Encapsulate(renderers[i].bounds);
                visual.ConfigureStar(model,renderers[1].transform,renderers[2].transform,renderers,rest);
                CheckMotion(visual);
                EditorUtility.SetDirty(visual);
                PrefabUtility.SaveAsPrefabAsset(root,Prefab,out bool saved);
                Require(saved,"Could not save the shared star prefab.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            var result = LoadVisual();
            Require(result != null && result.IsWingedStar, "The winged star did not serialize correctly.");
            Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(result, out string newGuid, out long newId) &&
                guid == newGuid && componentId == newId, "The currency prefab component reference changed.");
            RunChecks();
            return result;
        }

        static SignalSparkVisual LoadVisual()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            return prefab != null ? prefab.GetComponent<SignalSparkVisual>() : null;
        }

        static Transform Child(string name, Transform parent)
        {
            var child = new GameObject(name);
            SceneManager.MoveGameObjectToScene(child, parent.gameObject.scene);
            child.transform.SetParent(parent,false);
            return child.transform;
        }

        static Mesh MeshAsset(WingedStarModel.Part part, string name)
        {
            string path = Folder + "/" + name + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name=name };
                AssetDatabase.CreateAsset(mesh,path);
            }
            mesh.Clear();
            mesh.vertices = part.Positions.ConvertAll(p => new Vector3(p.X,p.Y,p.Z)).ToArray();
            mesh.colors32 = part.Colors.ConvertAll(c =>
                new Color32((byte)Math.Round(c.X),(byte)Math.Round(c.Y),(byte)Math.Round(c.Z),255)).ToArray();
            mesh.SetTriangles(part.Triangles,0,true);
            mesh.RecalculateNormals();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        [MenuItem("Radio Archipelago/Winged star/Check pickup")]
        public static void RunChecks()
        {
            var source = LoadVisual();
            Require(source != null && source.IsWingedStar, "An animated star prefab is required.");
            var obj = PrefabUtility.LoadPrefabContents(Prefab);
            try { CheckMotion(obj.GetComponent<SignalSparkVisual>()); }
            finally { PrefabUtility.UnloadPrefabContents(obj); }
            Debug.Log("WINGED_STAR_CHECKS_PASS shared pickup, three surfaces, animated wings, native ground clearance.");
        }

        static void CheckMotion(SignalSparkVisual visual)
        {
            var views = visual.ModelRenderers;
            Require(visual.IsWingedStar && views.Length == 3 &&
                visual.GetComponentsInChildren<Collider>(true).Length == 0 &&
                visual.GetComponentsInChildren<Light>(true).Length == 0, "Pickup must be visual only.");
            Bounds bounds = visual.LocalVisualBounds;
            Require(bounds.size.x > 1.4f && bounds.size.x < 1.86f && bounds.size.y > .92f, "Unexpected pickup dimensions.");
            foreach (var v in views)
                Require(v != null && v.sharedMaterial == views[0].sharedMaterial &&
                    v.GetComponent<MeshFilter>().sharedMesh != null, "A shared surface is missing.");
            Transform root = visual.transform;
            Transform model = views[0].transform.parent;
            var rest = model.localPosition;
            try
            {
                root.position = Vector3.up * (IslandGroundFinishPath.SparkGroundClearance - bounds.min.y);
                for (int i=0;i<180;++i)
                {
                    visual.Tick(i*.017f,i%3);
                    float low = visual.WorldBottomY;
                    Require(low >= .44f && low <= .58f, "Star clearance is outside the ground-finish range.");
                }
            }
            finally
            {
                model.localPosition = rest;
                views[1].transform.localRotation = views[2].transform.localRotation = Quaternion.identity;
                root.position = Vector3.zero;
            }
        }

        static void Require(bool ok, string error)
        {
            if (!ok) throw new InvalidOperationException(error);
        }
    }
}
