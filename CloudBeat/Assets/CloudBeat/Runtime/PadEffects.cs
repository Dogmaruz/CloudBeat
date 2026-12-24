using System;
using UnityEngine;

namespace CloudBeat.Game
{
    // A hit changes the visible marker and wakes the emitters. It never
    // resizes or moves the contact zone, which stays in chart coordinates.
    public static class PadEffects
    {
        static readonly ParticleSystem[] Empty = Array.Empty<ParticleSystem>();
        static readonly Quaternion ScoreToTrack = Quaternion.Normalize(Quaternion.Euler(-90,0,0));

        static PadEffectState State(GameObject pad)
        {
            if (pad.TryGetComponent<PadEffectState>(out var state)) return state;
            state = pad.AddComponent<PadEffectState>();
            state.Chime = Emitters(pad.transform, "Chime");
            state.Encore = Emitters(pad.transform, "Encore");
            state.Marker = pad.transform.Find("Sphere") ?? pad.transform.Find("Point");
            state.Idle = state.Marker ? state.Marker.GetComponentsInChildren<ParticleSystem>(true) : Empty;
            return state;
        }

        static ParticleSystem[] Emitters(Transform root, string group)
        {
            var branch = root.Find(group);
            return branch ? branch.GetComponentsInChildren<ParticleSystem>(true) : Empty;
        }

        static void Play(ParticleSystem[] emitters)
        {
            foreach (var ps in emitters) ps.Play(false);
        }

        static void Stop(ParticleSystem[] emitters)
        {
            foreach (var ps in emitters) ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        public static void SetHoldMarker(GameObject pad, GameObject marker)
        {
            if (!marker || !marker.transform.Find("Point"))
                throw new ArgumentException("Missing pearl for the hold checkpoint.",nameof(marker));
            State(pad).Template=marker;
        }

        public static GameObject GetHoldPointTemplate(GameObject pad) => State(pad).Template;

        public static GameObject CreateHoldMarker(GameObject pad, Vector3 worldPosition)
        {
            var point=UnityEngine.Object.Instantiate(GetHoldPointTemplate(pad),pad.transform);
            point.transform.position=worldPosition;
            point.SetActive(true);
            State(point);
            return point;
        }

        public static Collider GetHoldExitCollider(GameObject pad) =>
            pad.transform.Find("Jump")?.GetComponent<Collider>();

        public static void Configure(GameObject pad, PadNote element, BeatPhrase span)
        {
            var state=State(pad);
            if (element.id==2 || element.id==3)
            {
                if (span==null) throw new InvalidOperationException("Missing hold length.");
                // In the chart, a hold runs along -Y. Rotate the offset before
                // converting to world space to retain the takeoff precision.
                var exit=pad.transform.Find("Jump");
                exit.position=pad.transform.TransformPoint(ScoreToTrack * (Vector3.up*element.se.y));
                state.Band=pad.transform.Find("Hold_Light");
                if (!state.Band) throw new InvalidOperationException("Missing hold progress inlay.");
                state.Length=span.endZ-span.z;
            }
            RestartLap(pad);
        }

        public static void RestartLap(GameObject pad)
        {
            if (!pad.TryGetComponent<PadEffectState>(out var state)) return;
            Stop(state.Chime);
            Stop(state.Encore);
            if (state.Marker)
            {
                state.Marker.gameObject.SetActive(true);
                foreach(var ps in state.Idle)
                    if (ps.main.loop && ps.main.playOnAwake && !ps.isPlaying) ps.Play(false);
            }
            if (state.Band)
            {
                state.Band.gameObject.SetActive(false);
                state.Filling=false;
            }
        }

        public static void OnHit(GameObject pad, bool perfect, bool slider, int streak)
        {
            var state=State(pad);
            if (state.Marker) state.Marker.gameObject.SetActive(false);
            Play(state.Chime);
            if (!slider && perfect && streak>=ComboScore.ChainLength) Play(state.Encore);
            if (state.Band)
            {
                state.Filling=true;
                UpdateHoldFill(pad,pad.transform.position.z);
            }
        }

        public static void ResetHoldFill(GameObject pad, float playerZ)
        {
            var state=State(pad);
            if (!state.Band) return;
            state.Filling=true;
            UpdateHoldFill(pad,playerZ);
        }

        public static void UpdateHoldFill(GameObject pad, float playerZ)
        {
            if (!pad.TryGetComponent<PadEffectState>(out var state) || !state.Filling) return;
            float distance=Mathf.Clamp(playerZ-pad.transform.position.z,0,state.Length);
            state.Band.localScale=new Vector3(1,1,Mathf.Max(.0001f,distance));
            if (!state.Band.gameObject.activeSelf) state.Band.gameObject.SetActive(true);
            if (distance>=state.Length) state.Filling=false;
        }
    }

    internal sealed class PadEffectState : MonoBehaviour
    {
        internal Transform Marker, Band;
        internal GameObject Template;
        internal ParticleSystem[] Chime, Encore, Idle;
        internal float Length;
        internal bool Filling;
    }
}
