using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace RadioArchipelago.World
{
    /// <summary>
    /// Remove the original Coral palms without hiding the flowers or wooden
    /// details batched with them. See bake_coral_palm_clearance.py.
    /// </summary>
    public sealed class IslandPalmClearance : IDisposable
    {
        private const string Marker = "PalmOnly_";
        private readonly List<(MeshFilter node, Mesh original, Mesh replacement)> swaps = new(23);
        private readonly List<MeshRenderer> hidden = new(27);

        public IslandPalmClearance(Transform islandModel)
        {
            var model = Resources.Load<GameObject>("RadioArchipelago/CoralPalmClearance");
            if (model == null) throw new InvalidDataException("Missing Coral palm clearance.");
            var targets = new Dictionary<string, MeshFilter>(StringComparer.Ordinal);
            foreach (var filter in islandModel.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.name.StartsWith("RA_Coral_Wood_", StringComparison.Ordinal) ||
                    filter.name.StartsWith("RA_Coral_Foliage_", StringComparison.Ordinal))
                    targets.Add(filter.name, filter);
            }
            if (targets.Count == 0) return;

            // Confirm all 50 cells before altering the island. Only explicit
            // empty markers in the auxiliary FBX identify palm-only cells.
            int marked = 0;
            foreach (var part in model.GetComponentsInChildren<Transform>(true))
            {
                bool empty = part.name.StartsWith(Marker, StringComparison.Ordinal);
                var cell = part.GetComponent<MeshFilter>();
                if (!empty && cell == null) continue;
                string name = empty ? part.name.Substring(Marker.Length) : part.name;
                if (!targets.TryGetValue(name, out var node) ||
                    !node.TryGetComponent<MeshRenderer>(out var renderer))
                    throw new InvalidDataException("Unexpected Coral palm cell " + name);
                targets.Remove(name);
                if (empty)
                {
                    if (renderer.enabled) hidden.Add(renderer);
                    marked++;
                }
                else
                {
                    if (cell.sharedMesh == null) throw new InvalidDataException("Missing residual mesh " + name);
                    swaps.Add((node, node.sharedMesh, cell.sharedMesh));
                }
            }
            if (swaps.Count != 23 || marked != 27)
                throw new InvalidDataException("Incomplete Coral palm clearance.");

            foreach (var (node, _, replacement) in swaps) node.sharedMesh = replacement;
            foreach (var renderer in hidden) renderer.enabled = false;
        }

        public void Dispose()
        {
            foreach (var (node, original, replacement) in swaps)
                if (node != null && node.sharedMesh == replacement) node.sharedMesh = original;
            foreach (var renderer in hidden)
                if (renderer != null) renderer.enabled = true;
            swaps.Clear();
            hidden.Clear();
        }
    }
}
