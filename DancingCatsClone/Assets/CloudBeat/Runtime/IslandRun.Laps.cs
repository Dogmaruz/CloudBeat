using System;
using UnityEngine;

namespace CloudBeat.Game
{
    public sealed partial class IslandRun
    {
        public int LapNumber => _circuit+1;
        public double LapDuration => _songSource!=null && _songSource.clip!=null ?
            (double)_songSource.clip.samples / _songSource.clip.frequency : Selected.audioLengthSeconds;

        // The first ten turns add five percentage points each. Then keep
        // increasing towards double speed, within the mobile pitch range.
        public static float RateForLap(int finished)
        {
            if (finished<=10) return 1f+.05f*Math.Max(0,finished);
            return (float)(2d-5d/finished);
        }

        private void SetPlaybackRate(float rate)
        {
            _rate = rate;
            _songSource.pitch = rate;
        }

        private void ResetLaps()
        {
            _circuit = 0;
            SetPlaybackRate(1f);
        }

        public float LapCloud
        {
            get
            {
                if (!Endless || Phase!=RunPhase.Playing) return 0;
                if (_onFinalJump)
                    return Mathf.SmoothStep(0,1,Mathf.InverseLerp(.41f,.072f,(float)(LapDuration-GameTime)));
                if (_circuit>0)
                    return Mathf.SmoothStep(1,0,Mathf.InverseLerp(.045f,.33f,(float)GameTime));
                return 0;
            }
        }

        private void RestartCircuit(double targetTime)
        {
            // The DSP source plays a continuous loop. Its last 0.6 chart
            // seconds are the opening flight of the next lap. Carry over the
            // current frame's overshoot and never start the clip twice.
            double duration=LapDuration;
            double over=Math.Max(0,targetTime-duration);
            _musicEpoch+=(targetTime-_timeAtStart)/_rate;
            _timeAtStart=over;
            if (_circuit < int.MaxValue-1) _circuit++;
            SetPlaybackRate(RateForLap(_circuit));

            _onFinalJump=_onMeadow=_victory=_shieldLanding=_dragging=false;
            _steeringX=0;
            Support=null;
            GameTime=0;
            RhythmPad start=null;
            foreach(var tile in _pads)
            {
                tile.RestartLap();
                if (tile.element.kind=="Start") start=tile;
            }
            if(IslandActive) islandStage.RestartLap();
            _previousPad=start;
            start.MarkConsumed();
            Actor.position=start.element.pos+Vector3.up*JumpPhysics.GroundOffset;
            LaunchCourier(start.element.pos,start.element.jumpDistance);
            _motion.SetFacing(0);
            FollowCamera(true);
            Progression.FlushPickups();
            NotifyChanged();
        }
    }
}
