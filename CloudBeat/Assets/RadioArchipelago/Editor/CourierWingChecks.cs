using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    // Measure both authored shoulders in the visual frame so that banking,
    // whole-body rotations and the imported bone axes cannot count as wingbeats.
    internal static class CourierWingChecks
    {
        const string Folder = "Library/RadioArchipelago/CourierWings";
        const int Size = 384;
        [Serializable] sealed class Report { public bool passed; public List<Sample> samples = new(); }
        [Serializable] sealed class Sample
        {
            public string hero, pack;
            public float duration, leftPeak, rightPeak, leftEnd, rightEnd;
            public int fps, leftStrokes, rightStrokes;
        }

        internal static void Run()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CourierCatalog>("Assets/RadioArchipelago/Content/CourierCatalog.asset");
            Directory.CreateDirectory(Folder);
            var report = new Report();
            var scene = EditorSceneManager.NewPreviewScene();
            var active = RenderTexture.active;
            var target = RenderTexture.GetTemporary(Size, Size, 24, RenderTextureFormat.ARGB32);
            var strip = new Texture2D(3 * Size, Size, TextureFormat.RGB24, false);
            try
            {
                var stage = new GameObject("Courier wingbeat preview");
                SceneManager.MoveGameObjectToScene(stage, scene);
                var camera = stage.AddComponent<Camera>();
                camera.enabled = false;
                camera.scene = scene;
                camera.targetTexture = target;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.80f, .90f, .98f);
                camera.orthographic = true;
                camera.orthographicSize = 2.0f;
                camera.transform.position = new Vector3(0, 3.2f, -8);
                camera.transform.LookAt(new Vector3(0, 1.61f, 0));
                void LightAt(float yaw, float strength)
                {
                    var node = new GameObject("Key");
                    node.transform.SetParent(stage.transform, false);
                    node.transform.rotation = Quaternion.Euler(32, yaw, 0);
                    var light = node.AddComponent<Light>();
                    light.type = LightType.Directional;
                    light.intensity = strength;
                }
                LightAt(-26, 1.6f);
                LightAt(145, 1.1f);
                foreach (var hero in catalog.entries)
                {
                    var actor = Object.Instantiate(hero.prefab);
                    SceneManager.MoveGameObjectToScene(actor, scene);
                    try
                    {
                        var gear = actor.GetComponent<CourierWardrobeRig>();
                        var pack = catalog.FindEquipment(hero.defaultBackpackId, CourierEquipmentKind.Backpack);
                        if (pack == null || CourierPrices.PackOwner(pack.id) != hero.id || CourierPrices.Price(pack.id) != 0)
                            throw new InvalidDataException(hero.id + " has no matching included pack.");
                        gear.Apply(pack, null, null);
                        if (!gear.Equipped(CourierEquipmentKind.Backpack).GetComponentInChildren<Renderer>())
                            throw new InvalidDataException(hero.id + " has no visible pack.");
                        gear.motion.ManualSimulation = true;
                        using var bake = new CourierPreviewSkinBake(actor);
                        void Capture(int column)
                        {
                            bake.Refresh();
                            camera.Render();
                            RenderTexture.active = target;
                            strip.ReadPixels(new Rect(0, 0, Size, Size), column * Size, 0, false);
                        }
                        Measure(report, hero, gear, .18f, 30, null);
                        Measure(report, hero, gear, .32f, 60, Capture);
                        Measure(report, hero, gear, .90f, 60, null);
                        strip.Apply(false);
                        File.WriteAllBytes(Path.Combine(Folder, hero.id + ".png"), strip.EncodeToPNG());
                    }
                    finally { Object.DestroyImmediate(actor); }
                }
                report.passed = true;
            }
            finally
            {
                RenderTexture.active = active;
                EditorSceneManager.ClosePreviewScene(scene);
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(strip);
                File.WriteAllText(Path.Combine(Folder, "report.json"), JsonUtility.ToJson(report, true));
            }
        }

        static void Measure(Report report, CourierDefinition hero, CourierWardrobeRig gear, float duration, int fps, Action<int> capture)
        {
            var result = new Sample { hero = hero.id, pack = hero.defaultBackpackId, duration = duration, fps = fps };
            report.samples.Add(result);
            var motion = gear.motion;
            motion.ResetMotion();
            motion.PlayJump(duration);
            var frame = gear.bodyRig.visualPivot;
            var arms = new[] { gear.bodyRig.leftArm, gear.bodyRig.rightArm };
            var markers = new Vector3[2];
            var signs = new float[2];
            var raised = new bool[2];
            for (int i = 0; i < 2; i++)
            {
                markers[i] = arms[i].InverseTransformDirection(frame.right);
                signs[i] = Mathf.Sign(frame.InverseTransformPoint(arms[i].position).x);
            }
            capture?.Invoke(0);
            int count = Mathf.CeilToInt(duration * fps);
            for (int n = 1; n <= count; n++)
            {
                motion.SetFlightProgress(Mathf.Min(n / (duration * fps), 1));
                motion.SimulateSprings(Mathf.Min(1f / fps, duration - (n - 1f) / fps));
                for (int i = 0; i < 2; i++)
                {
                    Vector3 direction = frame.InverseTransformDirection(arms[i].TransformDirection(markers[i]));
                    float angle = Mathf.Atan2(direction.y * signs[i], direction.x) * Mathf.Rad2Deg;
                    if (angle > 60 && !raised[i])
                    {
                        raised[i] = true;
                        if (i == 0) result.leftStrokes++; else result.rightStrokes++;
                    }
                    if (angle < 35) raised[i] = false;
                    if (i == 0) { result.leftPeak = Mathf.Max(angle, result.leftPeak); result.leftEnd = angle; }
                    else { result.rightPeak = Mathf.Max(angle, result.rightPeak); result.rightEnd = angle; }
                }
                if (n == count / 2) capture?.Invoke(1);
            }
            capture?.Invoke(2);
            if (result.leftStrokes < (duration > .7f ? 2 : 1) || result.leftStrokes != result.rightStrokes ||
                Mathf.Abs(result.leftPeak - result.rightPeak) > 2 || result.leftEnd > 22 || result.rightEnd > 22)
                throw new InvalidDataException("Incomplete wingbeat " + JsonUtility.ToJson(result));
        }
    }
}
