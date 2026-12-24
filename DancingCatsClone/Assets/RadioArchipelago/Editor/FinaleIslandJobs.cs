using System;
using System.IO;
using CloudBeat.Game;
using CloudBeat.Game.Editor;
using RadioArchipelago.World;
using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    // One deterministic authoring path for the four final worlds, without changing earlier scores.
    public static class FinaleIslandJobs
    {
        const string Root="Assets/RadioArchipelago/Content/Islands/";
        public static string DefinitionPath(string islandId) => Root+islandId+"/"+islandId+".asset";
        public static string SkyPath(string islandId) => Root+islandId+"/"+islandId+"Sky.mat";
        sealed class Entry
        {
            public string id,name,master,pcm;
            public int catalog;
            public IslandFinishTheme theme;
            public Color zenith,horizon,abyss,cloud;
            public string Island => theme.ToString();
            public string Folder => Root+Island;
            public IslandChartRelease Release => new IslandChartRelease(id,catalog,name,Island,master);
            public Entry(string song,int catalogId,string title,IslandFinishTheme world,string source,string samples,
                int top,int rim,int floor,int vapour)
            {
                id=song;catalog=catalogId;name=title;theme=world;master=source;pcm=samples;
                zenith=RGB(top);horizon=RGB(rim);abyss=RGB(floor);cloud=RGB(vapour);
            }
            static Color RGB(int c)=>(Color)new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
        }
        static readonly Entry[] Worlds={
            new Entry("PikoSela",20009,"Piko Sela",IslandFinishTheme.StarGrove,
                "ae7e11bc5df626b5fcd5f7471d3da60beef9c584c11f209b37829152451d4891",
                "1c64c592ad93d9dc68bf0a71f221afcf1240113e2a184a4f82dc31cfaa298c85",
                0x11103d,0x6763af,0x283884,0x8c79c7),
            new Entry("RumiNeli",20010,"Rumi Neli",IslandFinishTheme.SnowChimes,
                "be7ec48ae396b41f929ea16e4c2fe9a70e248a792e7997759aef36241becddc0",
                "d1b5c42393acc8ee612ba3706ddad6810d007aa214c41f73ea1327e65094bc14",
                0x193a72,0xc0cef3,0x7d95df,0xe9efff),
            new Entry("SoliSuni",20011,"Soli Suni",IslandFinishTheme.SunHarbor,
                "c59507bf30b6b688b5d0100cad8c66a0dd330250c748a4ddcee0484040d30efd",
                "6a40911f4e8785cc71538a620d1dac70a0bc40a124d566f9035b28db87e8fbde",
                0x1484e7,0xaceafb,0x45bdeb,0xfffcf2),
            new Entry("VelaPela",20012,"Vela Pela",IslandFinishTheme.CloudRegatta,
                "d0acfbbc67fcb5ab5f24df9d975d26c5a0aa9cd93dfdf788f3b9cf6e7d819659",
                "931badc122ef426a046902444832c2819e8875b81981ed3f44939fddf5e94a91",
                0x5347b5,0xffb98f,0xa37ac0,0xffdec6),
        };

        [MenuItem("Ритм облаков/Последние острова/Построить карты")]
        public static void Charts()
        {
            IslandReliefJobs.RequireEditMode();
            foreach(var e in Worlds)
            {
                var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(e.Release.Master);
                var voice=PcmVocalAnalysis.LoadForClip(clip);
                var notes=PcmInstrumentalEvidence.LoadForClip(clip);
                if (!clip || clip.frequency!=44100 || clip.channels!=2 || voice==null || notes==null ||
                    voice.sourceFileSha256!=e.master || voice.sourcePcmSha256!=e.pcm ||
                    notes.sourceFileSha256!=e.master || notes.sourcePcmSha256!=e.pcm)
                    throw new InvalidDataException("Incorrect import or evidence for "+e.id);
                var settings=AudioChartGenerator.IslandOptions();
                settings.title=e.name;settings.catalogId=e.catalog;settings.preferAuthoredScore=false;
                settings.releaseOnAccents=true;
                var map=AudioChartGenerator.Generate(clip,e.id,settings);
                PcmContactTiming.Align(map,clip);
                AudioChartGeneratorValidation.ValidateMap(map);
                Directory.CreateDirectory(Path.GetDirectoryName(e.Release.Candidate));
                File.WriteAllText(e.Release.Candidate,JsonUtility.ToJson(map,true));
                if (!File.Exists(DefinitionPath(e.Island))) e.Release.Publish(prepare:true);
            }
        }

        public static void Build(int index)
        {
            IslandReliefJobs.RequireEditMode();
            var e=Worlds[index];
            var score=JsonUtility.FromJson<Beatmap>(File.ReadAllText(e.Release.Candidate));
            IslandChartRelease.PrepareGestures(score);
            IslandContourAuthoring.Write(e.Folder,score,10,1.2f,e.Folder+"/Elevation.json");
            var modelPath=e.Folder+"/"+e.Island+".skytrail";
            AssetDatabase.ImportAsset(modelPath,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var chart=AssetDatabase.LoadAssetAtPath<TextAsset>(e.Folder+"/"+e.id+e.Island+".timeline.json");
            var elevation=AssetDatabase.LoadAssetAtPath<TextAsset>(e.Folder+"/Elevation.json");
            var route=AssetDatabase.LoadAssetAtPath<TextAsset>(e.Folder+"/Route.json");
            if (!model || !chart || !elevation || !route || model.GetComponentsInChildren<MeshRenderer>().Length<60)
                throw new InvalidDataException("Missing island scenery or bindings for "+e.Island);
            var stage=AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(DefinitionPath(e.Island));
            if (!stage)
            {
                stage=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(DrumValleyJobs.DefinitionPath));
                stage.name=e.Island;
                AssetDatabase.CreateAsset(stage,DefinitionPath(e.Island));
            }
            stage.SongId=e.id;stage.Prefab=model;stage.RouteJson=route;stage.ElevationJson=elevation;
            stage.Chart=chart;stage.TileElevation=.80f;stage.FinishTheme=e.theme;stage.SkyColor=e.horizon;
            stage.SparseCloudSteps=true;stage.CloudStepRanges=Array.Empty<Vector2>();
            EditorUtility.SetDirty(stage);
            AssetDatabase.SaveAssetIfDirty(stage);
            var sky=AssetDatabase.LoadAssetAtPath<Material>(SkyPath(e.Island));
            if(!sky)
            {
                sky=new Material(Shader.Find("RadioArchipelago/Archipelago Sky")) {name=e.Island+"Sky"};
                AssetDatabase.CreateAsset(sky,SkyPath(e.Island));
            }
            sky.SetColor("_ZenithColor",e.zenith);
            sky.SetColor("_HorizonColor",e.horizon);
            sky.SetColor("_AbyssColor",e.abyss);
            sky.SetColor("_CloudColor",e.cloud);
            sky.SetFloat("_CloudStrength",.46f);
            sky.SetFloat("_HazeStrength",.34f);
            EditorUtility.SetDirty(sky);AssetDatabase.SaveAssetIfDirty(sky);
            e.Release.Publish();
        }

        [MenuItem("Ритм облаков/Последние острова/Обновить атлас")]
        public static void Menu()
        {
            RadioIslandMenuJobs.Prepare();
            foreach(var e in Worlds) IslandMenuArtBake.Bake(e.Island);
        }
    }
}
