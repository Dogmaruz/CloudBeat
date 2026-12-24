using System;
using UnityEngine;

namespace RadioArchipelago.World
{
    /// <summary>One presentation-only transition after the last native reward contact.</summary>
    public sealed class IslandFinishCelebration
    {
        public const float Duration = 3.6f;
        public const float TurnSeconds = .76f;
        public const float CameraSeconds = 1.03f;
        private int lastFrame;
        private Vector3 origin, cameraFrom, cameraTo;
        private Quaternion heading, rotationFrom, rotationTo;
        private float fieldOfViewFrom, surface, bodyHeight;
        private Transform left, right;
        private Vector3 soleLeft, soleRight;
        private IslandFinishFireworks fireworks;
        public bool Started { get; private set; }
        public int CollectedCoinsAtStart { get; private set; }
        public float Elapsed { get; private set; }
        public float Turn => Mathf.SmoothStep(0, 1, Elapsed / TurnSeconds);
        public float CameraBlend => Mathf.SmoothStep(0, 1, Elapsed / CameraSeconds);
        public Vector3 Offset { get; private set; }
        public Quaternion Rotation => heading * Quaternion.Euler(0, Turn * 180f, 0) *
            Quaternion.Slerp(Quaternion.identity, CourierMotion.MenuSway(Elapsed), Turn);
        public int BurstCount => fireworks?.VisibleBursts ?? 0;
        public bool FireworksVisible => fireworks != null && fireworks.Visible;
        public Vector3 FireworksCenter => fireworks != null ? fireworks.Center : origin;

        public bool TryBegin(bool won, int coins, Vector3 position, Quaternion forward, int frame)
        {
            if (!won || Started) return false;
            if (coins < 0 || !float.IsFinite(position.sqrMagnitude))
                throw new ArgumentException("The finish needs a valid native position and collection count.");
            origin = position;
            heading = forward;
            lastFrame = frame;
            CollectedCoinsAtStart = coins;
            Started = true;
            return true;
        }

        public void Advance(float dt, int frame)
        {
            if (!Started || frame == lastFrame || !float.IsFinite(dt) || dt <= 0) return;
            lastFrame = frame;
            Elapsed = Mathf.Min(Duration, Elapsed + dt);
        }

        internal void FrameCourier(Transform root, Transform courier, Renderer[] renderers,
            Camera camera, float ground)
        {
            surface = ground;
            Bounds body = CourierVisualBounds.MeasureBody(renderers);
            Bounds full = CourierVisualBounds.Measure(renderers);
            bodyHeight = Mathf.Max(.1f, body.size.y);
            // Sample the contact planes once. Track their motion with the same two feet as the menu.
            foreach (var bone in courier.GetComponentsInChildren<Transform>())
            {
                if (bone.name == "foot.L") left = bone;
                if (bone.name == "foot.R") right = bone;
            }
            if (left != null && right != null)
            {
                soleLeft = left.InverseTransformPoint(left.position + Vector3.up * (body.min.y - left.position.y));
                soleRight = right.InverseTransformPoint(right.position + Vector3.up * (body.min.y - right.position.y));
            }

            cameraFrom = camera.transform.position;
            rotationFrom = camera.transform.rotation;
            fieldOfViewFrom = camera.fieldOfView;
            var forward = heading * Vector3.forward;
            var groundPoint = new Vector3(origin.x, surface, origin.z);
            // Reserve room for horizontal sways, long scarves, hats and radio antennas.
            float width = Mathf.Max(full.size.x, full.size.z);
            float screenHeight = Mathf.Max(bodyHeight * 2.85f, full.size.y * 1.93f,
                width * 1.33f / Mathf.Max(.25f, camera.aspect));
            float distance = screenHeight / (2 * Mathf.Tan(20f * Mathf.Deg2Rad));
            cameraTo = groundPoint + Vector3.up * (screenHeight * .36f) - forward * distance;
            rotationTo = Quaternion.LookRotation(groundPoint + Vector3.up * (screenHeight * .258f) - cameraTo);
            fireworks = new IslandFinishFireworks(root, groundPoint, heading, screenHeight, camera.aspect);
        }

        public void Present(Transform anchor, Camera camera, float hover)
        {
            Vector3 native = anchor.position;
            anchor.SetPositionAndRotation(origin, Rotation);
            float bottom = origin.y - hover;
            if (left != null && right != null)
                bottom = Mathf.Min(left.TransformPoint(soleLeft).y, right.TransformPoint(soleRight).y);
            anchor.position += Vector3.up * ((surface - bottom) * Mathf.SmoothStep(0, 1, Elapsed / .48f));
            Offset = anchor.position - native;
            if (camera == null || fireworks == null) return;
            float t = CameraBlend;
            camera.fieldOfView = Mathf.Lerp(fieldOfViewFrom, 40, t);
            camera.transform.SetPositionAndRotation(Vector3.Lerp(cameraFrom, cameraTo, t),
                Quaternion.Slerp(rotationFrom, rotationTo, t));
            fireworks.Tick(Elapsed);
        }

        public void Reset()
        {
            fireworks?.Dispose();
            fireworks = null;
            left = right = null;
            Elapsed = 0;
            Started = false;
            CollectedCoinsAtStart = 0;
            Offset = Vector3.zero;
            heading = Quaternion.identity;
        }
    }
}
