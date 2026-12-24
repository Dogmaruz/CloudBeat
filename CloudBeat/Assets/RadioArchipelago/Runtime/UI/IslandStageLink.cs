using System;
using RadioArchipelago.World;
using UnityEngine;

namespace RadioArchipelago.UI
{
    // One Resources root per island. The menu holds only the address, never
    // eleven hierarchies of terrain, vegetation, particles and water.
    public sealed class IslandStageLink : ScriptableObject
    {
        public const string Folder="RadioArchipelago/Playable/";
        public IslandStageDefinition stage;

        public IslandStageDefinition Resolve(string songId)
        {
            if (!stage || stage.SongId!=songId || !stage.Prefab || !stage.RouteJson ||
                !stage.Chart || !stage.ElevationJson)
                throw new InvalidOperationException("Incomplete island data for "+songId);
            return stage;
        }
    }
}