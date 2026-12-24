using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RadioArchipelago.World
{
    /// <summary>
    /// Installs the densified, bank-fitted surfaces from bake_island_water.py
    /// on the existing renderers. The source FBX stays non-readable on mobile.
    /// Only the shaders advance the waves, on the shared island clock.
    /// </summary>
    public sealed class IslandWaterDynamics : IDisposable
    {
        private readonly List<(MeshFilter filter, Mesh original, Mesh replacement)> surfaces = new();

        public IslandWaterDynamics(Transform islandModel, IslandStageDefinition definition)
        {
            string stage = definition.FinishTheme switch
            {
                IslandFinishTheme.EmeraldMeadow => "EmeraldAbyss",
                IslandFinishTheme.CoralShore => "CoralOasis",
                IslandFinishTheme.MoonCrystalGarden => "MoonResonance",
                IslandFinishTheme.AmberAutumn => "AmberWinds",
                _ => null
            };
            if (stage == null) return;
            var asset = Resources.Load<TextAsset>("RadioArchipelago/Water" + stage);
            if (asset == null) throw new InvalidDataException("Missing water surfaces for " + stage);
            using var input = new MemoryStream(asset.bytes, false);
            using var inflated = new GZipStream(input, CompressionMode.Decompress);
            using var reader = new BinaryReader(inflated);
            if (reader.ReadInt32() != 1) throw new InvalidDataException("Unsupported water mesh version");
            int count = reader.ReadInt32();
            var filters = islandModel.GetComponentsInChildren<MeshFilter>(true);
            var buffer = new byte[32 * 1024];
            try
            {
                for (int n = 0; n < count; n++)
                {
                    string name = reader.ReadString();
                    MeshFilter filter = Array.Find(filters, item => item.name == name);
                    if (filter == null) throw new InvalidDataException("Missing water node " + name);
                    var replacement = ReadMesh(reader, filter.transform, buffer);
                    surfaces.Add((filter, filter.sharedMesh, replacement));
                    filter.sharedMesh = replacement;
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private static Mesh ReadMesh(BinaryReader reader, Transform node, byte[] buffer)
        {
            int count = reader.ReadInt32();
            int indexCount = reader.ReadInt32();
            if (count <= 0 || count >= 65535 || indexCount <= 0 || indexCount > count * 9 || indexCount % 3 != 0)
                throw new InvalidDataException("Invalid water surface dimensions");
            Vector2 direction = new Vector2(reader.ReadSingle(), reader.ReadSingle()).normalized;
            var channels = new float[count * 15];
            var triangles = new int[indexCount];
            ReadArray(reader, channels, buffer);
            ReadArray(reader, triangles, buffer);

            Matrix4x4 worldToLocal = node.worldToLocalMatrix;
            Matrix4x4 normalToLocal = node.localToWorldMatrix.transpose;
            var pos = new Vector3[count];
            var normal = new Vector3[count];
            var tint = new Color32[count];
            var sheet = new Vector2[count];
            var bank = new Vector2[count];
            var flow = new List<Vector3>(count);
            for (int i = 0; i < count; i++)
            {
                pos[i] = worldToLocal.MultiplyPoint3x4(new Vector3(channels[i], channels[count + i], channels[2 * count + i]));
                normal[i] = normalToLocal.MultiplyVector(new Vector3(channels[3 * count + i],
                    channels[4 * count + i], channels[5 * count + i])).normalized;
                tint[i] = new Color(channels[6 * count + i], channels[7 * count + i],
                    channels[8 * count + i], channels[9 * count + i]);
                sheet[i] = new Vector2(channels[10 * count + i], channels[11 * count + i]);
                bank[i] = new Vector2(channels[12 * count + i], channels[13 * count + i]);
                flow.Add(new Vector3(direction.x, direction.y, channels[14 * count + i]));
            }

            var mesh = new Mesh
            {
                name = node.name + " • Current",
                hideFlags = HideFlags.DontSave,
                vertices = pos,
                normals = normal,
                colors32 = tint,
                uv = sheet,
                uv2 = bank
            };
            mesh.SetUVs(2, flow);
            mesh.SetTriangles(triangles, 0);
            Bounds bounds = mesh.bounds;
            bounds.Expand(.7f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(!Application.isEditor);
            return mesh;
        }

        // A single scratch buffer serves every mesh on this island. Do not
        // allocate a second copy of the complete decompressed vertex/index data.
        private static void ReadArray(BinaryReader reader, Array target, byte[] buffer)
        {
            int size = Buffer.ByteLength(target);
            for (int offset = 0; offset < size;)
            {
                int read = reader.Read(buffer, 0, Math.Min(size - offset, buffer.Length));
                if (read == 0) throw new EndOfStreamException("Incomplete water mesh");
                Buffer.BlockCopy(buffer, 0, target, offset, read);
                offset += read;
            }
        }

        public void Dispose()
        {
            foreach (var (filter, original, replacement) in surfaces)
            {
                if (filter != null && filter.sharedMesh == replacement) filter.sharedMesh = original;
                if (Application.isPlaying) Object.Destroy(replacement);
                else Object.DestroyImmediate(replacement);
            }
            surfaces.Clear();
        }
    }
}
