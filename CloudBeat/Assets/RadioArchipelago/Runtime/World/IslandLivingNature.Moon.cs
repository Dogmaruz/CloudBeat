using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.World
{
    public sealed partial class IslandLivingNature
    {
        private void CreateMoonCrossings(Material stone)
        {
            var groups = new List<SkyDrift>(36);
            var landings = CloudLandings();
            var gardens = new Mesh[2];

            // These are gaps in the lunar terrain mesh, measured along the XZ
            // centreline in metres. The last two bends have an open left bank.
            Ridge(46, 109, 9);
            Ridge(276, 284, 1);
            // The four original stepping-cloud windows keep their individual
            // crests. Roll a lower layer of vapour through the spaces below them.
            Ridge(445, 459, 2, 1.65f);
            Ridge(471, 480, 1, 1.45f);
            Ridge(498, 510, 2, 1.55f);
            Ridge(522, 551, 4, 1.35f, -1.6f);
            Ridge(592, 625, 5, 0, -1.6f);

            // The small gardens sit outside the curved lines of sight to the
            // landing notes. Alternate height and side to keep the horizon open.
            Garden(64, -7.8f, -.36f, 1.66f);
            Garden(74, 7.9f, .74f, 1.3f);
            Garden(78, -11.8f, 2.15f, 1.8f);
            Garden(96, -10.4f, .34f, 1.45f);
            Garden(450, 9.3f, .3f, 1.35f);
            Garden(481, -11, 1.85f, 1.35f);
            Garden(500, 10, .72f, 1.66f);
            Garden(538, -8, .56f, 1.4f);
            Garden(602, -8, 1.23f, 1.72f);
            Garden(617, -10, -.23f, 1.51f);
            scenery = groups.ToArray();

            void Ridge(float start, float stop, int count, float drop = 0, float offset = 0)
            {
                float step = (stop - start) / count;
                for (int i = 0; i < count; i++)
                {
                    float station = start + step * (i + .5f);
                    var frame = route.Evaluate(station);
                    int index = groups.Count;
                    int shape = (index * 3 + 1) % volumeBounds.Length;
                    var volume = volumeBounds[shape];
                    var box = volume.bounds;
                    // Follow the player's side of the channel where the notes
                    // swing wide. Interpolate through holds and moving supports.
                    float lateral = 0, weight = 0;
                    foreach (var note in landings)
                    {
                        float w = Max(0, 1 - Abs(note.distance - station) / step);
                        lateral += note.lateral * w;
                        weight += w;
                    }
                    lateral = offset + lateral / Max(1, weight) * .68f + .62f * Sin(station);
                    float width = Lerp(12.4f, 15.3f, Noise(index + 823));
                    float height = Lerp(4.5f, 6.35f, Noise(index + 183));
                    float depth = step * 1.68f;
                    var scale = new Vector3(width / box.size.x, height / box.size.y, depth / box.size.z);
                    var turn = frame.Rotation * Quaternion.Euler(0, 13 * Cos(station), 0);
                    // Fit the unwarped optical envelope beneath the lowest note
                    // over the entire billow, including corners, drift and bends.
                    float reach = .5f * Sqrt(width * width + depth * depth) + Abs(lateral) + .55f;
                    float floor = frame.Position.y;
                    for (float d = -reach; d <= reach; d += .5f)
                        floor = Min(floor, route.Evaluate(station + d).Position.y);
                    var crown = frame.Position + frame.Right * lateral;
                    crown.y = floor + definition.TileElevation - .86f - drop;
                    var root = NewRoot("Lunar cloud ridge " + index);
                    var cap = new Vector3(box.center.x, box.max.y, box.center.z);
                    root.SetPositionAndRotation(crown - turn * Vector3.Scale(cap, scale), turn);
                    root.localScale = scale;
                    AddCloud(root, "Moonlit billows", volume, cloudMaterial, 100 + index, false);
                    groups.Add(new SkyDrift(root, station, frame.Right * .21f, .064f));
                }
            }

            void Garden(float station, float x, float y, float radius)
            {
                var frame = route.Evaluate(station);
                var root = NewRoot("Drifting crystal garden " + station);
                root.SetPositionAndRotation(frame.Position + frame.Right * x + Vector3.up * y,
                    frame.Rotation * Quaternion.Euler(0, station * 137.5f, 0));
                root.localScale = Vector3.one * (radius / 3.1f);
                int variant = groups.Count % gardens.Length;
                if (!gardens[variant])
                    gardens[variant] = Own(IslandTethers.AttachMoonlet(root, stone, 3911 + 937 * variant));
                else
                    AddMesh(root, "Moon crystal garden", gardens[variant], stone);
                groups.Add(new SkyDrift(root, station, frame.Right * .13f, .32f));
            }
        }

    }
}
