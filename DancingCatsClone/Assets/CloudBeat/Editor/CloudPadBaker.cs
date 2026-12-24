using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RadioArchipelago.Editor;
using RadioArchipelago.World;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CloudBeat.Game.Editor
{
    // All art needed by a pad is created here or by CloudChimeFactory. The
    // game draws the ceramic bodies with the island's own curved surface code.
    public static class CloudPadBaker
    {
        public const string Folder = "Assets/CloudBeat/Generated/CloudPads";
        internal const string Guide = "Assets/CloudBeat/Shaders/SignalGlass.shader";
        static readonly string[] Keys = {
            "Environment1", "EndPlatform1", "Jump1", "Jump2", "Hold",
            "Hold_Light", "Follow", "FollowMid", "FollowEnd", "MidShotItem"
        };

        [MenuItem("Cloud Beat/Art/Rebuild pad kit")]
        public static void Bake()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Rebuild pads in Edit Mode.");
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder(Path.GetDirectoryName(Folder).Replace('\\','/'), "CloudPads");

            var kit = Resources.Load<StageKit>("StageKit");
            var glass = ShaderAt(Guide);
            var pearl = ShaderAt("Assets/CloudBeat/Shaders/CloudPearl.shader");
            CloudChimeFactory.Prepare(Folder);
            var enamel = Store(new Material(pearl) { name = "Honey Pearl" }, ".mat");
            var film = new Material(glass) { name = "Glide Inlay" };
            film.SetFloat("_SoftEdge",1);
            film = Store(film,".mat");
            var inlay = Store(Inlay(),".asset");
            var bead = Store(Bead(),".asset");
            var bindings = new List<StageKit.PrefabEntry>();
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                foreach (var key in Keys)
                {
                    var root = CloudContactFactory.Create(key);
                    try
                    {
                        SceneManager.MoveGameObjectToScene(root,preview);
                        if (key=="Hold")
                        {
                            var band = new GameObject("Hold_Light").transform;
                            band.SetParent(root.transform,false);
                            band.localPosition=Vector3.up*.013f;
                            Surface(band,inlay,film);
                            band.gameObject.SetActive(false);
                        }
                        if (key=="FollowMid" || key=="Hold_Light")
                        {
                            var marker = root.transform.Find(key=="FollowMid"?"Sphere":"Point");
                            marker.localPosition=Vector3.up*(key=="FollowMid"?.19f:.082f);
                            Surface(marker,bead,enamel);
                            if (key=="Hold_Light") marker.localScale=new Vector3(.65f,.44f,.65f);
                        }
                        CloudChimeFactory.Attach(root,key);
                        var prefab=PrefabUtility.SaveAsPrefabAsset(root,Folder+"/"+key+".prefab",out bool ok);
                        if (!ok || !prefab) throw new InvalidOperationException("Could not save "+key);
                        bindings.Add(new StageKit.PrefabEntry { name=key,asset=prefab });
                    }
                    finally { Object.DestroyImmediate(root); }
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }

            kit.prefabs=bindings.ToArray();
            Save(kit);
            foreach(string path in IslandFinishPresentationChecks.Stages)
            {
                var stage=AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(path);
                if (!stage || !stage.UnifiedHoldTiles || !stage.FinishCurrencyPrefab)
                    throw new InvalidOperationException("Missing island pad geometry or stars in "+path);
                stage.HoldTracerShader=glass;
                Save(stage);
            }
            Validate();
        }

        static Shader ShaderAt(string path)
        {
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(path);
            if (!shader || ShaderUtil.ShaderHasError(shader)) throw new BuildFailedException("Pad shader: "+path);
            return shader;
        }

        static void Save(Object item)
        {
            EditorUtility.SetDirty(item);
            AssetDatabase.SaveAssetIfDirty(item);
        }

        static T Store<T>(T value,string extension) where T : Object
        {
            string path=Folder+"/"+value.name+extension;
            var saved=AssetDatabase.LoadAssetAtPath<T>(path);
            if (!saved) { AssetDatabase.CreateAsset(value,path); return value; }
            EditorUtility.CopySerialized(value,saved);
            Object.DestroyImmediate(value);
            Save(saved);
            return saved;
        }

        static void Surface(Transform node, Mesh mesh, Material material)
        {
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=node.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=material;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
        }

        // Two triangles are enough. Their projection is resampled at the
        // physical length of each hold, including sloping tracks and curves.
        static Mesh Inlay()
        {
            const float edge=.565f;
            return new Mesh {
                name="Ribbon",
                vertices=new[]{new Vector3(-edge,0,0),new Vector3(-edge,0,1),new Vector3(edge,0,1),new Vector3(edge,0,0)},
                uv=new[]{Vector2.zero, Vector2.up, Vector2.one, Vector2.right},
                triangles=new[]{0,1,2,0,2,3}
            };
        }

        // Small rotationally symmetric glass bead, including separate poles.
        static Mesh Bead()
        {
            const int columns=16, arcs=10;
            var points=new List<Vector3>{Vector3.up};
            var faces=new List<int>();
            for(int j=1;j<arcs;j++)
            {
                float angle=j*Mathf.PI/arcs, r=Mathf.Sin(angle);
                for(int i=0;i<columns;i++)
                {
                    float t=i*2*Mathf.PI/columns;
                    points.Add(new Vector3(r*Mathf.Sin(t),Mathf.Cos(angle),r*Mathf.Cos(t)));
                }
            }
            int bottom=points.Count;
            points.Add(Vector3.down);
            for (int i=0;i<columns;i++)
            {
                int a=i+1,b=(i+1)%columns+1;
                faces.AddRange(new[]{0,a,b});
                for(int j=1;j<arcs-1;j++,a+=columns,b+=columns)
                    faces.AddRange(new[]{a,a+columns,b,b,a+columns,b+columns});
                faces.AddRange(new[]{a,bottom,b});
            }
            return new Mesh { name="Pearl",vertices=points.Select(v=>v*.155f).ToArray(),
                normals=points.ToArray(),triangles=faces.ToArray() };
        }

        public static bool Retired(string path) => path.StartsWith("Assets/Recovered/",StringComparison.Ordinal)
            || path.Contains("/Shaders/Recovered/") || path.Contains("/ReadableEffects/")
            || path=="Assets/Resources/CloudBeat/RouteColours.json"
            || path=="Assets/CloudBeat/Generated/Environment1.prefab"
            || path=="Assets/CloudBeat/Generated/EndPlatform1.prefab";

        [MenuItem("Cloud Beat/Checks/Validate original pad kit")]
        public static void Validate()
        {
            var kit=Resources.Load<StageKit>("StageKit");
            if (!kit || kit.prefabs.Length!=Keys.Length ||
                !kit.prefabs.Select(x=>x.name).OrderBy(n=>n).SequenceEqual(Keys.OrderBy(n=>n)))
                throw new BuildFailedException("Stage kit keys are missing or duplicated.");
            foreach(var entry in kit.prefabs)
            {
                if(!entry.asset || AssetDatabase.GetAssetPath(entry.asset)!=Folder+"/"+entry.name+".prefab")
                    throw new BuildFailedException("Unexpected prefab for "+entry.name);
                if(entry.name=="Hold_Light" || entry.name=="FollowMid")
                {
                    var bead=entry.asset.transform.Find(entry.name=="Hold_Light"?"Point":"Sphere");
                    if(!bead || !bead.GetComponent<MeshRenderer>() ||
                        bead.GetComponentInChildren<ParticleSystem>(true) || !entry.asset.GetComponent<Collider>() ||
                        !entry.asset.transform.Find("Chime/Grace"))
                        throw new BuildFailedException("Expected a single pearl and its contact burst: "+entry.name);
                }
                foreach(var filter in entry.asset.GetComponentsInChildren<MeshFilter>(true))
                    if (!filter.sharedMesh || !filter.sharedMesh.isReadable)
                        throw new BuildFailedException("Missing pad mesh on "+filter.name);
                foreach(var renderer in entry.asset.GetComponentsInChildren<Renderer>(true))
                    if (!renderer.sharedMaterial || !renderer.sharedMaterial.shader ||
                        !renderer.sharedMaterial.shader.name.StartsWith("CloudBeat/",StringComparison.Ordinal))
                        throw new BuildFailedException("Unexpected visual asset on "+renderer.name);
            }
            var paths=IslandFinishPresentationChecks.Stages.Concat(new[]{AssetDatabase.GetAssetPath(kit)}).ToArray();
            foreach(var p in AssetDatabase.GetDependencies(paths,true))
                if (Retired(p)) throw new BuildFailedException("Retired asset still referenced: "+p);
            Debug.Log("CLOUD_BEAT_PADS PASS: 10 authored templates, 11 island dependency graphs.");
        }
    }

    sealed class VerifyCloudPadsBeforeBuild : IPreprocessBuildWithReport
    {
        public int callbackOrder => -90;
        public void OnPreprocessBuild(UnityEditor.Build.Reporting.BuildReport report) => CloudPadBaker.Validate();
    }
}
