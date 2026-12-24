using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using CloudBeat.Game;
using CloudBeat.Game.Editor;
using RadioArchipelago.World;
using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    // The first release added three moving rides after the terrain pass. Its
    // elevation came from an earlier terrain export. This exception is limited
    // to the exact reviewed inputs and outputs, never a tolerance for new maps.
    internal static class PublishedLumiLaiChecks
    {
        const string Chart = IslandAbyssJobs.ContentPath + "/LumiLaiAbyss.timeline.json";
        const string Grades = IslandAbyssJobs.ContentPath + "/LumiLaiHoldGrades.json";
        const string Terrain = IslandAbyssJobs.ImportPath + "/emerald_abyss_island.fbx";
        const string Prefab = IslandAbyssJobs.ContentPath + "/EmeraldAbyss.prefab";
        const string BaseProfile = IslandAbyssJobs.ImportPath + "/play_elevation.json";
        const string ApprovedChart = "a990da054bdaf17004e2946287ff8ac9cb871f54832a118f4825431f5c650d34";
        const string ApprovedGrades = "d8280beb06aa457d32f4e9847eb08d43055c4d00d5395ed2f7c675204e5369fa";
        // Docs/QA/CloudBeatFreshLap20261220/Checks/AbyssComparison.json.
        // This is a diagnostic fingerprint, never an approved replacement asset.
        const string KnownRebuild = "bd354378c2eccdc1744ddaa6de57f9a79f850818656a2dcc0a1d5903cfc9ed62";

        [Serializable] internal sealed class Report
        {
            public bool passed, chartReproducedWithRides, profileReproduced, terrainClearance;
            public string error, chartSha256, elevationSha256, regeneratedElevationSha256;
            public int events, holds, rides, movingRounds, storedKeys, rebuiltKeys, commonDistances, changedHeights;
            public float maxAbsoluteHeightDeltaAtCommonDistances, distanceAtMaximum;
            public float maxProfileGrade, maxHoldChordError, maxHoldGradeVariation, minTileClearance, minCorridorClearance;
        }

        internal static bool IsPublishedChart(IslandStageDefinition stage) =>
            stage.SongId == LumiLaiChartAuthoring.SongId && AssetDatabase.GetAssetPath(stage.Chart) == Chart &&
            Digest(Chart) == ApprovedChart;

        internal static Report Verify(IslandStageDefinition stage, IslandAbyssChartAuthoring.Result generated)
        {
            var report = new Report { chartSha256 = Digest(Chart), elevationSha256 = Digest(Grades),
                regeneratedElevationSha256 = generated.Report.elevationSha256 };
            try
            {
                if (report.chartSha256 != ApprovedChart || report.elevationSha256 != ApprovedGrades ||
                    AssetDatabase.GetAssetPath(stage.ElevationJson) != Grades ||
                    File.ReadAllText(Chart) != stage.Chart.text || File.ReadAllText(Grades) != stage.ElevationJson.text)
                    throw new InvalidDataException("The approved Lumi-Lai chart and elevation must remain paired.");
                if (Digest(LumiLaiChartAuthoring.BaseChartPath) != "284060748614aaddbdbc8b68a1fca6a45faf685121378302928fae31b8578481" ||
                    generated.Report.sourceElevationSha256 != "f2e112c5a7b7a53d2114aad410edfa9d19e7e98219d86219b23a8176652a4136" ||
                    generated.Report.routeSha256 != "2df85bc34509c0fb49a547efc5c44aff8c4ebf22e5860a9dfdaf5c02452834e3" ||
                    AssetDatabase.GetAssetPath(stage.Prefab) != Prefab || !AssetDatabase.GetDependencies(Prefab).Contains(Terrain) ||
                    Digest(Prefab) != "4bd27c9335583170c214767115ff30d920ca0ecd860d785e175286fa96d3658d" ||
                    Digest(Terrain) != "82b58962e8f81b165e3192a32bbe1af81852ca3b2804870824ae0f4b6df32bdd" ||
                    !stage.UniformRoundTiles || stage.StartDistance != 0 || stage.DistanceScale != 1.18f ||
                    stage.LateralScale != IslandAbyssJobs.CourseLateralScale || stage.TileElevation != 1 || stage.TileThickness != .30f)
                    throw new InvalidDataException("Lumi-Lai source chart, terrain, route or stage settings changed.");

                var map = JsonUtility.FromJson<Beatmap>(stage.Chart.text);
                VerifyTiming(map, report);
                EarlyIslandRides.VerifyPublishedLumiLai(stage, generated.ChartJson);
                report.chartReproducedWithRides = true;
                VerifyElevation(stage, map, generated.ElevationJson, report);

                // This gate reads the actual imported triangles and the bound chart/profile.
                IslandTerrainClearanceDiagnostics.RunBaseline();
                var clearance = JsonUtility.FromJson<IslandTerrainClearanceDiagnostics.Report>(
                    File.ReadAllText(IslandTerrainClearanceDiagnostics.Folder + "/terrain-clearance-baseline.json"));
                report.minTileClearance = clearance.minTileClearance;
                report.minCorridorClearance = clearance.minCorridorClearance;
                if (!clearance.passed) throw new InvalidDataException("Published Lumi-Lai terrain clearance failed.");
                report.terrainClearance = true;
                if (!report.profileReproduced)
                {
                    if (report.regeneratedElevationSha256 != KnownRebuild)
                        throw new InvalidDataException("An unreviewed difference appeared in the regenerated Lumi-Lai elevation.");
                    Debug.LogWarning($"LUMI_LAI_PROFILE_DRIFT: saved {report.storedKeys} keys, regenerated {report.rebuiltKeys}. " +
                        "The approved profile passed independent checks. Regeneration is not byte-identical.");
                }
                report.passed = true;
                return report;
            }
            catch (Exception ex) { report.error = ex.Message; throw; }
            finally
            {
                Directory.CreateDirectory(IslandPilotJobs.ReviewPath);
                File.WriteAllText(Path.Combine(IslandPilotJobs.ReviewPath, "lumi-lai-published-checks.json"), JsonUtility.ToJson(report, true));
            }
        }

        static void VerifyTiming(Beatmap map, Report report)
        {
            var clip = LumiLaiChartAuthoring.LoadSource();
            var source = JsonUtility.FromJson<Beatmap>(File.ReadAllText(LumiLaiChartAuthoring.BaseChartPath));
            report.events = map.events.Length;
            report.rides = map.segments.Count(s => s.kind == "Follow");
            report.holds = map.segments.Count(s => s.kind == "Hold");
            report.movingRounds = map.elements.Count(e => e.updateType == 3);
            if (report.events != 228 || report.rides != 3 || report.holds != 18 ||
                map.audio.rawSha256 != LumiLaiChartAuthoring.SourceSha256 || map.sampleRate != clip.frequency ||
                map.delayTime != source.delayTime || map.forwardSpeed != source.forwardSpeed ||
                !map.events.Select(e => (e.index, e.command, e.mStartSample, e.mEndSample)).SequenceEqual(
                    source.events.Select(e => (e.index, e.command, e.mStartSample, e.mEndSample))))
                throw new InvalidDataException("The 228 Lumi-Lai events or the approved musical clock changed.");

            // Hold entries already count as one contact. Include their later
            // ticks, each ride marker and the finish, excluding only Start.
            var samples = map.elements.Skip(1).SelectMany(e =>
                new[] { e.audioTime }.Concat(e.holdTicks.Skip(1).Select(t => t.audioTime)))
                .Select(time => (int)Math.Round(time * map.sampleRate));
            if (!samples.SequenceEqual(map.events.Select(e => e.mStartSample)))
                throw new InvalidDataException("Published contacts differ from the original sample positions.");
        }

        static void VerifyElevation(IslandStageDefinition stage, Beatmap map, string rebuilt, Report report)
        {
            var saved = JsonUtility.FromJson<IslandElevationProfile.Document>(stage.ElevationJson.text);
            var profile = new IslandElevationProfile(saved.length, saved.closed, saved.keys);
            var calculated = JsonUtility.FromJson<IslandElevationProfile.Document>(rebuilt);
            var byDistance = calculated.keys.ToDictionary(k => k.distance, k => k.height);
            report.profileReproduced = stage.ElevationJson.text == rebuilt;
            report.storedKeys = saved.keys.Length;
            report.rebuiltKeys = calculated.keys.Length;
            foreach (var key in saved.keys)
            {
                if (!byDistance.TryGetValue(key.distance, out float height)) continue;
                report.commonDistances++;
                float delta = Math.Abs(height - key.height);
                if (delta > 0) report.changedHeights++;
                if (delta <= report.maxAbsoluteHeightDeltaAtCommonDistances) continue;
                report.maxAbsoluteHeightDeltaAtCommonDistances = delta;
                report.distanceAtMaximum = key.distance;
            }

            var source = IslandElevationProfile.FromJson(File.ReadAllText(BaseProfile));
            if (!profile.Closed || profile.Length != source.Length || report.storedKeys != 8111)
                throw new InvalidDataException("Published Lumi-Lai elevation does not match the closed route.");
            void CheckGrade(double distance)
            {
                report.maxProfileGrade = Math.Max(report.maxProfileGrade, Math.Abs(profile.Grade(distance)));
                if (profile.Evaluate(distance) < source.Evaluate(distance) - .001f)
                    throw new InvalidDataException("Published elevation falls below the route at " + distance);
            }
            for (double s = 0; s < profile.Length; s += .025) CheckGrade(s);
            for (int i = 1; i < saved.keys.Length; ++i)
            {
                double a = saved.keys[i - 1].distance, b = saved.keys[i].distance;
                for (int q = 0; q <= 4; ++q) CheckGrade(a + (b - a) * q / 4);
            }

            // Only solid Hold bodies are straight. The later Follow rides are
            // moving discs, checked by the swept footprint audit in Prepare.
            foreach (var hold in map.segments.Where(s => s.kind == "Hold"))
            {
                double a = stage.StartDistance + (double)hold.z * stage.DistanceScale - .67;
                double b = stage.StartDistance + (double)hold.endZ * stage.DistanceScale + .67;
                double start = profile.Evaluate(a), end = profile.Evaluate(b);
                float low = float.MaxValue, high = float.MinValue;
                int count = Math.Max(2, (int)Math.Ceiling((b - a) / .05));
                for (int j = 0; j <= count; ++j)
                {
                    double t = (double)j / count, distance = a + (b - a) * t;
                    float grade = profile.Grade(distance);
                    low = Math.Min(low, grade); high = Math.Max(high, grade);
                    report.maxHoldChordError = Math.Max(report.maxHoldChordError,
                        (float)Math.Abs(profile.Evaluate(distance) - (start + (end - start) * t)));
                }
                report.maxHoldGradeVariation = Math.Max(report.maxHoldGradeVariation, high - low);
            }
            if (report.maxProfileGrade > .75f || report.maxHoldChordError > .0002f || report.maxHoldGradeVariation > .002f)
                throw new InvalidDataException("The saved profile exceeds the generator's slope or straight Hold limits.");
        }

        static string Digest(string path)
        {
            using var sha = SHA256.Create();
            using var file = File.OpenRead(path);
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
        }
    }
}
