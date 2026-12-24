using UnityEngine;

namespace CloudBeat.Game
{
    public sealed partial class IslandRun
    {
        private bool adPaused;
        private float adStarted;
        private int adDismissedFrame = -1;
        private float ReviveClock => adPaused ? adStarted : Time.unscaledTime;
        internal string AttemptId => _attemptKey;
        private bool CanWaitForRevive => CanRevive &&
            Presenter is RadioArchipelago.UI.RadioMenuPresenter menu && menu.CanOfferRevive;

        // A Back press that dismissed an ad must not also resume/leave the run.
        private bool AdInputBlocked => adPaused || adDismissedFrame == Time.frameCount;

        internal void SetAdPause(bool paused)
        {
            if (adPaused == paused) return;
            adPaused = paused;
            _dragging = false;
            if (paused) adStarted = Time.unscaledTime;
            else
            {
                if (Phase == RunPhase.Dead) _fallTime += Time.unscaledTime - adStarted;
                adDismissedFrame = Time.frameCount;
            }
            if (_motion != null) _motion.SetPaused(paused || Phase == RunPhase.Paused);
        }
    }
}
