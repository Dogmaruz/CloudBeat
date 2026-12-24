using System;
using System.IO;
using System.Linq;
using CloudBeat.Game;
using RadioArchipelago.UI;
using RhythmGame.Services;
using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    // One explicit Editor action. Never run on load, on entering Play Mode,
    // from a game build, or from automated checks of the public player profile.
    internal static class IslandPreviewProfile
    {
        const string Folder = "Library/RadioArchipelago/LocalPreview";
        const string Hero = CourierSelection.PreferenceKey;
        const int Completed = 6, Wallet = 20000;

        [Serializable] sealed class Slot { public string key; public bool present; public int value; }
        [Serializable] sealed class Backup { public bool hadSave; public string save; public Slot[] slots; }
        [Serializable] sealed class Report
        {
            public string selected, courier, pack, backup;
            public string[] owned, playable, locked;
            public int stars, completed;
        }

        static PlayerJourney Load(string text) => PlayerJourney.FromJson(JourneyRules.Load(),
            text, new ResourceSongCatalog(new UnityGameResources()), new PlayerPrefsProfileStore());

        static Report Check(PlayerJourney p, CourierCatalog catalog)
        {
            string[] ids = Enumerable.Range(0,RadioIslandMenuPolicy.IslandCount).Select(RadioIslandMenuPolicy.SongId).ToArray();
            var state = p.State;
            var report = new Report { selected=state.selectedSong, stars=p.Gold,
                completed=RadioIslandMenuPolicy.FirstUnfinished(p),
                owned=state.ownedCosmetics.ToArray(), playable=ids.Where(p.CanPlaySong).ToArray(),
                locked=ids.Where(id=>!p.CanPlaySong(id)).ToArray() };
            if (report.stars != Wallet || report.completed != Completed || report.selected != ids[Completed] ||
                report.playable.Length != Completed+1 || report.owned.Length != 2 ||
                !p.HasItem(CourierPrices.Starter) || !p.HasItem(CourierPrices.StarterPack) ||
                state.importPreviousOutfit || catalog.entries.Count(hero=>p.HasItem(hero.id))!=1 ||
                catalog.equipment.Count(item=>p.HasItem(item.id))!=1)
                throw new InvalidDataException("The private preview profile did not match the requested progression.");
            return report;
        }

        public static void SetUp()
        {
            IslandReliefJobs.RequireEditMode();
            var catalog = AssetDatabase.LoadAssetAtPath<CourierCatalog>("Assets/RadioArchipelago/Content/CourierCatalog.asset");
            var keys = catalog.entries.SelectMany(hero=>Enum.GetNames(typeof(CourierEquipmentKind))
                .Select(kind=>"RadioArchipelago.v1.outfit."+hero.id+"."+kind)).Append(Hero).Distinct();
            var backup = new Backup { hadSave = PlayerPrefs.HasKey(PlayerJourney.SaveKey),
                save = PlayerPrefs.GetString(PlayerJourney.SaveKey, ""),
                slots = keys.Select(k=>new Slot { key=k, present=PlayerPrefs.HasKey(k), value=PlayerPrefs.GetInt(k) }).ToArray() };
            var p = Load(backup.save);
            var state = p.State;
            state.gold = Wallet;
            state.ownedCosmetics.Clear();
            state.ownedCosmetics.Add(CourierPrices.Starter);
            state.ownedCosmetics.Add(CourierPrices.StarterPack);
            state.importPreviousOutfit = state.starHeadphonesOwned = false;
            state.selectedSong = RadioIslandMenuPolicy.SongId(Completed);
            state.unlockedSongs.RemoveAll(id=>RadioIslandMenuPolicy.IndexOf(id)>=0);
            for (int i=0; i<RadioIslandMenuPolicy.IslandCount; ++i)
            {
                string id = RadioIslandMenuPolicy.SongId(i);
                var result = p.SongProgress(id);
                if (i>=Completed)
                {
                    if (result!=null) result.completions=0;
                    continue;
                }
                if (result==null) state.songs.Add(result=new IslandResult {id=id});
                result.completions = Math.Max(1,result.completions);
                result.starts = Math.Max(result.starts,result.completions);
                result.normalStars = 3;
            }
            Check(Load(p.ToJson()),catalog);
            Directory.CreateDirectory(Folder);
            string path=Folder+"/before-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+".json";
            string text=JsonUtility.ToJson(backup,true);
            File.WriteAllText(path,text);
            if(File.ReadAllText(path)!=text) throw new IOException("Unable to verify Editor preferences snapshot.");
            try
            {
                foreach(var slot in backup.slots) PlayerPrefs.DeleteKey(slot.key);
                PlayerPrefs.SetInt(Hero,CourierSelection.HeroToken(CourierPrices.Starter));
                p.Save();
                var report=Check(Load(PlayerPrefs.GetString(PlayerJourney.SaveKey)),catalog);
                var restored=new CourierSelection(catalog,new PlayerPrefsProfileStore());
                report.courier=restored.SelectedId;
                report.pack=restored.SelectedEquipment(CourierEquipmentKind.Backpack)?.id;
                if(report.courier!=CourierPrices.Starter || report.pack!=CourierPrices.StarterPack)
                    throw new InvalidDataException("Unexpected Editor outfit.");
                report.backup=path;
                File.WriteAllText(Folder+"/profile.json",JsonUtility.ToJson(report,true));
            }
            catch
            {
                foreach(var slot in backup.slots)
                    if(slot.present) PlayerPrefs.SetInt(slot.key,slot.value); else PlayerPrefs.DeleteKey(slot.key);
                if(backup.hadSave) PlayerPrefs.SetString(PlayerJourney.SaveKey,backup.save);
                else PlayerPrefs.DeleteKey(PlayerJourney.SaveKey);
                PlayerPrefs.Save();
                throw;
            }
        }
    }
}
