using CloudBeat.Game;
using UnityEngine;

namespace RadioArchipelago.World
{
    // One instance per ride, retained across a revive. Contacts use the same
    // chart space and movement substeps as the carrier, independent of rendering.
    public sealed class IslandGlideStars
    {
        public struct Pickup
        {
            public float x, z;
            public bool collected;
        }

        private readonly Pickup[] pickups;
        public int Count => pickups.Length;
        public Pickup this[int index] => pickups[index];

        internal void Reset()
        {
            for(int i=0;i<pickups.Length;i++) pickups[i].collected=false;
        }

        public IslandGlideStars(BeatPhrase ride, int ordinal)
        {
            // Short slides need only one cue toward the exit. On longer ones
            // spread a pair (occasionally three) across both sides of the lane.
            int count = ride.duration >= 1.18 || (ride.duration >= .86 && ordinal % 3 == 2) ? 3 :
                ride.duration >= .81 || (ride.duration >= .64 && ordinal % 3 == 0) ? 2 : 1;
            pickups = new Pickup[count];
            var path = ride.path;
            for (int i = 0; i < count; ++i)
            {
                float t = count == 1 ? .79f : count == 2 ? (i == 0 ? .25f : .805f) : .20f + i * .325f;
                float z = Mathf.Lerp(ride.z, ride.endZ, t);
                int k = 1;
                while (k < path.Length-1 && path[k].z < z) ++k;
                var a = path[k-1];
                var b = path[k];
                float x = Mathf.Lerp(a.x, b.x, Mathf.InverseLerp(a.z, b.z, z));
                // Keep the optional stars just outside the centre line but
                // reachable without missing a note or reversing at the exit.
                if (Mathf.Abs(x) > .06f) x += Mathf.Sign(x)*.085f;
                pickups[i] = new Pickup { x = Mathf.Clamp(x, -1.35f, 1.35f), z = z };
            }
        }

        public bool Collect(float playerX, float playerZ, float lateralScale, float distanceScale)
        {
            for (int i = 0; i < pickups.Length; ++i)
            {
                if (pickups[i].collected) continue;
                float dz = (playerZ-pickups[i].z)*distanceScale;
                if (Mathf.Abs(dz) > .46f) continue;
                float dx = (playerX-pickups[i].x)*lateralScale;
                if (dx*dx + dz*dz > .46f*.46f) continue;
                pickups[i].collected = true;
                return true;
            }
            return false;
        }
    }
}
