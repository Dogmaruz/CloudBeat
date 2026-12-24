using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace RadioArchipelago.World
{
    /// <summary>
    /// Replace the original seven stacked buttes in their eleven spatial cells.
    /// Retain the transforms, materials and unrelated shoreline stones.
    /// See bake_coral_sandstone.py for geometry and placement checks.
    /// </summary>
    public sealed class IslandSandstone : IDisposable
    {
        private readonly List<(MeshFilter node, Mesh original, Mesh replacement)> swaps = new(11);

        public IslandSandstone(Transform islandModel, IslandStageDefinition definition, Material rockMaterial)
        {
            if (definition.FinishTheme != IslandFinishTheme.CoralShore) return;
            var model = Resources.Load<GameObject>("RadioArchipelago/CoralSandstone");
            if (model == null) throw new InvalidDataException("Missing Coral sandstone rock cells.");
            var targets = islandModel.GetComponentsInChildren<MeshFilter>(true);
            var cells = model.GetComponentsInChildren<MeshFilter>(true);
            if (cells.Length != 11) throw new InvalidDataException("Incomplete Coral sandstone model.");

            // Validate every target before changing the first one. Never disable a
            // spatial batch. All of them also hold unrelated stones.
            foreach (var cell in cells)
            {
                var node = Array.Find(targets, f => f.name == cell.name);
                if (node == null || cell.sharedMesh == null ||
                    !node.TryGetComponent<MeshRenderer>(out var renderer) || renderer.sharedMaterial != rockMaterial)
                    throw new InvalidDataException("Unexpected Coral rock cell " + cell.name);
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
