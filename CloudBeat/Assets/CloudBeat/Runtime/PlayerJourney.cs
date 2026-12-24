using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using RhythmGame.Services;
using Islands = RadioArchipelago.UI.RadioIslandMenuPolicy;

namespace CloudBeat.Game
{
    [Serializable]
    public sealed class JourneyRules
    {
        public int schemaVersion;
        public int savedRunLimit;
        public int islandTheme;

        public static JourneyRules Load()
            => LoadFrom(new UnityGameResources());

        public static JourneyRules LoadFrom(IGameResources resources)
        {
            var asset = resources.Load<TextAsset>("CloudBeat/JourneyRules");
            if (asset == null) throw new FileNotFoundException("Island progression configuration is missing.");
            var result = JsonUtility.FromJson<JourneyRules>(asset.text);
            if (result == null || result.schemaVersion != 1 || result.savedRunLimit < 1 || result.savedRunLimit > 128 || result.islandTheme != 1)
                throw new InvalidDataException("Island progression configuration is invalid.");
            return result;
        }
    }

    [Serializable] public sealed class PriorUnlock { public string id; public int count; }
    [Serializable]
    public sealed class IslandResult
    {
        public string id;
        public int normalStars, endlessStars, normalScore, endlessScore, completions, starts;
        public int bestClearScore, lastClearScore, lastEndlessScore;
        // Scores earned before v5 use different units. Keep the best attempt
        // (which may be a failed run) separate from the best completed run.
        public int previousNormalScore, previousBestClearScore, previousLastClearScore;
        public int previousEndlessScore, previousLastEndlessScore;
        public bool favorite;
    }
    [Serializable]
    public sealed class PlayPreferences
    {
        public bool sound = true, vibration = true, postProcessing = true;
        public float musicVolume = 1f, effectsVolume = 1f;
        public int language;
        public float calibrationOffsetSeconds, rhythmLineHeight;
    }
    [Serializable]
    public sealed class JourneySnapshot
    {
        public bool starHeadphonesOwned, importPreviousOutfit;
        public List<string> ownedCosmetics = new List<string>();
        public int schemaVersion = PlayerJourney.CurrentSchemaVersion, gold, diamonds;
        public string selectedSong = "LumiLai";
        // Keep ownership data from early local profiles, even for retired items.
        public string selectedRole, selectedTrail;
        public List<string> unlockedRoles = new List<string>(), unlockedTrails = new List<string>(), unlockedSongs = new List<string>();
        public List<PriorUnlock> roleProgress = new List<PriorUnlock>(), trailProgress = new List<PriorUnlock>();
        public List<IslandResult> songs = new List<IslandResult>();
        public PlayPreferences settings = new PlayPreferences();
        public string shopGiftDay = "";
        public List<RunReceipt> settlements = new List<RunReceipt>();
    }
    [Serializable]
    public sealed class RunReceipt
    {
        public string runId;
        public int earnedStars, collectedCoins, totalGold;
        public bool eligible, claimed, islandReward, doubled;
    }
    public sealed class PlayerJourney
    {
        // The key predates schema versioning. Never derive it from a release or a catalog.
        public const string SaveKey = "DancingCatsClone.v1.progression";
        public const int CurrentSchemaVersion = 5;
        private bool pickupsDirty;
        public bool RecoveredFromCorruptSave { get; private set; }
        public bool IsTemporarySession { get; private set; }
        public JourneyRules Config { get; private set; }
        public JourneySnapshot State { get; private set; }
        public int Gold { get { return State.gold; } }
        public int Diamonds { get { return State.diamonds; } }
        public event Action Changed;
        private readonly bool autoSave;
        private readonly ISongCatalog songCatalog;
        private readonly IProfileStore profileStore;
        private SongRecord[] SongCatalog => songCatalog.Songs;

        public PlayerJourney(JourneyRules config, JourneySnapshot state,
            ISongCatalog catalog, IProfileStore store, bool autoSave = false)
        {
            if (config == null) throw new ArgumentNullException("config");
            songCatalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            profileStore = store ?? throw new ArgumentNullException(nameof(store));
            if (catalog.Songs == null || catalog.Songs.Length == 0)
                throw new ArgumentException("Progression requires a nonempty song catalog.", nameof(catalog));
            this.autoSave = autoSave;
            Config = config;
            State = state ?? new JourneySnapshot();
            Normalize();
        }

