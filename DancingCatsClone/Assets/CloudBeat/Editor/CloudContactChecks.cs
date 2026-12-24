using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RadioArchipelago.Editor;
using RadioArchipelago.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CloudBeat.Game.Editor
{
    // Chart-space contract, independent of renderer hierarchy, object IDs and decorative assets.
    public static class CloudContactChecks
    {
        const string Folder = "Library/CloudBeat/ContactsV3";
        const string Baseline = Folder + "/before.json";

        [Serializable]
        sealed class Snapshot
        {
            public int templates, colliders, finishPickups, islands, events, holds, movingPads, rides, rideStars;
            public List<string> contacts = new List<string>();
            public List<string> charts = new List<string>();
            public List<float> spans = new List<float>();
            public List<float> heights = new List<float>();
            public List<float> shape = new List<float>();
            public List<float> lateral = new List<float>();
        }

        [Serializable]
        sealed class Result
        {
            public bool passed;
            public bool identicalContacts;
            public int comparedSpans, samples;
            public float largestHeightChange, largestArcChange;
            public float largestLateralChange, largestImpactError;
            public string[] removed, added;
        }

        // Quantize the physical coordinates, not the source transform components.
        static int Units(float x) => Mathf.RoundToInt(x * 10000);
        static string V(Vector3 v) => $"({Units(v.x)},{Units(v.y)},{Units(v.z)})";
        static string Digest(string data) => Hash128.Compute(data).ToString();

        static string Shape(Collider c, Transform root)
        {
            Transform t = c.transform;
            bool active = c.enabled;
            for (var p = t; p != null && p != root; p = p.parent) active &= p.gameObject.activeSelf;
            string state = $"active={active} trigger={c.isTrigger} layer={c.gameObject.layer}";
            if (c is BoxCollider box)
                return $"{state} box {V(t.TransformPoint(box.center)-root.position)} axes " +
                    $"{V(t.TransformVector(Vector3.right*box.size.x))} {V(t.TransformVector(Vector3.up*box.size.y))} " +
                    V(t.TransformVector(Vector3.forward*box.size.z));
            if (c is SphereCollider sphere)
                return $"{state} sphere {V(t.TransformPoint(sphere.center)-root.position)} radius {Units(sphere.radius*t.lossyScale.MaxComponent())}";
            throw new InvalidDataException("Unexpected hit shape " + c.GetType().Name);
        }

        static float MaxComponent(this Vector3 v) => Mathf.Max(Mathf.Abs(v.x), Mathf.Max(Mathf.Abs(v.y), Mathf.Abs(v.z)));

        static void SampleStage(Snapshot snapshot, IslandStageDefinition stage, GameObject hold, RhythmPad probe)
        {
            var chart = JsonUtility.FromJson<Beatmap>(stage.Chart.text);
            var phrases = chart.segments.GroupBy(p => p.sourceIndex).ToDictionary(g => g.Key, g => g.First());
            var poses = new StringBuilder();
            int ride = 0;
            foreach (var e in chart.elements.OrderBy(n => n.pos.z).ThenBy(n => n.sourceIndex))
            {
                if (e.updateType == 1 || e.updateType == 3)
                {
                    probe.element = e;
                    probe.initialX = e.pos.x;
                    probe.initialZ = e.pos.z;
                    probe.transform.position = e.pos;
                    foreach (float ahead in new[] { 12f, 4f, .5f, 0f, -.5f })
                    {
                        probe.Tick(e.pos.z - ahead);
                        // Compare the approach separately from the immutable
                        // landing target. Y and Z may never drift.
                        Vector3 at=probe.transform.position;
                        if(e.updateType==3)
                        {
                            snapshot.lateral.Add(at.x);
                            if(ahead!=0) at.x=0;
                        }
                        poses.Append(V(at));
                    }
                    poses.Append(V(probe.ContactPosition));
                    snapshot.movingPads++;
                }
                if (e.id == 2 || e.id == 3)
                {
                    var span = phrases[e.sourceIndex];
                    hold.transform.position = e.pos;
                    var body = hold.GetComponent<BoxCollider>();
                    float length = span.endZ - span.z;
                    var size = body.size;
                    var center = body.center;
                    size.z = length + 1.2f;
                    center.z = length * .5f;
                    body.size = size;
                    body.center = center;
                    PadEffects.Configure(hold, e, span);
                    var exit = hold.transform.Find("Jump");
                    poses.Append(Shape(body, hold.transform)).Append(Shape(exit.GetComponent<Collider>(), hold.transform));
                    snapshot.holds++;
                }
                if (e.id == 4 && e.updateType == 2 && phrases.TryGetValue(e.sourceIndex, out var path) && path.path?.Length >= 2)
                {
                    var stars = new IslandGlideStars(path, ride++);
                    snapshot.rides++;
                    for (int i = 0; i < stars.Count; i++)
                    {
                        var target = stars[i];
                        poses.Append(V(new Vector3(target.x, 0, target.z)));
                        snapshot.rideStars++;
                    }
                }
                float height = JumpPhysics.HeightForDistance(e.jumpDistance);
                // Contact and missed-landing invariants are exact. Compare interior
                // positions numerically so changes to the flight shape are measurable.
                poses.Append(Units(JumpPhysics.JumpY(e.pos.y,height,0))).Append(',')
                    .Append(Units(JumpPhysics.JumpY(e.pos.y,height,1))).Append(',')
                    .Append(Units(JumpPhysics.JumpY(0,1,1.125f))).Append(',');
                if (e.jumpDistance>0 && !snapshot.spans.Contains(e.jumpDistance))
                {
                    snapshot.spans.Add(e.jumpDistance);
                    snapshot.heights.Add(height);
                }
            }
            snapshot.events += chart.events.Length;
            snapshot.islands++;
            var score = Resources.Load<TextAsset>("CustomData/Maps/" + stage.SongId + ".timeline");
            string spatial = V(new Vector3(stage.StartDistance, stage.DistanceScale, stage.LateralScale)) +
                V(new Vector3(stage.TileElevation, stage.TileThickness, stage.JumpHeightScale));
            snapshot.charts.Add($"{stage.SongId} events={chart.events.Length} stage={Digest(stage.Chart.text)} " +
                $"score={Digest(score.text)} route={Digest(stage.RouteJson.text)} height={Digest(stage.ElevationJson?.text ?? "")} " +
                $"scale={spatial} sampled={Digest(poses.ToString())}");
        }

        static Snapshot Measure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Run in Edit Mode.");
            var kit = Resources.Load<StageKit>("StageKit");
            var data = new Snapshot();
            for(int i=0;i<=256;i++) data.shape.Add(JumpPhysics.JumpY(0,1,i/256f));
            foreach (var entry in kit.prefabs)
            {
                var root = entry.asset.transform;
                data.templates++;
                foreach (var c in root.GetComponentsInChildren<Collider>(true))
                {
                    bool pickup = c.name.StartsWith("Pickable", StringComparison.Ordinal);
                    if (pickup) data.finishPickups++;
                    string role = c.transform == root ? "root" : pickup ? "pickup" :
                        c.name == "FinalTile01" ? "finish" : c.name == "Jump" ? "exit" : "other";
                    data.contacts.Add($"{entry.name} {role} {Shape(c, root)}");
                    data.colliders++;
                }
            }
            data.contacts.Sort(StringComparer.Ordinal);
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject Spawn(string key) => (GameObject)PrefabUtility.InstantiatePrefab(
                    kit.prefabs.Single(p => p.name == key).asset, preview);
                var hold = Spawn("Hold");
                var probe = Spawn("Jump1").AddComponent<RhythmPad>();
                foreach (string path in IslandFinishPresentationChecks.Stages)
                    SampleStage(data, AssetDatabase.LoadAssetAtPath<IslandStageDefinition>(path), hold, probe);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
            if (data.templates != 10 || data.islands != 11 || data.finishPickups != 60 ||
                data.events == 0 || data.holds == 0 || data.movingPads == 0 || data.rideStars == 0)
                throw new InvalidDataException("Incomplete physics coverage " + JsonUtility.ToJson(data));
            return data;
        }

        public static void Capture()
        {
            Directory.CreateDirectory(Folder);
            if (File.Exists(Baseline)) throw new IOException("Preserve or archive the previous baseline before re-capturing.");
            var snapshot = Measure();
            File.WriteAllText(Baseline, JsonUtility.ToJson(snapshot, true));
            Debug.Log($"Cloud contacts captured: {snapshot.colliders} colliders, {snapshot.events} chart events.");
        }

        public static void Compare()
        {
            var before = JsonUtility.FromJson<Snapshot>(File.ReadAllText(Baseline));
            var after = Measure();
            File.WriteAllText(Folder + "/after.json", JsonUtility.ToJson(after, true));
            var a = before.contacts.Concat(before.charts);
            var b = after.contacts.Concat(after.charts);
            var result = new Result {
                identicalContacts = a.SequenceEqual(b) && before.spans.SequenceEqual(after.spans),
                removed = a.Except(b).ToArray(), added = b.Except(a).ToArray()
            };
            if (result.identicalContacts && before.shape.Count==257 && after.shape.Count==257)
            {
                for(int n=0;n<before.spans.Count;n++)
                {
                    result.comparedSpans++;
                    result.largestHeightChange=Mathf.Max(result.largestHeightChange, Mathf.Abs(before.heights[n]-after.heights[n]));
                    for(int i=0;i<before.shape.Count;i++)
                    {
                        float y=JumpPhysics.JumpY(0,after.heights[n],i/256f);
                        result.largestArcChange=Mathf.Max(result.largestArcChange,Mathf.Abs(before.heights[n]*before.shape[i]-y));
                        result.samples++;
                    }
                }
                if (before.lateral.Count!=after.lateral.Count || after.lateral.Count==0)
                    throw new InvalidDataException("Incomplete lateral coverage.");
                for(int i=0;i<before.lateral.Count;i++)
                {
                    float difference=Mathf.Abs(after.lateral[i]-before.lateral[i]);
                    result.largestLateralChange=Mathf.Max(result.largestLateralChange,difference);
                    if(i%5==3)result.largestImpactError=Mathf.Max(result.largestImpactError,difference);
                }
                result.passed=result.comparedSpans>0 && result.largestHeightChange<=.025f && result.largestArcChange<=.05f
                    && result.largestImpactError<.00001f && result.largestLateralChange<.12f;
            }
            File.WriteAllText(Folder + "/comparison.json", JsonUtility.ToJson(result, true));
            if (!result.passed) throw new InvalidDataException("Contact drift. See " + Folder + "/comparison.json");
            Debug.Log($"Cloud contacts PASS: {after.colliders} colliders, {after.events} chart events, {after.islands} islands.");
        }
    }
}
