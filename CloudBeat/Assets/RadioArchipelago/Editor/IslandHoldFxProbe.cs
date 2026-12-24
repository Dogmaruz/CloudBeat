using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CloudBeat.Game;
using RadioArchipelago.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RadioArchipelago.Editor
{
    /// <summary>One-shot view-only isolation of native Hold meshes and flashes.</summary>
    [InitializeOnLoad]
    public static class IslandHoldFxProbe
    {
        private const string Armed = "RadioArchipelago.HoldFxProbe.Armed";
        private static readonly string Folder = Path.Combine("Library", "IslandPilotReview", "hold-fx-probe");
        [Serializable] private sealed class Snapshot
        {
            public float chartTime, holdProgress;
            public string source, notes;
            public Entry[] renderers;
        }
        [Serializable] private sealed class Entry
        {
            public string name, type, material, shader, mesh;
            public bool enabled;
            public int particles;
            public Vector3 boundsCenter, boundsSize, localScale, particleSize;
        }

        static IslandHoldFxProbe() { EditorApplication.update -= Tick; EditorApplication.update += Tick; }
        public static void Begin()
        {
            if (!EditorApplication.isPlaying) RunChecks();
            SessionState.SetBool(Armed, true); Debug.Log("HOLD_FX_PROBE_ARMED: first active Hold will be isolated once.");
        }

        public static void RunChecks() { CheckCollectibleMarker(); CheckHoldFlashSelection(); }

        private static void CheckHoldFlashSelection()
        {
            foreach(var key in new[] {"Hold","Hold_Light"})
            {
                var pad=Resources.Load<StageKit>("StageKit").Prefab(key);
                var chime=pad.transform.Find("Chime");
                if (!chime) throw new InvalidOperationException("Missing hold chime on "+key);
                int notes=0;
                foreach(var system in pad.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var renderer=system.GetComponent<ParticleSystemRenderer>();
                    if (!renderer || renderer.renderMode==ParticleSystemRenderMode.Mesh || !renderer.sharedMaterial)
                        throw new InvalidOperationException("Unexpected transverse mesh flash on "+key);
                    if (renderer.sharedMaterial.mainTexture?.name=="CloudBeatNotes") notes++;
                }
                if (notes==0) throw new InvalidOperationException("No musical note burst on "+key);
            }
            Debug.Log("HOLD_FLASH_SELECTION_PASS notes present, no transverse mesh emitters");
        }

        public static void CheckCollectibleMarker()
        {
            var prefab = Resources.Load<StageKit>("StageKit").Prefab("FollowMid");
            if (prefab == null) throw new InvalidOperationException("The native FollowMid fixture is missing.");
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var marker = instance.transform.Find("Sphere");
                if (marker == null) throw new InvalidOperationException("The native FollowMid Sphere fixture is missing.");
                PadEffects.Configure(instance, new PadNote { id = 5 }, null);
                var burst=instance.transform.Find("Chime/Grace").GetComponent<ParticleSystem>();
                if (!marker.gameObject.activeSelf || !marker.GetComponent<MeshRenderer>().enabled ||
                    marker.GetComponentInChildren<ParticleSystem>(true) || burst.isPlaying)
                    throw new InvalidOperationException("A checkpoint must show one pearl with no idle particles.");
                PadEffects.OnHit(instance, false, false, 1);
                if (marker.gameObject.activeSelf || !burst.isPlaying) throw new InvalidOperationException("Missing pickup or contact burst.");
                PadEffects.RestartLap(instance);
                if (!marker.gameObject.activeSelf || burst.isPlaying) throw new InvalidOperationException("Pickup did not reset for the next lap.");
                Directory.CreateDirectory(Folder);
                File.WriteAllText(Path.Combine(Folder, "marker-restart-checks.json"), "{\"passed\":true,\"idleParticles\":0,\"hiddenOnHit\":true,\"burstOnHit\":true,\"restoredOnLap\":true}");
                Debug.Log("FOLLOW_MARKER_RESTART_PASS single pearl, note on contact, reset on next lap");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(Armed, false) || !EditorApplication.isPlaying || EditorApplication.isPaused) return;
            var game = UnityEngine.Object.FindAnyObjectByType<IslandRun>();
            if (game == null || game.Phase != RunPhase.Playing || game.Support == null ||
                (game.Support.element.id != 2 && game.Support.element.id != 3)) return;
            var hold = game.Support;
            float end = hold.segment != null ? hold.segment.endZ : hold.initialZ + hold.element.mfendPos;
            float progress = Mathf.InverseLerp(hold.initialZ, end, game.Actor.position.z);
            if (progress < .18f || progress > .65f) return;
            SessionState.SetBool(Armed, false);
            try { Capture(game, progress); }
            catch (Exception error) { Debug.LogError("HOLD_FX_PROBE_FAILED: " + error); }
        }

        private static void Capture(IslandRun game, float progress)
        {
            var projection = game.IslandStage.ParticleProjection;
            var renderers = projection.GetComponentsInChildren<Renderer>(true);
            var enabled = new bool[renderers.Length]; var entries = new List<Entry>();
            for (int i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i]; enabled[i] = renderer.enabled;
                if (!renderer.gameObject.activeInHierarchy || !renderer.enabled) continue;
                var entry = new Entry { name = renderer.name, type = renderer.GetType().Name, enabled = renderer.enabled,
                    material = renderer.sharedMaterial != null ? renderer.sharedMaterial.name : "",
                    shader = renderer.sharedMaterial != null && renderer.sharedMaterial.shader != null ? renderer.sharedMaterial.shader.name : "",
                    boundsCenter = renderer.bounds.center, boundsSize = renderer.bounds.size, localScale = renderer.transform.lossyScale };
                if (renderer is ParticleSystemRenderer particles)
                {
                    entry.mesh = particles.mesh != null ? particles.mesh.name : "";
                    var system = particles.GetComponent<ParticleSystem>(); entry.particles = system.particleCount;
                    var buffer = new ParticleSystem.Particle[Mathf.Max(1, system.particleCount)];
                    if (system.GetParticles(buffer) > 0) entry.particleSize = buffer[0].GetCurrentSize3D(system);
                }
                else
                {
                    var filter = renderer.GetComponent<MeshFilter>(); entry.mesh = filter != null && filter.sharedMesh != null ? filter.sharedMesh.name : "";
                }
                entries.Add(entry);
            }
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "snapshot.json"), JsonUtility.ToJson(new Snapshot { chartTime = (float)game.GameTime,
                holdProgress = progress, source = game.Support.name, renderers = entries.ToArray(),
                notes = "View-only render isolation. No colliders, source animation, particles, music or chart time are changed. Readback can stall the Editor; do not use this diagnostic pass as a performance run." }, true));
            try
            {
                Render(game.IslandStage.Camera, "all");
                Isolate(renderers, enabled, r => r is ParticleSystemRenderer && (r.name.EndsWith(" Light1", StringComparison.Ordinal) || r.name.EndsWith(" Light2", StringComparison.Ordinal)));
                Render(game.IslandStage.Camera, "without-light-flashes");
                Isolate(renderers, enabled, r => r is ParticleSystemRenderer);
                Render(game.IslandStage.Camera, "without-particles");
                Isolate(renderers, enabled, r => r is MeshRenderer && r.name.EndsWith(" Hold_Light", StringComparison.Ordinal));
                Render(game.IslandStage.Camera, "without-hold-band");
                Isolate(renderers, enabled, r => r is MeshRenderer && r.name.EndsWith(" Hold_Line", StringComparison.Ordinal));
                Render(game.IslandStage.Camera, "without-center-line");
            }
            finally { for (int i = 0; i < renderers.Length; i++) if (renderers[i] != null) renderers[i].enabled = enabled[i]; }
            Debug.Log("HOLD_FX_PROBE_CAPTURED " + Path.GetFullPath(Folder));
        }

        private static void Isolate(Renderer[] renderers, bool[] enabled, Func<Renderer, bool> excluded)
        { for (int i = 0; i < renderers.Length; i++) if (renderers[i] != null) renderers[i].enabled = enabled[i] && !excluded(renderers[i]); }

        private static void Render(Camera camera, string label)
        {
            var target = RenderTexture.GetTemporary(540, 960, 24, RenderTextureFormat.ARGB32);
            var oldActive = RenderTexture.active;
            var image = new Texture2D(540, 960, TextureFormat.RGB24, false);
            try
            {
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture.active = target; image.ReadPixels(new Rect(0, 0, 540, 960), 0, 0); image.Apply();
                File.WriteAllBytes(Path.Combine(Folder, label + ".png"), image.EncodeToPNG());
            }
            finally { RenderTexture.active = oldActive; RenderTexture.ReleaseTemporary(target); UnityEngine.Object.DestroyImmediate(image); }
        }
    }
}
