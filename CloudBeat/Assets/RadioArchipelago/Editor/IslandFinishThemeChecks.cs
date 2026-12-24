using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RadioArchipelago.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    public static partial class IslandFinishThemeJobs
    {
        private static readonly string[] Definitions = {
            IslandAbyssJobs.DefinitionPath,CoralOasisIslandJobs.DefinitionPath,
            MoonResonanceIslandJobs.DefinitionPath,AmberWindsIslandJobs.DefinitionPath };
        [Serializable] private sealed class ThemeReport
        {
            public string definition,theme,meshSha256;
            public int triangles,renderers,flatSamples,supportSamples,wildflowers,butterflies,plantVertices;
            public float maximumGroundError,maximumSupportError,maximumCentralDecorationHeight,decorationCheckHalfWidth;
            public bool noColliders,completeDisposal,borrowedMaterialsUnchanged;
        }
        [Serializable] private sealed class ThemeCheckReport
        {
            public bool passed,deterministicMeshes,allThemesStructurallyDifferent;
            public string scope = "Eleven actual stage paths, grounded reward corridors, plants and butterflies, deterministic meshes and borrowed material ownership.";
            public List<ThemeReport> themes = new List<ThemeReport>();
        }

        [MenuItem("Radio Archipelago/Finish worlds/Install island themes")]
        public static void Install()
        {
            RequireEditMode();
            // Never save/rewrite the first definition just to serialize a zero.
            for (int i=1;i<Definitions.Length;i++)
            {
                var definition=AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(Definitions[i]);
                if (!definition) throw new InvalidOperationException("Missing finish theme definition: "+Definitions[i]);
                var theme=(IslandFinishTheme)i;
                if (definition.FinishTheme==theme) continue;
                definition.FinishTheme=theme;
                EditorUtility.SetDirty(definition); AssetDatabase.SaveAssetIfDirty(definition);
            }
            Debug.Log("FINISH_WORLD_THEMES installed: Coral shore, Moon crystal garden, Amber autumn; Emerald untouched.");
        }

        [MenuItem("Radio Archipelago/Finish worlds/Check island themes")]
        public static void RunChecks()
        {
            RequireEditMode();
            var report=new ThemeCheckReport();
            var hashes=new HashSet<string>();
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var stages=IslandFinishPresentationChecks.Stages;
                for (int i=0;i<stages.Length;i++)
                {
                    var definition=AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(stages[i]);
                    if (!definition || definition.FinishTheme!=(IslandFinishTheme)i)
                        throw new InvalidOperationException("The island definition must explicitly select its own finish world: "+stages[i]);
                    var node=new GameObject("Finish world actual runtime validation");
                    SceneManager.MoveGameObjectToScene(node,scene);
                    try
                    {
                        var glade=node.AddComponent<IslandFinishGlade>();
                        Material[] borrowed={Borrow(definition,"Terrain"),Borrow(definition,"Cliffs"),Borrow(definition,"Grass"),Borrow(definition,"Foliage")};
                        var accent=definition.FinishTheme==IslandFinishTheme.MoonCrystalGarden ? Borrow(definition,"Crystal") : null;
                        var all=accent ? borrowed.Concat(new[] {accent}).ToArray() : borrowed;
                        var before=all.Select(material=>EditorJsonUtility.ToJson(material)).ToArray();
                        var path=IslandFinishPresentationChecks.ReadPath(definition,out var route,out _);
                        var frame=path.LandingFrame;
                        void Generate() => glade.Configure(frame.Position,frame.Tangent,path.GroundHeight,path.CoinRunLength,14,
                            borrowed[0],borrowed[1],borrowed[2],borrowed[3],71237,definition.FinishTheme,accent,path);
                        Generate();
                        var item=new ThemeReport {definition=stages[i],theme=glade.Theme.ToString(),meshSha256=MeshFingerprint(glade),
                            triangles=glade.GeneratedTriangleCount,renderers=glade.GeneratedRendererCount,
                            wildflowers=glade.WildflowerCount,butterflies=glade.ButterflyCount};
                        report.themes.Add(item); hashes.Add(item.meshSha256);
                        bool shore=glade.Theme==IslandFinishTheme.EmeraldMeadow || glade.Theme==IslandFinishTheme.CoralShore ||
                            glade.Theme==IslandFinishTheme.Firebloom;
                        Require(glade.Theme==definition.FinishTheme && item.renderers==(shore ? 4 : 3) &&
                            item.triangles>0 && item.triangles<180000,"Unexpected shore or plant batches for "+item.theme);
                        Require(item.wildflowers>=105 && item.butterflies>0 && glade.CornflowerCount>=35 &&
                            glade.DaisyCount>=35 && glade.DandelionCount>=35,
                            "Missing finish flowers or butterflies for "+item.theme);
                        item.noColliders=node.GetComponentsInChildren<Collider>(true).Length==0;
                        Require(item.noColliders,"Decorative finish world must not add gameplay colliders.");
                        CheckCorridor(definition,route,path,glade,item);
                        var firstMeshes=glade.OwnedMeshes.ToArray();
                        Generate();
                        Require(firstMeshes.All(m=>m==null),"Regenerating the finish leaked its previous mesh set.");
                        Require(item.meshSha256==MeshFingerprint(glade),"The same finish seed produced different geometry for "+item.theme);
                        item.borrowedMaterialsUnchanged=before.SequenceEqual(all.Select(material=>EditorJsonUtility.ToJson(material)));
                        Require(item.borrowedMaterialsUnchanged,"Finish generation mutated borrowed island materials.");
                        Mesh[] owned=glade.OwnedMeshes.ToArray(); glade.Dispose();
                        item.completeDisposal=glade.GeneratedRoot==null && glade.OwnedMeshes.Count==0 && owned.All(mesh=>mesh==null);
                        Require(item.completeDisposal,"All finish meshes must be released on teardown.");
                    }
                    finally { Object.DestroyImmediate(node); }
                }
                report.deterministicMeshes=true;
                report.allThemesStructurallyDifferent=hashes.Count==stages.Length;
                Require(report.allThemesStructurallyDifferent,"Each finish must generate its own regional geometry.");
                report.passed=true;
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene); Directory.CreateDirectory(ReviewFolder);
                File.WriteAllText(ReviewFolder+"/theme-checks.json",JsonUtility.ToJson(report,true));
            }
            Debug.Log("FINISH_WORLD_THEMES PASS: eleven distinct routes, deterministic flowers and butterflies, clear running lanes and complete cleanup.");
        }

        private static void CheckCorridor(IslandStageDefinition stage, IslandRoute route, IslandGroundFinishPath path,
            IslandFinishGlade glade, ThemeReport item)
        {
            float start=stage.StartDistance+path.LandingChartZ*stage.DistanceScale;
            int count=Mathf.CeilToInt(path.CoinRunLength*2);
            var centres=new Vector3[count+1];
            // The logical path alone cannot detect a missing shore or a hole
            // between the existing beach and its extension beyond the pickups.
            var shore=new IslandTerrainClearanceDiagnostics.HeightIndex(glade.gameObject,
                new IslandTerrainClearanceDiagnostics.Report());
            var terrain=glade.Theme==IslandFinishTheme.EmeraldMeadow || glade.Theme==IslandFinishTheme.Firebloom ?
                null : new IslandTerrainClearanceDiagnostics.HeightIndex(stage.Prefab,
                    new IslandTerrainClearanceDiagnostics.Report());
            for (int i=0;i<=count;i++)
            {
                var f=route.Evaluate(start+path.CoinRunLength*i/count);
                centres[i]=f.Position;
                for (int lane=-8;lane<=8;lane++)
                {
                    var p=f.Position+f.Right*(.5f*lane);
                    Require(glade.TrySampleGround(p,out float height),"Missing finish ground on "+item.theme);
                    item.maximumGroundError=Mathf.Max(item.maximumGroundError,Mathf.Abs(height-path.GroundHeight));
                    item.flatSamples++;
                }
                for (int lane=-1;lane<=1;lane++)
                {
                    var p=f.Position+f.Right*(1.05f*lane*stage.LateralScale);
                    bool hit=shore.TryHeight(p,false,out float y,out _,out _);
                    if (terrain!=null && terrain.TryHeight(p,false,out float islandY,out _,out _))
                    {
                        y=hit ? Mathf.Max(y,islandY) : islandY;
                        hit=true;
                    }
                    Require(hit,"Missing triangle beneath the pickup line on "+item.theme+" at "+p);
                    item.maximumSupportError=Mathf.Max(item.maximumSupportError,Mathf.Abs(y-path.GroundHeight));
                    item.supportSamples++;
                }
            }
            Require(item.maximumGroundError<.0001f,"Incorrect height along the finish path on "+item.theme);
            // The stone path on Singing Cliffs includes a 7.5 cm noise relief
            // and raised edges. Other finishes are level in the pickup lanes.
            float tolerance=glade.Theme==IslandFinishTheme.SingingCliffs ? .12f : glade.Theme>=IslandFinishTheme.DrumValley ? .055f : .03f;
            Require(item.maximumSupportError<tolerance,"The reward path separated from the visible ground on "+
                item.theme+" by "+item.maximumSupportError+" m.");

            // Measure actual plant vertices against the sampled route. Local X
            // relative to the landing frame is wrong on Emerald's long bend.
            item.decorationCheckHalfWidth=CloudBeat.Game.JumpPhysics.HorizontalLimit*stage.LateralScale;
            float radius2=item.decorationCheckHalfWidth*item.decorationCheckHalfWidth;
            foreach (var filter in glade.GetComponentsInChildren<MeshFilter>(true))
            {
                bool plant=filter.name.IndexOf("butterfl",StringComparison.OrdinalIgnoreCase)<0 &&
                    filter.GetComponent<Renderer>().sharedMaterials.All(m=>!m.name.Contains("Terrain") && !m.name.Contains("Cliffs"));
                foreach (var vertex in filter.sharedMesh.vertices)
                {
                    Require(Finite(vertex),"A finish mesh contains a nonfinite vertex.");
                    if (!plant) continue;
                    item.plantVertices++;
                    var world=filter.transform.TransformPoint(vertex);
                    float height=world.y-path.GroundHeight;
                    if (height<=item.maximumCentralDecorationHeight) continue;
                    foreach (var centre in centres)
                    {
                        float x=world.x-centre.x,z=world.z-centre.z;
                        if (x*x+z*z>=radius2) continue;
                        item.maximumCentralDecorationHeight=height;
                        break;
                    }
                }
            }
            Require(item.plantVertices>0 && glade.MaxCorridorPlantHeight<=.30f && item.maximumCentralDecorationHeight<=.30f,
                "Tall plants entered the collection lane on "+item.theme);
        }

        private static bool Finite(Vector3 v)=>!float.IsNaN(v.x)&&!float.IsInfinity(v.x)&&!float.IsNaN(v.y)&&!float.IsInfinity(v.y)&&!float.IsNaN(v.z)&&!float.IsInfinity(v.z);
        private static void Require(bool ok,string message) { if (!ok) throw new InvalidOperationException(message); }
    }
}
