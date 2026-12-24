using UnityEngine;

namespace CloudBeat.Game
{
    /// <summary>Cloud Beat flight, steering and contact rules in musical chart space.</summary>
    public static class JumpPhysics
    {
        /// <summary>Apply the same elapsed-time response at different frame rates.</summary>
        public static float SteerLateral(float current, float target, float deltaTime, bool touch = false)
        {
            float response = touch ? TouchHorizontalLerp : HorizontalLerp;
            float gain = 1f - Mathf.Pow(1f - response, Mathf.Max(0, deltaTime) * 60f);
            return Mathf.Clamp(current + (target - current) * gain, -HorizontalLimit, HorizontalLimit);
        }
        public const float GroundOffset = .25f;
        public const float DragWorldRange = 6.6f;
        public const float HorizontalLimit = 1.5f;
        public const float HorizontalLerp = .25f;
        // A held finger gets a slightly shorter drag and less lag than before.
        // Keep mouse, keyboard and chart validation on their existing response.
        private const float TouchHorizontalLerp = .30f;
        public const float TouchFullSpanScreenFraction = .225f;

        public static float DragTargetX(float pointerX, float screenWidth, bool touch, ref float pointerOrigin, ref float dragOrigin)
        {
            float gain = touch ? 2f * HorizontalLimit / TouchFullSpanScreenFraction : DragWorldRange;
            float target = dragOrigin + (pointerX - pointerOrigin) * gain / Mathf.Max(1, screenWidth);
            if (!touch) return target;
            float clamped = Mathf.Clamp(target, -HorizontalLimit, HorizontalLimit);
            if (target != clamped)
            {
                // Discard finger travel beyond the edge. Otherwise reversing
                // must unwind an invisible overshoot before the hero responds.
                pointerOrigin = pointerX; dragOrigin = clamped;
            }
            return clamped;
        }
        // Seven parts up and five down. Distance along the chart is the clock:
        // changing tempo changes flight duration without moving the landing beat.
        public const float ApexAt = 7f / 12f;
        public const float HeightLimit = 2f;
        private const float ShortSpan = 2f;

        public static float HeightForDistance(float distance)
        {
            // A little more lift on rapid taps. Ease off on longer crossings
            // so the courier stays inside the portrait camera's framing.
            float span = Mathf.Max(0f, distance);
            float near = Mathf.Min(span, ShortSpan);
            return Mathf.Min(HeightLimit, near * .41f + (span - near) * .39f);
        }

        public static float JumpY(float beginY, float height, float percent)
        {
            if (percent <= 0f) return beginY;
            if (percent >= 1f)
            {
                // A missed pad has no supporting surface. Keep falling past
                // the beat, with the same recovery window at any frame rate.
                float over = percent - 1f;
                return beginY - height * (4f * over * (1f + over));
            }

            // Shape the vertical displacement directly. Both pieces meet
            // with zero velocity at the apex. Signed height also supports
            // the smaller step from the last pad onto the meadow.
            bool rising = percent < ApexAt;
            float u = rising ? percent / ApexAt : (1f - percent) / (1f - ApexAt);
            float toPeak = 1f - u;
            float bend = rising ? .25f : -.45f;
            return beginY + height * (1f - toPeak * toPeak * (1f + bend * u));
        }

        public static bool IsPerfect(float error, bool slider, bool followEnd)
            => followEnd || Mathf.Abs(error) <= (slider ? .2f : .25f);

        public static float MoveCycleX(float initialX, float distanceAhead, bool moveLeft)
            => new PadSweep(initialX, moveLeft).At(distanceAhead);

        public static float MovePercent(float distanceAhead, float begin, float end)
        {
            if (distanceAhead > begin) return 0f;
            if (distanceAhead < end) return 1f;
            return (begin - distanceAhead) / (begin - end);
        }
    }

    // Chart files store the landing lane as an angle. Decode it once when
    // binding a pad. No motion is integrated from frame to frame.
    public readonly struct PadSweep
    {
        public const float Period = 30f;
        const float TravelPerUnit = 4f / Period;
        // d(1.5u - 0.5u³)/du is largest at the middle of the lane.
        public const float MaximumSlope = 6f / Period;
        public readonly float Target;
        readonly float crossing, step;

        public PadSweep(float encodedLane, bool towardLeft)
        {
            Target = Mathf.Sin(2f * Mathf.PI * (encodedLane / 5f));
            // Invert the monotone cubic on [-1,1] at the musical contact.
            crossing = 2f * Mathf.Sin(Mathf.Asin(Target) / 3f);
            step = towardLeft ? -TravelPerUnit : TravelPerUnit;
        }

        public float At(float distanceAhead)
        {
            if (distanceAhead == 0) return Target;
            float u = Mathf.PingPong(1f + crossing + step * distanceAhead, 2f) - 1f;
            return u * (1.5f - .5f * u * u);
        }

        public float SpeedAtContact => MaximumSlope * Mathf.Max(0,1f-crossing*crossing);
    }

    public sealed class ComboScore
    {
        public int Value { get; private set; }
        public int Streak { get; private set; }
        public const int ChainLength = 8;
        public const int MaxMultiplier = 4;
        public int Multiplier => Mathf.Min(MaxMultiplier, 1 + Streak / ChainLength);
        public bool EnhancedPerfect => Multiplier>1;

        public int Apply(bool perfect)
        {
            // An edge landing keeps the player on the course but ends the
            // precision chain before this beat is scored.
            if (!perfect) BreakStreak();
            else if (Streak<int.MaxValue) Streak++;
            int awarded = (perfect ? 50 : 25) * Multiplier;
            Value = Value > int.MaxValue - awarded ? int.MaxValue : Value + awarded;
            return awarded;
        }

        public void BreakStreak() => Streak = 0;
        public void Reset() { Value = 0; Streak = 0; }
    }
}
