using System;
using System.Collections.Generic;
using UnityEngine;

namespace CloudBeat.Game
{
    [CreateAssetMenu(menuName = "Cloud Beat/Stage kit")]
    public sealed class StageKit : ScriptableObject
    {
        [Serializable] public sealed class PrefabEntry { public string name; public GameObject asset; }
        public PrefabEntry[] prefabs = Array.Empty<PrefabEntry>();

        private Dictionary<string,GameObject> byName;
        public GameObject Prefab(string name)
        {
            if(byName==null)
            {
                byName=new Dictionary<string,GameObject>(prefabs.Length,StringComparer.Ordinal);
                foreach(var entry in prefabs)byName.Add(entry.name,entry.asset);
            }
            if (!byName.TryGetValue(name,out var value) || !value) throw new InvalidOperationException("Missing stage prefab: "+name);
            return value;
        }
    }

    public enum RunPhase { Menu, Ready, Playing, Paused, Dead, Results }
}