        public static PlayerJourney FromJson(JourneyRules config, string json,
            ISongCatalog catalog, IProfileStore store, bool autoSave = false)
        {
            var state = Decode(json);
            bool recovered = false, temporary = false;
            if (state == null)
            {
                string mirror = (store as IProfileMirror)?.ReadMirror();
                state = Decode(mirror);
                if (state == null && (!string.IsNullOrEmpty(json) || !string.IsNullOrEmpty(mirror)))
                {
                    if (!(store is IProfileRescue archive))
                        throw new InvalidDataException("Unreadable saved progress. The original data was left intact.");
                    recovered = archive.ArchiveUnreadable(json, mirror);
                    temporary = !recovered;
                }
            }
            if (state != null && (state.schemaVersion < 0 || state.schemaVersion > CurrentSchemaVersion) &&
                store is IProfileRescue protection)
            {
                // A downgrade may not replace a profile written by a newer build.
                protection.ProtectPreferences();
                temporary = true;
                state = null;
            }
            return new PlayerJourney(config, state, catalog, store, autoSave && !temporary)
                { RecoveredFromCorruptSave=recovered, IsTemporarySession=temporary };
        }

        private static JourneySnapshot Decode(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            json = json.Trim();
            if (!json.StartsWith("{", StringComparison.Ordinal) || !json.EndsWith("}", StringComparison.Ordinal) ||
                !json.Contains("\"")) return null;
            // Overwrite a fresh DTO so fields missing from an older profile retain their defaults.
            var state = new JourneySnapshot { schemaVersion = 0 };
            try { JsonUtility.FromJsonOverwrite(json, state); }
            catch (ArgumentException) { return null; }
            // JsonUtility silently ignores unknown fields. Do not treat an
            // unrelated object or a partial current save as an empty wallet.
            char ValueStart(string field)
            {
                int at=json.IndexOf("\""+field+"\"",StringComparison.Ordinal);
                if (at<0) return '\0';
                at+=field.Length+2;
                while(at<json.Length && char.IsWhiteSpace(json[at])) at++;
                if(at>=json.Length || json[at++]!=':') return '\0';
                while(at<json.Length && char.IsWhiteSpace(json[at])) at++;
                return at<json.Length ? json[at] : '\0';
            }
            bool Has(string field) => ValueStart(field)!='\0';
            if (state.schemaVersion>=3 && state.schemaVersion<=CurrentSchemaVersion &&
                (!char.IsDigit(ValueStart(nameof(state.gold))) || ValueStart(nameof(state.selectedSong))!='"' ||
                ValueStart(nameof(state.settings))!='{' || ValueStart(nameof(state.ownedCosmetics))!='[' ||
                ValueStart(nameof(state.settlements))!='[' || ValueStart(nameof(state.songs))!='[' ||
                state.gold<0 || state.ownedCosmetics==null || state.settlements==null || state.settings==null ||
                state.songs==null || state.songs.Any(s=>s==null || string.IsNullOrWhiteSpace(s.id) ||
                    s.completions<0 || s.starts<0 || s.normalScore<0 || s.endlessScore<0))) return null;
            if (state.schemaVersion>=0 && state.schemaVersion<3 && !Has(nameof(state.gold)) && !Has(nameof(state.songs)) &&
                !Has(nameof(state.unlockedRoles)) && !Has(nameof(state.settings)) && !Has(nameof(state.diamonds))) return null;
            return state;
        }

        public string ToJson() { return JsonUtility.ToJson(State); }
        public void Save()
        {
            if (IsTemporarySession) return;
            profileStore.Write(ToJson());
            pickupsDirty=false;
        }
        private void Commit() { if (autoSave) Save(); if (Changed != null) Changed(); }

