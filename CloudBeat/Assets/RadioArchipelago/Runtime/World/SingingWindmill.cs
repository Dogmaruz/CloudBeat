using CloudBeat.Game;
using UnityEngine;

namespace RadioArchipelago.World
{
    [DisallowMultipleComponent]
    public sealed class SingingWindmill : MonoBehaviour
    {
        public Transform rotor, pennant, beacon;
        public float startingAngle, beatsPerTurn = 24;
        private IslandRun player;
        private float turns;

        private void Awake()
        {
            // The public island and the stand-alone scenery preview both instantiate
            // the imported hierarchy. Keep rotations local to the cloned pivots.
            if (!rotor) rotor = transform.Find("Sails");
            if (!pennant) pennant = transform.Find("Pennant");
            if (!beacon) beacon = transform.Find("Beacon");
            player = GetComponentInParent<IslandRun>();
            if (!player && GetComponentInParent<IslandStagePresentation>())
                player = FindAnyObjectByType<IslandRun>();
        }

        private void LateUpdate()
        {
            if (player && (player.Phase == RunPhase.Paused || player.Phase == RunPhase.Dead)) return;
            bool onAir = player && player.Phase == RunPhase.Playing && player.Map != null;
            double seconds = Time.timeAsDouble;
            if (onAir)
            {
                var map = player.Map;
                seconds = player.GameTime - map.delayTime;
                if (map.tempoSections != null && map.tempoSections.Length > 0 && map.sampleRate > 0)
                    seconds -= (double)map.tempoSections[0].startSample / map.sampleRate;
            }
            const float beatRate = 128f / 60f;
            float phase = (float)(seconds * beatRate % 32) * (2 * Mathf.PI);
            float wind = Mathf.Sin(phase / 8 + startingAngle * Mathf.Deg2Rad);
            // Integrate speed rather than changing angle to the song clock. Entering
            // play, continuing after a revive or wrapping a lap cannot snap the sails.
            float beats = Time.deltaTime * beatRate * (onAir ? player.PlaybackRate : 1f);
            turns = Mathf.Repeat(turns + beats * (1 + .11f * wind + .16f * Mathf.Cos(phase)) / beatsPerTurn, 1);
            if (rotor) rotor.localRotation = Quaternion.AngleAxis(startingAngle - 360 * turns, Vector3.forward);
            if (pennant) pennant.localRotation = Quaternion.Euler(0, 12 * wind, 4 * Mathf.Sin(phase + wind));
            if (beacon) beacon.localRotation = Quaternion.AngleAxis(58 * Mathf.Sin(4 * Mathf.PI * turns), Vector3.up);
        }
    }
}
