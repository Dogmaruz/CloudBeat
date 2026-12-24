using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CloudBeat.Game.Editor
{
    // Chart-space contacts only. IslandStagePresentation draws the matching
    // ceramic surfaces and stars in curved, world-space coordinates.
    internal static class CloudContactFactory
    {
        internal static GameObject Create(string key)
        {
            var root = new GameObject(key);
            try
            {
                if (key != "Environment1" && key != "MidShotItem")
                    root.layer = LayerMask.NameToLayer("Tile");

                switch (key)
                {
                    case "Jump1":
                    case "Jump2":
                        root.tag = "Jump";
                        Box(root, Vector3.one * 1.3f, Vector3.down * .65f);
                        break;
                    case "Hold":
                        // IslandRun stretches the body at spawn. The takeoff
                        // zone moves to the last beat and keeps its own size.
                        var footprint = new Vector3(1.4f, 1, 1);
                        Box(root, footprint, Vector3.down * .33f);
                        Box(Child(root, "Jump", root.layer), footprint, Vector3.zero);
                        break;
                    case "Hold_Light":
                        Box(root, new Vector3(1, 1, .01f), Vector3.down * .33f);
                        Child(root, "Point").transform.localPosition = Vector3.up * .025f;
                        break;
                    case "Follow":
                        Box(root, new Vector3(1.3f, 1, 1.6f), new Vector3(0, -.44f, -.0053037405f));
                        break;
                    case "FollowMid":
                        root.AddComponent<SphereCollider>().radius = .5f;
                        Child(root, "Sphere", root.layer);
                        break;
                    case "FollowEnd":
                        Box(root, new Vector3(4, 1, 1), Vector3.zero);
                        break;
                    case "MidShotItem":
                        // Timing cue only. Adding a surface here would grant a landing.
                        break;
                    case "EndPlatform1":
                        Finish(root);
                        break;
                    case "Environment1":
                        View(root);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown Cloud Beat contact.");
                }
                return root;
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(root);
                throw;
            }
        }

        private static GameObject Child(GameObject parent, string name, int layer = 0)
        {
            var child = new GameObject(name) { layer = layer };
            child.transform.SetParent(parent.transform, false);
            return child;
        }

        private static void Box(GameObject target, Vector3 size, Vector3 center, bool trigger = false)
        {
            var box = target.AddComponent<BoxCollider>();
            box.size = size;
            box.center = center;
            box.isTrigger = trigger;
        }

        private static void Finish(GameObject root)
        {
            // Stay clear of the player until the chart places the finish.
            root.transform.position = Vector3.right * 1000;
            Box(root, new Vector3(4, 1, 20), new Vector3(0, -.5f, 9));
            var ground = Child(root, "floor");
            ground.transform.localPosition = Vector3.down * .5f;
            Box(ground, new Vector3(4, 1, 50), Vector3.forward * 25);

            var gate = Child(root, "FinalTile01", LayerMask.NameToLayer("Trigger"));
            gate.transform.localPosition = Vector3.forward * 28.88f;
            gate.transform.localScale = new Vector3(1.35f, 1, 1);
            Box(gate, new Vector3(8.58f, 7.63f, 1), Vector3.zero, true);

            int pickupLayer = LayerMask.NameToLayer("Pickable");
            for (int row = 0; row < 20; row++)
            for (int lane = -1; lane <= 1; lane++)
            {
                var pickup = Child(root, $"Pickable {row + 1:D2}-{lane + 2}", pickupLayer);
                pickup.transform.localPosition = new Vector3(lane * 1.05f, -.09f, 2 + row * 1.25f);
                Box(pickup, new Vector3(.5f, 1, .5f), Vector3.up * .3f, true);
                Child(pickup, "Art").transform.localPosition = Vector3.up * .1f;
            }
        }

        private static void View(GameObject root)
        {
            var eye = Child(root, "Main Camera");
            eye.tag = "MainCamera";
            eye.transform.localPosition = new Vector3(0, 3.85f, -7.9f);
            eye.transform.localRotation = Quaternion.Euler(20, 0, 0);
            var camera = eye.AddComponent<Camera>();
            camera.nearClipPlane = .03f;
            camera.farClipPlane = 50;
            camera.fieldOfView = 45;
            camera.depth = -1;
            camera.cullingMask = LayerMask.GetMask("Default", "TransparentFX", "Ignore Raycast",
                "Water", "Ball", "Enemy", "Pickable", "Tile", "SubBall", "Trigger", "Tranlucent");
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.74698377f, .08962262f, 1, 0);
            camera.allowHDR = true;
            camera.allowMSAA = true;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            eye.AddComponent<AudioListener>();
        }
    }
}
