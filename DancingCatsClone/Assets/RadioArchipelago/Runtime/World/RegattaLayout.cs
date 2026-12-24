using System;
using UnityEngine;

namespace RadioArchipelago.World
{
    // One source of truth for both the cut ends of the meadow and their
    // animated banks of vapour. Coordinates follow route length, in metres.
    public static class RegattaLayout
    {
        private static readonly Vector2[] Gaps =
        {
            new(42,79), new(120,144), new(223,264), new(314,346),
            new(403,449), new(491,530), new(592,644)
        };

        public static ReadOnlySpan<Vector2> Crossings => Gaps;
    }
}

