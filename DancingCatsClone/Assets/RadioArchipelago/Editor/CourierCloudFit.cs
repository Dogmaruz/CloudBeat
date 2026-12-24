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
    // One-time authoring job. All resulting poses live in each courier's ordinary
    // editable equipmentFits entries. There is no runtime layout or per-frame work.
    public static class CourierCloudFit
    {
        const string Root = "Library/CourierCloudFit/";
        const string CatalogPath = "Assets/RadioArchipelago/Content/CourierCatalog.asset";
        static readonly string[] Heroes = { "Tiko","Lumen","Nori","Fira","Miro","Rumi","Boro","Soli","Vela","Piko" };
        static readonly string[] Hats = { "hat_AmberBeret","hat_AviatorCap","hat_ExplorerHat","hat_NavigatorCap",
            "hat_ObservatoryCap","hat_SailorBeret","hat_SignalBeanie" };
        static readonly string[] Scarves = { "scarf_NoriBlue","scarf_TikoCoral","scarf_Mint","scarf_Honey","scarf_Lilac" };
        static readonly string[] Packs = {
            "backpack_Boro","backpack_Boro_Pulse","backpack_Fira","backpack_Fira_Beacon",
            "backpack_Lumen","backpack_Lumen_Glider","backpack_Miro","backpack_Miro_Garden",
            "backpack_Nori","backpack_Nori_Nocturne","backpack_Piko","backpack_Piko_Voyager",
            "backpack_Rumi","backpack_Rumi_Orbit","backpack_Soli","backpack_Soli_Helio",
            "backpack_Tiko","backpack_Tiko_Resonator","backpack_Vela","backpack_Vela_Cloud" };

        // Absolute root dimensions in the existing authored variant's frame.
        // Entries follow Hats. Preserve each individually sculpted insert,
        // hand-set crown height, horizontal centring, yaw and roll.
        readonly struct Brim
        {
            public readonly float width,depth,z,pitch,gap;
            public Brim(float width,float depth,int z,float pitch,int gap)
            { this.width=width; this.depth=depth; this.z=z*.001f; this.pitch=pitch; this.gap=.001f*gap; }
        }
        // Width and depth axes, forward offset (mm), pitch (degrees), eye relief (mm).
        static readonly Brim[,] Millinery = {
            { // Tiko. Pull the beanie forward and keep its badge above the curl.
                new(1.530f,1.493f, 10,-8.5f,168), new(1.598f,1.586f,  8,-7,148),
                new(1.848f,1.693f, 74,-7.5f, 79), new(1.587f,1.502f, 64,-7, 85),
                new(1.435f,1.384f,-21,-9, 79), new(1.434f,1.358f, 12,-9,118), new(1.414f,1.335f, -9,-12, 86)
            },
            { // Lumen. Slim crown and narrow cheeks, taller forehead.
                new(.743f,.731f, -9,-8,118), new(.908f,.901f,  1,-6,205),
                new(.923f,.883f,  5,-7,117), new(.766f,.735f, -2,-6.5f,153),
                new(.711f,.673f,  0,-8,114), new(.946f,.913f,  5,-8,184), new(1.010f,.953f, 3,-9.5f,135)
            },
            { // Nori. Keep room around the white face and sit lower on the round crown.
                new(1.125f,1.079f,  8,-8,232), new(1.066f,1.061f,  8,-6,317),
                new(1.292f,1.149f, 47,-7,101), new(1.068f,1.026f,  1,-7,107),
                new(.962f,.925f,  8,-9, 91), new(1.096f,1.049f, 11,-8,119), new(.989f,.934f,  7,-6.5f, 90)
            },
            { // Fira. A shallow face but broad temples under the two side tips.
                new(1.602f,1.562f,-52,-8,112), new(1.610f,1.302f, 13,-6,126),
                new(1.776f,1.561f, 35,-8.5f, 79), new(1.719f,1.588f,126,-6.5f, 83),
                new(1.590f,1.459f, 11,-10, 78), new(1.817f,1.739f,-49,-8.5f, 79), new(1.589f,1.478f,-53,-9, 81)
            },
            { // Miro. Compact front-to-back seat behind the folded fringe.
                new(1.042f,.984f,-10,-8, 77), new(.937f,.920f,-14,-5, 65),
                new(1.061f,.944f, 36,-7.5f, 68), new(1.012f,.949f,-11,-6, 25),
                new(.872f,.824f, -2,-8, 15), new(1.023f,.975f, -6,-7, 77), new(1.298f,1.197f, 23,-9.5f, 56)
            },
            { // Rumi. Maintain temple width while reducing overhang at the rear.
                new(1.809f,1.591f,-14,-8,105), new(1.045f,.988f, 16,-6,185),
                new(1.072f,.972f, 73,-7, 87), new(1.022f,.946f, 12,-7, 89),
                new(.909f,.850f, 17,-8, 91), new(1.056f,.979f, 13,-8,103), new(.946f,.879f,  8,-6, 87)
            },
            { // Boro. A wider jaw needs less taper on the aviator ear flaps.
                new(1.010f,.976f,  9,-8, 92), new(1.045f,1.018f, 12,-6,153),
                new(1.213f,1.129f, 13,-7,124), new(1.006f,.966f,  4,-6, 81),
                new(.916f,.870f, 10,-8, 81), new(1.042f,.997f,  4,-7.5f,105), new(.947f,.886f,  7,-6, 79)
            },
            { // Soli. Leave space across the rays, reduce only the long rear edge.
                new(1.983f,1.915f,-48,-9,186), new(1.101f,1.041f, 12,-6,236),
                new(1.263f,1.147f, 35,-7.5f,105), new(1.106f,1.001f, -6,-7, 90),
                new(.968f,.877f, 18,-8, 85), new(1.114f,1.038f,  4,-8, 80), new(.997f,.900f,  6,-6.5f,105)
            },
            { // Vela. Fit around the white face panel beneath the swept ears.
                new(.951f,.914f,  2,-8,109), new(.946f,.939f, 11,-5.5f,183),
                new(1.151f,1.078f, 16,-7, 99), new(.954f,.894f,  4,-7, 84),
                new(.888f,.828f,  5,-8, 76), new(.984f,.935f,  8,-8, 79), new(.911f,.839f,  9,-6, 81)
            },
            { // Piko. Keep the low brow clear and the rear seam off the case lid.
                new(1.613f,1.545f, 10,-8, 79), new(.974f,.940f, 18,-6,105),
                new(1.132f,.978f, 40,-7, 79), new(.947f,.888f, 11,-7, 84),
                new(.845f,.790f, 12,-8, 89), new(.964f,.918f, 13,-8, 85), new(.868f,.801f, 12,-6, 83)
            }
        };

        // Coral has its own cloth pattern. All four colours of the original
        // NoriBlue pattern must keep precisely the same drape on each body.
        readonly struct Knot
        {
            public readonly float x,z,yaw,scale,gap;
            public Knot(int x,int z,int yaw,float scale,int gap)
            { this.x=.001f*x; this.z=.001f*z; this.yaw=yaw; this.scale=scale; this.gap=.001f*gap; }
        }
        static readonly Knot[,] Neckwear = {
            { new(-12,-19,-157,1.387f, 99), new(-25, -9,-162,1.329f,101) },
            { new( -6, 21,-157,1.094f, 88), new(-13, 17,-160,1.027f, 91) },
            { new(-23, 45,-158,1.655f,104), new(-31, 51,-163,1.535f,108) },
            { new(-17, 26,-159,1.379f, 97), new(-25, 30,-164,1.316f,100) },
            { new(-15, 16,-160,1.482f,103), new(-19, 25,-165,1.433f,108) },
            { new(-30, 50,-161,1.555f,114), new(-35, 54,-166,1.439f,116) },
            { new(-19, 40,-158,1.445f, 98), new(-32, 46,-161,1.352f,100) },
            { new(-10, 28,-156,1.703f, 94), new(-20, 36,-160,1.586f, 99) },
            { new(-18, 54,-159,1.431f,100), new(-30, 55,-164,1.330f,104) },
            { new(-33, 61,-160,1.458f,103), new(-45, 70,-165,1.353f,105) }
        };

        // Rear rail fitting. The first table gives the rise from the rear of
        // the two straps, pitch following the torso, and padding overlap.
        // The second adjusts for each case's lid, weight and back plate.
        // The contact plane excludes the discarded source straps, unlike the
        // original bounding boxes. Their extrema can differ by nearly half a metre.
        static readonly Vector3[] Backs = {
            new(134,1.5f, 9), new(119,1.8f, 8), new(129,2.1f, 8), new(108,5.3f,11), new(114,6.1f, 9),
            new(132,2.9f,10), new(121,3.8f, 9), new(140,3.7f,12), new(120,4.2f,10), new(119,4.6f,11)
        };
        static readonly Vector3[] Cases = {
            new(  7,-.5f, 2), new( -6, .2f, 0), new( -4, .4f,-2), new(  3,-.3f, 1),
            new(-14,-.4f, 1), new( -2, .5f, 4), new(  9,-.3f, 1), new( 11,-.5f,-2),
            new(-12,-.6f,-2), new( -7,-.4f,-1), new( -1, .2f, 2), new( 12,-.3f, 3),
            new( -5, .1f,-2), new(  4, .4f, 4), new( -3,-.1f,-1), new( -9,-.6f, 3),
            new(-13,-.7f,-2), new(-11,-.4f, 3), new( -8, .3f,-3), new( 10,-.1f, 0)
        };

        [Serializable] sealed class Pose
        {
            public Vector3 position,euler,axes;
            public float scale;
            public string variant;
            public Pose(CourierEquipmentFit fit)
            {
                position=fit.position; euler=fit.euler; axes=fit.axisScale; scale=fit.scale;
                variant=fit.prefabOverride ? AssetDatabase.GetAssetPath(fit.prefabOverride) : "";
            }
            public bool Same(Pose p) => position==p.position && euler==p.euler && axes==p.axes &&
                Mathf.Approximately(scale,p.scale) && variant==p.variant;
            public void Set(CourierEquipmentFit fit)
            {
                fit.position=position; fit.euler=euler; fit.axisScale=axes; fit.scale=scale;
            }
        }

        [Serializable] sealed class Entry
        {
            public string hero,id;
            public Pose before,after;
            public float eyeGap,railOverlap,caseWidth,caseHeight,rotorClearance;
        }
        [Serializable] sealed class Results
        {
            public bool passed;
            public int savedHeroes;
            public List<Entry> entries=new List<Entry>();
        }
        [Serializable] sealed class Eye { public float[] center=null; public float radiusZ=0; }
        [Serializable] sealed class Blink { public Eye[] eyes=null; }
        [Serializable] sealed class Model { public Blink blink=null; }
        readonly struct Face
        {
            public readonly float top,bottom,front;
            public Face(string hero)
            {
                string path="Assets/RadioArchipelago/Imported/Modular/Characters/"+hero+"/Meta.json";
                var eyes=JsonUtility.FromJson<Model>(File.ReadAllText(path)).blink.eyes;
                top=eyes.Max(e=>e.center[2]+e.radiusZ);
                bottom=eyes.Min(e=>e.center[2]-e.radiusZ);
                front=eyes.Min(e=>-e.center[1]);
            }
        }

        static Vector3 Rail(CourierMountProfile profile)
        {
            // Centre of the two strap seats, rather than a single arbitrary sample.
            Vector3 Rear(Vector3[] route)
            {
                float back=route.Min(p=>p.z);
                Vector3 seat=Vector3.zero;
                int count=0;
                foreach(var p in route)
                    if(p.z<=back+.005f) { seat+=p; ++count; }
                return seat/count;
            }
            return .5f*(Rear(profile.leftHarnessPath)+Rear(profile.rightHarnessPath));
        }

        static float Rim(GameObject hat,Matrix4x4 toBody,float eyeZ)
        {
            float low=float.PositiveInfinity;
            foreach(var filter in hat.GetComponentsInChildren<MeshFilter>(false))
            {
                var matrix=toBody*filter.transform.localToWorldMatrix;
                using var data=MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh);
                using var vertices=new Unity.Collections.NativeArray<Vector3>(data[0].vertexCount,Unity.Collections.Allocator.Temp);
                data[0].GetVertices(vertices);
                for(int i=0;i<vertices.Length;i++)
                {
                    Vector3 p=matrix.MultiplyPoint3x4(vertices[i]);
                    if(Mathf.Abs(p.x)<.34f && p.z>eyeZ-.12f) low=Mathf.Min(low,p.y);
                }
            }
            if(float.IsInfinity(low)) throw new InvalidDataException("No front brim on "+hat.name);
            return low;
        }

        static readonly string[] MiroBrims = { "hat_NavigatorCap", "hat_ObservatoryCap", "hat_SignalBeanie" };

        static float EyeLine(string hero,string id,Face face)
        {
            // Miro's blink envelope reaches above the visible eye texture. For
            // the three close-fitting brims use the top painted pixel, rounded
            // up to 1.535 in the neutral Studio view (row 97 of 202, height 3).
            // ApplyMiroBrims additionally checks the rendered gap over both eyes.
            return hero=="Miro" && MiroBrims.Contains(id) ? 1.535f : face.top;
        }

        static Pose Tailor(int hero,CourierEquipmentFit fit,CourierEquipmentDefinition item,Face eyes,Vector3 rail)
        {
            var pose=new Pose(fit);
            if(item.kind==CourierEquipmentKind.Hat)
            {
                var cut=Millinery[hero,Array.IndexOf(Hats,item.id)];
                var hat=fit.prefabOverride ? fit.prefabOverride : item.prefab;
                pose.axes.x=cut.width; pose.axes.z=cut.depth;
                pose.position.y=0; pose.position.z=cut.z;
                pose.euler.x=cut.pitch;
                var size=Vector3.Scale(hat.transform.localScale,pose.axes)*pose.scale;
                var matrix=Matrix4x4.TRS(pose.position,Quaternion.Euler(pose.euler),size);
                pose.position.y=EyeLine(Heroes[hero],item.id,eyes)+cut.gap-Rim(hat,matrix*hat.transform.worldToLocalMatrix,eyes.front);
            }
            else if(item.kind==CourierEquipmentKind.Scarf)
            {
                bool coral=item.id=="scarf_TikoCoral";
                var cut=Neckwear[hero,coral ? 1 : 0];
                // Scarf model heights at unit scale include the 0.68 vertical
                // compression of SuppliedModel. The back fold changes depth only.
                float height=coral ? .604842f : .524797f;
                pose.scale=cut.scale;
                pose.euler.y=cut.yaw;
                pose.position=new Vector3(cut.x,eyes.bottom-cut.gap-height*pose.scale,cut.z);
            }
            else
            {
                var spec=Backs[hero]+Cases[Array.IndexOf(Packs,item.id)];
                var rig=item.prefab.GetComponent<CourierEquipmentRig>();
                var centre=(rig.caseBoundsMax+rig.caseBoundsMin)*.5f;
                pose.euler.x=spec.y;
                float rise=.001f*spec.x;
                var contact=new Vector3(centre.x,centre.y,rig.caseContactZ)*pose.scale;
                // Pitch about the contact plate, not about the lower FBX origin.
                // Keep the original measured dimensions and a vertical antenna.
                var mount=new Vector3(0,rail.y+rise,rail.z+spec.z*.001f+rise*Mathf.Tan(spec.y*Mathf.Deg2Rad));
                pose.position=mount-Quaternion.Euler(pose.euler)*contact;
            }
            return pose;
        }

        static void Validate(CourierWardrobeRig rig,CourierEquipmentKind kind,Face eyes,Vector3 rail,Entry row)
        {
            var pivot=rig.bodyRig.visualPivot;
            var gear=rig.Equipped(kind);
            var pack=rig.Equipped(CourierEquipmentKind.Backpack).GetComponent<CourierEquipmentRig>();
            row.rotorClearance=pack.SweptTopMinimum-rig.profile.bodyHeight;
            string label=row.hero+" / "+row.id;
            if(!gear || !rig.BodyHarness || !(row.rotorClearance>=.114f))
                throw new InvalidDataException("Check antenna or straps on "+label);
            if(kind==CourierEquipmentKind.Backpack)
            {
                var m=pivot.worldToLocalMatrix*gear.transform.localToWorldMatrix;
                var span=pack.caseBoundsMax-pack.caseBoundsMin;
                row.caseWidth=m.MultiplyVector(Vector3.right*span.x).magnitude;
                row.caseHeight=m.MultiplyVector(Vector3.up*span.y).magnitude;
                var hit=m.inverse.MultiplyPoint3x4(rail);
                row.railOverlap=(pack.caseContactZ-hit.z)*row.after.scale;
                if(!(row.railOverlap>.002f && row.railOverlap<.021f &&
                    hit.y>pack.caseBoundsMin.y+.08f && hit.y<pack.caseBoundsMax.y-.08f &&
                    (Mathf.Abs(row.caseHeight-1.18f)<.0002f || Mathf.Abs(row.caseWidth-1.22f)<.0002f)))
                    throw new InvalidDataException("Unseated case or unexpected scale on "+label+" overlap "+row.railOverlap);
            }
            else
            {
                if(kind==CourierEquipmentKind.Hat)
                    row.eyeGap=Rim(gear,pivot.worldToLocalMatrix,eyes.front)-EyeLine(row.hero,row.id,eyes);
                else
                {
                    float high=float.NegativeInfinity;
                    foreach(var filter in gear.GetComponentsInChildren<MeshFilter>(false))
                    {
                        var matrix=pivot.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                        foreach(var p in filter.sharedMesh.vertices) high=Mathf.Max(high,matrix.MultiplyPoint3x4(p).y);
                    }
                    row.eyeGap=eyes.bottom-high;
                }
                // The rounded sides are below the centre above each eye.
                // For Miro check those eyes separately in the actual studio render.
                float minimum=row.hero=="Miro" && MiroBrims.Contains(row.id) ? .012f : .042f;
                if(!(row.eyeGap>minimum && row.eyeGap<.42f))
                    throw new InvalidDataException("Check eye clearance on "+label+" gap "+row.eyeGap);
            }
        }

        [Serializable] sealed class MiroReview
        {
            public bool passed;
            public int saved;
            public Entry[] brims=new Entry[3];
            public int[] beforePixels,afterPixels;
        }

        // The studio projection is fixed. Count visible mint pixels above each
        // eye, starting from the dark eye centre and walking towards the brim.
        static int[] ForeheadPixels(string capture)
        {
            var tex=new Texture2D(2,2,TextureFormat.RGB24,false);
            try
            {
                if(!tex.LoadImage(File.ReadAllBytes(capture)) || tex.width!=492 || tex.height!=202)
                    throw new InvalidDataException("Miro portrait projection has changed.");
                var pixels=tex.GetPixels32();
                var gaps=new int[6];
                for(int i=0;i<6;i++)
                {
                    int x=(i/2)*164+(i%2==0 ? 69 : 94);
                    Color32 At(int row)=>pixels[(tex.height-1-row)*tex.width+x];
                    int y=106;
                    while(y>85 && At(y).r<95 && At(y).g<115 && At(y).b<130) y--;
                    if(y<95 || y>99) throw new InvalidDataException("Miro's eyes must stay fully visible.");
                    for(;y>65;y--)
                    {
                        var c=At(y);
                        if(c.g<122 || c.b<115 || c.g-c.r<17 || c.b-c.r<15) break;
                        gaps[i]++;
                    }
                }
                return gaps;
            }
            finally { Object.DestroyImmediate(tex); }
        }

        public static void ApplyMiroBrims()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Run the fit job in Edit Mode.");
            const string folder=Root+"MiroBrims/";
            Directory.CreateDirectory(folder);
            var active=SceneManager.GetActiveScene();
            bool dirty=active.isDirty;
            var catalog=AssetDatabase.LoadAssetAtPath<CourierCatalog>(CatalogPath);
            var hero=catalog.entries.Single(h=>h.assetId=="Miro");
            string path=AssetDatabase.GetAssetPath(hero.prefab);
            var source=hero.prefab.GetComponent<CourierWardrobeRig>().profile;
            var hats=MiroBrims.Select(id=>catalog.equipment.Single(e=>e.id==id)).ToArray();
            var pack=catalog.equipment.Single(e=>e.id=="backpack_Miro");
            var face=new Face("Miro");
            var result=new MiroReview();
            float[] baseline={1.8025002f,1.9167928f,1.5843319f};
            for(int i=0;i<hats.Length;i++)
            {
                var fit=source.FindFit(hats[i].id);
                var row=result.brims[i]=new Entry { hero="Miro",id=hats[i].id,before=new Pose(fit),
                    after=Tailor(Array.IndexOf(Heroes,"Miro"),fit,hats[i],face,default) };
                var original=new Pose(fit);
                original.position.y=row.after.position.y;
                if(!original.Same(row.after) || (!row.before.Same(row.after) && Mathf.Abs(fit.position.y-baseline[i])>.0001f))
                    throw new InvalidDataException("Preserving newer manual fit on Miro / "+row.id);
                if(!row.before.Same(row.after)) result.saved++;
            }
            if(result.saved==0) { Debug.Log("MIRO_BRIMS already applied."); return; }
            if(!File.Exists(folder+"Original.prefab")) File.Copy(path,folder+"Original.prefab");
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                using var studio=new CourierFitReview20261216.Studio(scene);
                var actor=Object.Instantiate(hero.prefab);
                SceneManager.MoveGameObjectToScene(actor,scene);
                var rig=actor.GetComponent<CourierWardrobeRig>();
                rig.motion.ManualSimulation=true;
                rig.motion.ResetMotion();
                int[] Capture(bool revised)
                {
                    studio.Begin(3,1);
                    for(int i=0;i<3;i++)
                    {
                        var row=result.brims[i];
                        if(revised) rig.profile.FindFit(row.id).position.y=row.after.position.y;
                        rig.Apply(pack,hats[i],null);
                        rig.motion.ResetMotion();
                        using var skin=new CourierPreviewSkinBake(actor);
                        if(revised) Validate(rig,CourierEquipmentKind.Hat,face,default,row);
                        studio.Take(i,0,CourierEquipmentKind.Hat);
                    }
                    string image=folder+(revised ? "After" : "Before");
                    studio.Write(image);
                    return ForeheadPixels(image+".png");
                }
                result.beforePixels=Capture(false);
                result.afterPixels=Capture(true);
                for(int i=0;i<6;i++)
                    if(result.afterPixels[i]<3 || result.afterPixels[i]>7)
                        throw new InvalidDataException("Check visible forehead gap for "+hats[i/2].id+" / "+result.afterPixels[i]);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            if(active!=SceneManager.GetActiveScene() || dirty!=active.isDirty)
                throw new InvalidOperationException("Active scene changed.");

            var contents=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var profile=contents.GetComponent<CourierWardrobeRig>().profile;
                foreach(var row in result.brims)
                {
                    var fit=profile.FindFit(row.id);
                    if(!new Pose(fit).Same(row.before)) throw new InvalidDataException("Concurrent edit on "+row.id);
                    fit.position.y=row.after.position.y;
                }
                PrefabUtility.SaveAsPrefabAsset(contents,path,out bool ok);
                if(!ok) throw new IOException("Cannot save Miro's brim heights.");
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
            var saved=hero.prefab.GetComponent<CourierWardrobeRig>().profile;
            result.passed=result.brims.All(row=>new Pose(saved.FindFit(row.id)).Same(row.after));
            File.WriteAllText(folder+"review.json",JsonUtility.ToJson(result,true));
            if(!result.passed) throw new InvalidDataException("Check saved Miro brim heights.");
            Debug.Log("MIRO_BRIMS PASS. Poses saved: "+result.saved+". Eye gaps: "+string.Join(",",result.afterPixels));
        }

        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Run the fit job in Edit Mode.");
            var active=SceneManager.GetActiveScene();
            bool wasDirty=active.isDirty;
            var catalog=AssetDatabase.LoadAssetAtPath<CourierCatalog>(CatalogPath);
            var bodies=Heroes.Select(id=>catalog.entries.Single(hero=>hero.assetId==id)).ToArray();
            var items=Hats.Concat(Scarves).Concat(Packs).Select(id=>catalog.equipment.Single(e=>e.id==id)).ToArray();
            var faces=Heroes.Select(id=>new Face(id)).ToArray();
            var report=new Results();
            var pending=new HashSet<string>();
            var plan=new Dictionary<string,Entry>();
            var seen=new Dictionary<string,Pose>();
            const string backup=Root+"Original/";
            Directory.CreateDirectory(backup);
            // Never replace a first-run snapshot. The pose log also lets a later
            // iteration detect and preserve any intervening edits to these items.
            string priorFile=Root+"plan.json";
            var prior=File.Exists(priorFile)
                ? JsonUtility.FromJson<Results>(File.ReadAllText(priorFile)).entries.ToDictionary(e=>e.hero+"/"+e.id)
                : new Dictionary<string,Entry>();
            foreach(var hero in bodies)
            {
                string copy=backup+hero.assetId+".prefab";
                if(!File.Exists(copy)) File.Copy(AssetDatabase.GetAssetPath(hero.prefab),copy);
            }
            for(int h=0;h<bodies.Length;h++)
            {
                var hero=bodies[h];
                var profile=hero.prefab.GetComponent<CourierWardrobeRig>().profile;
                var rail=Rail(profile);
                foreach(var item in items)
                {
                    string key=hero.assetId+"/"+item.id;
                    var fit=profile.FindFit(item.id) ?? throw new InvalidDataException("Missing fit "+key);
                    var current=new Pose(fit);
                    var target=Tailor(h,fit,item,faces[h],rail);
                    bool changed=!current.Same(target);
                    if(prior.TryGetValue(key,out var old) && changed && !old.before.Same(current) && !old.after.Same(current))
                        throw new InvalidDataException("Preserving later manual adjustment on "+key+". Reconcile this pose before applying.");
                    if(!(Vector3.Distance(current.position,target.position)<.29f && target.scale>.2f &&
                        Mathf.Abs(target.scale-current.scale)<.15f && current.variant==target.variant &&
                        (target.axes-current.axes).magnitude<.38f))
                        throw new InvalidDataException("Unexpected source geometry on "+key+" "+current.position+" to "+target.position);
                    var row=new Entry { hero=hero.assetId,id=item.id,before=old?.before ?? current,after=target };
                    seen.Add(key,current);
                    plan.Add(key,row); report.entries.Add(row);
                    if(changed) pending.Add(hero.assetId);
                }
            }

            // Preview the precise proposed transforms on disposable actors. If any
            // of the 320 combinations fails, no prefab has yet been written.
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                using var studio=new CourierFitReview20261216.Studio(scene);
                if(!File.Exists(Root+"Before/Bags2-side.png")) Render("Before",false);
                Render("After",true);
                void Render(string stage,bool revised)
                {
                    string directory=Root+stage+"/";
                    Directory.CreateDirectory(directory);
                    Sheet("Hats",0,7); Sheet("Scarves",7,5); Sheet("Bags1",12,10); Sheet("Bags2",22,10);
                    void Sheet(string name,int start,int count)
                    {
                        studio.Begin(count,bodies.Length);
                        for(int h=0;h<bodies.Length;h++)
                        {
                            var hero=bodies[h];
                            var actor=Object.Instantiate(hero.prefab);
                            SceneManager.MoveGameObjectToScene(actor,scene);
                            try
                            {
                                var rig=actor.GetComponent<CourierWardrobeRig>();
                                rig.motion.ManualSimulation=true;
                                rig.motion.ResetMotion();
                                var rail=Rail(rig.profile);
                                foreach(var item in items)
                                {
                                    var record=plan[hero.assetId+"/"+item.id];
                                    (revised ? record.after : record.before).Set(rig.profile.FindFit(item.id));
                                }
                                var standard=items.Single(i=>i.id=="backpack_"+hero.assetId);
                                for(int j=0;j<count;j++)
                                {
                                    var item=items[start+j];
                                    var kind=item.kind;
                                    rig.Apply(kind==CourierEquipmentKind.Backpack ? item : standard,
                                        kind==CourierEquipmentKind.Hat ? item : null,
                                        kind==CourierEquipmentKind.Scarf ? item : null);
                                    rig.motion.ResetMotion();
                                    using var skin=new CourierPreviewSkinBake(actor);
                                    if(revised) Validate(rig,kind,faces[h],rail,plan[hero.assetId+"/"+item.id]);
                                    studio.Take(j,h,kind);
                                }
                            }
                            finally { Object.DestroyImmediate(actor); }
                        }
                        studio.Write(directory+name);
                    }
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            if(active!=SceneManager.GetActiveScene() || active.isDirty!=wasDirty || report.entries.Count!=320)
                throw new InvalidOperationException("Incomplete review or active scene changed.");
            File.WriteAllText(priorFile,JsonUtility.ToJson(report,true));
            foreach(var hero in bodies)
            {
                if(!pending.Contains(hero.assetId)) continue;
                string path=AssetDatabase.GetAssetPath(hero.prefab);
                var actor=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var profile=actor.GetComponent<CourierWardrobeRig>().profile;
                    foreach(var item in items)
                    {
                        string key=hero.assetId+"/"+item.id;
                        var fit=profile.FindFit(item.id);
                        if(!seen[key].Same(new Pose(fit))) throw new InvalidDataException("Concurrent edit on "+key);
                        plan[key].after.Set(fit);
                    }
                    PrefabUtility.SaveAsPrefabAsset(actor,path,out bool ok);
                    if(!ok) throw new IOException("Cannot save "+path);
                    report.savedHeroes++;
                }
                finally { PrefabUtility.UnloadPrefabContents(actor); }
            }
            foreach(var hero in bodies)
            {
                var profile=hero.prefab.GetComponent<CourierWardrobeRig>().profile;
                foreach(var item in items)
                {
                    var pose=new Pose(profile.FindFit(item.id));
                    if(!plan[hero.assetId+"/"+item.id].after.Same(pose))
                        throw new InvalidDataException("Pose not persisted on "+hero.assetId+" / "+item.id);
                }
                foreach(var colour in Scarves.Skip(2))
                    if(!new Pose(profile.FindFit(Scarves[0])).Same(new Pose(profile.FindFit(colour))))
                        throw new InvalidDataException("Scarf colour drift on "+hero.assetId);
            }
            report.passed=active==SceneManager.GetActiveScene() && active.isDirty==wasDirty;
            File.WriteAllText(Root+"review.json",JsonUtility.ToJson(report,true));
            if(!report.passed) throw new InvalidOperationException("Active scene changed.");
            Debug.Log("CLOUD_FIT PASS 320 poses. Saved "+report.savedHeroes+" hero prefabs. Evidence in "+Root);
        }
    }
}