        private void Normalize()
        {
            // Unversioned and v1 saves already used persistent IDs. Retain the full
            // ownership ledger in v2, including content absent in this release.
            if (State.schemaVersion < 0 || State.schemaVersion > CurrentSchemaVersion)
                throw new InvalidDataException("Unsupported profile version " + State.schemaVersion + ". The save was left intact.");
            bool beforeClearRecords=State.schemaVersion<4;
            bool previousScale=State.schemaVersion<5;
            if (State.schemaVersion < 3) State.importPreviousOutfit = true;
            State.schemaVersion = CurrentSchemaVersion;
            State.ownedCosmetics = OwnedIds(State.ownedCosmetics);
            AddUnique(State.ownedCosmetics, RadioArchipelago.CourierPrices.Starter);
            AddUnique(State.ownedCosmetics, RadioArchipelago.CourierPrices.StarterPack);
            if (State.starHeadphonesOwned) AddUnique(State.ownedCosmetics, RadioArchipelago.CourierPrices.StarHeadphones);
            State.starHeadphonesOwned = HasItem(RadioArchipelago.CourierPrices.StarHeadphones);
            State.gold = Math.Max(0, State.gold); State.diamonds = Math.Max(0, State.diamonds);
            State.unlockedRoles = OwnedIds(State.unlockedRoles);
            State.unlockedTrails = OwnedIds(State.unlockedTrails);
            State.unlockedSongs = OwnedIds(State.unlockedSongs);
            State.roleProgress = RewardProgress(State.roleProgress);
            State.trailProgress = RewardProgress(State.trailProgress);
            State.songs = (State.songs ?? new List<IslandResult>())
                .Where(s => s != null && !string.IsNullOrWhiteSpace(s.id)).GroupBy(s => s.id)
                .Select(g => new IslandResult {
                    id = g.Key, favorite = g.Any(s => s.favorite),
                    normalStars = g.Max(s => s.normalStars), endlessStars = g.Max(s => s.endlessStars),
                    normalScore = g.Max(s => s.normalScore), endlessScore = g.Max(s => s.endlessScore),
                    bestClearScore = beforeClearRecords ? g.Where(s=>s.completions>0).Select(s=>s.normalScore).DefaultIfEmpty().Max()
                        : g.Max(s=>s.bestClearScore),
                    // Duplicate rows may contain results for only one mode.
                    lastClearScore = g.LastOrDefault(s=>s.bestClearScore>0 || s.lastClearScore>0)?.lastClearScore ?? 0,
                    lastEndlessScore = g.LastOrDefault(s=>s.endlessScore>0 || s.lastEndlessScore>0)?.lastEndlessScore ?? 0,
                    previousNormalScore = g.Max(s=>s.previousNormalScore),
                    previousBestClearScore = g.Max(s=>s.previousBestClearScore),
                    previousLastClearScore = g.LastOrDefault(s=>s.previousBestClearScore>0 || s.previousLastClearScore>0)?.previousLastClearScore ?? 0,
                    previousEndlessScore = g.Max(s=>s.previousEndlessScore),
                    previousLastEndlessScore = g.LastOrDefault(s=>s.previousEndlessScore>0 || s.previousLastEndlessScore>0)?.previousLastEndlessScore ?? 0,
                    starts = Math.Max(0, g.Max(s => s.starts)), completions = Math.Max(0, g.Max(s => s.completions))
                }).ToList();
            if (previousScale)
            {
                // Archive once after grouping by stable ID, including any
                // temporarily unpublished songs. Wins and currency carry over.
                foreach (var song in State.songs)
                {
                    song.previousNormalScore=song.normalScore;
                    song.previousBestClearScore=song.bestClearScore;
                    song.previousLastClearScore=song.lastClearScore;
                    song.previousEndlessScore=song.endlessScore;
                    song.previousLastEndlessScore=song.lastEndlessScore;
                    song.normalScore=song.bestClearScore=song.lastClearScore=0;
                    song.endlessScore=song.lastEndlessScore=0;
                }
            }
            if (State.settings == null) State.settings = new PlayPreferences();
            if (beforeClearRecords) State.settings.musicVolume=State.settings.effectsVolume=1;
            State.settings.musicVolume=MixLevel(State.settings.musicVolume);
            State.settings.effectsVolume=MixLevel(State.settings.effectsVolume);
            State.settlements = (State.settlements ?? new List<RunReceipt>()).Where(q => q != null && !string.IsNullOrEmpty(q.runId)).GroupBy(q => q.runId).Select(g => g.OrderByDescending(q => q.claimed).First()).ToList();
            TrimPaidRuns();
        }

        private static List<string> OwnedIds(List<string> ids) =>
            (ids ?? new List<string>()).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();

