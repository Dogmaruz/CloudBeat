using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    /// <summary>Authors fitted hats in the couriers' visual frame. No procedural geometry during play.</summary>
    public static partial class CourierCloudHats
    {
        const string Content = "Assets/RadioArchipelago/Content/";
        const string Folder = Content + "Modular/CloudHats";
        const string Output = "Library/CourierFit20261216/CloudHats";
        const CourierEquipmentKind Hat = CourierEquipmentKind.Hat;
        enum Style { Reindeer, Santa, Frog, Kitten, Berry, Bear }
        static readonly string[] Names = { "Оленьи ушки", "Колпак Санты", "Лягушонок", "Котёнок", "Клубничка", "Медвежонок" };
        static string Id(Style style) => "hat_Cloud" + style;

        readonly struct Head
        {
            public readonly float seat, centre, width, depth, rise, forehead;
            public readonly float earY, earX, earZ, arch, lean, pad, flare;
            public Head(float seat, float z, float w, float d, float h,
                float earY, float earX, float earZ, float top, float lean, float pad, float flare, float forehead=0)
            {
                this.seat=seat; centre=z; width=w; depth=d; rise=h;
                this.earY=earY; this.earX=earX; this.earZ=earZ; arch=top-earY;
                this.lean=lean; this.pad=pad; this.flare=flare; this.forehead=forehead;
            }
            public Vector3 Anchor(Style style) => style == Style.Reindeer
                ? new Vector3(0,earY,earZ) : new Vector3(0,seat,centre);
        }

        // Brim centre, half-width, half-depth and rise measured on the tucked silhouette.
        // The second set of measurements follows the open headset contour with untucked ears.
        static readonly Dictionary<string,Head> Cuts = new Dictionary<string,Head>
        {
            ["Tiko"]  = new Head(1.548f,-.060f,.574f,.563f,.565f, 1.405f,.562f,-.020f,2.127f,-.070f,.258f, .000f),
            ["Lumen"] = new Head(1.380f,-.032f,.438f,.413f,.427f, 1.353f,.405f, .000f,2.102f,-.085f,.226f,-.025f,.072f),
            ["Nori"]  = new Head(1.600f,-.025f,.694f,.657f,.595f, 1.458f,.685f,-.018f,2.133f,-.090f,.285f, .040f,.033f),
            ["Fira"]  = new Head(1.570f,-.056f,.711f,.516f,.530f, 1.428f,.606f, .052f,2.094f,-.170f,.253f, .130f),
            ["Miro"]  = new Head(1.640f, .005f,.435f,.436f,.421f, 1.410f,.495f, .005f,2.032f,-.210f,.242f, .000f),
            ["Rumi"]  = new Head(1.530f,-.019f,.687f,.592f,.673f, 1.346f,.618f, .194f,2.114f, .020f,.225f,-.065f),
            ["Boro"]  = new Head(1.640f,-.025f,.650f,.487f,.570f, 1.470f,.622f,-.005f,2.147f,-.075f,.281f, .075f,.032f),
            ["Soli"]  = new Head(1.518f,-.025f,.763f,.545f,.660f, 1.387f,.837f, .088f,2.125f,-.145f,.264f, .035f),
            ["Vela"]  = new Head(1.490f,-.015f,.580f,.536f,.475f, 1.343f,.598f, .055f,2.045f, .058f,.241f, .032f),
            ["Piko"]  = new Head(1.500f,-.024f,.557f,.471f,.447f, 1.348f,.570f, .042f,1.942f, .126f,.244f,-.046f)
        };

        [MenuItem("Radio Archipelago/Modular couriers/Build fitted winter and animal hats")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Run in Edit mode.");
            var catalog = AssetDatabase.LoadAssetAtPath<CourierCatalog>(Content + "CourierCatalog.asset");
            if (!catalog) throw new InvalidDataException("Courier catalog not found.");
            EnsureFolder(Folder);
            EnsureFolder(Folder + "/Yarn");
            var weave = Knit();
            var fabrics = new Dictionary<int,Material>();
            var definitions = new CourierEquipmentDefinition[Names.Length];
            for (int i=0; i<definitions.Length; ++i)
            {
                string path = Folder + "/" + (Style)i;
                EnsureFolder(path);
                definitions[i] = new CourierEquipmentDefinition { id=Id((Style)i), kind=Hat, displayName=Names[i] };
            }
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                foreach (var hero in catalog.entries)
                {
                    if (!Cuts.TryGetValue(hero.assetId, out var cut))
                        throw new InvalidDataException("Missing head measurements for " + hero.assetId);
                    var overrides = new GameObject[definitions.Length];
                    for (int i=0; i<definitions.Length; ++i)
                    {
                        var style = (Style)i;
                        string name = "Cloud" + style + "_" + hero.assetId;
                        string file = Folder + "/" + style + "/" + name;
                        var tailor = new Tailor(cut);
                        var mesh = tailor.Make(style);
                        mesh.name = name;
                        mesh = Save(mesh, file + ".asset");
                        var materials = new Material[tailor.Colours.Count];
                        for (int j=0; j<materials.Length; ++j)
                        {
                            int rgb = tailor.Colours[j];
                            if (!fabrics.TryGetValue(rgb, out materials[j]))
                                fabrics.Add(rgb, materials[j] = Fabric(rgb, weave));
                        }
                        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(CourierEquipmentRig));
                        SceneManager.MoveGameObjectToScene(go, scene);
                        go.GetComponent<MeshFilter>().sharedMesh = mesh;
                        go.GetComponent<MeshRenderer>().sharedMaterials = materials;
                        var gear = go.GetComponent<CourierEquipmentRig>();
                        gear.boundsMin = mesh.bounds.min;
                        gear.boundsMax = mesh.bounds.max;
                        var prefab = PrefabUtility.SaveAsPrefabAsset(go, file + ".prefab");
                        if (!prefab) throw new IOException(file);
                        Object.DestroyImmediate(go);
                        overrides[i] = prefab;
                        if (hero.assetId == "Boro" || !definitions[i].prefab) definitions[i].prefab = prefab;
                    }
                    Fit(hero, cut, overrides);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            var all = new List<CourierEquipmentDefinition>(catalog.equipment);
            for (int i=0; i<definitions.Length; ++i)
            {
                var item = definitions[i];
                item.icon = Icon(item.prefab, "Hats_Cloud" + (Style)i);
                int at = all.FindIndex(old => old?.id == item.id);
                if (at < 0) all.Add(item); else all[at] = item;
            }
            catalog.equipment=all.ToArray();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
            Review();
        }

        static Sprite Icon(GameObject prefab,string name)
        {
            // A cold shader cache can leave the very first synchronous shot blank.
            // Verify the actual PNG before exposing its Sprite in the wardrobe.
            bool async = ShaderUtil.allowAsyncCompilation;
            var sample = new Texture2D(2,2);
            try
            {
                ShaderUtil.allowAsyncCompilation=false;
                for (int attempt=0;attempt<2;attempt++)
                {
                    var sprite=ModularCourierAssetBuilder.IconForPrefab(prefab,name);
                    if (!sprite || !sample.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite)))) continue;
                    var pixels=sample.GetPixels32();
                    var bg=pixels[0];
                    int count=0;
                    foreach (var c in pixels)
                        if (Mathf.Abs(c.r-bg.r)+Mathf.Abs(c.g-bg.g)+Mathf.Abs(c.b-bg.b)>48 && ++count>300) return sprite;
                }
                throw new InvalidDataException("Empty wardrobe preview for "+name);
            }
            finally { ShaderUtil.allowAsyncCompilation=async; Object.DestroyImmediate(sample); }
        }

        static void Fit(CourierDefinition hero, Head cut, GameObject[] overrides)
        {
            string path = AssetDatabase.GetAssetPath(hero.prefab);
            var instance = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var profile = instance.GetComponent<CourierWardrobeRig>().profile;
                var poses = new List<CourierEquipmentFit>(profile.equipmentFits);
                bool changed = false;
                for (int i=0; i<overrides.Length; ++i)
                {
                    var style=(Style)i;
                    var fit = profile.FindFit(Id(style));
                    if (fit == null)
                    {
                        fit = new CourierEquipmentFit { equipmentId=Id(style), position=cut.Anchor(style) };
                        poses.Add(fit);
                    }
                    // A subsequent build replaces the shape only. Keep manual pose adjustments.
                    if (fit.prefabOverride == overrides[i]) continue;
                    fit.prefabOverride = overrides[i];
                    changed = true;
                }
                if (!changed) return;
                profile.equipmentFits = poses.ToArray();
                PrefabUtility.SaveAsPrefabAsset(instance, path, out bool ok);
                if (!ok) throw new IOException(path);
            }
            finally { PrefabUtility.UnloadPrefabContents(instance); }
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int i = path.LastIndexOf('/');
            AssetDatabase.CreateFolder(path.Substring(0,i), path.Substring(i+1));
        }

        static T Save<T>(T source, string path) where T : Object
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!existing) { AssetDatabase.CreateAsset(source, path); return source; }
            if (source is Mesh mesh && existing is Mesh target)
            {
                target.Clear();
                target.vertices=mesh.vertices;
                target.normals=mesh.normals;
                target.uv=mesh.uv;
                target.subMeshCount=mesh.subMeshCount;
                for (int i=0; i<mesh.subMeshCount; ++i) target.SetTriangles(mesh.GetTriangles(i),i,false);
                target.RecalculateBounds();
                target.UploadMeshData(false);
            }
            else if (source is Texture2D texture && existing is Texture2D tile)
            {
                tile.SetPixels32(texture.GetPixels32());
                tile.Apply(true);
            }
            else EditorUtility.CopySerialized(source,existing);
            Object.DestroyImmediate(source);
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssetIfDirty(existing);
            return existing;
        }

        static Texture2D Knit()
        {
            // A seamless repeat of interlocking yarn loops, sampled through UVs in real metres.
            const int size=128;
            var tile = new Texture2D(size,size,TextureFormat.RGBA32,true)
                { name="Stockinette", filterMode=FilterMode.Trilinear, wrapMode=TextureWrapMode.Repeat, anisoLevel=2 };
            var pixels = new Color32[size*size];
            for (int y=0; y<size; ++y)
            for (int x=0; x<size; ++x)
            {
                float u = Mathf.Abs((x%32+.5f)/32-.5f), v = (y%32+.5f)/32;
                float thread = (u-.085f-.255f*v)/.14f;
                float fibre = Mathf.Cos((u-v*.255f)*119f)*.018f;
                float value = .79f + .195f*Mathf.Exp(-thread*thread) + fibre + .023f*Mathf.Sin(v*Mathf.PI);
                byte c=(byte)Mathf.Clamp(Mathf.RoundToInt(255*value),0,255);
                pixels[y*size+x]=new Color32(c,c,c,255);
            }
            tile.SetPixels32(pixels);
            tile.Apply(true);
            return Save(tile,Folder + "/Yarn/Stockinette.asset");
        }

        static Material Fabric(int rgb, Texture2D weave)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) {name="Yarn_"+rgb.ToString("X6")};
            mat.SetColor("_BaseColor",new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255));
            mat.SetTexture("_BaseMap",weave);
            mat.SetFloat("_Metallic",0);
            mat.SetFloat("_Smoothness",.075f);
            mat.SetFloat("_SpecularHighlights",0);
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            return Save(mat, Folder + "/Yarn/" + mat.name + ".mat");
        }

        public static void Review()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CourierCatalog>(Content + "CourierCatalog.asset");
            Directory.CreateDirectory(Path.GetDirectoryName(Output));
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                using (var studio = new CourierFitReview20261216.Studio(scene))
                {
                    studio.Begin(Names.Length, catalog.entries.Length);
                    for (int row=0; row<catalog.entries.Length; ++row)
                    {
                        var actor=Object.Instantiate(catalog.entries[row].prefab);
                        SceneManager.MoveGameObjectToScene(actor,scene);
                        var rig=actor.GetComponent<CourierWardrobeRig>();
                        rig.motion.ManualSimulation=true;
                        for (int i=0; i<Names.Length; ++i)
                        {
                            var item=catalog.FindEquipment(Id((Style)i),Hat);
                            var fit=rig.profile.FindFit(item.id);
                            if (fit?.prefabOverride == null || fit.prefabOverride.GetComponent<MeshFilter>().sharedMesh == null)
                                throw new InvalidDataException(actor.name + " missing " + item.id);
                            rig.Apply(null,item,null);
                            rig.motion.ResetMotion();
                            using (var bake=new CourierPreviewSkinBake(actor)) studio.Take(i,row,Hat);
                        }
                        Object.DestroyImmediate(actor);
                    }
                    studio.Write(Output);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            Debug.Log("Cloud hats fitted on " + catalog.entries.Length + " couriers. " + Output + ".png");
        }
    }
}
