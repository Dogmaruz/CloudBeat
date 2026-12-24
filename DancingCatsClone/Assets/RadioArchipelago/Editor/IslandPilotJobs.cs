using System.IO;
using RadioArchipelago.Editor;
using UnityEngine;

namespace CloudBeat.Game.Editor
{
    // Common lighting assets and report paths still used by the public islands.
    public static class IslandPilotJobs
    {
        public const string ScenePath = IslandAbyssJobs.ScenePath;
        public const string ContentPath = "Assets/RadioArchipelago/Content/Islands/Emerald";
        public const string ImportPath = "Assets/RadioArchipelago/Imported/Islands/Emerald";
        public static string ReviewPath => Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/IslandPilotReview"));
    }
}
