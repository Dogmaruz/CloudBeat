using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using CloudBeat.Game;
using CloudBeat.Game.Editor;
using RadioArchipelago.World;
using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    /// <summary>One-song previews and guarded publication for the three older advanced islands.</summary>
    public static class FirstIslandRefinements
    {
        const string Root = "Library/FirstIslandRefinements/";
        const string Catalog = "Assets/Resources/CustomData/songs.json";
        static readonly Encoding Utf8 = new UTF8Encoding(false, true);

        public static void PreviewTiko() => Run(TikoTaChartAuthoring.SongId, false);
        public static void PreviewNori() => Run(NoriNoChartAuthoring.SongId, false);
        public static void PreviewTrio() => Run(RadioTrioChartAuthoring.SongId, false);
        public static void ApplyTiko() => Run(TikoTaChartAuthoring.SongId, true);
        public static void ApplyNori() => Run(NoriNoChartAuthoring.SongId, true);
        public static void ApplyTrio() => Run(RadioTrioChartAuthoring.SongId, true);

        [Serializable] sealed class RouteData { public Vector3[] points = Array.Empty<Vector3>(); public bool closed = false; }
        [Serializable] sealed class Report
        {
            public string id, state, error, run, audioSha, pcmSha, voiceSha, notesSha, sceneDependencies;
            public string sourceSignature, candidateSignature, routeSha, originalRelease;
            public int catalogId, protectedSongs, spanPairs;
            public float minRadius, maxGrade, maxHoldChordError, gradeVariation;
            public FirstIslandPhrasing.Metrics baseline, live, raw, candidate;
            public bool restoredOnFailure, terrainChecked;
        }

        static void Run(string id, bool apply)
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                !EditorApplication.isUpdating, "Run in stable Edit Mode.");
            string folder = Root + id + "/";
            string run = folder + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + "/";
            Directory.CreateDirectory(run);
            var r = new Report { id = id, state = "checking", run = run };
            try
            {
                var preview = apply ? JsonUtility.FromJson<Report>(File.ReadAllText(folder + "preview.json")) : null;
                string definition, imported, stem;
                AudioClip clip;
                Action terrainChecks;
                switch (id)
                {
                    case TikoTaChartAuthoring.SongId:
                        definition = CoralOasisIslandJobs.DefinitionPath;
                        imported = CoralOasisIslandJobs.ImportPath;
                        stem = "TikoTaOasis";
                        clip = TikoTaChartAuthoring.LoadSource();
                        terrainChecks = CoralOasisTerrainChecks.RunChecks;
                        break;
                    case NoriNoChartAuthoring.SongId:
                        definition = MoonResonanceIslandJobs.DefinitionPath;
                        imported = MoonResonanceIslandJobs.ImportPath;
                        stem = "NoriNoMoon";
                        clip = NoriNoChartAuthoring.LoadSource();
                        terrainChecks = MoonResonanceTerrainChecks.RunChecks;
                        break;
                    case RadioTrioChartAuthoring.SongId:
                        definition = AmberWindsIslandJobs.DefinitionPath;
                        imported = AmberWindsIslandJobs.ImportPath;
                        stem = "RadioTrioAmber";
                        clip = RadioTrioChartAuthoring.LoadSource();
                        terrainChecks = AmberWindsTerrainChecks.RunChecks;
                        break;
                    default: throw new InvalidDataException("Not a refinable island.");
                }
                var stage = AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(definition);
                string island = definition.Substring(0, definition.LastIndexOf('/') + 1);
                string[] targets = { "Assets/Resources/CustomData/Maps/" + id + ".timeline.json",
                    island + stem + ".timeline.json", island + stem + "HoldGrades.json", Catalog };
                Require(stage && stage.SongId == id && stage.Prefab && stage.RouteJson && stage.UniformRoundTiles &&
                    stage.UnifiedHoldTiles && AssetDatabase.GetAssetPath(stage.Chart) == targets[1] &&
                    AssetDatabase.GetAssetPath(stage.ElevationJson) == targets[2], "Unexpected stage bindings.");
                var before = targets.Select(File.ReadAllBytes).ToArray();
                string catalog = Utf8.GetString(before[3]);
                var objects = AudioChartGenerator.CatalogObjects(catalog);
                string originalRow = objects.Single(o => JsonUtility.FromJson<SongRecord>(o).id == id);
                var row = JsonUtility.FromJson<SongRecord>(originalRow);
                var old = Read(before[1]);
                var previousBase = Read(before[0]);
                r.catalogId = row.catalogId;
                r.protectedSongs = objects.Length - 1;
                Require(row.timeline == targets[0] && row.catalogId == row.catalog.id &&
                    objects.Count(o => JsonUtility.FromJson<SongRecord>(o).catalogId == row.catalogId) == 1 &&
                    row.catalogId == previousBase.catalog.id && row.catalogId == old.catalog.id && old.id == id &&
                    previousBase.id == id && old.events.Length == row.eventCount && old.events.Select(e => e.mStartSample)
                        .SequenceEqual(previousBase.events.Select(e => e.mStartSample)), "Inconsistent live song metadata.");
                AudioChartGeneratorValidation.ValidateMap(old);
                r.sceneDependencies = AssetDatabase.GetAssetDependencyHash(definition).ToString();
                r.routeSha = Hash(File.ReadAllBytes(AssetDatabase.GetAssetPath(stage.RouteJson)));
                var rawProfile = File.ReadAllBytes(imported + "/play_elevation.json");
                var voice = PcmVocalAnalysis.LoadForClip(clip);
                var notes = PcmInstrumentalEvidence.LoadForClip(clip);
                Require(voice != null && notes != null && voice.sourceFileSha256 == notes.sourceFileSha256 &&
                    old.audio.rawSha256 == voice.sourceFileSha256 && previousBase.audio.rawSha256 == voice.sourceFileSha256 &&
                    row.audioFile == AssetDatabase.GetAssetPath(clip), "Stale or missing music evidence.");
                r.audioSha = voice.sourceFileSha256;
                r.pcmSha = voice.sourcePcmSha256;
                r.voiceSha = voice.featureSha256;
                r.notesSha = notes.featureSha256;
                string current = Signature(before, originalRow);
                r.sourceSignature = InputSignature(current, rawProfile, r);
                bool laneRevision = old.sourceMapBundle.Contains("+island-score-v1");
                var baseline = laneRevision ? FirstBackup(folder, targets, current, rawProfile, r) : old;
                if (apply) Require(preview != null && preview.id == id && preview.state == "ready" &&
                    preview.sourceSignature == r.sourceSignature && (!laneRevision || preview.originalRelease == r.originalRelease),
                    "Inputs changed. Preview this song again.");

                var options = CloudChartReview.IslandOptions(true);
                options.title = row.title;
                options.artist = row.artist;
                options.catalogId = row.catalogId;
                options.forwardSpeed = old.forwardSpeed;
                options.delayTime = old.delayTime;
                var source = AudioChartGenerator.Generate(clip, id, options);
                Require(source.sourceMapBundle.Contains("-v13") && source.sourceMapBundleSha256 == r.pcmSha &&
                    source.audio.rawSha256 == r.audioSha && source.sampleRate == old.sampleRate &&
                    Math.Abs(source.audio.declaredLengthSeconds - old.audio.declaredLengthSeconds) * source.sampleRate < .5,
                    "Source, timing or generator mismatch.");
                source.catalog = row.catalog;
                var mix = PcmSpectralAnalysis.Analyze(ChartPcmReader.Read(clip), clip.frequency, clip.channels);
                r.live = FirstIslandPhrasing.Measure(old, voice, mix);
                r.baseline = FirstIslandPhrasing.Measure(baseline, voice, mix);
                r.raw = FirstIslandPhrasing.Measure(source, voice, mix);
                var map = FirstIslandPhrasing.Compile(source, options, voice, mix, r.baseline.contacts);
                var baseBytes = Encode(map);
                if (laneRevision)
                {
                    // Rebuild every time from PCM. A spatial revision must never rewrite
                    // the base score or apply another round of corrections to a live chart.
                    Require(baseBytes.SequenceEqual(before[0]), "The underlying generated score changed. Review it separately.");
                }
                var playable = IslandChartAuthoring.Create(Utf8.GetString(baseBytes), true);
                var route = JsonUtility.FromJson<RouteData>(stage.RouteJson.text);
                Require(route.closed, "Expected a closed route.");
                var settings = new IslandDynamicSupportSpacing.Settings(stage.StartDistance, stage.DistanceScale,
                    Math.Max(35, stage.VisibleAhead), stage.VisibleBehind, map.forwardSpeed, stage.LateralScale);
                float separation = id == TikoTaChartAuthoring.SongId ? 0 : .005f;
                var importedProfile = JsonUtility.FromJson<IslandElevationProfile.Document>(Text(rawProfile));
                var preliminary = IslandAbyssChartAuthoring.FlattenSpansWithConditioning(playable, importedProfile,
                    stage.StartDistance, stage.DistanceScale, new IslandAbyssChartAuthoring.Report(), 0, separation);
                FirstIslandPhrasing.SetLanes(playable, MakeRoute(preliminary), settings);
                IslandChartAuthoring.Verify(Read(baseBytes), playable);
                // Terrain probes depend on the final lanes, including the entire swept range
                // of each moving tile. Rebuild the floor from the imported route, never
                // by applying corrections to the already flattened live profile.
                var safety = new IslandAbyssChartAuthoring.Report();
                IslandElevationProfile.Document final;
                if (id==NoriNoChartAuthoring.SongId || id==RadioTrioChartAuthoring.SongId)
                    final=IslandContourAuthoring.Fit(island.TrimEnd('/'),playable,stage.StartDistance,stage.DistanceScale,safety);
                else
                {
                    var floor = IslandTerrainClearanceAuthoring.BuildFloor(stage.Prefab, stage.RouteJson.text,
                        preliminary, playable, stage.StartDistance, stage.DistanceScale, stage.LateralScale,
                        stage.TileElevation, stage.TileThickness);
                    final = IslandAbyssChartAuthoring.FlattenSpansWithConditioning(playable, floor,
                        stage.StartDistance, stage.DistanceScale, safety, .67f, separation);
                }
                r.maxGrade = safety.maxProfileGrade;
                r.maxHoldChordError = safety.maxHoldChordError;
                r.gradeVariation = safety.maxHoldGradeVariation;
                Require(r.maxGrade <= .75f && r.maxHoldChordError <= .0002f && r.gradeVariation <= .002f,
                    $"Terrain too steep or a long tile is bent. Peak grade {r.maxGrade:F5}.");
                var islandBytes = Encode(playable);
                var heights = Encode(final);
                var actual = Read(islandBytes);
                var world = MakeRoute(JsonUtility.FromJson<IslandElevationProfile.Document>(Text(heights)));
                AudioChartGeneratorValidation.ValidateMap(actual);
                IslandOpeningChecks.VerifyOpening(actual);
                Require(actual.events.Select(e => e.mStartSample).SequenceEqual(map.events.Select(e => e.mStartSample)) &&
                    actual.events.Last().mStartSample == old.events.Last().mStartSample,
                    "The island changed its scoring clock or finish.");
                var radii = new float[actual.elements.Length];
                var preferred = Enumerable.Repeat(IslandSupportSpacing.NativeJumpRadius, radii.Length).ToArray();
                IslandDynamicSupportSpacing.Resolve(world, settings, actual.elements, preferred, radii);
                r.minRadius = radii.Min();
                var spans = IslandSpanSupportSpacing.Audit(actual, world, settings, stage.TileThickness, stage.TileElevation);
                r.spanPairs = spans.coexistingSpanPairs;
                Require(r.minRadius >= IslandSupportSpacing.NativeJumpRadius && spans.passed,
                    $"Full-size spacing failed, minimum radius {r.minRadius}. " + JsonUtility.ToJson(spans));
                r.candidate = FirstIslandPhrasing.Measure(actual, voice, mix);
                Require(r.candidate.contacts == r.baseline.contacts && r.candidate.perfectScore == r.baseline.perfectScore &&
                    r.candidate.vocalMatches > r.baseline.vocalMatches && r.candidate.broadMatches >= r.baseline.broadMatches - 1 &&
                    r.candidate.fastWide == 0 && r.candidate.fastestLaneChange < r.baseline.fastestLaneChange &&
                    r.candidate.shortFlights < r.baseline.shortFlights && r.candidate.shortestFlightMs >= r.baseline.shortestFlightMs - .1f &&
                    r.candidate.moving > 0 && r.candidate.follows == r.baseline.follows &&
                    r.candidate.fullRangeLeft > 0 && r.candidate.fullRangeRight > 0,
                    "Insufficient improvement or missing full-width accents. Keep the live map.");
                if (laneRevision) Require(r.candidate.fastestLaneChange <= r.live.fastestLaneChange + .00001f &&
                    r.candidate.vocalMatches == r.live.vocalMatches && r.candidate.broadMatches == r.live.broadMatches &&
                    r.candidate.shortFlights == r.live.shortFlights && r.candidate.perfectScore == r.live.perfectScore,
                    "A lane revision must preserve timing, score and the existing speed envelope.");

                // Only the structural counts and finish source indices change. Preserve
                // every other catalog row verbatim, including independently approved songs.
                row.elementCount = map.elements.Length;
                row.segmentCount = map.segments.Length;
                row.holdTickCount = map.elements.Sum(e => e.holdTicks.Length);
                row.followPathPointCount = map.segments.Sum(s => s.path.Length);
                row.finish = new[] { map.segments.Last() };
                string newRow = laneRevision ? originalRow : JsonUtility.ToJson(row, true);
                int offset = catalog.IndexOf(originalRow, StringComparison.Ordinal);
                string nextCatalog = catalog.Remove(offset, originalRow.Length).Insert(offset, newRow);
                var updated = AudioChartGenerator.CatalogObjects(nextCatalog);
                Require(updated.SequenceEqual(objects.Select(o => o == originalRow ? newRow : o)) &&
                    MusicLibrary.FromJsonArray<SongRecord>(nextCatalog.TrimStart('\uFEFF')).Length == objects.Length,
                    "Unexpected catalog changes.");
                byte[][] after = { baseBytes, islandBytes, heights, Utf8.GetBytes(nextCatalog) };
                r.candidateSignature = Signature(after, newRow);
                for (int i = 0; i < targets.Length; ++i)
                {
                    File.WriteAllBytes(run + "before-" + Path.GetFileName(targets[i]), before[i]);
                    File.WriteAllBytes(run + "candidate-" + Path.GetFileName(targets[i]), after[i]);
                }
                if (apply)
                {
                    Require(preview.candidateSignature == r.candidateSignature,
                        "The recomputed result differs from the preview. Review it again.");
                    Require(AssetDatabase.GetAssetDependencyHash(definition).ToString() == r.sceneDependencies &&
                        File.ReadAllBytes(imported + "/play_elevation.json").SequenceEqual(rawProfile) &&
                        Hash(File.ReadAllBytes(AssetDatabase.GetAssetPath(clip))) == r.audioSha,
                        "Dependencies changed during preflight.");
                    Commit(targets, before, after, terrainChecks, r);
                }
                r.state = apply ? "published" : "ready";
                Debug.Log($"FIRST_ISLAND {r.state} {id}, voice {r.baseline.vocalMatches} -> {r.candidate.vocalMatches}, " +
                    $"fast turns {r.baseline.fastWide} -> {r.candidate.fastWide}, " +
                    $"full range {r.candidate.fullRangeLeft}/{r.candidate.fullRangeRight}. {run}");

                IslandRoute MakeRoute(IslandElevationProfile.Document d) =>
                    new IslandRoute(route.points, new IslandElevationProfile(d.length, d.closed, d.keys));
            }
            catch (Exception error)
            {
                r.error = error.ToString();
                r.state = "failed";
                throw;
            }
            finally
            {
                File.WriteAllBytes(run + "report.json", Encode(r));
                File.WriteAllBytes(folder + (apply ? "apply.json" : "preview.json"), Encode(r));
            }
        }

        // A re-preview compares musical quality against the first pre-release
        // snapshot while concurrency checks and rollback always use today's bytes.
        static Beatmap FirstBackup(string folder, string[] paths, string current, byte[] rawProfile, Report r)
        {
            var releases = Directory.GetDirectories(folder).OrderBy(p => p, StringComparer.Ordinal)
                .Select(p => Path.Combine(p, "report.json")).Where(File.Exists)
                .Select(p => (file: p, report: JsonUtility.FromJson<Report>(File.ReadAllText(p))))
                .Where(x => x.report.state == "published" && x.report.id == r.id).ToArray();
            Require(releases.Length > 0 && releases.Last().report.candidateSignature == current,
                "The installed chart differs from the last published revision or its receipt is missing.");
            var first = releases[0];
            string directory = Path.GetDirectoryName(first.file);
            var files = paths.Select(p => File.ReadAllBytes(Path.Combine(directory, "before-" + Path.GetFileName(p)))).ToArray();
            string row = AudioChartGenerator.CatalogObjects(Utf8.GetString(files[3]))
                .Single(o => JsonUtility.FromJson<SongRecord>(o).id == r.id);
            Require(first.report.audioSha == r.audioSha && first.report.pcmSha == r.pcmSha &&
                first.report.routeSha == r.routeSha && first.report.catalogId == r.catalogId &&
                InputSignature(Signature(files, row), rawProfile, first.report) == first.report.sourceSignature,
                "The original backup, source or route no longer matches its release receipt.");
            var original = Read(files[1]);
            AudioChartGeneratorValidation.ValidateMap(original);
            r.originalRelease = first.report.run;
            return original;
        }

        static string InputSignature(string chartSignature, byte[] profile, Report r) =>
            Hash(Utf8.GetBytes(chartSignature + Hash(profile) + r.sceneDependencies +
                r.routeSha + r.audioSha + r.pcmSha + r.voiceSha + r.notesSha));

        static void Commit(string[] paths, byte[][] before, byte[][] after, Action check, Report report)
        {
            for (int i = 0; i < paths.Length; ++i)
                Require(File.ReadAllBytes(paths[i]).SequenceEqual(before[i]), "Concurrent edit: " + paths[i]);
            var changed = Enumerable.Range(0, paths.Length).Where(i => !before[i].SequenceEqual(after[i])).ToArray();
            try
            {
                Write(after);
                check();
                report.terrainChecked = true;
            }
            catch
            {
                Write(before);
                report.restoredOnFailure = true;
                throw;
            }
            void Write(byte[][] data)
            {
                AssetDatabase.StartAssetEditing();
                try { foreach (int i in changed) File.WriteAllBytes(paths[i], data[i]); }
                finally { AssetDatabase.StopAssetEditing(); }
                foreach (int i in changed)
                {
                    AssetDatabase.ImportAsset(paths[i], ImportAssetOptions.ForceSynchronousImport);
                    Require(File.ReadAllBytes(paths[i]).SequenceEqual(data[i]), "Import changed " + paths[i]);
                }
            }
        }

        static string Signature(byte[][] files, string row) =>
            Hash(Utf8.GetBytes(string.Concat(files.Take(3).Select(Hash)) + row));
        static byte[] Encode(object data) => Utf8.GetBytes(JsonUtility.ToJson(data, true));
        static string Text(byte[] data) => Utf8.GetString(data).TrimStart('\uFEFF');
        static Beatmap Read(byte[] data) => JsonUtility.FromJson<Beatmap>(Text(data));
        static string Hash(byte[] data)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
        }
        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
        }
    }
}
