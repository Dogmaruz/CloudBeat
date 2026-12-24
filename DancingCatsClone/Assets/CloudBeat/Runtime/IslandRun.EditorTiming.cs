#if UNITY_EDITOR
using System;
using UnityEngine;

namespace CloudBeat.Game
{
    public sealed partial class IslandRun
    {
        // Temporary diagnostics: never present in a player and no sample work without a subscriber.
        public struct EditorTimingSample
        {
            public IslandRun game;
            public RhythmPad tile;
            public string stage, resource;
            public int frame, musicSamples, musicFrequency;
            public double realTime, dspTime, gameTime, clockOffset, dspStart, effectiveDelay;
            public float userDelay, rate, lapOffset, jumpDistance;
            public Vector3 actorPosition, jumpBegin;
        }

        public static event Action<EditorTimingSample> EditorTimingObserved;
        private RhythmPad _editorTimingTile;

        private void ObserveEditorTiming(string stage, RhythmPad tile, string resource = null)
        {
            var observe = EditorTimingObserved;
            if (observe == null) return;
            var sample = new EditorTimingSample
            {
                game = this, tile = tile, stage = stage, resource = resource,
                realTime = Time.realtimeSinceStartupAsDouble, dspTime = _songClock.DspTime,
                frame = Time.frameCount, gameTime = GameTime, clockOffset = _timeAtStart,
                dspStart = _musicEpoch, effectiveDelay = EffectiveDelay, userDelay = UserDelay,
                rate = _rate, lapOffset = _chartOriginZ, jumpDistance = _flightLength,
                actorPosition = Actor.position, jumpBegin = _takeoff,
                musicSamples = _songSource.timeSamples, musicFrequency = _songSource.clip != null ? _songSource.clip.frequency : 0
            };
            observe(sample);
        }
    }
}
#endif
