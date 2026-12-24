using UnityEngine;

namespace CloudBeat.Game
{
    public sealed class RhythmPad : MonoBehaviour
    {
        public IslandRun owner;
        public PadNote element;
        public BeatPhrase segment;
        public RadioArchipelago.World.IslandGlideStars GlideStars { get; internal set; }
        public bool checkpoint, consumed;
        public float initialZ, initialX;
        private Collider[] _colliders;
        private PadSweep _sweep;
        private float _boundLane;
        private bool _boundLeft, _bound;
        private PadSweep Sweep
        {
            get
            {
                bool left=element.msLeft!=0;
                if (!_bound || initialX!=_boundLane || left!=_boundLeft)
                {
                    _bound=true; _boundLane=initialX; _boundLeft=left;
                    _sweep=new PadSweep(initialX,left);
                }
                return _sweep;
            }
        }

        public void Initialize(IslandRun game, PadNote source, BeatPhrase support = null, bool point = false)
        {
            owner = game; element = source; segment = support; checkpoint = point;
            initialZ = source.pos.z; initialX = source.pos.x;
            _colliders = GetComponents<Collider>();
            if (_colliders.Length == 0) _colliders = GetComponentsInChildren<Collider>(true);
            if (source.id != 7)
                foreach (var particle in GetComponentsInChildren<ParticleSystem>(true)) particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach (var animator in GetComponentsInChildren<Animator>(true)) animator.speed = 1;
        }

        public void Tick(float playerZ)
        {
            if (element == null) return;
            float ahead = initialZ - playerZ;
            var position = transform.position;
            if (element.updateType == 1)
            {
                float progress = JumpPhysics.MovePercent(ahead, element.begin, element.end);
                position.x = Mathf.Lerp(element.mstartPos.x, initialX, progress);
                position.y = Mathf.Lerp(element.mstartPos.y, element.pos.y, progress);
            }
            else if (element.updateType == 2 && owner.Support == this && ahead <= 0)
            {
                position.x = owner.Actor.position.x;
                position.z = initialZ + Mathf.Min(-ahead, element.mfendPos);
            }
            else if (element.updateType == 3)
                position.x = Sweep.At(ahead);
            transform.position = position;
        }

        public float CenterX => transform.position.x;
        public float TopY => transform.position.y;

        /// <summary>World contact at this tile's chart time, without advancing its live pose.</summary>
        public Vector3 ContactPosition
        {
            get
            {
                if (element == null) return transform.position;
                var position = element.pos;
                if (element.updateType == 1)
                {
                    float progress = JumpPhysics.MovePercent(0, element.begin, element.end);
                    position.x = Mathf.Lerp(element.mstartPos.x, initialX, progress);
                    position.y = Mathf.Lerp(element.mstartPos.y, element.pos.y, progress);
                }
                else if (element.updateType == 3)
                    position.x = Sweep.Target;
                return position;
            }
        }

        public void MarkConsumed() { consumed = true; }

        internal void RestartLap()
        {
            consumed=false;
            GlideStars?.Reset();
            // Only steerable carriers accumulate a translation. The other
            // moving tiles evaluate their absolute pose from chart distance.
            if (element.id==4) transform.position=element.pos;
            if (element.id!=10) Tick(0);
            PadEffects.RestartLap(gameObject);
        }

        public bool ContainsSphere(Vector3 center, float radius)
        {
            foreach (var collider in _colliders)
            {
                if (collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy) continue;
                if ((collider.ClosestPoint(center) - center).sqrMagnitude <= radius * radius + .00001f) return true;
            }
            return false;
        }
    }

    public sealed class LandingSensor : MonoBehaviour
    {
        public IslandRun owner;
        private void OnTriggerEnter(Collider other)
        {
            var tile = other.GetComponentInParent<RhythmPad>();
            if (tile != null) owner.HitPad(tile);
        }
        private void OnTriggerExit(Collider other)
        {
            var tile = other.GetComponentInParent<RhythmPad>();
            if (tile != null) owner.ExitPad(tile);
        }
    }
}