        private static List<PriorUnlock> RewardProgress(List<PriorUnlock> entries) =>
            (entries ?? new List<PriorUnlock>()).Where(p => p != null && !string.IsNullOrWhiteSpace(p.id))
                .GroupBy(p => p.id).Select(g => new PriorUnlock { id = g.Key, count = Math.Max(0, g.Max(p => p.count)) }).ToList();

        private static bool AddUnique<T>(List<T> list, T value)
        {
            if (list.Contains(value)) return false;
            list.Add(value); return true;
        }
        public bool CanPlaySong(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            int island = Islands.IndexOf(id);
            return island >= 0 && island <= Islands.FirstUnfinished(this) && SongCatalog.Any(s => s.id == id);
        }

        public const int StarHeadphonesPrice = RadioArchipelago.CourierPrices.HeadphonesPrice;
        public bool TryUnlockHeadphones() => TryUnlockItem(RadioArchipelago.CourierPrices.StarHeadphones);
        public bool HasItem(string id)
        {
            // Pre-bundle purchases remain usable even without the matching
            // courier. Existing heroes gain their classic pack on first load.
            if (State.ownedCosmetics.Contains(id)) return true;
            string owner = RadioArchipelago.CourierPrices.PackOwner(id);
            return owner != null && State.ownedCosmetics.Contains(owner);
        }

        internal void ImportPreviousOutfit(IEnumerable<string> ids)
        {
            if (!State.importPreviousOutfit) return;
            foreach (string id in ids)
                if (!string.IsNullOrEmpty(id) && id != RadioArchipelago.CourierPrices.StarHeadphones)
                    AddUnique(State.ownedCosmetics, id);
            State.importPreviousOutfit = false;
            Commit();
        }

        public bool TryUnlockItem(string id)
        {
            int price = RadioArchipelago.CourierPrices.Price(id);
            if (price <= 0 || State.gold < price || HasItem(id)) return false;
            State.gold -= price;
            State.ownedCosmetics.Add(id);
            if (id == RadioArchipelago.CourierPrices.StarHeadphones) State.starHeadphonesOwned = true;
            Commit();
            return true;
        }

        public void DepositStars(int amount) { if (amount < 0) throw new ArgumentOutOfRangeException("amount"); State.gold = SaturatingAdd(State.gold, amount); Commit(); }
        // The HUD and wallet change together. Save in batches away from the
        // rhythm clock, including pause, departure, failure and the finish.
        internal void CollectStar()
        {
            State.gold=SaturatingAdd(State.gold,1);
            pickupsDirty=true;
            Changed?.Invoke();
        }
        public void FlushPickups() { if (pickupsDirty && autoSave) Save(); }
        private static int SaturatingAdd(int balance, int amount) { return (int)Math.Min(int.MaxValue, (long)balance + Math.Max(0, amount)); }

        private static string Day(DateTime now) { return now.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
        private static bool ReadDay(string value, out DateTime result)
        { return DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out result); }
        private static bool LaterDay(string saved, DateTime now)
        { DateTime previous; return !ReadDay(saved, out previous) || now.Date > previous; }

        public const int ShopGift = 10;
        public bool CanClaimShopGift(DateTime now) => LaterDay(State.shopGiftDay,now);
        internal bool ClaimShopGift(DateTime now)
        {
            if (!CanClaimShopGift(now)) return false;
            State.shopGiftDay=Day(now);
            State.gold=SaturatingAdd(State.gold,ShopGift);
            Commit();
            return true;
        }

        public IslandResult SongProgress(string id)
        { return State.songs.FirstOrDefault(s => s.id == id); }
        private IslandResult EnsureSong(string id)
        {
            var value = SongProgress(id);
            if (value == null) { value = new IslandResult { id = id }; State.songs.Add(value); }
            return value;
        }
        public void CountAttempt(string id)
        {
            if (SongCatalog.All(s => s.id != id)) return;
            var entry = EnsureSong(id);
            entry.starts = SaturatingAdd(entry.starts, 1); Commit();
        }

        public int PreviousEditionBest(string id,bool endless)
        {
            var entry=SongProgress(id);
            return entry==null ? 0 : endless ? entry.previousEndlessScore : entry.previousBestClearScore;
        }
        public int PreviousEditionLast(string id,bool endless)
        {
            var entry=SongProgress(id);
            return entry==null ? 0 : endless ? entry.previousLastEndlessScore : entry.previousLastClearScore;
        }
        public int BestScore(string id,bool endless)
        {
            var entry=SongProgress(id);
            return entry==null ? 0 : endless ? entry.endlessScore : entry.bestClearScore;
        }
        public int LastScore(string id,bool endless)
        {
            var entry=SongProgress(id);
            return entry==null ? 0 : endless ? entry.lastEndlessScore : entry.lastClearScore;
        }

