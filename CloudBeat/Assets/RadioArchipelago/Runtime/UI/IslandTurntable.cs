using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RadioArchipelago.UI
{
    /// <summary>Renders the menu models without cameras, scene lights or gameplay objects.</summary>
    public sealed class IslandTurntable : IDisposable
    {
        private const int Width = 640, Height = 480;
        private const float Pitch = 14f, Speed = 6f;
        private static readonly int ToClip = Shader.PropertyToID("_IslandToClip");
        private static readonly int ToView = Shader.PropertyToID("_IslandToView");
        private static readonly int Terrain = Shader.PropertyToID("_TerrainMap");
        private static readonly int Coverage = Shader.PropertyToID("_CoverageMap");
        private readonly Mesh[] models;
        private readonly Texture2D[] terrainMaps;
        private readonly float[] angles;
        private readonly RenderTexture[] images;
        private readonly RenderTexture surface;
        private readonly Material material;
        private readonly CommandBuffer commands;
        private readonly MaterialPropertyBlock parameters = new MaterialPropertyBlock();
        private readonly Matrix4x4 projection;
        private bool disposed;

        public IslandTurntable(Mesh[] models, Texture2D[] terrainMaps, float[] yaws)
        {
            if (models == null || terrainMaps == null || yaws == null || models.Length == 0 ||
                models.Length != terrainMaps.Length || models.Length != yaws.Length)
                throw new ArgumentException("Supply one map and starting angle for each island.");
            var shader = Resources.Load<Shader>("RadioArchipelago/IslandTurntable");
            if (shader == null || !shader.isSupported)
                throw new InvalidOperationException("The menu island shader is missing or unsupported.");
            this.models = models;
            this.terrainMaps = terrainMaps;
            angles = (float[])yaws.Clone();
            images = new RenderTexture[models.Length];
            const float halfWidth = 1.11f, halfHeight = halfWidth * Height / Width;
            projection = GL.GetGPUProjectionMatrix(
                Matrix4x4.Ortho(-halfWidth, halfWidth, -halfHeight, halfHeight, .1f, 6f), true);

            try
            {
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                commands = new CommandBuffer { name = "Radio island miniature" };
                // Only one color/depth pair needs multisampling. The distant islands retain
                // their last view in regular mipmapped textures as the selected one turns.
                var descriptor = new RenderTextureDescriptor(Width, Height, RenderTextureFormat.ARGB32, 24)
                    { msaaSamples = 4, bindMS = false, useMipMap = false };
                descriptor.msaaSamples = Mathf.Max(1, SystemInfo.GetRenderTextureSupportedMSAASampleCount(descriptor));
                surface = new RenderTexture(descriptor)
                    { name = "Island coverage", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
                for (int i = 0; i < images.Length; i++)
                {
                    if (models[i] == null) throw new ArgumentException("Missing island mesh at index " + i);
                    images[i] = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGB32)
                    {
                        name = "Menu view " + models[i].name, hideFlags = HideFlags.HideAndDontSave,
                        useMipMap = true, autoGenerateMips = true,
                        wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear
                    };
                    Render(i);
                }
            }
            catch { Dispose(); throw; }
        }

        public RenderTexture TextureAt(int index)
        {
            if (disposed) throw new ObjectDisposedException(nameof(IslandTurntable));
            if (!images[index].IsCreated()) Render(index);
            return images[index];
        }

        public void Tick(int selected, float dt)
        {
            if (disposed) return;
            for (int i = 0; i < images.Length; i++)
            {
                if (i == selected && dt > 0)
                    angles[i] = Mathf.Repeat(angles[i] + Speed * Mathf.Min(.1f, dt), 360f);
                else if (images[i].IsCreated()) continue;
                Render(i);
            }
        }

        private void Render(int i)
        {
            var image = images[i];
            if ((!surface.IsCreated() && !surface.Create()) || (!image.IsCreated() && !image.Create()))
                throw new InvalidOperationException("Cannot allocate the island preview render target.");
            var orientation = Quaternion.Euler(Pitch, angles[i], 0);
            var eye = -.19f * Vector3.up - orientation * (Vector3.forward * 3);
            // Camera space looks down -Z. Keep this transform local to the draw so
            // neither the game's camera nor the courier's preview inherits it.
            var view = Matrix4x4.TRS(eye, orientation, new Vector3(1, 1, -1)).inverse;
            parameters.Clear();
            parameters.SetMatrix(ToView, view);
            parameters.SetMatrix(ToClip, projection * view);
            parameters.SetTexture(Terrain, terrainMaps[i] != null ? terrainMaps[i] : Texture2D.whiteTexture);
            commands.Clear();
            commands.SetRenderTarget(surface, RenderBufferLoadAction.DontCare,
                surface.antiAliasing > 1 ? RenderBufferStoreAction.Resolve : RenderBufferStoreAction.Store,
                RenderBufferLoadAction.DontCare, RenderBufferStoreAction.DontCare);
            commands.ClearRenderTarget(true, true, Color.clear);
            commands.DrawMesh(models[i], Matrix4x4.identity, material, 0, 0, parameters);
            parameters.Clear();
            parameters.SetTexture(Coverage, surface);
            commands.SetRenderTarget(image, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store);
            commands.DrawProcedural(Matrix4x4.identity, material, 1, MeshTopology.Triangles, 3, 1, parameters);
            Graphics.ExecuteCommandBuffer(commands);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            commands?.Release();
            foreach (var image in images) Release(image);
            Release(surface);
            Release(material);
        }

        private static void Release(Object item)
        {
            if (item == null) return;
            if (item is RenderTexture texture) texture.Release();
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }
    }
}
