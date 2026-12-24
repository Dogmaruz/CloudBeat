using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CloudBeat.Game
{
    public sealed partial class IslandRun
    {
        private bool _mobileRendering;
        private Camera _coveredCamera;
        private UniversalAdditionalCameraData _coveredCameraData;
        private int _worldMask;
        private CameraClearFlags _worldClearFlags;
        private bool _worldShadows;

        internal bool MenuWorldHidden => _mobileRendering && Phase == RunPhase.Menu;

        private void ApplyPhaseRendering(bool postProcessing)
        {
            if (!_mobileRendering) return;
            int fps = Phase == RunPhase.Playing ? 60 : 30;
            if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;

            // The opaque menu owns separate cameras for its 3D portraits.
            // Keep the stage camera's AudioListener and screen clear alive.
            if (MenuWorldHidden && _camera)
            {
                if (_coveredCamera != _camera)
                {
                    _coveredCamera = _camera;
                    _worldMask = _camera.cullingMask;
                    _worldClearFlags = _camera.clearFlags;
                    _coveredCameraData = _camera.GetComponent<UniversalAdditionalCameraData>();
                    _worldShadows = _coveredCameraData && _coveredCameraData.renderShadows;
                    _camera.cullingMask = 0;
                    _camera.clearFlags = CameraClearFlags.SolidColor;
                    if (_coveredCameraData) _coveredCameraData.renderShadows = false;
                }
                // A settings change may have reapplied the user's effects.
                if (_coveredCameraData) _coveredCameraData.renderPostProcessing = false;
                return;
            }

            // The same song can start without Prepare. A different island
            // creates a new camera which must keep its own authored settings.
            if (_coveredCamera && _coveredCamera == _camera)
            {
                _camera.cullingMask = _worldMask;
                _camera.clearFlags = _worldClearFlags;
                if (_coveredCameraData)
                {
                    _coveredCameraData.renderShadows = _worldShadows;
                    _coveredCameraData.renderPostProcessing = postProcessing;
                }
            }
            _coveredCamera = null;
            _coveredCameraData = null;
        }
    }
}