        public void SaveAttempt(string id, int stars, int score, bool endless, bool completed, DateTime now)
        {
            if (SongCatalog.All(s => s.id != id)) return;
            ApplyScore(id,stars,score,endless,completed);
            Commit();
        }

        private void ApplyScore(string id,int stars,int score,bool endless,bool completed)
        {
            var entry = EnsureSong(id); stars = Mathf.Clamp(stars, 0, endless ? 9 : 3); score = Math.Max(0, score);
            if (endless)
            {
                entry.endlessStars = Math.Max(entry.endlessStars, stars);
                entry.endlessScore = Math.Max(entry.endlessScore, score);
                entry.lastEndlessScore=score;
            }
            else
            {
                entry.normalStars = Math.Max(entry.normalStars, stars);
                entry.normalScore = Math.Max(entry.normalScore, score);
                if (completed)
                {
                    entry.bestClearScore = Math.Max(entry.bestClearScore, score);
                    entry.lastClearScore=score;
                    entry.completions = SaturatingAdd(entry.completions,1);
                }
            }
        }
        public RunReceipt GetRunReceipt(string runId)
        { return State.settlements.FirstOrDefault(q => q.runId == runId); }

        private void TrimPaidRuns()
        {
            // Do not discard any outstanding legacy entitlements. In the
            // public game only the current results screen can double a run.
            int paid=0;
            for(int i=State.settlements.Count-1;i>=0;i--)
                if(State.settlements[i].claimed && ++paid>Config.savedRunLimit)
                    State.settlements.RemoveAt(i);
        }

        // Stars were already picked up in memory. Persist them, the receipt,
        // record and island clear in ONE snapshot before starting the dance.
        public void SaveVictory(string runId, string songId, int score, int marks, int collected, DateTime now)
        {
            if (string.IsNullOrEmpty(runId) || collected < 0 || SongCatalog.All(s=>s.id!=songId))
                throw new ArgumentException("Invalid island finish.");
            if (GetRunReceipt(runId) != null) return;
            ApplyScore(songId,marks,score,false,true);
            State.settlements.Add(new RunReceipt {
                runId=runId, earnedStars=marks, collectedCoins=collected, totalGold=collected,
                eligible=collected>0, claimed=true, islandReward=true
            });
            TrimPaidRuns();
            Commit();
        }

        internal bool DoubleIslandReward(string runId)
        {
            var quote=GetRunReceipt(runId);
            if (quote==null || !quote.islandReward || !quote.claimed || quote.doubled ||
                !quote.eligible || quote.collectedCoins<=0) return false;
            quote.doubled=true;
            State.gold=SaturatingAdd(State.gold,quote.collectedCoins);
            quote.totalGold=SaturatingAdd(quote.totalGold,quote.collectedCoins);
            Commit();
            return true;
        }

        private static float MixLevel(float level) => float.IsFinite(level) ? Mathf.Clamp01(level) : 1f;
        public void SetMix(float musicVolume,float effectsVolume)
        {
            var s=State.settings;
            musicVolume=MixLevel(musicVolume);
            effectsVolume=MixLevel(effectsVolume);
            if(s.musicVolume==musicVolume && s.effectsVolume==effectsVolume) return;
            s.musicVolume=musicVolume;
            s.effectsVolume=effectsVolume;
            Commit();
        }
        public void SetSettings(bool sound, bool vibration, bool postProcessing, int language, float calibrationOffsetSeconds)
        {
            if (float.IsNaN(calibrationOffsetSeconds) || float.IsInfinity(calibrationOffsetSeconds)) throw new ArgumentOutOfRangeException("calibrationOffsetSeconds");
            State.settings.sound = sound; State.settings.vibration = vibration; State.settings.postProcessing = postProcessing;
            State.settings.language = Mathf.Clamp(language, 0, 13); State.settings.calibrationOffsetSeconds = calibrationOffsetSeconds;
            Commit();
        }
    }
}
