using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace RadioArchipelago.World
{
    /// <summary>
    /// Replace the four affected rock cells, retaining their renderer settings and
    /// transforms. The fourth cell contained only the columns and now carries
    /// the weathered shelves. See bake_island_talus.py for the geometry checks.
    /// </summary>
    public sealed class IslandTalus : IDisposable
    {
        private readonly List<(MeshFilter node, Mesh original, Mesh replacement)> swaps = new(4);

        public IslandTalus(Transform islandModel, IslandStageDefinition definition, Material rockMaterial)
        {
            if (definition.FinishTheme != IslandFinishTheme.AmberAutumn) return;
            var model = Resources.Load<GameObject>("RadioArchipelago/AmberTalus");
            if (model == null) throw new InvalidDataException("Missing Amber canyon rock cells.");
            var targets = islandModel.GetComponentsInChildren<MeshFilter>(true);
            var cells = model.GetComponentsInChildren<MeshFilter>(true);
            if (cells.Length != 4) throw new InvalidDataException("Incomplete Amber canyon model.");

            // Validate every target before changing the first one. Never disable a
            // spatial batch: three of them also hold unrelated shoreline stones.
            foreach (var cell in cells)
            {
                var node = Array.Find(targets, f => f.name == cell.name);
                if (node == null || cell.sharedMesh == null ||
                    !node.TryGetComponent<MeshRenderer>(out var renderer) || renderer.sharedMaterial != rockMaterial)
                    throw new InvalidDataException("Unexpected Amber rock cell " + cell.name);
                swaps.Add((node, node.sharedMesh, cell.sharedMesh));
            }
            foreach (var (node, _, replacement) in swaps) node.sharedMesh = replacement;
        }

        public void Dispose()
        {
            foreach (var (node, original, replacement) in swaps)
                if (node != null && node.sharedMesh == replacement) node.sharedMesh = original;
            swaps.Clear();
        }
    }
}
