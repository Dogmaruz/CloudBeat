using System;
using System.Collections.Generic;
using System.IO;
using CloudBeat.Game;
using RadioArchipelago.World;
using UnityEditor;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    public static class IslandFinishPresentationChecks
    {
        public const string Folder = "Library/RadioArchipelago/FinishMeadow";
        internal static readonly string[] Stages = {
            IslandAbyssJobs.DefinitionPath, CoralOasisIslandJobs.DefinitionPath,
            MoonResonanceIslandJobs.DefinitionPath, AmberWindsIslandJobs.DefinitionPath,
            FirebloomIslandJobs.DefinitionPath, SingingCliffsJobs.DefinitionPath, DrumValleyJobs.DefinitionPath,
            FinaleIslandJobs.DefinitionPath("StarGrove"), FinaleIslandJobs.DefinitionPath("SnowChimes"),
            FinaleIslandJobs.DefinitionPath("SunHarbor"), FinaleIslandJobs.DefinitionPath("CloudRegatta") };
        private static readonly float[] GroundLevels = { -.70f, 1.60f, 1.35f, 1.35f, 26.82f, 1.60f, 4f, 4f, 4f, 4f, 4f };
        [Serializable] private sealed class RouteData { public Vector3[] points; }
        [Serializable] private sealed class Candidate
        {
            public string song;
            public float groundHeight, maximumPenetration = float.NegativeInfinity;
            public int samples, obstructed, terrainObstructions, bodyRayObstructions, flightBodyRayObstructions;
            public Vector3 landing, end;
            public string worstMesh, worstMaterial;
        }
        [Serializable] private sealed class SurveyReport
        {
            public string scope = "Imported opaque solids and structures along the curved Emerald finish through the reward path and final trigger.";
            public List<Candidate> candidates = new List<Candidate>();
        }
        internal static IslandGroundFinishPath ReadPath(IslandStageDefinition definition, out IslandRoute route, out PadNote last)
        {
            route = new IslandRoute(JsonUtility.FromJson<RouteData>(definition.RouteJson.text).points,
                IslandElevationProfile.FromJson(definition.ElevationJson.text));
            var map = JsonUtility.FromJson<Beatmap>(definition.Chart.text);
            last = null;
            foreach (var element in map.elements) if (element.kind == "FinishJump") last = element;
            if (last == null) throw new InvalidOperationException("Missing genuine finish jump.");
            float landingZ = last.pos.z + last.jumpDistance;
            // SpawnPads adds the end platform at +5. The final collider reaches
            // beyond the last pickup. Keep its extra two units of ground reserve.
            Require(Mathf.Abs(last.jumpDistance - 5) < .001f, "The finish jump must reach the native end platform.");
            var platform = Resources.Load<StageKit>("StageKit").Prefab("EndPlatform1");
            Require(platform, "Missing end platform prefab.");
            var trigger = platform.transform.Find("FinalTile01");
            Require(trigger && trigger.GetComponent<Collider>(), "Missing end platform trigger.");
            float endZ = landingZ + Mathf.Max(29, trigger.localPosition.z + 2);
            return new IslandGroundFinishPath(route, definition.StartDistance, definition.DistanceScale,
                definition.TileElevation, last.pos.z, landingZ, endZ, definition.FinishTheme);
        }

        public static void Survey()
        {
            var definition = AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(IslandAbyssJobs.DefinitionPath);
            var path = ReadPath(definition, out _, out var last);
            float landingZ = path.LandingChartZ;
            var index = new IslandTerrainClearanceDiagnostics.HeightIndex(definition.Prefab,
                new IslandTerrainClearanceDiagnostics.Report(), true);
            var report = new SurveyReport();
            var candidate = new Candidate { song = definition.SongId, groundHeight = path.GroundHeight,
                landing = path.LandingFrame.Position,
                end = path.Evaluate(definition.StartDistance + path.EndChartZ * definition.DistanceScale).Position };
            int stations = Mathf.CeilToInt(path.CoinRunLength / .5f);
            for (int station = 0; station <= stations; station++)
            {
                float z = Mathf.Lerp(landingZ, path.EndChartZ, station / (float)stations);
                var frame = path.Evaluate(definition.StartDistance + z * definition.DistanceScale);
                float previousZ = Mathf.Lerp(landingZ, path.EndChartZ, (station - 1f) / stations);
                var previous = path.Evaluate(definition.StartDistance + previousZ * definition.DistanceScale);
                for (float x = -3.4f; x <= 3.401f; x += .4f)
                {
                    candidate.samples++;
                    var world = frame.Position + frame.Right * x;
                    if (index.TryHeight(world, false, out float terrainHeight, out _, out _) && terrainHeight > path.GroundHeight + .02f)
                        candidate.terrainObstructions++;
                    var floorPoint = world; floorPoint.y = path.GroundHeight + .1f;
                    if (index.TryRayHit(floorPoint, floorPoint + Vector3.up * 3.1f, out _, out _, out _)) candidate.bodyRayObstructions++;
                    if (z > landingZ)
                        for (float rayHeight = .3f; rayHeight <= 3.1f; rayHeight += .4f)
                        {
                            var from = previous.Position + previous.Right * x;
                            from.y = path.GroundHeight + rayHeight;
                            var to = floorPoint; to.y = from.y;
                            if (index.TryRayHit(from, to, out _, out _, out _)) candidate.bodyRayObstructions++;
                        }
                    if (!index.TryHeight(world, true, out float height, out string material, out string mesh)) continue;
                    float penetration = height - path.GroundHeight;
                    if (penetration > .02f) candidate.obstructed++;
                    if (penetration > candidate.maximumPenetration)
                    { candidate.maximumPenetration = penetration; candidate.worstMesh = mesh; candidate.worstMaterial = material; }
                }
            }
            for (int station = 1; station < 64; station++)
            {
                float progress = station / 64f, chartZ = Mathf.Lerp(last.pos.z, landingZ, progress);
                var frame = path.Evaluate(definition.StartDistance + chartZ * definition.DistanceScale);
                float feet = path.FlightSurfaceY(last.pos, last.jumpDistance, chartZ) +
                    JumpPhysics.JumpY(last.pos.y, IslandGroundFinishPath.StepHeight, progress) - .1f;
                for (float x = -2.7f; x <= 2.701f; x += .54f)
                {
                    var world = frame.Position + frame.Right * x; world.y = feet;
                    if (index.TryRayHit(world, world + Vector3.up * 3.2f, out _, out _, out _)) candidate.flightBodyRayObstructions++;
                }
            }
            report.candidates.Add(candidate);
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Folder + "/finish-route-survey.json", JsonUtility.ToJson(report, true));
        }

        public static void RunChecks()
        {
            Survey();
            var report = JsonUtility.FromJson<SurveyReport>(File.ReadAllText(Folder + "/finish-route-survey.json"));
            var chosen = report.candidates[0];
            Require(chosen.samples > 0 && chosen.terrainObstructions == 0 &&
                chosen.bodyRayObstructions == 0 && chosen.flightBodyRayObstructions == 0,
                "Final reward corridor intersects the imported terrain or a physical structure.");
            for (int i = 0; i < Stages.Length; i++)
            {
                var stage = AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(Stages[i]);
                Require(stage && stage.EnableGroundFinish && stage.FinishTheme == (IslandFinishTheme)i,
                    "Unexpected finish definition at " + Stages[i]);
                CheckRoute(stage, GroundLevels[i]);
            }
            Debug.Log("RADIO_FINISH_PRESENTATION PASS: clear Emerald corridor, six grounded routes, continuous entry and landing.");
        }

        private static void CheckRoute(IslandStageDefinition stage, float ground)
        {
            var path = ReadPath(stage, out var route, out var jump);
            float takeoff = stage.StartDistance + path.TakeoffChartZ * stage.DistanceScale;
            float landing = stage.StartDistance + path.LandingChartZ * stage.DistanceScale;
            float end = stage.StartDistance + path.EndChartZ * stage.DistanceScale;
            Require(Mathf.Abs(path.GroundHeight - ground) < .001f &&
                Mathf.Abs(path.SurfaceY(path.TakeoffChartZ) - ground - .38f) < .001f &&
                Mathf.Abs(path.SurfaceY(path.LandingChartZ) - ground) < .001f,
                stage.SongId + " has an incorrect takeoff or landing height.");
            foreach (float seam in new[] { takeoff - 29, takeoff, landing })
            {
                var before = path.Evaluate(seam - .0001f);
                var after = path.Evaluate(seam + .0001f);
                Require(Vector3.Distance(before.Position, after.Position) < .001f &&
                    Vector3.Angle(before.Tangent, after.Tangent) < .1f,
                    stage.SongId + " has a discontinuity at " + seam);
            }
            for (int i = 0; i <= 1600; i++)
            {
                float distance = Mathf.Lerp(takeoff - 34, end, i / 1600f);
                float z = (distance - stage.StartDistance) / stage.DistanceScale;
                var frame = path.Evaluate(distance);
                var raw = route.Evaluate(distance);
                var delta = frame.Position - raw.Position;
                Require(delta.x * delta.x + delta.z * delta.z < .000001f &&
                    Vector3.Angle(frame.Tangent, raw.Tangent) < .05f,
                    stage.SongId + " left the authored route at " + distance);
                Require(path.CourierHoverOffset(z) == 0, stage.SongId + " retained a hover offset.");
                if (distance <= takeoff - 29)
                    Require(Mathf.Abs(delta.y) < .0001f, stage.SongId + " changed elevation before the approach.");
                else if (distance < takeoff)
                {
                    float original = raw.Position.y + stage.TileElevation;
                    float soil = stage.FinishTheme >= IslandFinishTheme.DrumValley ? raw.Position.y : ground;
                    float target = Mathf.SmoothStep(original, soil + .38f, (distance - takeoff + 29) / 29);
                    Require(Mathf.Abs(path.SurfaceY(z) - target) < .001f, stage.SongId + " has an uneven approach.");
                }
                else if (distance >= landing)
                    Require(Mathf.Abs(path.SurfaceY(z) - ground) < .001f, stage.SongId + " left the ground during collection.");
            }
            for (int i = 0; i <= 600; i++)
            {
                float t = i / 600f;
                float z = Mathf.Lerp(path.TakeoffChartZ, path.LandingChartZ, t);
                float chord = path.FlightSurfaceY(jump.pos, jump.jumpDistance, z);
                Require(Mathf.Abs(chord - Mathf.Lerp(ground + .38f, ground, t)) < .001f,
                    stage.SongId + " final flight does not join the last tile to ground level.");
            }
        }

        private static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }
    }
}
