using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.World
{
    // One cast per winter stage. Only one rig is active at a time; the same
    // actors greet the player on the second half of the route. No colliders.
    public sealed partial class WinterGuests : IDisposable
    {
        private enum Guest { Elf, Fawn, Puff, Frost, Snow }

        // Signed stations on the SnowChimes centreline. Kept between the
        // cottage lampposts, on stretches with a clear view of the shoulder.
        private static readonly (float station, Guest guest)[] Visits = {
            (54, Guest.Elf), (90, Guest.Snow), (-125, Guest.Fawn), (197, Guest.Puff),
            (-267, Guest.Frost), (344, Guest.Elf), (-416, Guest.Puff),
            (-450, Guest.Snow), (490, Guest.Fawn), (-564, Guest.Frost), (636, Guest.Elf)
        };

        private sealed partial class Rig
        {
            public Transform root, body, head, left, right, tail, wrist;
            public Transform[] thighs, calves, hooves;
        }

        private readonly Transform company;
        private readonly Material cloth;
        private readonly Material shade;
        private readonly Transform footprint;
        private readonly List<Mesh> pieces = new List<Mesh>();
        private readonly Rig[] rigs;
        private readonly IslandRoute route;
        private const float Tau = 2 * PI;
        private bool disposed;

        public int EncounterCount => Visits.Length;
        public int ActiveIndex { get; private set; } = -1;
        public float Ahead { get; private set; }
        public Transform ActiveGuest => Active?.root;
        public Transform ActiveHead => Active?.head;
        private Rig Active => ActiveIndex < 0 ? null : rigs[(int)Visits[ActiveIndex].guest];

        public WinterGuests(Transform parent, IslandRoute path)
        {
            route = path;
            company = Joint(parent, "Snow Chimes • holiday visitors", Vector3.zero);
            cloth = new Material(Resources.Load<Shader>("RadioArchipelago/WinterCloth"))
            {
                name = "Snow Chimes • wool, velvet and gilt",
                hideFlags = HideFlags.DontSave
            };

            rigs = new[] { Elf(), Fawn(), Puff(), Frost(), Snowman() };
            foreach (var actor in rigs) actor.root.gameObject.SetActive(false);
            shade = new Material(Resources.Load<Shader>("RadioArchipelago/WinterFootprint")) {hideFlags=HideFlags.DontSave};
            footprint = Joint(company,"Contact shade",Vector3.zero);
            var plane = new Mesh { name="Guest contact", hideFlags=HideFlags.DontSave };
            plane.vertices = new[] { P(-1,0,-1), P(-1,0,1), P(1,0,1), P(1,0,-1) };
            plane.triangles = new[] { 0,1,2, 0,2,3 };
            plane.UploadMeshData(true);
            pieces.Add(plane);
            footprint.gameObject.AddComponent<MeshFilter>().sharedMesh=plane;
            var surface=footprint.gameObject.AddComponent<MeshRenderer>();
            surface.sharedMaterial=shade;
            surface.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            footprint.gameObject.SetActive(false);
        }

        public void Tick(float distance, float clock)
        {
            if (disposed) return;
            int visit = -1;
            for (int i = 0; i < Visits.Length; ++i)
            {
                float gap = Abs(Visits[i].station) - distance;
                if (gap < -6 || gap > 28) continue;
                visit = i;
                break;
            }
            if (visit != ActiveIndex)
            {
                if (ActiveIndex >= 0) Active.root.gameObject.SetActive(false);
                ActiveIndex = visit;
                if (visit >= 0) Active.root.gameObject.SetActive(true);
                footprint.gameObject.SetActive(visit>=0);
            }
            if (visit < 0) return;

            Rig actor = Active;
            var (mark, kind) = Visits[visit];
            float side = Sign(mark);
            float station = Abs(mark);
            float run = 0;
            float offset = kind == Guest.Snow ? 4.26f : kind == Guest.Frost ? 4.07f : 4.04f;
            if (kind == Guest.Fawn)
            {
                // Both the stride and travel depend on actual chart distance.
                // A pause, tempo change or rewind cannot slide the hooves.
                run = Clamp(.32f * (distance - station + 1), -9, 3);
                station -= run;
                offset = 3.92f + .16f * Sin(run * .84f);
            }
            Ahead = station - distance;
            var frame = route.Evaluate(station);
            float tilt = kind == Guest.Fawn ? -7.65f * Cos(.84f * run) : Lerp(29, 11, InverseLerp(1, 21, Ahead));
            Vector3 foot = frame.Position + side * offset * frame.Right + Vector3.up * (kind == Guest.Frost ? .064f : .03f);
            actor.root.SetPositionAndRotation(foot, frame.Rotation * Quaternion.Euler(0, 180 + tilt * side, 0));
            float beat = clock * (Tau * 128 / 60) + visit;
            float hello = SmoothStep(0, 1, InverseLerp(24, 11, Ahead));
            float size = SmoothStep(0, 1, InverseLerp(28, 22, Abs(mark) - distance));
            actor.root.localScale = Vector3.one * (size * (kind==Guest.Frost ? 1.095f : 1.06f));
            footprint.SetPositionAndRotation(foot+Vector3.up*.034f,Quaternion.LookRotation(frame.SurfaceTangent,Vector3.up));
            footprint.localScale = size * (kind==Guest.Fawn ? P(.59f,1,1.08f) :
                kind==Guest.Snow || kind==Guest.Frost ? P(1.19f,1,1.06f) : P(.86f,1,.71f));
            switch (kind)
            {
                case Guest.Elf: AnimateElf(actor,clock,beat,hello,side); break;
                case Guest.Frost: AnimateFrost(actor,clock,beat,hello,side,Ahead); break;
                case Guest.Puff: AnimatePuff(actor,clock,beat,hello,side); break;
                case Guest.Fawn: AnimateFawn(actor,run,frame.Grade,side,clock,hello); break;
                case Guest.Snow: AnimateSnowman(actor,clock,beat,hello,side); break;
            }
        }

        private static void Trot(Rig rig, float run, float grade, float side)
        {
            const float stride = 1.48f, contact = .42f;
            float cycle = run / stride;
            float phase = Tau * cycle;
            float bounce = .051f * Cos(phase * 2);
            rig.body.localPosition = Vector3.up * (.96f + bounce);
            rig.body.localRotation = Quaternion.Euler(Atan(grade) * Rad2Deg, 0, 0);
            rig.head.localRotation = Quaternion.Euler(-9 + 4 * Cos(phase * 2), 14 * side, 6 * Sin(phase));
            rig.tail.localRotation = Quaternion.Euler(12 * Sin(phase), 0, 20 * Cos(phase));
            for (int i = 0; i < 4; ++i)
            {
                // Diagonally paired trot. During stance the hoof moves back
                // exactly one metre for each metre travelled by its shoulder.
                float t = Repeat(cycle + (i == 0 || i == 3 ? 0 : .5f) + .21f, 1);
                float swing = InverseLerp(contact, 1, t);
                float forward = stride * (t < contact ? contact * .5f - t :
                    contact * (SmoothStep(0, 1, swing) - .5f));
                float lift = .255f * Sin(PI * swing);
                float down = .79f + bounce - lift;
                float bend = Acos(Clamp01(Sqrt(forward * forward + down * down) / .86f)) * Rad2Deg;
                if (i >= 2) bend = -bend;
                float reach = Atan2(-forward, down) * Rad2Deg;
                rig.thighs[i].localRotation = Quaternion.Euler(reach - bend, 0, 0);
                rig.calves[i].localRotation = Quaternion.Euler(2 * bend, 0, 0);
                rig.hooves[i].localRotation = Quaternion.Euler(-reach - bend + 18 * Sin(Tau * swing), 0, 0);
            }
        }

        private Rig Actor(string label, float pivot)
        {
            var rig = new Rig { root = Joint(company, label, Vector3.zero) };
            rig.body = Joint(rig.root, "Coat", Vector3.up * pivot);
            return rig;
        }

        private static Transform Joint(Transform parent, string label, Vector3 local)
        {
            var node = new GameObject(label).transform;
            node.SetParent(parent, false);
            node.localPosition = local;
            return node;
        }

        private void Finish(Transform joint, Shape part)
        {
            var mesh = part.Bake(joint.name);
            pieces.Add(mesh);
            joint.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = joint.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = cloth;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            ActiveIndex = -1;
            if (company != null) { company.gameObject.SetActive(false); Release(company.gameObject); }
            foreach (var mesh in pieces) Release(mesh);
            pieces.Clear();
            Release(cloth);
            Release(shade);
        }

        private static void Release(UnityEngine.Object item)
        {
            if (item == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(item);
            else UnityEngine.Object.DestroyImmediate(item);
        }
    }
}

