using System;
using UnityEngine;

namespace CloudBeat.Game.Editor
{
    public static class JumpPhysicsChecks
    {
        public static void Run()
        {
            float lastHeight=0;
            for (int step=0; step<=320; step++)
            {
                float distance=step/32f;
                float height=JumpPhysics.HeightForDistance(distance);
                Check(float.IsFinite(height) && height>=lastHeight && height<=JumpPhysics.HeightLimit,
                    "Height must stay within the camera envelope.");
                lastHeight=height;
            }
            Near(JumpPhysics.HeightForDistance(0),0,"stationary support");
            Near(JumpPhysics.HeightForDistance(2),.82f,"short span");
            Near(JumpPhysics.HeightForDistance(3),1.21f,"long span");
            Near(JumpPhysics.HeightForDistance(8),2f,"camera limit");
            const float floor=.3f;
            foreach (float height in new[] {.35f, 1.21f, 2f, -.8f})
            {
                Near(JumpPhysics.JumpY(floor,height,-.01f),floor,"before takeoff");
                Near(JumpPhysics.JumpY(floor,height,0),floor,"at takeoff");
                Near(JumpPhysics.JumpY(floor,height,JumpPhysics.ApexAt),floor+height,"at apex");
                Near(JumpPhysics.JumpY(floor,height,1),floor,"landing on the beat");
                float last=0;
                for (int i=1;i<=240;i++)
                {
                    float t=i/240f;
                    float h=(JumpPhysics.JumpY(floor,height,t)-floor)/height;
                    Check(float.IsFinite(h) && h>=-.00001f && h<=1.00001f,"Overshoot in flight.");
                    Check(t<=JumpPhysics.ApexAt ? h>=last-.00001f : h<=last+.00001f,"Unexpected second peak.");
                    last=h;
                }
            }
            Check(JumpPhysics.JumpY(0,1,1.25f)<JumpPhysics.JumpY(0,1,1.05f)
                && JumpPhysics.JumpY(0,1,1.05f)<0,"A missed landing must keep falling.");
            Check(JumpPhysics.IsPerfect(.249f,false,false) && !JumpPhysics.IsPerfect(.251f,false,false)
                && !JumpPhysics.IsPerfect(.21f,true,false) && JumpPhysics.IsPerfect(.21f,true,true),
                "Landing precision changed.");
            var score=new ComboScore();
            Check(score.Apply(false)==25 && score.Streak==0 && score.Multiplier==1,
                "An edge landing must not start a precision chain.");
            for (int i=1;i<=32;i++)
            {
                int expected=i<8?1:i<16?2:i<24?3:4;
                Check(score.Apply(true)==50*expected && score.Streak==i && score.Multiplier==expected,
                    "Wrong chain reward at landing "+i);
            }
            int before=score.Value;
            Check(score.Apply(false)==25 && score.Streak==0 && score.Multiplier==1 && score.Value==before+25,
                "An edge landing at x4 must earn only 25 and clear the whole streak.");
            Check(score.Apply(true)==50 && score.Streak==1 && score.Multiplier==1,
                "The next centred hit must begin a new streak.");
            before=score.Value;
            score.BreakStreak();
            Check(score.Streak==0 && score.Multiplier==1 && score.Value==before && score.Apply(false)==25,
                "Missing a marker must reset the multiplier without losing collected points.");
            score.Reset();
            Check(score.Value==0 && score.Streak==0 && score.Multiplier==1,"New attempt carried rewards.");
            Debug.Log("CLOUD_BEAT_FLIGHT PASS: signed arcs, peak, landing, missed pad, scoring.");
        }

        static void Near(float actual,float expected,string detail) =>
            Check(Mathf.Abs(actual-expected)<.00001f,detail);
        static void Check(bool ok,string detail)
        {
            if(!ok) throw new InvalidOperationException("Cloud Beat flight: "+detail);
        }
    }
}
