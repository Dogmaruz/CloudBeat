using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.World
{
    public sealed partial class WinterGuests
    {
        private sealed partial class Rig
        {
            public Transform visitorEyes, visitorGleam, visitorCap, visitorBell, visitorScarf;
            public Transform visitorLeftEar, visitorRightEar, visitorLeftFoot, visitorRightFoot;
        }

        // One pair of lids and one moving pair of catchlights, drawn in the
        // same material as the rest of the face. The brow stays on the head.
        private void VisitorEyes(Rig rig, float spacing, float y, float z, float radius, int iris)
        {
            rig.visitorEyes = Joint(rig.head, "Lids and irises", P(0,y,z));
            rig.visitorGleam = Joint(rig.visitorEyes, "Starlight in the eyes", Vector3.zero);
            var eyes = new Shape();
            var lights = new Shape();
            for (int side=-1; side<=1; side+=2)
            {
                float x=side*spacing;
                Vector3 At(float u,float v,float depth) => P(x+radius*u,radius*v,radius*depth);
                eyes.Oval(At(0,0,0),.86f*radius,radius,.51f*radius,Ink,-side*5,16);
                eyes.Oval(At(0,-.13f,.284f),.73f*radius,.807f*radius,.28f*radius,iris,0,14);
                eyes.Oval(At(-.053f,.093f,.417f),.585f*radius,.707f*radius,.204f*radius,0x180f30,0,14);
                eyes.Curve(At(-side*.73f,.32f,.17f),At(0,1.44f,.03f),At(side*.96f,.45f,0),
                    .084f*radius,.107f*radius,Ink,7,5);
                eyes.Curve(At(side*.65f,.68f,.02f),At(side*.95f,.56f,.05f),At(side*1.18f,.87f,0),
                    .15f*radius,.006f*radius,Ink,5,6);
                lights.Oval(At(-.218f,.337f,.605f),.261f*radius,.286f*radius,.094f*radius,White,-21);
                lights.Bead(At(.286f,-.307f,.534f),.139f*radius,Ice);
                lights.Bead(At(.069f,-.593f,.491f),.079f*radius,White);
            }
            Finish(rig.visitorEyes,eyes);
            Finish(rig.visitorGleam,lights);
        }

        private static void BlinkAndLook(Rig actor, float time, float phase)
        {
            // A quick close, slower release and a little lift in the upper lid.
            float t=Repeat(time,1.87f);
            float open=1-SmoothStep(0,1,InverseLerp(.015f,.072f,t))+
                SmoothStep(0,1,InverseLerp(.08f,.187f,t));
            actor.visitorEyes.localScale=P(1,.09f+open*(.92f+.05f*Sin(phase*.36f)),1);
            actor.visitorEyes.localRotation=Quaternion.Euler(0,0,1.46f*Cos(phase*.4f));
            actor.visitorGleam.localPosition=P(.013f*Sin(.52f*phase),.009f*Cos(phase*.7f),.001f);
            actor.visitorGleam.localScale=P(1,open*(1+.23f*Sin(phase*1.37f)),open);
        }

        private static void AnimateElf(Rig actor, float clock, float beat, float hello, float side)
        {
            float sway=Sin(.5f*beat), bounce=Cos(beat-.42f);
            float welcome=Sin(beat+.24f*Sin(.53f*beat));
            // Feet stay under the body as it bends at the waist and tips its cap.
            actor.body.localPosition=P(.073f*sway,.622f+.044f*bounce,.031f*Sin(.5f*beat+.7f));
            actor.body.localRotation=Quaternion.Euler(3*Sin(beat),9*sway,5*sway);
            actor.right.localRotation=Quaternion.Euler(9+10*Cos(beat),-9,
                27+hello*(83+22*welcome));
            actor.wrist.localRotation=Quaternion.Euler(15,11*Sin(beat),hello*34*Sin(beat-.72f));
            actor.left.localRotation=Quaternion.Euler(-16-11*bounce,0,-29-13*Cos(beat)-8*sway);
            actor.head.localRotation=Quaternion.Euler(-11+6*Sin(beat-.57f),
                side*(6*hello-10*Cos(.5f*beat)),8*Sin(.5f*beat-.75f));
            actor.visitorCap.localRotation=Quaternion.Euler(5*sway,3*Sin(beat),-7*Sin(beat-.88f));
            actor.visitorBell.localRotation=Quaternion.Euler(12*Cos(beat),0,27*Sin(beat-1.59f));
            actor.visitorScarf.localRotation=Quaternion.Euler(-14-9*bounce,-6,-16+14*Sin(beat-1.43f));
            BlinkAndLook(actor,clock+.28f,beat);
        }

        private static void AnimatePuff(Rig actor, float clock, float beat, float hello, float side)
        {
            // Rise and fall are a parabola followed by a soft landing. The feet
            // fold underneath at take-off and open again before the next bounce.
            float cycle=Repeat(beat/(2*Tau),1);
            float t=InverseLerp(.18f,.86f,cycle);
            float hop=hello*4*t*(1-t);
            float squash=1-.13f*hello*Max(0,Cos(Tau*(cycle-.028f)*2.0f))*(1-hop);
            float tilt=Sin(beat*.5f);
            actor.body.localPosition=P(.073f*tilt,.83f*squash+.585f*hop,0);
            actor.body.localScale=P(1+(1-squash)*.46f,squash,1);
            actor.body.localRotation=Quaternion.Euler(6*Sin(beat),12*Cos(.5f*beat),tilt*(2+9*hop));
            actor.head.localRotation=Quaternion.Euler(-11+4*Cos(beat),side*(5+11*Sin(.5f*beat)),6*Sin(beat-.3f));
            float spread=37+hello*(19+69*hop);
            actor.left.localRotation=Quaternion.Euler(-22+7*tilt,0,-spread-12*Sin(beat));
            actor.right.localRotation=Quaternion.Euler(-22-7*tilt,0,spread-12*Sin(beat));
            actor.visitorLeftFoot.localRotation=Quaternion.Euler(-36*hop,0,-18*hop);
            actor.visitorRightFoot.localRotation=Quaternion.Euler(29*hop,0,22*hop);
            actor.tail.localRotation=Quaternion.Euler(15*Sin(beat),16*Cos(.5f*beat),21*Cos(beat-.68f));
            actor.visitorLeftEar.localRotation=Quaternion.Euler(-13*tilt,0,9*Sin(beat-.9f)+13*hop);
            actor.visitorRightEar.localRotation=Quaternion.Euler(-15*tilt,0,8*Sin(beat-1.22f)-14*hop);
            actor.visitorBell.localRotation=Quaternion.Euler(11*tilt,0,22*Sin(beat-1.11f));
            actor.visitorScarf.localRotation=Quaternion.Euler(-11-16*hop,0,-12+17*Cos(beat));
            BlinkAndLook(actor,clock+.68f,beat);
        }

        private static void AnimateFawn(Rig actor, float run, float grade, float side, float clock, float hello)
        {
            Trot(actor,run,grade,side);
            float phase=Tau*run/1.48f;
            // The one playful bound is tied to the approach, not wall time.
            // Blend out of the underlying trot and return to the exact hoof
            // contacts when the animal touches down.
            float t=InverseLerp(-2.19f,-.52f,run);
            float lift=4*t*(1-t);
            float tuck=SmoothStep(0,1,lift);
            actor.body.localPosition+=Vector3.up*(.48f*lift);
            actor.body.localRotation=Quaternion.Euler(Atan(grade)*Rad2Deg+12*lift*(2*t-1),0,side*6*tuck);
            actor.head.localRotation=Quaternion.Euler(-11+4*Cos(phase*2)-7*lift,
                side*(7+hello*(11+11*lift)+4*Cos(phase)),5*Sin(phase)-7*side*lift);
            actor.tail.localRotation=Quaternion.Euler(19*Sin(phase)+24*lift,0,21*Cos(phase));
            actor.visitorLeftEar.localRotation=Quaternion.Euler(-22*tuck,14*Sin(phase),13*Cos(phase)+7*lift);
            actor.visitorRightEar.localRotation=Quaternion.Euler(-18*tuck,-12*Sin(phase),-11*Cos(phase-.36f)-8*lift);
            actor.visitorScarf.localRotation=Quaternion.Euler(-23-16*Cos(phase),7*Sin(phase),-31+14*Sin(phase));
            actor.visitorBell.localRotation=Quaternion.Euler(-9-9*Cos(phase*2),0,19*Sin(phase));
            BlinkAndLook(actor,clock+.11f,phase);
            if (lift<=0) return;
            for (int i=0;i<4;++i)
            {
                float stagger=i%2==0 ? 9 : -9;
                float thigh=(i<2 ? -59 : 61)+stagger;
                float calf=(i<2 ? 94 : -73)-stagger;
                actor.thighs[i].localRotation=Quaternion.Slerp(actor.thighs[i].localRotation,Quaternion.Euler(thigh,0,0),tuck);
                actor.calves[i].localRotation=Quaternion.Slerp(actor.calves[i].localRotation,Quaternion.Euler(calf,0,0),tuck);
                actor.hooves[i].localRotation=Quaternion.Slerp(actor.hooves[i].localRotation,Quaternion.Euler(i<2 ? 18 : 28,0,0),tuck);
            }
        }
    }
}
