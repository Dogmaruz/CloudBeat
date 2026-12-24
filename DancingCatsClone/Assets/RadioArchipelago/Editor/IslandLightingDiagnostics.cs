using System;
using System.IO;
using System.Linq;
using RadioArchipelago.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CloudBeat.Game.Editor
{
    [InitializeOnLoad]
    public static class IslandLightingDiagnostics
    {
        [Serializable] private class LightRecord
        { public string name, type; public bool enabled; public float intensity; public uint layers; public Vector3 position, direction; }
        [Serializable] private class RuntimeReport
        { public bool sunEnabled, lightLayers; public string sun, pipeline; public LightRecord[] lights; public uint[] worldLayers; }
        private static bool captured;
        static IslandLightingDiagnostics()
        {
            EditorApplication.playModeStateChanged += mode => { if (mode == PlayModeStateChange.EnteredPlayMode) captured = false; };
            EditorApplication.update += CaptureRuntime;
        }

        private static void CaptureRuntime()
        {
            if (captured || !EditorApplication.isPlaying || Time.frameCount < 20) return;
            var stage = UnityEngine.Object.FindAnyObjectByType<IslandStagePresentation>();
            if (stage == null || stage.Route == null) return;
            var report = new RuntimeReport
            {
                sun = RenderSettings.sun != null ? RenderSettings.sun.name : "none",
                sunEnabled = RenderSettings.sun != null && RenderSettings.sun.enabled && RenderSettings.sun.gameObject.activeInHierarchy,
                lightLayers = Shader.IsKeywordEnabled("_LIGHT_LAYERS"),
                pipeline = GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.name : "none",
                lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Select(l => new LightRecord
                { name = l.name, type = l.type.ToString(), enabled = l.enabled, intensity = l.intensity, layers = (uint)l.renderingLayerMask, position = l.transform.position, direction = -l.transform.forward }).ToArray(),
                worldLayers = stage.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.renderingLayerMask).Distinct().ToArray()
            };
            Directory.CreateDirectory(IslandPilotJobs.ReviewPath);
            File.WriteAllText(Path.Combine(IslandPilotJobs.ReviewPath, "lighting-runtime.json"), JsonUtility.ToJson(report, true)); captured = true;
        }
    }
}
