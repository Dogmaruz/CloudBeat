using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    /// <summary>Ten rigid, independently curved pairs. No mesh generation during play.</summary>
    public static class CourierHeadphones20261216
    {
        const string Root = "Assets/RadioArchipelago/Content/";
        const string Folder = Root + "Modular/Headphones";
        const string Key = "hat_Boom";
        internal static bool IsOriginalHat(CourierEquipmentDefinition item) =>
            item != null && item.kind == CourierEquipmentKind.Hat && item.id != Key &&
            !item.id.StartsWith("hat_Cloud",StringComparison.Ordinal);

        // Cup height, ear half-width, depth, crown height, crown setback, cup radius,
        // lateral flare above the ear. Based on the individual resting silhouettes.
        static readonly Dictionary<string,(float y,float x,float z,float top,float lean,float radius,float flare)> Shapes =
            new Dictionary<string,(float,float,float,float,float,float,float)>
        {
            ["Tiko"]  = (1.405f,.562f,-.020f,2.127f,-.07f,.258f, .00f),
            ["Lumen"] = (1.353f,.405f, .000f,2.102f,-.085f,.226f,-.025f),
            ["Nori"]  = (1.458f,.685f,-.018f,2.133f,-.09f,.285f, .04f),
            ["Fira"]  = (1.428f,.606f, .052f,2.094f,-.17f,.253f, .13f),
            ["Miro"]  = (1.410f,.495f, .005f,2.032f,-.21f,.242f, .00f),
            ["Rumi"]  = (1.346f,.618f, .194f,2.114f, .020f,.225f,-.065f),
            ["Boro"]  = (1.470f,.622f,-.005f,2.147f,-.075f,.281f, .075f),
            ["Soli"]  = (1.387f,.837f, .088f,2.125f,-.145f,.264f, .035f),
            ["Vela"]  = (1.343f,.598f, .055f,2.045f, .058f,.241f, .032f),
            ["Piko"]  = (1.348f,.570f, .042f,1.942f, .126f,.244f,-.046f)
        };

        [MenuItem("Radio Archipelago/Modular couriers/Build fitted headphones and colour variants")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit mode only.");
            var catalog = AssetDatabase.LoadAssetAtPath<CourierCatalog>(Root+"CourierCatalog.asset");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(Root+"Modular", "Headphones");
            var colours = new[] { Make("Foam",0x211F54,.25f), Make("Cobalt",0x3344EC,.47f),
                Make("Tangerine",0xFF721F,.48f), Make("Honey",0xFFBD37,.58f), Make("Vanilla",0xFFF4BB,.43f) };
            var shot = new CourierEquipmentDefinition {id=Key,displayName="Наушники «Бум»",kind=CourierEquipmentKind.Hat};
            foreach (var hero in catalog.entries)
            {
                var fit = Shapes[hero.assetId];
                string file = Folder+"/Boom_"+hero.assetId;
                var mesh = new Sculpture().Build(fit.x,fit.top-fit.y,fit.lean,fit.radius,fit.flare);
                mesh.name = "Boom_"+hero.assetId;
                var model = Save(mesh,file+".asset");
                var scene = EditorSceneManager.NewPreviewScene();
                GameObject prefab;
                try
                {
                    var pair = new GameObject(model.name,typeof(MeshFilter),typeof(MeshRenderer),typeof(CourierEquipmentRig));
                    SceneManager.MoveGameObjectToScene(pair,scene);
                    pair.GetComponent<MeshFilter>().sharedMesh = model;
                    pair.GetComponent<MeshRenderer>().sharedMaterials = colours;
                    prefab = PrefabUtility.SaveAsPrefabAsset(pair,file+".prefab");
                    if (!prefab) throw new IOException(file);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
                if (hero.assetId=="Boro") shot.prefab=prefab;
                string path=AssetDatabase.GetAssetPath(hero.prefab);
                var actor=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var profile=actor.GetComponent<CourierWardrobeRig>().profile;
                    var pose=profile.FindFit(Key);
                    if (pose==null)
                    {
                        pose=new CourierEquipmentFit { equipmentId=Key };
                        profile.equipmentFits=profile.equipmentFits.Concat(new[]{pose}).ToArray();
                    }
                    var target=new Vector3(0,fit.y,fit.z);
                    if(pose.prefabOverride==prefab && pose.position==target) continue;
                    pose.prefabOverride=prefab;
                    pose.position=target;
                    PrefabUtility.SaveAsPrefabAsset(actor,path,out bool ok);
                    if(!ok) throw new IOException(path);
                }
                finally { PrefabUtility.UnloadPrefabContents(actor); }
            }
            shot.icon=ModularCourierAssetBuilder.IconForPrefab(shot.prefab,"Hats_Boom");
            catalog.equipment=catalog.equipment.Where(e=>e.id!=Key).Concat(new[]{shot}).ToArray();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
            CourierColors20261216.Build(catalog);
        }

        static Material Make(string label,int rgb,float gloss)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) {name=label};
            mat.SetColor("_BaseColor",new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255));
            mat.SetFloat("_Smoothness",gloss);
            mat.SetFloat("_Metallic",label=="Honey" ? .33f : .03f);
            return Save(mat,Folder+"/"+label+".mat");
        }
        internal static T Save<T>(T model,string path) where T:Object
        {
            var previous=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!previous) { AssetDatabase.CreateAsset(model,path); return model; }
            if(previous is Mesh destination && model is Mesh source)
            {
                destination.Clear();
                destination.vertices=source.vertices;
                destination.normals=source.normals;
                destination.subMeshCount=source.subMeshCount;
                for(int i=0;i<source.subMeshCount;i++) destination.SetTriangles(source.GetTriangles(i),i,false);
                destination.RecalculateBounds();
                destination.UploadMeshData(false);
            }
            else EditorUtility.CopySerialized(model,previous);
            Object.DestroyImmediate(model);
            EditorUtility.SetDirty(previous);
            AssetDatabase.SaveAssetIfDirty(previous);
            return previous;
        }

        internal static Mesh StarShell(string hero)
        {
            var fit=Shapes[hero];
            return new Sculpture().Build(fit.x,fit.top-fit.y,fit.lean,fit.radius,fit.flare,true);
        }

        sealed class Sculpture
        {
            readonly List<Vector3> points=new List<Vector3>();
            readonly List<int>[] groups=Enumerable.Range(0,5).Select(i=>new List<int>()).ToArray();

            // Consecutive cross-sections share normals along a continuous rounded shell.
            void Sweep(int material,int rows,int columns,Func<int,float,Vector3> at,bool mirror=false)
            {
                var group=groups[material]; int start=points.Count;
                for(int i=0;i<rows;i++)
                for(int j=0;j<columns;j++)
                {
                    points.Add(at(i,2*Mathf.PI*j/columns));
                    if(i==rows-1) continue;
                    int a=start+i*columns+j,b=start+i*columns+(j+1)%columns;
                    if(mirror) (a,b)=(b,a);
                    group.Add(a); group.Add(b); group.Add(a+columns);
                    group.Add(b); group.Add(b+columns); group.Add(a+columns);
                }
            }

            internal Mesh Build(float ear,float crown,float lean,float radius,float flare,bool star=false)
            {
                // Three strips give the arch a soft inner pad, outer moulding and centre inlay.
                void Arch(int m,float offset,float depth,float width,float limit)
                {
                    Sweep(m,45,12,(i,a)=>{
                        float t=(i/44f-.5f)*Mathf.PI*limit;
                        float x=Mathf.Sin(t),y=Mathf.Cos(t);
                        var p=new Vector3(x*(ear+.113f+flare*y),crown*y,lean*y*y);
                        return p + new Vector3(x,y,0)*(offset+depth*Mathf.Cos(a)) + Vector3.forward*(width*Mathf.Sin(a));
                    });
                }
                Arch(0,-.038f,.041f,.097f,.82f);
                Arch(1, .011f,.049f,.103f,1);
                Arch(3, .054f,.011f,.026f,.89f);
                foreach(int direction in new[]{-1,1})
                {
                    int s=direction;
                    Vector3 OnCup(float x,float y,float z) => new Vector3(s*(ear+radius*x),radius*y,s*radius*z);
                    void Cup(int m,params (float x,float r)[] profile)
                    {
                        Sweep(m,profile.Length,36,(i,a)=>OnCup(profile[i].x,profile[i].r*Mathf.Cos(a),profile[i].r*Mathf.Sin(a)));
                    }
                    Cup(0,(-.11f,0),(-.11f,.66f),(-.085f,.81f),(.01f,.94f),(.17f,1),(.34f,.99f),(.47f,.90f),(.51f,.72f),(.51f,0));
                    Cup(1,(.28f,0),(.29f,.92f),(.35f,1),(.48f,1.035f),(.59f,.99f),(.67f,.90f),(.68f,0));
                    Cup(3,(.58f,0),(.58f,.81f),(.63f,.915f),(.71f,.925f),(.76f,.89f),(.8f,.80f),(.8f,0));
                    Cup(2,(.70f,0),(.70f,.84f),(.78f,.86f),(.88f,.76f),(.94f,.57f),(.96f,.30f),(.967f,0));
                    if (star)
                    {
                        CourierStarHeadphones.Badge(OnCup,points,groups);
                        continue;
                    }
                    // Two raised quavers on the outer face, readable from either side.
                    void Bead(float x,float y,float z,float rx,float ry,float rz)
                    {
                        Sweep(4,11,14,(i,a)=>{
                            float t=(i/10f-.5f)*Mathf.PI, k=Mathf.Cos(t);
                            return OnCup(x+rx*Mathf.Sin(t),y+ry*k*Mathf.Cos(a),z+rz*k*Mathf.Sin(a));
                        });
                    }
                    foreach (float d in new[]{-.22f,.22f})
                    {
                        Bead(.979f,-.235f-d*.31f,d+.072f,.084f,.158f,.182f);
                        Bead(.985f,.054f-d*.31f,d-.029f,.074f,.398f,.082f);
                    }
                    Sweep(4,7,10,(i,a)=>{
                        float z=i*.08f-.27f;
                        return OnCup(.986f+.081f*Mathf.Cos(a),.362f-.31f*z+.090f*Mathf.Sin(a),z);
                    });
                }
                var mesh = new Mesh();
                mesh.SetVertices(points);
                mesh.subMeshCount=groups.Length;
                for(int i=0;i<groups.Length;i++) mesh.SetTriangles(groups[i],i,false);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        public static void Review()
        {
            var catalog=AssetDatabase.LoadAssetAtPath<CourierCatalog>(Root+"CourierCatalog.asset");
            var scene=EditorSceneManager.NewPreviewScene();
            const string work="Library/CourierFit20261216/";
            Directory.CreateDirectory(work);
            try
            {
                using(var studio=new CourierFitReview20261216.Studio(scene))
                for(int set=0;set<4;set++)
                {
                    studio.Begin(5,2);
                    for(int i=0;i<catalog.entries.Length;i++)
                    {
                        var actor=Object.Instantiate(catalog.entries[i].prefab);
                        SceneManager.MoveGameObjectToScene(actor,scene);
                        try
                        {
                            var rig=actor.GetComponent<CourierWardrobeRig>();
                            rig.motion.ManualSimulation=true;
                            rig.motion.ResetMotion();
                            var bag=set==0?null:catalog.FindEquipment(catalog.entries[i].defaultBackpackId,CourierEquipmentKind.Backpack);
                            var scarf=set==0?null:catalog.FindEquipment("scarf_"+new[]{"Mint","Honey","Lilac"}[set-1],CourierEquipmentKind.Scarf);
                            rig.Apply(bag,catalog.FindEquipment(Key,CourierEquipmentKind.Hat),scarf);
                            rig.motion.ResetMotion();
                            if(rig.Equipped(CourierEquipmentKind.Hat)==null || (set>0 && (bag==null || scarf==null))) throw new InvalidDataException("Missing outfit");
                            using(var baked=new CourierPreviewSkinBake(actor)) studio.Take(i%5,i/5,CourierEquipmentKind.Hat,set!=0);
                        }
                        finally { Object.DestroyImmediate(actor); }
                    }
                    studio.Write(work+"Boom"+set);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
