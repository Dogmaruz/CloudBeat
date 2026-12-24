using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RhythmGame.Services;
using UnityEngine;
using RadioArchipelago;
using Islands = RadioArchipelago.UI.RadioIslandMenuPolicy;
using UnityEditor;

namespace CloudBeat.Game.Editor
{
    /// <summary>Simulate updates and broken saves without opening the user's PlayerPrefs.</summary>
    public static class ProfileUpgradeChecks
    {
        const string Folder = "Library/RadioArchipelago/ProfileUpgrade";

        class Store : IProfileStore, IProfileMirror, IPlayerPreferences
        {
            public string primary, mirror;
            public int writes;
            readonly Dictionary<string,int> values=new Dictionary<string,int>();
            public int GetInt(string key,int fallback=0) => values.TryGetValue(key,out int n) ? n : fallback;
            public void SetInt(string key,int value) => values[key]=value;
            public string Read() => primary;
            public string ReadMirror() => mirror;
            public void Write(string json) { writes++; primary = mirror = json; }
        }

        sealed class RescueStore : Store, IProfileRescue
        {
            public string archivedPrimary,archivedMirror;
            public bool readOnly;
            public bool ArchiveUnreadable(string a,string b)
            {
                if (readOnly) return false;
                archivedPrimary=a; archivedMirror=b;
                return true;
            }
            public void ProtectPreferences() => readOnly=true;
        }

        sealed class Catalog : ISongCatalog
        {
            public SongRecord[] Songs { get; set; }
            public Beatmap LoadMap(string id) => throw new NotSupportedException();
            public AudioClip LoadAudio(SongRecord song, bool preview = false) => throw new NotSupportedException();
        }

        [Serializable] sealed class Report
        {
            public bool passed;
            public int schema = PlayerJourney.CurrentSchemaVersion;
            public List<string> checks = new();
            public string error;
        }

