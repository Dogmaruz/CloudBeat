using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.World
{
    public sealed partial class IslandLivingNature
    {
        private void CreateValleyClouds()
        {
            // Broad shelves below the airborne gardens, with their brightest
            // crowns behind the streams. Heights follow the island's elevation.
            // White backlit vapour behind the opening falls. This material is
            // owned by this stage and rebuilt when the player changes islands.
            cloudMaterial.SetFloat("_Island", 0);
            var banks = new List<SkyDrift>(21);
            Shelf(51,-19,20,19,-4.7f);
            Shelf(58,21,21,18,-4.3f);
            Shelf(76,-26,28,21,-8.7f);
            Shelf(73,24,24,23,-7.5f);
            Shelf(90,22,25,24,-6.8f);
            Shelf(68,-21,29,25,5.4f);
            Shelf(83,22,32,28,5.9f);
            Shelf(85,-35,42,37,8.2f);
            Shelf(117,31,34,32,11);
            Shelf(240,29,35,28,5.5f);
            Shelf(251,31,34,25,-4.7f);
            Shelf(261,34,42,37,7.8f);
            Shelf(275,-29,32,26,6.8f);
            Shelf(412,28,36,26,5.8f);
            Shelf(425,36,42,33,7.4f);
            Shelf(449,-43,44,35,7.2f);
            Shelf(608,29,36,31,5.8f);
            Shelf(630,38,43,33,7.5f);
            Shelf(705,-33,34,24,7);
            Shelf(735,30,38,29,6.5f);
            Shelf(744,-31,39,34,6.2f);
            scenery = banks.ToArray();

            void Shelf(float station, float x, float width, float depth, float drop)
            {
                int index = banks.Count;
                var frame = route.Evaluate(station);
                var volume = volumeBounds[(index * 3) % volumeBounds.Length];
                var box = volume.bounds;
                var root = NewRoot("Mist below the valley " + index);
                var scale = new Vector3(width / box.size.x, (depth * .79f) / box.size.y, depth / box.size.z);
                var turn = frame.Rotation * Quaternion.Euler(0, 12 * Cos(station), 0);
                var crest = frame.Position + frame.Right * x - Vector3.up * drop;
                var cap = new Vector3(box.center.x, box.max.y, box.center.z);
                root.SetPositionAndRotation(crest - turn * Vector3.Scale(cap, scale), turn);
                root.localScale = scale;
                AddCloud(root, "Cloud forest", volume, cloudMaterial, 201 + index, false);
                banks.Add(new SkyDrift(root, station, frame.Right * .89f, .43f));
            }
        }
    }
}
