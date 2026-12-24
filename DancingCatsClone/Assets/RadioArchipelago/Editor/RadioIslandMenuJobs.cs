using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using CloudBeat.Game;
using RadioArchipelago.UI;
using RadioArchipelago.World;
using RhythmGame.Services;
using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    public static class RadioIslandMenuJobs
    {
        public const string AssetPath = "Assets/Resources/RadioArchipelago/IslandMenuCatalog.asset";
        public const string ReviewFolder = "Library/RadioArchipelago/PublicIslandMenu";
        [Serializable] private sealed class Report
        {
            public bool passed, onlyPublicVisible, originalCatalogUnchanged, hiddenSelectionsFallBack, navigationWraps, definitionsMatch;
            public int underlyingCatalogCount, hiddenCount;
            public string[] visibleIds, definitions;
            public string catalogSha256;
        }

        [MenuItem("Radio Archipelago/Menu/Prepare public island selection")]
        public static void Prepare()
        {
            RequireEditMode();
            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var catalog = AssetDatabase.LoadAssetAtPath<RadioIslandMenuCatalog>(AssetPath);
            if (catalog == null) { catalog = ScriptableObject.CreateInstance<RadioIslandMenuCatalog>(); AssetDatabase.CreateAsset(catalog, AssetPath); }
            catalog.Islands = new[]
            {
                Entry(IslandAbyssJobs.DefinitionPath, IslandAbyssJobs.ContentPath+"/ArchipelagoSky.mat",
                    new Color(.57f,.72f,.88f),new Color(.39f,.49f,.54f),new Color(.25f,.32f,.35f),new Color(.72f,.83f,.9f),
                    new Color(1,.94f,.82f),2.3f,new Quaternion(.38791165f,-.27470842f,.12230807f,.8712638f)),
                Entry(CoralOasisIslandJobs.DefinitionPath,CoralOasisIslandJobs.ContentPath+"/CoralOasisSky.mat",
                    new Color(.60f,.73f,.86f),new Color(.60f,.52f,.46f),new Color(.36f,.28f,.25f),new Color(.79f,.85f,.89f),
                    new Color(1,.87f,.71f),1.45f,Quaternion.Euler(44,-34,0)),
                Entry(MoonResonanceIslandJobs.DefinitionPath,MoonResonanceIslandJobs.ContentPath+"/MoonResonanceSky.mat",
                    new Color(.62f,.64f,.84f),new Color(.60f,.55f,.67f),new Color(.32f,.29f,.40f),new Color(.75f,.73f,.85f),
                    new Color(1,.88f,.84f),1.35f,Quaternion.Euler(44,-34,0)),
                Entry(AmberWindsIslandJobs.DefinitionPath,AmberWindsIslandJobs.ContentPath+"/AmberWindsSky.mat",
                    new Color(.64f,.74f,.81f),new Color(.61f,.54f,.43f),new Color(.31f,.34f,.31f),new Color(.80f,.84f,.82f),
                    new Color(1,.90f,.73f),1.65f,Quaternion.Euler(38,-34,0)),
                Entry(FirebloomIslandJobs.DefinitionPath,FirebloomIslandJobs.SkyPath,
                    new Color(.78f,.73f,.92f),new Color(.75f,.55f,.56f),new Color(.37f,.28f,.38f),new Color(.98f,.76f,.72f),
                    new Color(1,.82f,.64f),1.85f,Quaternion.Euler(41,-31,0)),
                Entry(SingingCliffsJobs.DefinitionPath,SingingCliffsJobs.SkyPath,
                    new Color(.60f,.76f,.93f),new Color(.53f,.68f,.65f),new Color(.36f,.42f,.51f),new Color(.685f,.891f,.955f),
                    new Color(1,.94f,.78f),1.72f,Quaternion.Euler(41,-41,0)),
                Entry(DrumValleyJobs.DefinitionPath,DrumValleyJobs.SkyPath,
                    new Color(.65f,.82f,.95f),new Color(.52f,.67f,.55f),new Color(.32f,.43f,.36f),new Color(.80f,.91f,.91f),
                    new Color(1,.91f,.74f),1.87f,Quaternion.Euler(39,32,0)),
                Entry(FinaleIslandJobs.DefinitionPath("StarGrove"),FinaleIslandJobs.SkyPath("StarGrove"),
                    new Color(.37f,.50f,.85f),new Color(.26f,.46f,.57f),new Color(.18f,.31f,.40f),new Color(.30f,.44f,.67f),
                    new Color(.76f,.85f,1),1.52f,Quaternion.Euler(34,-38,0)),
                Entry(FinaleIslandJobs.DefinitionPath("SnowChimes"),FinaleIslandJobs.SkyPath("SnowChimes"),
                    new Color(.70f,.77f,.98f),new Color(.65f,.69f,.84f),new Color(.47f,.54f,.75f),new Color(.83f,.83f,.98f),
                    new Color(1,.87f,.95f),1.44f,Quaternion.Euler(33,41,0)),
                Entry(FinaleIslandJobs.DefinitionPath("SunHarbor"),FinaleIslandJobs.SkyPath("SunHarbor"),
                    new Color(.60f,.84f,.99f),new Color(.57f,.74f,.72f),new Color(.49f,.50f,.43f),new Color(.82f,.94f,.99f),
                    new Color(1,.95f,.84f),1.94f,Quaternion.Euler(48,-45,0)),
                Entry(FinaleIslandJobs.DefinitionPath("CloudRegatta"),FinaleIslandJobs.SkyPath("CloudRegatta"),
                    new Color(.78f,.69f,.93f),new Color(.82f,.61f,.65f),new Color(.47f,.38f,.55f),new Color(.99f,.79f,.84f),
                    new Color(1,.78f,.62f),1.79f,Quaternion.Euler(28,36,0))
            };
            catalog.Validate(); EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssetIfDirty(catalog);
            RunChecks();
        }

        private static RadioIslandMenuCatalog.Entry Entry(string definition,string sky,Color ambientSky,Color equator,Color ground,Color fog,
            Color sun,float intensity,Quaternion rotation)
        {
            var stage=AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(definition);
            if (!stage || !stage.Prefab) throw new InvalidDataException("Missing island at "+definition);
            const string folder="Assets/Resources/RadioArchipelago/Playable";
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/Resources/RadioArchipelago","Playable");
            string path=folder+"/"+stage.SongId+".asset";
            var reference=AssetDatabase.LoadAssetAtPath<IslandStageLink>(path);
            if (!reference)
            {
                reference=ScriptableObject.CreateInstance<IslandStageLink>();
                AssetDatabase.CreateAsset(reference,path);
            }
            reference.stage=stage;
            EditorUtility.SetDirty(reference);
            AssetDatabase.SaveAssetIfDirty(reference);
            return new RadioIslandMenuCatalog.Entry { SongId=stage.SongId, StageName=stage.name,
                Skybox=AssetDatabase.LoadAssetAtPath<Material>(sky),AmbientSky=ambientSky,AmbientEquator=equator,AmbientGround=ground,
                FogColor=fog,SunColor=sun,SunIntensity=intensity,SunRotation=rotation };
        }

        [MenuItem("Radio Archipelago/Menu/Check public island selection")]
        public static void RunChecks()
        {
            RequireEditMode();
            var content=AssetDatabase.LoadAssetAtPath<RadioIslandMenuCatalog>(AssetPath);
            Require(content!=null,"The public island catalog is missing."); content.Validate();
            Require(!AssetDatabase.GetDependencies(AssetPath,true).Intersect(IslandFinishPresentationChecks.Stages).Any(),
                "The menu catalog would load playable islands synchronously.");
            foreach(var item in content.Islands)
                Require(item.StageName==item.Definition.name,"Miniature does not match "+item.SongId);
            const string catalogFile="Assets/Resources/CustomData/songs.json";
            string before=Digest(catalogFile);
            SongRecord[] all=MusicLibrary.LoadFrom(new UnityGameResources());
            string original=JsonUtility.ToJson(new SongArray { songs=all });
            SongRecord[] visible=RadioIslandMenuPolicy.VisibleSongs(all);
            var boro=visible.Single(s=>s.id=="BoroToke");
            Require(boro.catalogId==20008 && boro.title=="Boro Toke" &&
                RadioIslandMenuPolicy.IslandName(6)=="Долина барабанов" && RadioIslandMenuPolicy.IslandName(6,"en")=="Drum Valley" &&
                AssetDatabase.GetAssetPath(content.ForSong(boro.id).Definition)==DrumValleyJobs.DefinitionPath &&
                AssetDatabase.GetAssetPath(content.ForSong(boro.id).Skybox)==DrumValleyJobs.SkyPath,
                "Boro Toke must be bound to Drum Valley and its morning sky.");
            var finale=new[] {("StarGrove","Piko Sela"),("SnowChimes","Rumi Neli"),
                ("SunHarbor","Soli Suni"),("CloudRegatta","Vela Pela")};
            for(int i=0;i<finale.Length;i++)
            {
                var (island,title)=finale[i];
                var song=visible[7+i];
                var entry=content.ForSong(song.id);
                Require(song.catalogId==20009+i && song.title==title &&
                    AssetDatabase.GetAssetPath(entry.Definition)==FinaleIslandJobs.DefinitionPath(island) &&
                    AssetDatabase.GetAssetPath(entry.Skybox)==FinaleIslandJobs.SkyPath(island),
                    "Wrong title, island or sky for "+song.id);
            }
            var report=new Report { underlyingCatalogCount=all.Length,hiddenCount=all.Length-visible.Length,
                visibleIds=visible.Select(s=>s.id).ToArray(), definitions=content.Islands.Select(e=>AssetDatabase.GetAssetPath(e.Definition)).ToArray(),
                catalogSha256=before };
            Require(all.Length==RadioIslandMenuPolicy.IslandCount && visible.Length==RadioIslandMenuPolicy.IslandCount,"The release must contain exactly the playable islands.");
            for(int i=0;i<visible.Length;i++)
            {
                Require(visible[i].id==RadioIslandMenuPolicy.SongId(i),"Visible island order changed.");
                Require(content.ForSong(visible[i].id)?.Definition?.SongId==visible[i].id,"Song-to-island binding is wrong.");
                var map=JsonUtility.FromJson<Beatmap>(content.ForSong(visible[i].id).Definition.Chart.text);
                Require(map.id==visible[i].id,"Public island chart is bound to a different recording.");
            }
            Require(RadioIslandMenuPolicy.ResolveSelection(visible,"UnityPop054")==visible[0],"Retired selections must safely resolve to Lumi-Lai.");
            Require(RadioIslandMenuPolicy.ResolveSelection(visible,null)==visible[0],"An absent selection must safely resolve to Lumi-Lai.");
            Require(RadioIslandMenuPolicy.Next(visible,visible[visible.Length-1].id,1,_=>true)==visible[0] &&
                RadioIslandMenuPolicy.Next(visible,"LumiLai",-1,_=>true)==visible[visible.Length-1],"Navigation must wrap only through the public islands.");
            Require(RadioIslandMenuPolicy.Next(visible,"LumiLai",1,id=>id!="TikoTa")==visible[2],"Locked public entries must be skipped.");
            Require(RadioIslandMenuPolicy.Next(visible,"LumiLai",1,id=>id=="LumiLai")==null,"A single unlocked entry must not invent a different next island.");
            ExpectFailure(()=>RadioIslandMenuPolicy.VisibleSongs(all.Where(s=>s.id!="NoriNo").ToArray()));
            ExpectFailure(()=>RadioIslandMenuPolicy.VisibleSongs(all.Concat(new[]{visible[0]}).ToArray()));
            Require(JsonUtility.ToJson(new SongArray {songs=all})==original && Digest(catalogFile)==before,"Menu policy changed the song catalog.");
            report.onlyPublicVisible=report.originalCatalogUnchanged=report.hiddenSelectionsFallBack=report.navigationWraps=report.definitionsMatch=report.passed=true;
            Directory.CreateDirectory(ReviewFolder); File.WriteAllText(ReviewFolder+"/menu-checks.json",JsonUtility.ToJson(report,true));
            Debug.Log($"PUBLIC_ISLAND_MENU_CHECKS PASS: {visible.Length} public islands, full catalog preserved, correct direct references and navigation.");
        }
        [Serializable] private sealed class SongArray { public SongRecord[] songs; }
        private static void ExpectFailure(Action action)
        { bool rejected=false; try {action();} catch(InvalidOperationException){rejected=true;} Require(rejected,"Invalid public catalog was not rejected."); }
        private static string Digest(string path)
        { using(var stream=File.OpenRead(path)) using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant(); }
        private static void Require(bool condition,string message) {if(!condition) throw new InvalidOperationException(message);}
        private static void RequireEditMode()
        {if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) throw new InvalidOperationException("Public island authoring requires stable Edit Mode.");}
    }
}
