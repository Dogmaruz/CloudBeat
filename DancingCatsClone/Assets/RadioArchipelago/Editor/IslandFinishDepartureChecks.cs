using System;
using System.IO;
using System.Reflection;
using RadioArchipelago.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    /// <summary>The established Editor menu action now verifies the common victory sequence.</summary>
    public static class IslandFinishDepartureChecks
    {
        [Serializable] private sealed class Report
        {
            public bool passed, turnVerified, pauseVerified, triggerFrameExcluded, restoredOnRebind, restoredOnDeactivate;
            public int frameRatesChecked;
            public long warmedTickAllocatedBytes;
            public string checkedUtc;
        }

        public static void RunChecks()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Finish checks require stable Edit Mode.");
            CourierFinishHoverChecks.Run();
            var report = new Report { checkedUtc = DateTime.UtcNow.ToString("O") };
            Vector3 at = new Vector3(11, 4, -7);
            Quaternion heading = Quaternion.Euler(0, -53, 0);
            foreach (int fps in new[] { 30, 60, 120 })
            {
                var c = new IslandFinishCelebration();
                Require(!c.TryBegin(false,20,at,heading,10), "A collected coin cannot start the dance.");
                Require(c.TryBegin(true,20,at,heading,11) && c.CollectedCoinsAtStart==20, "Missing final trigger.");
                c.Advance(10,11);
                Require(c.Elapsed==0 && !c.TryBegin(true,99,at,Quaternion.identity,12),
                    "The trigger-frame delta predates the celebration. Later triggers cannot restart it.");
                c.Advance(0,13);
                Require(c.Elapsed==0 && Vector3.Dot(c.Rotation*Vector3.forward,heading*Vector3.forward)>.999f,
                    "The paused turn must still face along the route.");
                float last=0;
                for (int i=0; i<fps*3; i++)
                {
                    c.Advance(1f/fps,14+i);
                    float progress=c.Turn;
                    Require(progress>=last && progress-last<.085f && progress<=1, "The half-turn must be smooth and monotone.");
                    c.Advance(1f/fps,14+i);
                    Require(c.Turn==progress,"Duplicate frame advanced the turn.");
                    last=progress;
                }
                Require(c.CameraBlend==1 && c.Turn==1 && Vector3.Dot(c.Rotation*Vector3.forward,heading*Vector3.back)>.99f,
                    "The final pose must face the viewer.");
                c.Advance(10,10000);
                Require(c.Elapsed==IslandFinishCelebration.Duration, "The victory sequence must have a finite horizon.");
                c.Reset();
                Require(!c.Started && c.Offset==Vector3.zero && c.Elapsed==0, "Retry must clear celebration state.");
                report.frameRatesChecked++;
            }
            report.turnVerified=report.pauseVerified=report.triggerFrameExcluded=true;
            CheckRestoration(false); report.restoredOnRebind=true;
            CheckRestoration(true); report.restoredOnDeactivate=true;
            var warm = new IslandFinishCelebration();
            warm.TryBegin(true,20,at,heading,0);
            warm.Advance(.001f,1);
            long allocated = GC.GetAllocatedBytesForCurrentThread();
            for (int frame=2;frame<10002;frame++) warm.Advance(.00001f,frame);
            report.warmedTickAllocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
            Require(report.warmedTickAllocatedBytes==0,"Celebration clock allocated.");
            report.passed=true;
            const string folder = "Library/RadioArchipelago/FinishCelebration";
            Directory.CreateDirectory(folder);
            File.WriteAllText(folder+"/checks.json", JsonUtility.ToJson(report,true));
            Debug.Log("ISLAND_FINISH_CELEBRATION PASS: collection, turn, pause, rebind and reset.");
        }

        private static void CheckRestoration(bool deactivate)
        {
            var root = new GameObject("Isolated finish binding restoration") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var actor = new GameObject("Gameplay actor").transform; actor.SetParent(root.transform, false);
                var anchor = new GameObject("Presentation anchor").transform; anchor.SetParent(root.transform, false);
                var courier = new GameObject("Courier visual").transform; courier.SetParent(actor, false);
                courier.localPosition = new Vector3(0, -.25f, 0);
                courier.localRotation = Quaternion.Euler(0, 17, 0);
                courier.localScale = Vector3.one * .64f;
                var stage = root.AddComponent<IslandStagePresentation>();
                const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Instance;
                object binding = typeof(IslandStagePresentation).GetMethod("Capture", BindingFlags.NonPublic | BindingFlags.Static)
                    .Invoke(null, new object[] { courier });
                typeof(IslandStagePresentation).GetField("courierBinding", hidden).SetValue(stage, binding);
                typeof(IslandStagePresentation).GetField("actorAnchor", hidden).SetValue(stage, anchor);
                courier.SetParent(anchor, false);
                var c = stage.Celebration;
                c.TryBegin(true,20,Vector3.zero,Quaternion.identity,1);
                c.Advance(2f,2);
                c.Present(anchor,null,0);
                Require(courier.gameObject.activeSelf && courier.localScale==Vector3.one*.64f &&
                    Vector3.Dot(anchor.forward,Vector3.back)>.99f,"The visible hero must turn in place without shrinking.");
                if (deactivate) stage.Deactivate(); else stage.RestoreCourierParent(actor);
                Require(courier.gameObject.activeSelf && courier.parent == actor &&
                    courier.localPosition == new Vector3(0, -.25f, 0) && courier.localScale == Vector3.one * .64f &&
                    Quaternion.Angle(courier.localRotation, Quaternion.Euler(0, 17, 0)) < .01f,
                    "Rebind/deactivation must restore the courier's original visibility, parent and complete local pose.");
                Require(!c.Started && c.Elapsed==0 && c.Offset==Vector3.zero, "Reset must clear the celebration.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }
    }
}
