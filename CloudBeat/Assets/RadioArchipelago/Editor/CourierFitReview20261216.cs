using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    /// <summary>Inspect the equipped models after parenting to their actual sockets.</summary>
    public static class CourierFitReview20261216
    {
        const string CatalogPath="Assets/RadioArchipelago/Content/CourierCatalog.asset";
        const string Work="Library/CourierFit20261216/";
        static readonly string[] Hats={"hat_AmberBeret","hat_AviatorCap","hat_ExplorerHat","hat_NavigatorCap",
            "hat_ObservatoryCap","hat_SailorBeret","hat_SignalBeanie"};
        static readonly string[] Scarves={"scarf_NoriBlue","scarf_TikoCoral"};

        [Serializable] sealed class Report
        {
            public bool passed;
            public string[] heroes;
            public List<Pair> fits=new List<Pair>();
        }
        [Serializable] sealed class Pair
        {
            public string hero,id;
            public Vector3 position,euler,size,center,axisScale;
            public float scale,eyeGap,caseWidth,caseHeight,caseFront,backGap,topClearance;
            public int harnessMeshes;
            public string source;
        }
        [Serializable] sealed class Eye { public float[] center=null; public float radiusZ=0; }
        [Serializable] sealed class Blink { public Eye[] eyes=null; }
        [Serializable] sealed class Body { public Blink blink=null; }

        [MenuItem("Radio Archipelago/Review/Inspect existing wardrobe fits")]
        public static void Run() => Capture("Before");
        // Explicit differences from the inspected poses. Keep hand-shaped parts,
        // width, depth and slope. Only the low brims need more room above the eyes.
        // Scarves turn in towards the chest so their tails clear the swinging paw.
        static readonly Dictionary<string,(int blue,int coral,float[] lift)> Adjustments =
            new Dictionary<string,(int,int,float[])>(StringComparer.Ordinal)
            {
                // Yaw of the two scarf knots, then brim lift in the order of Hats.
                ["Tiko"]  = (-148,-153,new[] {   0f,   0f,.100f,.055f,.090f,   0f,.025f}),
                ["Lumen"] = (-146,-151,new[] {   0f,   0f,   0f,   0f,   0f,   0f,   0f}),
                ["Nori"]  = (-151,-156,new[] {   0f,   0f,.075f,   0f,.050f,   0f,   0f}),
                ["Fira"]  = (-152,-158,new[] {   0f,   0f,   0f,.050f,.130f,   0f,.035f}),
                ["Miro"]  = (-154,-159,new[] {.075f,.045f,.055f,.160f,.165f,.085f,.125f}),
                ["Rumi"]  = (-157,-160,new[] {   0f,   0f,.090f,.025f,.110f,   0f,.025f}),
                ["Boro"]  = (-149,-152,new[] {   0f,   0f,   0f,.050f,.065f,   0f,   0f}),
                ["Soli"]  = (-151,-155,new[] {   0f,   0f,.040f,.100f,.075f,.070f,   0f}),
                ["Vela"]  = (-153,-157,new[] {   0f,   0f,.080f,.095f,.095f,.040f,.055f}),
                ["Piko"]  = (-153,-158,new[] {.025f,   0f,   0f,.060f,.105f,.025f,.065f})
            };

        // After turning each asymmetrical knot the loop centre shifts. Bring the
        // fabric over the outer strap without enlarging it or raising it into the face.
        // Each entry is (blue X, blue Z, coral X, coral Z), in visual pivot metres.
        static readonly Dictionary<string,Vector4> LoopOffsets = new Dictionary<string,Vector4>
        {
            ["Tiko"]  = new Vector4(-.036f,.036f,-.062f,.044f),
            ["Lumen"] = new Vector4(-.030f,.045f,-.038f,.032f),
            ["Nori"]  = new Vector4(-.054f,.034f,-.066f,.041f),
            ["Fira"]  = new Vector4(-.039f,.030f,-.059f,.035f),
            ["Miro"]  = new Vector4(-.039f,.017f,-.048f,.028f),
            ["Rumi"]  = new Vector4(-.057f,.033f,-.067f,.038f),
            ["Boro"]  = new Vector4(-.049f,.035f,-.066f,.045f),
            ["Soli"]  = new Vector4(-.038f,.018f,-.048f,.026f),
            ["Vela"]  = new Vector4(-.047f,.038f,-.059f,.036f),
            ["Piko"]  = new Vector4(-.064f,.056f,-.081f,.062f)
        };

        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Run the wardrobe audit in Edit Mode.");
            var catalog=AssetDatabase.LoadAssetAtPath<CourierCatalog>(CatalogPath);
            foreach(var hero in catalog.entries)
            {
                if(!CourierHatCrestImporter.NeedsFold(hero.assetId)) continue;
                var mesh=hero.prefab.GetComponent<CourierWardrobeRig>().bodyRig.blinkRenderer.sharedMesh;
                if(mesh.GetBlendShapeIndex(CourierHatCrest.Shape)>=0) continue;
                string path=CourierHatCrestImporter.Models+hero.assetId+"/Model.fbx";
                if(AssetDatabase.GetAssetPath(mesh)!=path) throw new InvalidDataException("Unexpected model on "+hero.assetId);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
            }
            const string backup=Work+"Original/";
            Directory.CreateDirectory(backup);
            // A clean Library on a different workstation must never turn already
            // tailored prefabs into a baseline for applying the same lifts twice.
            string originalReport=backup+"review.json";
            string reference=File.Exists(originalReport) ? originalReport : Work+"Before/review.json";
            var before=JsonUtility.FromJson<Report>(File.ReadAllText(reference));
            if(!before.passed || before.fits.Count!=290 || before.fits.Any(r=>Scarves.Contains(r.id) && r.euler.y!=-125f))
                throw new InvalidDataException("These prefabs have already been tailored or differ from the original wardrobe.");
            if(reference!=originalReport) File.Copy(reference,originalReport);
            var dirty=new HashSet<string>();
            foreach(var hero in catalog.entries)
            {
                if(!Adjustments.ContainsKey(hero.assetId)) continue;
                string path=AssetDatabase.GetAssetPath(hero.prefab);
                var rig=hero.prefab.GetComponent<CourierWardrobeRig>();
                if(Adjust(rig,hero.assetId,false)) dirty.Add(path);
                if(!File.Exists(backup+hero.assetId+".prefab")) File.Copy(path,backup+hero.assetId+".prefab");
            }
            foreach(var hero in catalog.entries)
            {
                string path=AssetDatabase.GetAssetPath(hero.prefab);
                if(!dirty.Contains(path)) continue;
                var actor=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if(!Adjust(actor.GetComponent<CourierWardrobeRig>(),hero.assetId,true)) continue;
                    PrefabUtility.SaveAsPrefabAsset(actor,path,out bool saved);
                    if(!saved) throw new IOException("Could not save "+path);
                }
                finally { PrefabUtility.UnloadPrefabContents(actor); }
            }
            Capture("After");

            bool Adjust(CourierWardrobeRig rig,string hero,bool write)
            {
                bool changed=false;
                var adjustment=Adjustments[hero];
                foreach(string id in Hats.Concat(Scarves))
                {
                    var original=before.fits.Single(r=>r.hero==hero && r.id==id);
                    var fit=rig.profile.FindFit(id);
                    int column=Array.IndexOf(Hats,id);
                    var position=original.position;
                    var euler=original.euler;
                    if(column>=0) position.y+=adjustment.lift[column];
                    else
                    {
                        bool blue=id==Scarves[0];
                        euler.y=blue ? adjustment.blue : adjustment.coral;
                        var loop=LoopOffsets[hero];
                        position+=blue ? new Vector3(loop.x,0,loop.y) : new Vector3(loop.z,0,loop.w);
                    }
                    if(fit.position==position && fit.euler==euler) continue;
                    bool knotTurned=column<0 && fit.euler==euler;
                    if(fit.position!=original.position || (fit.euler!=original.euler && !knotTurned) ||
                       fit.axisScale!=original.axisScale || Mathf.Abs(fit.scale-original.scale)>.00001f)
                        throw new InvalidDataException("A newer edit needs review on "+hero+" / "+id);
                    changed=true;
                    if(write) { fit.position=position; fit.euler=euler; }
                }
                return changed;
            }
        }

        static void Capture(string stage)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Run the wardrobe audit in Edit Mode.");
            var catalog=AssetDatabase.LoadAssetAtPath<CourierCatalog>(CatalogPath);
            var active=SceneManager.GetActiveScene();
            bool wasDirty=active.isDirty;
            var report=new Report {heroes=catalog.entries.Select(e=>e.assetId).ToArray()};
            var scene=EditorSceneManager.NewPreviewScene();
            string folder=Work+stage;
            Directory.CreateDirectory(folder);
            try
            {
                var hats=Hats.Select(id=>catalog.FindEquipment(id,CourierEquipmentKind.Hat)).ToArray();
                var scarves=Scarves.Select(id=>catalog.FindEquipment(id,CourierEquipmentKind.Scarf)).ToArray();
                var packs=catalog.equipment.Where(e=>e.kind==CourierEquipmentKind.Backpack).ToArray();
                using(var studio=new Studio(scene))
                {
                    Sheets("Hats",hats,CourierEquipmentKind.Hat);
                    Sheets("Scarves",scarves,CourierEquipmentKind.Scarf);
                    Sheets("Bags1",packs.Take(10).ToArray(),CourierEquipmentKind.Backpack);
                    Sheets("Bags2",packs.Skip(10).Take(10).ToArray(),CourierEquipmentKind.Backpack);
                    void Sheets(string label,CourierEquipmentDefinition[] items,CourierEquipmentKind kind)
                    {
                        studio.Begin(items.Length,catalog.entries.Length);
                        for(int h=0;h<catalog.entries.Length;h++)
                        {
                            var hero=catalog.entries[h];
                            var actor=Object.Instantiate(hero.prefab);
                            SceneManager.MoveGameObjectToScene(actor,scene);
                            try
                            {
                                var rig=actor.GetComponent<CourierWardrobeRig>();
                                rig.motion.ManualSimulation=true;
                                rig.motion.ResetMotion();
                                var body=JsonUtility.FromJson<Body>(File.ReadAllText("Assets/RadioArchipelago/Imported/Modular/Characters/"+hero.assetId+"/Meta.json"));
                                float eyeTop=body.blink.eyes.Max(e=>e.center[2]+e.radiusZ);
                                float eyeBase=body.blink.eyes.Min(e=>e.center[2]-e.radiusZ);
                                float eyeZ=body.blink.eyes.Min(e=>-e.center[1]);
                                var bag=catalog.FindEquipment(hero.defaultBackpackId,CourierEquipmentKind.Backpack);
                                for(int j=0;j<items.Length;j++)
                                {
                                    var item=items[j];
                                    var fit=rig.profile.FindFit(item.id);
                                    if(fit==null) throw new InvalidDataException(hero.assetId+" missing authored "+item.id);
                                    rig.Apply(kind==CourierEquipmentKind.Backpack ? item : bag,kind==CourierEquipmentKind.Hat ? item : null,
                                        kind==CourierEquipmentKind.Scarf ? item : null);
                                    rig.motion.ResetMotion();
                                    var gear=rig.Equipped(kind);
                                    if(stage=="After" && CourierHatCrestImporter.NeedsFold(hero.assetId))
                                    {
                                        var skin=rig.bodyRig.blinkRenderer;
                                        int index=skin.sharedMesh.GetBlendShapeIndex(CourierHatCrest.Shape);
                                        float expected=kind==CourierEquipmentKind.Hat ? 100 : 0;
                                        if(index<0 || !Mathf.Approximately(skin.GetBlendShapeWeight(index),expected))
                                            throw new InvalidDataException("Crest not reset correctly for "+hero.assetId+" / "+item.id);
                                    }
                                    var row=new Pair {hero=hero.assetId,id=item.id,position=fit.position,euler=fit.euler,scale=fit.scale,
                                        axisScale=fit.axisScale,source=AssetDatabase.GetAssetPath(fit.prefabOverride!=null ? fit.prefabOverride : item.prefab)};
                                    var pivot=rig.bodyRig.visualPivot;
                                    var pack=rig.Equipped(CourierEquipmentKind.Backpack).GetComponent<CourierEquipmentRig>();
                                    row.harnessMeshes=rig.BodyHarness.GetComponentsInChildren<MeshFilter>(false).Length;
                                    row.topClearance=pack.SweptTopMinimum-rig.profile.bodyHeight;
                                    var box=pivot.worldToLocalMatrix*pack.transform.localToWorldMatrix;
                                    row.caseWidth=box.MultiplyVector(Vector3.right*(pack.caseBoundsMax.x-pack.caseBoundsMin.x)).magnitude;
                                    row.caseHeight=box.MultiplyVector(Vector3.up*(pack.caseBoundsMax.y-pack.caseBoundsMin.y)).magnitude;
                                    row.caseFront=box.MultiplyPoint3x4(new Vector3(0,0,pack.caseContactZ)).z;
                                    row.backGap=rig.profile.bodySections.Min(s=>s.backZ)-row.caseFront;
                                    if(row.harnessMeshes==0 || row.topClearance<.10f || row.caseWidth<=0 || row.caseHeight<=0)
                                        throw new InvalidDataException("Loose or invalid pack binding on "+hero.assetId+" / "+item.id);
                                    using(var baked=new CourierPreviewSkinBake(actor))
                                    {
                                        if(kind!=CourierEquipmentKind.Backpack)
                                        {
                                            var low=Vector3.one*999; var high=-low;
                                            float gap=999;
                                            foreach(var filter in gear.GetComponentsInChildren<MeshFilter>(false))
                                            {
                                                var model=pivot.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                                                using var meshes=MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh);
                                                using var points=new Unity.Collections.NativeArray<Vector3>(meshes[0].vertexCount,Unity.Collections.Allocator.Temp);
                                                meshes[0].GetVertices(points);
                                                for(int n=0;n<points.Length;n++)
                                                {
                                                    Vector3 p=model.MultiplyPoint3x4(points[n]);
                                                    low=Vector3.Min(low,p); high=Vector3.Max(high,p);
                                                    if(Mathf.Abs(p.x)<.34f && p.z>eyeZ-.12f)
                                                        gap=Mathf.Min(gap,kind==CourierEquipmentKind.Hat ? p.y-eyeTop : eyeBase-p.y);
                                                }
                                            }
                                            row.eyeGap=gap;
                                            row.center=(low+high)*.5f; row.size=high-low;
                                        }
                                        studio.Take(j,h,kind);
                                    }
                                    report.fits.Add(row);
                                }
                            }
                            finally {Object.DestroyImmediate(actor);}
                        }
                        studio.Write(folder+"/"+label);
                    }
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            report.passed=report.fits.Count==290 && active==SceneManager.GetActiveScene() && active.isDirty==wasDirty;
            if(stage=="After")
            {
                var previous=JsonUtility.FromJson<Report>(File.ReadAllText(Work+"Original/review.json"));
                foreach(var row in report.fits)
                {
                    var old=previous.fits.Single(p=>p.hero==row.hero&&p.id==row.id);
                    bool hat=Hats.Contains(row.id), scarf=Scarves.Contains(row.id);
                    if(row.source!=old.source || row.axisScale!=old.axisScale || !Mathf.Approximately(row.scale,old.scale)
                        || (!scarf && row.euler!=old.euler) || (!hat && !scarf && row.position!=old.position)
                        || (scarf && row.position.y!=old.position.y)
                        || (hat && (row.position.x!=old.position.x || row.position.z!=old.position.z))
                        || ((hat||scarf) && (row.eyeGap<.028f||row.eyeGap>1)))
                    {
                        report.passed=false;
                        Debug.LogError("Check manual pose, shape or eye clearance: "+row.hero+" / "+row.id);
                    }
                }
            }
            File.WriteAllText(folder+"/review.json",JsonUtility.ToJson(report,true));
            if(!report.passed) throw new InvalidDataException("Incomplete review or active scene changed.");
            Debug.Log("COURIER_FITS: "+report.fits.Count+" item/body pairs in "+folder);
        }

        internal sealed class Studio : IDisposable
        {
            const int W=164,H=202;
            readonly Camera camera;
            readonly RenderTexture before,target;
            Texture2D front,side;
            readonly Scene scene;
            public Studio(Scene s)
            {
                scene=s;
                var node=new GameObject("Tailoring camera",typeof(Camera)); SceneManager.MoveGameObjectToScene(node,scene);
                camera=node.GetComponent<Camera>();camera.scene=scene;camera.enabled=false;
                camera.orthographic=true;camera.nearClipPlane=.05f;camera.farClipPlane=20;
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.91f,.93f,.95f);
                camera.allowHDR=false;camera.allowMSAA=true;
                AddLight(new Vector3(31,143,0),1.48f,new Color(1,.96f,.9f));
                AddLight(new Vector3(24,-23,0),1.12f,new Color(.84f,.92f,1));
                AddLight(new Vector3(-12,89,0),.42f,Color.white);
                before=RenderTexture.active;
                target=RenderTexture.GetTemporary(W,H,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,2);
                camera.targetTexture=target;
            }

            void AddLight(Vector3 euler,float strength,Color c)
            {
                var node=new GameObject("Light",typeof(Light));SceneManager.MoveGameObjectToScene(node,scene);
                var light=node.GetComponent<Light>();light.type=LightType.Directional;
                node.transform.rotation=Quaternion.Euler(euler);light.intensity=strength;light.color=c;
            }

            public void Begin(int width,int height)
            {
                front=new Texture2D(W*width,H*height,TextureFormat.RGB24,false);
                side=new Texture2D(W*width,H*height,TextureFormat.RGB24,false);
            }
            public void Take(int x,int y,CourierEquipmentKind kind,bool outfit=false)
            {
                bool hat=kind==CourierEquipmentKind.Hat;
                camera.orthographicSize=hat ? 1.50f : 1.25f;
                var aim=Vector3.up*(hat ? 1.47f : 1.15f);
                if(outfit) { camera.orthographicSize=1.81f; aim=Vector3.up*1.65f; }
                void View(Vector3 direction,Texture2D texture)
                {
                    camera.transform.position=aim+direction.normalized*6;
                    camera.transform.LookAt(aim);
                    camera.Render(); RenderTexture.active=target;
                    texture.ReadPixels(new Rect(0,0,W,H),W*x,texture.height-H*(1+y),false);
                }
                View(kind==CourierEquipmentKind.Backpack ? new Vector3(.35f,.07f,-1) : Vector3.forward,front);
                View(new Vector3(1,.02f,kind==CourierEquipmentKind.Backpack ? -.16f : outfit ? .59f : .15f),side);
            }
            public void Write(string path)
            {
                File.WriteAllBytes(path+".png",front.EncodeToPNG());
                File.WriteAllBytes(path+"-side.png",side.EncodeToPNG());
                Object.DestroyImmediate(front);Object.DestroyImmediate(side);
            }
            public void Dispose()
            {
                if(front!=null)Object.DestroyImmediate(front);
                if(side!=null)Object.DestroyImmediate(side);
                camera.targetTexture=null;RenderTexture.active=before; RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