        public static void Run()
        {
            var report = new Report();
            void Check(bool ok, string message)
            {
                if (!ok) throw new InvalidDataException("Profile upgrade failed: " + message);
                report.checks.Add(message);
            }
            try
            {
                var config = JourneyRules.Load();
                var store = new Store();
                var six = Enumerable.Range(0,6).Select(Islands.SongId)
                    .Select(id => new SongRecord { id = id, catalog = new SongDetails() }).ToArray();
                var catalog = new Catalog { Songs = six };
                PlayerJourney Load() => PlayerJourney.FromJson(config, store.Read(), catalog, store, true);
                Check(Load().Gold == 0 && store.primary == null && Load().State.selectedSong==Islands.SongId(0),
                    "Empty storage creates a fresh isolated profile starting at the first public song");
                store.primary = "{\"gold\":9}";
                Check(Load().Gold == 9 && Load().State.settings.sound, "Unversioned save keeps its wallet and default settings");
                store.primary = @"{""schemaVersion"":1,""selectedRole"":""4"",""unlockedRoles"":[""4""],""gold"":4000,""diamonds"":24,""selectedSong"":""MiroRaka"",
                    ""roleProgress"":[{""id"":""20"",""count"":4}],""trailProgress"":[{""id"":""10"",""count"":2}],
                    ""songs"":[{""id"":""MiroRaka"",""normalStars"":3,""normalScore"":840,""completions"":2},
                               {""id"":""MiroRaka"",""endlessStars"":9,""endlessScore"":2370,""favorite"":true}],
                    ""settlements"":[{""runId"":""claimed"",""eligible"":true,""claimed"":true,""totalGold"":77}]}";
                var old = Load();
                Check(old.State.schemaVersion==report.schema && old.Diamonds==24 && old.PreviousEditionBest("MiroRaka",false)==840 &&
                    old.PreviousEditionBest("MiroRaka",true)==2370 && old.BestScore("MiroRaka",false)==0 &&
                    old.BestScore("MiroRaka",true)==0 &&
                    old.State.songs.Count==1,"Version 1 combines duplicate scores by persistent song ID");
                int expectedWallet=4000-PlayerJourney.StarHeadphonesPrice-CourierPrices.Price("miro");
                Check(old.TryUnlockItem("miro") && old.TryUnlockHeadphones() &&
                    old.Gold==expectedWallet,"A courier and a wardrobe item debit their exact star prices");
                catalog.Songs=six.Take(3).ToArray();
                var hidden=Load();
                Check(hidden.HasItem("miro") && hidden.State.selectedRole=="4" &&
                    hidden.PreviousEditionBest("MiroRaka",false)==840,"Temporarily hidden content retains ownership and earned scores");
                hidden.Save();
                var seventh = new SongRecord { id = "BoroToke", catalogId = 20008, catalog = new SongDetails() };
                catalog.Songs = six.Append(seventh).Reverse().ToArray();
                var updated = Load();
                var miro = updated.SongProgress("MiroRaka");
                Check(updated.State.selectedSong == miro.id && miro.favorite && miro.previousNormalScore == 840 && miro.previousEndlessScore == 2370 &&
                    miro.normalScore == 0 && miro.endlessScore == 0 &&
                    miro.completions == 2 && miro.normalStars == 3 && miro.endlessStars == 9 && updated.SongProgress(seventh.id) == null,
                    "Adding Boro and reversing the catalog preserves Miro and starts Boro empty");
                Check(updated.State.selectedRole=="4" && updated.State.unlockedRoles.Contains("4") &&
                    updated.State.roleProgress.Single().count==4 && updated.State.trailProgress.Single().count==2,
                    "Retired catalog unlocks stay in the local profile without installing obsolete game modes");
                Check(updated.GetRunReceipt("claimed")?.claimed==true && !updated.TryUnlockHeadphones() &&
                    !updated.TryUnlockItem("miro") && updated.Gold==expectedWallet,
                    "No duplicate debit and no repeat of a previously paid reward");
                store.primary = "{\"schemaVersion\":3}";
                Check(Load().Gold==expectedWallet && Load().State.starHeadphonesOwned,
                    "A truncated current profile cannot replace the mirror with an empty wallet");
                store.primary = "{broken";
                var recovered = Load();
                Check(recovered.Gold == expectedWallet && recovered.State.starHeadphonesOwned && recovered.HasItem("miro"), "Recovery uses the post-purchase snapshot");
                recovered.CountAttempt(seventh.id);
                Check(Load().SongProgress(seventh.id).starts == 1 && Load().Gold == expectedWallet, "Recovered profile saves and reloads");
                var published=RadioArchipelago.UI.RadioIslandMenuPolicy.VisibleSongs(
                    MusicLibrary.LoadFrom(new UnityGameResources()));
                catalog.Songs=published.Reverse().ToArray();
                var allIslands=Load();
                CheckRecordsAndRecovery(config,catalog,Check);
                CheckScoringEdition(config,catalog,Check);
                Check(allIslands.Gold==expectedWallet && allIslands.Diamonds==24 && allIslands.HasItem("miro") && allIslands.State.starHeadphonesOwned &&
                    allIslands.SongProgress("MiroRaka").normalStars==3 && allIslands.SongProgress("BoroToke").starts==1 &&
                    published.Skip(7).All(s=>allIslands.SongProgress(s.id)==null),
                    "The published catalog preserves prior progress and leaves all new islands unplayed");
                Check(Islands.ResolveSelection(published,allIslands.State.selectedSong,allIslands)==published[0] &&
                    !allIslands.CanPlaySong("MiroRaka") && !allIslands.CanPlaySong("BoroToke") &&
                    allIslands.SongProgress("MiroRaka").completions==2,
                    "Old out-of-order results stay saved without skipping earlier islands on startup");
                var journey=new Store();
                PlayerJourney LoadJourney() => PlayerJourney.FromJson(config,journey.Read(),catalog,journey,true);
                var path=LoadJourney();
                path.State.gold=1000;
                path.State.unlockedSongs.Add(published[1].id);
                Check(path.CanPlaySong(published[0].id) && published.Skip(1).All(s=>!path.CanPlaySong(s.id))
                    && !path.CanPlaySong("unlisted") && path.Gold==1000,
                    "Legacy flags and a positive wallet cannot skip the first island");
                for(int i=0;i<published.Length;i++)
                {
                    string id=published[i].id;
                    path.State.selectedSong=id;
                    path.CountAttempt(id);
                    path.SaveAttempt(id,3,200,false,false,DateTime.Today);
                    path.SaveAttempt(id,6,400,true,false,DateTime.Today);
                    path=LoadJourney();
                    Check(path.CanPlaySong(id) && Islands.FirstUnfinished(path)==i &&
                        Islands.ResolveSelection(published,path.State.selectedSong,path)==published[i] &&
                        published.Skip(i+1).All(s=>!path.CanPlaySong(s.id)) &&
                        (i==published.Length-1 || Islands.AfterRun(published,id,path)==null),
                        "Starts, failed runs and partial endless laps keep later tracks locked on "+id);
                    path.SaveAttempt(id,3,500,false,true,DateTime.Today);
                    path=LoadJourney();
                    Check(Islands.FirstUnfinished(path)==i+1 &&
                        published.Take(i+2).All(s=>path.CanPlaySong(s.id)) &&
                        published.Skip(i+2).All(s=>!path.CanPlaySong(s.id)) &&
                        Islands.AfterRun(published,id,path)==(i+1<published.Length ? published[i+1] : null) && path.Gold==1000,
                        "Clear unlocks just the next island after save/reload on "+id);
                }
                void Reject(string value)
                {
                    store.primary = value;
                    var mirror = store.mirror;
                    try { Load(); }
                    catch (InvalidDataException) when (store.primary == value && store.mirror == mirror) { return; }
                    throw new InvalidOperationException("Invalid or newer progress was overwritten or silently reset.");
                }
                Reject("{\"schemaVersion\":999,\"gold\":8}");
                store.mirror = null;
                Reject("{broken");
                Reject("{\"unrelated\":1}");
                Check(true, "Unknown versions and unreadable profiles remain untouched");
                RadioArchipelago.Editor.CourierSelectionChecks.Run();
                Check(true, "Hero and outfit migration");
                // Recreate a pre-shop player with a selected hero and one
                // explicitly saved outfit on a different hero.
                var legacy=new Store {primary=@"{""schemaVersion"":2,""gold"":271,""starHeadphonesOwned"":true,
                    ""songs"":[{""id"":""LumiLai"",""completions"":1,""normalScore"":431,""endlessScore"":625}]}"};
                var cast=AssetDatabase.LoadAssetAtPath<CourierCatalog>("Assets/RadioArchipelago/Content/CourierCatalog.asset");
                legacy.SetInt(CourierSelection.PreferenceKey,4);
                legacy.SetInt("RadioArchipelago.v1.outfit.orbit.Scarf",CourierSelection.StableToken("scarf_Mint"));
                PlayerJourney Reopen() => PlayerJourney.FromJson(config,legacy.Read(),catalog,legacy,true);
                CourierSelection Bind(PlayerJourney profile)
                {
                    var selection=new CourierSelection(cast,legacy);
                    typeof(CourierSelection).GetMethod("BindWardrobe",System.Reflection.BindingFlags.NonPublic |
                        System.Reflection.BindingFlags.Instance).Invoke(selection,new object[]{profile});
                    return selection;
                }
                var migrated=Reopen();
                var worn=Bind(migrated);
                Check(worn.SelectedId=="miro" && migrated.HasItem("miro") &&
                    migrated.HasItem("backpack_Miro") && migrated.HasItem("scarf_Mint") &&
                    migrated.HasItem(CourierPrices.StarHeadphones) && migrated.Gold==271,
                    "The pre-shop balance, current hero, outfit slots and prior purchase are kept");
                var reopened=Reopen();
                Check(reopened.CanPlaySong("TikoTa") && reopened.PreviousEditionBest("LumiLai",false)==431 &&
                    reopened.PreviousEditionBest("LumiLai",true)==625 && reopened.BestScore("LumiLai",false)==0 &&
                    reopened.BestScore("LumiLai",true)==0,
                    "Version 2 wardrobe migration preserves historical scores and island access");
                var equipped=Bind(reopened);
                equipped.Select(Array.FindIndex(cast.entries,e=>e.id=="vela"));
                equipped.Equip(CourierEquipmentKind.Scarf,"scarf_Honey");
                Check(!reopened.State.importPreviousOutfit && reopened.Gold==271 && equipped.SelectedId=="miro" &&
                    equipped.SelectedEquipment(CourierEquipmentKind.Scarf)==null &&
                    !reopened.TryUnlockItem("unknown") && !reopened.TryUnlockItem("backpack_Miro") &&
                    reopened.TryUnlockItem("sail") && !reopened.TryUnlockItem("sail") && Reopen().Gold==211,
                    "Ownership survives reload, a locked item cannot be equipped and a new purchase charges once");
                ProgressionValidation.Run();
                Check(true, "Existing progression, economy and settlement checks");
                report.passed = true;
            }
            catch (Exception error) { report.error = error.ToString(); throw; }
            finally
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(Folder + "/report.json", JsonUtility.ToJson(report, true));
            }
        }

        private static void CheckScoringEdition(JourneyRules config,Catalog catalog,Action<bool,string> check)
        {
            var store=new Store {primary=@"{""schemaVersion"":4,""gold"":741,""ownedCosmetics"":[""miro""],
                ""selectedSong"":""TikoTa"",""shopGiftDay"":""2026-12-30"",
                ""settings"":{""musicVolume"":0.23,""effectsVolume"":0.69,""vibration"":false},
                ""settlements"":[{""runId"":""paid-v4"",""totalGold"":42,""claimed"":true,""doubled"":true}],
                ""songs"":[{""id"":""LumiLai"",""starts"":12,""completions"":3,""normalStars"":3,""endlessStars"":9,
                    ""normalScore"":28000,""bestClearScore"":26106,""lastClearScore"":18744},
                    {""id"":""LumiLai"",""endlessScore"":60410,""lastEndlessScore"":35520},
                    {""id"":""TikoTa"",""starts"":1,""normalScore"":997}]}"};
            PlayerJourney Load() => PlayerJourney.FromJson(config,store.Read(),catalog,store,true);
            var current=Load();
            const string song="LumiLai";
            bool ArchiveIntact(PlayerJourney profile) =>
                profile.PreviousEditionBest(song,false)==26106 && profile.PreviousEditionLast(song,false)==18744 &&
                profile.PreviousEditionBest(song,true)==60410 && profile.PreviousEditionLast(song,true)==35520 &&
                profile.SongProgress(song).previousNormalScore==28000 &&
                profile.SongProgress("TikoTa").previousNormalScore==997 && profile.PreviousEditionBest("TikoTa",false)==0;
            check(ArchiveIntact(current) && current.State.schemaVersion==5 && store.writes==0,
                "Version 4 separates both previous records and latest results from a higher failed attempt");
            check(current.BestScore(song,false)==0 && current.LastScore(song,false)==0 &&
                current.BestScore(song,true)==0 && current.LastScore(song,true)==0,
                "The new scoring system starts without comparing incompatible scores");
            var day=new DateTime(2026,12,30);
            current.SaveVictory("paid-v4",song,99999,3,200,day);
            check(current.BestScore(song,false)==0 && current.SongProgress(song).completions==3 &&
                current.GetRunReceipt("paid-v4").doubled && !current.CanClaimShopGift(day),
                "An archived finish cannot create a new record or a duplicate reward");
            current.SaveVictory("v5",song,300,3,0,day);
            current.SaveAttempt(song,1,400,true,false,day);
            current=Load();
            check(ArchiveIntact(current) && current.BestScore(song,false)==300 && current.LastScore(song,false)==300 &&
                current.BestScore(song,true)==400 && current.LastScore(song,true)==400,
                "Smaller new scores create records independently in both modes");
            current.SaveVictory("v5-second",song,200,3,0,day);
            current.SaveAttempt(song,1,100,true,false,day);
            store.primary="{broken";
            current=Load();
            check(ArchiveIntact(current) && current.BestScore(song,false)==300 && current.LastScore(song,false)==200 &&
                current.BestScore(song,true)==400 && current.LastScore(song,true)==100,
                "Mirror recovery keeps all four new and four previous score values separate");
            var entry=current.SongProgress(song);
            check(entry.starts==12 && entry.completions==5 && entry.normalStars==3 && entry.endlessStars==9 &&
                current.State.selectedSong=="TikoTa" && current.CanPlaySong("TikoTa") && !current.CanPlaySong("NoriNo") &&
                current.Gold==741 && current.HasItem("miro") && !current.State.settings.vibration &&
                Mathf.Abs(current.State.settings.musicVolume-.23f)<.0001f &&
                Mathf.Abs(current.State.settings.effectsVolume-.69f)<.0001f,
                "Version 4 retains separate volumes, stars, outfits, progress and current island");
        }

        private static void CheckRecordsAndRecovery(JourneyRules config,Catalog catalog,Action<bool,string> check)
        {
            var store=new Store();
            PlayerJourney Reopen() => PlayerJourney.FromJson(config,store.Read(),catalog,store,true);
            var current=Reopen();
            string first=Islands.SongId(0), second=Islands.SongId(1);
            var now=new DateTime(2026,12,30,18,0,0);
            current.CountAttempt(first);
            current.SaveAttempt(first,2,900,false,false,now);
            current=Reopen();
            check(current.BestScore(first,false)==0 && current.LastScore(first,false)==0 &&
                !current.CanPlaySong(second),"A failed attempt cannot set the normal record or unlock a song");
            current.SaveAttempt(first,3,1111,true,true,now);
            current=Reopen();
            check(current.BestScore(first,true)==1111 && current.LastScore(first,true)==1111 &&
                !current.CanPlaySong(second),"An endless result does not advance the campaign");
            const System.Reflection.BindingFlags Hidden=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var pickup=typeof(PlayerJourney).GetMethod("CollectStar",Hidden);
            var twice=typeof(PlayerJourney).GetMethod("DoubleIslandReward",Hidden);
            int count=store.writes;
            for(int i=0;i<5;i++) pickup.Invoke(current,null);
            check(current.Gold==5 && store.writes==count,"Five stars change the wallet without five full profile writes");
            current.FlushPickups();
            current.FlushPickups();
            check(store.writes==count+1 && Reopen().Gold==5 && !Reopen().CanPlaySong(second),
                "A pause or abandoned run saves all collected stars once without clearing a level");
            for(int i=0;i<20;i++) pickup.Invoke(current,null);
            current.SaveVictory("island-a",first,700,3,25,now);
            current=Reopen();
            check(store.writes==count+2 && current.Gold==25 && current.CanPlaySong(second) &&
                current.SongProgress(first).completions==1 && current.BestScore(first,false)==700 &&
                current.LastScore(first,false)==700 && current.GetRunReceipt("island-a").totalGold==25,
                "One finish snapshot already contains wallet, victory, record, receipt and next island before the dance");
            current.SaveVictory("island-a",first,4000,3,999,now);
            check(store.writes==count+2 && current.Gold==25 && current.SongProgress(first).completions==1 &&
                current.BestScore(first,false)==700,"Repeating a finish after restart cannot record a second win");
            bool Double(PlayerJourney profile)=>(bool)twice.Invoke(profile,new object[]{"island-a"});
            check(Double(current) && !Double(Reopen()) && Reopen().Gold==50,"Double reward includes every star exactly once");
            current.SaveVictory("island-b",first,540,3,0,now);
            current.SaveAttempt(first,2,3300,false,false,now);
            current.SaveAttempt(first,3,420,true,false,now);
            current=Reopen();
            check(current.BestScore(first,false)==700 && current.LastScore(first,false)==540 &&
                current.BestScore(first,true)==1111 && current.LastScore(first,true)==420,
                "Separate recent and best scores survive restart, including a lower result");
            for(int i=0;i<75;i++)current.SaveVictory("island-new-"+i,first,820,3,0,now);
            current=Reopen();
            check(current.State.settlements.Count==32 && current.GetRunReceipt("island-new-74")!=null &&
                !Double(current) && current.Gold==50 && current.SongProgress(first).completions==77,
                "Paid receipt history stays bounded without losing wins or accepting old ad callbacks");
            current.SetMix(.27f,.64f);
            current=Reopen();
            check(Mathf.Abs(current.State.settings.musicVolume-.27f)<.0001f &&
                Mathf.Abs(current.State.settings.effectsVolume-.64f)<.0001f,"Music and effect volumes persist separately");

            var good=store.primary;
            foreach (string value in new[]{"","null","[{}]"})
            {
                store.primary="{\"schemaVersion\":3,\"gold\":1000,\"ownedCosmetics\":[],\"settlements\":[],\"selectedSong\":\"LumiLai\",\"settings\":{}"+
                    (value.Length>0?",\"songs\":"+value:"")+"}";
                var fresh=Reopen();
                check(fresh.CanPlaySong(second) && fresh.Gold==50 && fresh.BestScore(first,false)==820 && store.mirror==good,
                    "A broken song list is rejected before the backup can be overwritten ("+(value.Length==0?"missing":value)+")");
            }
            var v3=new Store {primary=@"{""schemaVersion"":3,""gold"":66,""ownedCosmetics"":[""miro""],""settlements"":[],
                ""selectedSong"":""LumiLai"",""settings"":{""sound"":false},""songs"":[
                {""id"":""LumiLai"",""completions"":1,""normalScore"":1234},
                {""id"":""TikoTa"",""completions"":0,""normalScore"":1250,""endlessScore"":921}]}"};
            var imported=PlayerJourney.FromJson(config,v3.primary,catalog,v3,true);
            check(imported.Gold==66 && imported.PreviousEditionBest(first,false)==1234 && imported.HasItem("miro") &&
                imported.PreviousEditionBest(second,false)==0 && imported.PreviousEditionBest(second,true)==921 &&
                imported.BestScore(first,false)==0 && imported.BestScore(second,true)==0 && imported.CanPlaySong(second) &&
                !imported.State.settings.sound && imported.State.settings.musicVolume==1f && imported.State.settings.effectsVolume==1f,
                "Version 3 preserves balances, purchases and completed scores, excluding failed-only personal bests");

            var rescue=new RescueStore {primary="{broken",mirror="{bad"};
            var recovered=PlayerJourney.FromJson(config,rescue.primary,catalog,rescue,true);
            recovered.CountAttempt(first);
            check(recovered.RecoveredFromCorruptSave && rescue.archivedPrimary=="{broken" && rescue.archivedMirror=="{bad" &&
                rescue.writes==1,"Two unreadable copies are archived before creating a replacement profile");
            foreach(string value in new[]{"{broken","{\"schemaVersion\":999}"})
            {
                var offline=new RescueStore {primary=value,mirror="{bad",readOnly=value=="{broken"};
                var temp=PlayerJourney.FromJson(config,offline.primary,catalog,offline,true);
                temp.CountAttempt(first); temp.Save();
                check(temp.IsTemporarySession && offline.writes==0 && offline.primary==value && offline.mirror=="{bad" && offline.readOnly,
                    "A newer profile or failed archive stays untouched in a temporary game ("+value+")");
            }
        }
    }
}
