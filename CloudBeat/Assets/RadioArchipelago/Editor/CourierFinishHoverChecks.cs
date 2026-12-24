using System;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    /// <summary>The reward passage faces forward without spinning or moving gameplay geometry.</summary>
    public static class CourierFinishHoverChecks
    {
        public static void Run()
        {
            foreach (int fps in new[] { 30, 60, 120 })
                using (var fixture = new Fixture())
                {
                    fixture.Motion.PlayFinishRun();
                    Require(fixture.Motion.IsFinishRun, "The collection passage must use the running pose.");
                    float first = Turn(fixture, 2, fps);
                    float second = Turn(fixture, 2, fps);
                    float third = Turn(fixture, 2, fps);
                    Require(Mathf.Abs(first) < .1f && Mathf.Abs(second) < .1f && Mathf.Abs(third) < .1f,
                        "Finish collection must remain forward-facing without continuous axial turns; " + fps +
                        " fps: " + first + ", " + second + ", " + third + ".");
                    Require(fixture.SupportChanges >= 15 && fixture.MaximumStride > .06f && fixture.MinimumStride < -.06f,
                        "A grounded run must transfer weight between feet and move each foot past the other.");
                    fixture.Motion.SetPaused(true);
                    var paused = fixture.Snapshot();
                    fixture.Motion.SimulateSprings(.2f);
                    fixture.Motion.SimulateSprings(.2f);
                    fixture.RequireSnapshot(paused, "Pausing must freeze the finish run.");
                    fixture.Motion.SetPaused(false);
                    fixture.Motion.SetFacing(25);
                    Require(Mathf.Abs(Turn(fixture, 2, fps)) < .1f,
                        "Resumed collection must still face forward even while the gameplay pointer steers laterally.");
                    fixture.Motion.SetFacing(0);
                    fixture.Motion.PlayIdle();
                    Require(fixture.Motion.IsMenuDance && !fixture.Motion.IsFinishRun,
                        "Finishing must switch the body to its menu dance.");
                    fixture.Motion.SimulateSprings(1f/fps);
                    fixture.RequireGameplayRest();
                    fixture.Motion.ResetMotion();
                    fixture.RequireSnapshot(fixture.Rest, "Reset must restore the authored visual and clear finish rotation.");
                    fixture.Motion.PlayIdle();
                    Require(Mathf.Abs(Turn(fixture, 2, fps)) < 5,
                        "Starting idle again must not inherit continuous finish rotation.");
                }
            CheckEntryContinuity();
            Debug.Log("RADIO_FINISH_RUN PASS: alternating grounded steps and dance handoff at 30/60/120 fps, smooth entry, pause, restart and unchanged root/collider.");
        }

        private static void CheckEntryContinuity()
        {
            using (var fixture = new Fixture())
            {
                fixture.Motion.PlayJump(1.6f);
                fixture.Motion.SetFlightProgress(.8f);
                fixture.Motion.SimulateSprings(.08f);
                float before = fixture.Heading();
                fixture.Motion.PlayFinishRun();
                Require(Mathf.Abs(Mathf.DeltaAngle(before, fixture.Heading())) < .01f,
                    "Entering finish collection must not snap the rendered heading.");
                fixture.Motion.SimulateSprings(1f / 120);
                Require(Mathf.Abs(Mathf.DeltaAngle(before, fixture.Heading())) < 2,
                    "The previous air pose must settle smoothly rather than snap to the forward heading.");
                for (int i = 0; i < 60; i++) fixture.Motion.SimulateSprings(1f / 120);
                Require(Mathf.Abs(fixture.Heading()) < .1f,
                    "After the short entry settle the courier must look forward along the collection path.");
                fixture.RequireGameplayRest();
            }
        }

        private static float Turn(Fixture fixture, float seconds, int fps)
        {
            float elapsed = 0, previous = fixture.Heading(), sum = 0;
            while (elapsed < seconds - .000001f)
            {
                float dt = Mathf.Min(1f / fps, seconds - elapsed);
                fixture.Motion.SimulateSprings(dt); elapsed += dt;
                float next = fixture.Heading(), delta = Mathf.DeltaAngle(previous, next);
                Require(Mathf.Abs(delta) < .06f,
                    "Settled finish yaw must remain forward rather than continuing a turn.");
                sum += delta; previous = next;
                if (fixture.Motion.IsFinishRun) fixture.CheckStep();
                fixture.RequireGameplayRest();
            }
            return sum;
        }

        private readonly struct PoseSnapshot
        {
            internal readonly Vector3 Position, Scale;
            internal readonly Quaternion Rotation;
            internal PoseSnapshot(Transform transform)
            { Position = transform.localPosition; Rotation = transform.localRotation; Scale = transform.localScale; }
        }

        private sealed class Fixture : IDisposable
        {
            private readonly GameObject root;
            private readonly CapsuleCollider collider;
            private readonly Vector3 rootPosition, rootScale;
            private readonly Quaternion rootRotation;
            internal readonly CourierMotion Motion;
            internal readonly Transform Visual;
            internal readonly PoseSnapshot Rest;
            private readonly Transform left, right;
            private int supportingFoot;
            internal int SupportChanges;
            internal float MinimumStride, MaximumStride;

            internal Fixture()
            {
                root = new GameObject("Courier finish run check") { hideFlags = HideFlags.HideAndDontSave };
                root.transform.SetPositionAndRotation(new Vector3(11, 2, -3), Quaternion.Euler(5, 27, -3));
                root.transform.localScale = new Vector3(.47f, .55f, .51f);
                rootPosition = root.transform.position; rootRotation = root.transform.rotation; rootScale = root.transform.localScale;
                collider = root.AddComponent<CapsuleCollider>(); collider.radius = .34f; collider.height = 1.5f;
                Visual = new GameObject("visual").transform; Visual.SetParent(root.transform, false);
                Visual.localPosition = new Vector3(.1f, .2f, -.1f);
                Visual.localRotation = Quaternion.Euler(0, 17, 0);
                Visual.localScale = new Vector3(1.2f, .9f, 1.1f); Rest = new PoseSnapshot(Visual);
                Motion = root.AddComponent<CourierMotion>(); Motion.ManualSimulation = true;
                // Use the short-legged modular rig path with known sole markers.
                // The nonuniform parent scale must not shift a planted foot.
                left = Foot(-.18f);
                right = Foot(.18f);
                root.AddComponent<CourierWardrobeRig>();
                Motion.ConfigureRig(new CourierRigBinding {
                    visualPivot = Visual, leftFoot = left, rightFoot = right,
                    blinkRenderer = Visual.gameObject.AddComponent<SkinnedMeshRenderer>()
                });
                Transform Foot(float x)
                {
                    var foot = new GameObject("Ankle").transform;
                    foot.SetParent(Visual, false);
                    foot.localPosition = new Vector3(x, .38f, 0);
                    return foot;
                }
            }

            internal void CheckStep()
            {
                float SoleHeight(Transform foot) => root.transform.InverseTransformPoint(
                    foot.TransformPoint(Vector3.down * .38f)).y;
                float l = SoleHeight(left), r = SoleHeight(right);
                Require(Mathf.Abs(Mathf.Min(l, r)) < .001f, "At least one sole must meet the finish surface on every frame.");
                float stride = left.localPosition.z - right.localPosition.z;
                MinimumStride = Mathf.Min(MinimumStride, stride);
                MaximumStride = Mathf.Max(MaximumStride, stride);
                if (Mathf.Abs(l - r) < .02f) return;
                int planted = l < r ? -1 : 1;
                if (supportingFoot != 0 && planted != supportingFoot) SupportChanges++;
                supportingFoot = planted;
            }

            internal float Heading()
            {
                Vector3 forward = Quaternion.Inverse(Rest.Rotation) * Visual.localRotation * Vector3.forward;
                return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            }

            internal PoseSnapshot Snapshot() => new PoseSnapshot(Visual);
            internal void RequireSnapshot(PoseSnapshot expected, string message)
            {
                Require((Visual.localPosition - expected.Position).sqrMagnitude < .00000001f
                    && (Visual.localScale - expected.Scale).sqrMagnitude < .00000001f
                    && Quaternion.Angle(Visual.localRotation, expected.Rotation) < .01f, message);
                RequireGameplayRest();
            }

            internal void RequireGameplayRest()
            {
                Require(root.transform.position == rootPosition && root.transform.localScale == rootScale
                    && Quaternion.Angle(root.transform.rotation, rootRotation) < .01f,
                    "The running pose must keep the gameplay root fixed.");
                Require(collider.radius == .34f && collider.height == 1.5f && collider.enabled,
                    "The running pose must preserve gameplay contacts and reward colliders.");
            }

            public void Dispose() => UnityEngine.Object.DestroyImmediate(root);
        }

        private static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }
    }
}
