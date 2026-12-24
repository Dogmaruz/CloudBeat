using System;
using RadioArchipelago.World;
using UnityEngine;

namespace CloudBeat.Game
{
    public sealed partial class IslandRun
    {
        [SerializeField] private IslandStagePresentation islandStage;
        private RadioArchipelago.CourierLightingRig _courierLights;
        private RadioArchipelago.UI.RadioIslandMenuCatalog.Entry pendingIsland;
        internal string PendingIslandAddress => pendingIsland?.Address;
        internal bool OpeningOnMenu { get; private set; }
        public IslandStagePresentation IslandStage => islandStage;
        /// <summary>Read-only native arc state used by the island presentation.</summary>
        public Vector3 IslandJumpStart => _takeoff;
        public float IslandJumpDistance => _flightLength;
        public bool IslandIsInFlight => _inFlight;
        private bool IslandActive => pendingIsland == null && islandStage != null && islandStage.IsActiveFor(Selected?.id);
        /// <summary>Chart input stays in the native lane domain; the island expands its world presentation.</summary>
        public float IslandLateralScale => IslandActive ? Mathf.Max(1, islandStage.Definition.LateralScale) : 1;
        public float IslandWorldLateralLimit => JumpPhysics.HorizontalLimit * IslandLateralScale;

        public void SetIslandStage(IslandStagePresentation stage) => islandStage = stage;

        // Browsing changes the selection and audio only. Map, tiles and the 3D world belong
        // to the last prepared run until the new selection is actually played.
        internal bool PreviewIsland(SongRecord song, RadioArchipelago.UI.RadioIslandMenuCatalog.Entry definition)
        {
            if (song == null || definition == null || definition.SongId != song.id || islandStage == null ||
                !Progression.CanPlaySong(song.id)) return false;
            if (Phase != RunPhase.Menu) CommitRunReward();
            if (Progression.State.selectedSong != song.id)
            {
                Progression.State.selectedSong = song.id;
                Progression.Save();
            }
            if (Selected == song && Phase == RunPhase.Menu)
            {
                if (OpeningOnMenu) pendingIsland=definition;
                return true;
            }
            pendingIsland = definition;
            Selected = song;
            Phase = RunPhase.Menu;
            _victory = false;
            _songSource.Stop();
            ResetLaps();
            StartMenuAudio();
            NotifyChanged();
            return true;
        }

        private void BindPendingIsland(SongRecord song)
        {
            var definition = pendingIsland?.Definition;
            pendingIsland = null;
            OpeningOnMenu=false;
            if (definition != null && definition.SongId == song.id && islandStage.Definition != definition)
                islandStage.Configure(this, definition);
        }

        private bool TouchesPad(RhythmPad tile, Vector3 center, float radius)
        {
            // A steering ride has no visible end pad. The carrier launches at
            // the final beat even if the player passed an optional side star.
            if (tile.element.id == 6 && Support != null && Support.GlideStars != null &&
                Mathf.Abs(tile.initialZ - Support.segment.endZ) < .02f)
                return center.z >= tile.initialZ - .04f;
            float width = IslandLateralScale;
            if (width > 1 && tile.element != null && tile.element.id != 10)
            {
                // Positions spread apart but ceramic supports retain their world
                // width. Query the original collider using world-sized X error;
                // Y/Z and the sphere radius keep their established semantics.
                center.x = tile.CenterX + (center.x - tile.CenterX) * width;
            }
            return tile.ContainsSphere(center, radius);
        }

        private float LandingOffset(RhythmPad tile) => (Actor.position.x - tile.CenterX) * IslandLateralScale;

        private static float ClampIslandPointerTarget(float target, float pointer, ref float origin, ref float dragOrigin)
        {
            float clamped = Mathf.Clamp(target, -JumpPhysics.HorizontalLimit, JumpPhysics.HorizontalLimit);
            if (target != clamped)
            {
                // Throw away travel past either edge so desktop reversals do
                // not need to unwind an invisible destination beyond the lane.
                origin = pointer; dragOrigin = clamped;
            }
            return clamped;
        }

        private void LoadIslandNotes()
        {
            if (IslandActive && islandStage.Definition.Chart != null)
            {
                Map = JsonUtility.FromJson<Beatmap>(islandStage.Definition.Chart.text);
                if (Map == null || Map.id != Selected.id || Map.elements == null || Map.segments == null || Map.forwardSpeed <= 0)
                    throw new InvalidOperationException("The island chart must match its selected song and contain a valid measured map.");
            }
            else if (islandStage != null) islandStage.Deactivate();
        }

        private void BindIslandCourier()
        {
            if (_motion == null) return;
            bool onIsland = IslandActive;
            // A previous outfit's inactive rig can still be under Actor until end of frame.
            if (onIsland)
                islandStage.BindCourier(_motion.transform, _courierLights.transform);
            // Initialization creates the role before a song is selected. Apply
            // scale after binding too, so cold launch and song changes agree.
            _motion.transform.localScale = Vector3.one * (onIsland ? islandStage.Definition.CourierScale : .47f);
            if (_courierLights != null)
                _courierLights.SetPresentation(_motion.transform.localScale.y, onIsland ? islandStage.Definition.FinishTheme : null);
        }
    }
}
