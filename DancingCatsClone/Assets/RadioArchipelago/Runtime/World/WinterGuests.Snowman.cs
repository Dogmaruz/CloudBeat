using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.World
{
    public sealed partial class WinterGuests
    {
        private sealed partial class Rig
        {
            public Transform snowChest, snowGloveL, snowGloveR, snowEyes, snowLaugh, snowPom, snowScarf, snowBall;
        }

        private const float SnowBase = .575f, SnowWaist = .35f, SnowShoulder = .45f,
            SnowReach = .642f, SnowGrip = .318f, SnowThrowAngle = 19, SnowThrowPlane = .60f;
        private const int SnowPearl = 0xfffaff, SnowSky = 0xcbeaff, SnowShade = 0x8dbce3,
            SnowBerry = 0xc60d46, SnowRose = 0xfe4161, SnowFir = 0x006876, SnowMint = 0x14cfb6;

        private Rig Snowman()
        {
            var rig = Actor("Snowball juggler", SnowBase);
            // A flat footprint stays planted, while the two upper snowballs
            // can turn and lean independently to follow each catch.
            var baseRoll = new Shape();
            baseRoll.Sew((P(0,-.619f,0),0,0,SnowShade),
                (P(0,-.599f,0),.508f,.453f,SnowShade),
                (P(0,-.51f,0),.626f,.56f,SnowSky),
                (P(0,-.38f,0),.695f,.641f,SnowSky),
                (P(.015f,-.21f,0),.752f,.689f,SnowSky),
                (P(.013f,-.051f,0),.762f,.707f,0xe4f6ff),
                (P(0,.157f,0),.712f,.66f,SnowPearl),
                (P(0,.29f,0),.626f,.586f,SnowPearl),
                (P(-.016f,.398f,0),.515f,.478f,SnowPearl),
                (P(0,.46f,0),.369f,.34f,SnowSky),
                (P(0,.51f,0),0,0,SnowShade));
            for (int i=0; i<10; ++i)
            {
                float a = Tau*i/10;
                baseRoll.Oval(P(.56f*Cos(a),-.544f,.50f*Sin(a)),.196f,.086f+.036f*Sin(a*3),.172f,SnowSky);
            }
            Finish(rig.body,baseRoll);

            var chest = rig.snowChest = Joint(rig.body,"Snow waist",P(0,SnowWaist,0));
            var vest = new Shape();
            vest.Oval(P(0,.323f,0),.547f,.537f,.52f,SnowPearl,0,24);
            for (int j=0; j<2; ++j)
            {
                var button = P(0,.155f+.226f*j,.492f+.021f*j);
                vest.Oval(button,.089f,.089f,.041f,Gold);
                vest.Oval(button+P(0,0,.022f),.066f,.067f,.046f,Navy);
                vest.Bead(button+P(-.015f,.024f,.062f),.015f,White,6);
            }
            // Overlapping rolled welts and contrasting chain stitches.
            vest.Oval(P(0,.64f,0),.577f,.145f,.551f,SnowFir,-7,22);
            vest.Oval(P(0,.69f,.018f),.602f,.127f,.557f,0x04a19b,7,22);
            vest.Oval(P(0,.757f,0),.584f,.119f,.579f,SnowMint,-4,22);
            for (int j=0; j<13; ++j)
            {
                float a=(j-6)*.2f;
                var stitch=P(.58f*Sin(a),.69f-.044f*Sin(a),.57f*Cos(a));
                for (int sign=-1; sign<=1; sign+=2)
                    vest.Stem(stitch,stitch+P(.037f*sign*Cos(a),.046f,-.037f*sign*Sin(a)),.013f,LightGold);
            }
            vest.Oval(P(-.38f,.647f,.427f),.168f,.14f,.134f,SnowMint,21,14);
            Finish(chest,vest);

            rig.snowScarf=Joint(chest,"Fluttering knitted fringe",P(-.37f,.654f,.417f));
            var ends=new Shape();
            ends.Sew((P(-.075f,-.618f,.205f),.12f,.041f,SnowFir),
                (P(-.065f,-.575f,.19f),.132f,.053f,SnowMint),
                (P(-.054f,-.52f,.164f),.126f,.057f,LightGold),
                (P(-.047f,-.487f,.144f),.126f,.06f,LightGold),
                (P(-.036f,-.449f,.115f),.124f,.065f,SnowFir),
                (P(-.019f,-.369f,.1f),.124f,.069f,SnowMint),
                (P(-.006f,-.184f,.077f),.123f,.065f,0x069c97),
                (P(0,0,0),.108f,.07f,SnowFir));
            ends.Flake(P(-.019f,-.283f,.164f),.099f,White);
            for (int j=-2;j<=2;++j)
            {
                Vector3 knot=P(-.075f+.05f*j,-.606f,.205f);
                ends.Stem(knot,knot+P(.022f,-.095f+.013f*Cos(j*5),.019f),.022f,SnowMint,.014f);
            }
            Finish(rig.snowScarf,ends);

            rig.left=SnowTwig(chest,-1,out rig.snowGloveL);
            rig.right=SnowTwig(chest,1,out rig.snowGloveR);
            rig.head=Joint(chest,"Carrot smile",P(0,1.128f,.045f));
            var face=new Shape();
            face.Oval(P(0,0,0),.582f,.514f,.535f,SnowPearl,0,28);
            for(int sign=-1;sign<=1;sign+=2)
            {
                face.Oval(P(sign*.325f,-.1f,.426f),.104f,.069f,.033f,0xff9189,sign*12,14);
                face.Bead(P(sign*.291f,-.08f,.453f),.018f,0xffdaca,6);
                face.Curve(P(sign*.135f,.14f,.498f),P(sign*.21f,.226f,.464f),
                    P(sign*.29f,.138f,.445f),.018f,.012f,0x6f4964,6,6);
            }
            // The carrot curves slightly away from the face. Chunky grooves
            // follow its taper and remain readable from the high game camera.
            var tip=P(-.108f,.024f,.914f);
            face.Curve(P(0,-.053f,.488f),P(-.016f,-.048f,.728f),tip,.1f,.019f,0xff801a,10,14);
            face.Bead(tip,.019f,0xffb438);
            face.Stem(P(-.012f,-.046f,.622f),P(-.017f,-.043f,.638f),.075f,0xe85411,.073f);
            face.Stem(P(-.046f,-.018f,.768f),P(-.051f,-.014f,.78f),.051f,0xe85411,.05f);
            face.Smile(P(0,-.217f,.48f),.192f);
            SnowCap(face);
            Finish(rig.head,face);

            rig.snowEyes=Joint(rig.head,"Blackberry eyes",P(0,.014f,.487f));
            var eyes=new Shape();
            for(int s=-1;s<=1;s+=2)
            {
                eyes.Oval(P(s*.202f,0,0),.092f,.113f,.048f,Navy,0,16);
                eyes.Oval(P(s*.202f,.023f,.019f),.079f,.084f,.037f,Ink,0,14);
                eyes.Bead(P(s*.202f-.022f,.041f,.052f),.029f,White,10);
                eyes.Bead(P(s*.202f+.035f,-.019f,.044f),.012f,Ice);
            }
            Finish(rig.snowEyes,eyes);
            rig.snowLaugh=Joint(rig.head,"Laugh",P(0,-.207f,.469f));
            var laugh=new Shape();
            laugh.Oval(P(0,-.022f,.012f),.116f,.061f,.037f,Ink,0,16);
            laugh.Oval(P(0,-.049f,.042f),.062f,.025f,.012f,SnowRose);
            Finish(rig.snowLaugh,laugh);
            rig.snowPom=Joint(rig.head,"Bobble",P(.298f,.688f,-.048f));
            var pom=new Shape();
            pom.Bead(P(.047f,.104f,0),.168f,SnowPearl,16);
            for(int j=0;j<11;++j)
            {
                float a=Tau*j/11;
                pom.Bead(P(.047f+.13f*Cos(a),.104f+.13f*Sin(a),.027f*Sin(a*3)),.062f,SnowPearl,7);
            }
            Finish(rig.snowPom,pom);
            rig.snowBall=Joint(rig.root,"Flying snowball",Vector3.zero);
            var ball=new Shape();
            ball.Bead(Vector3.zero,.186f,SnowPearl,20);
            for(int j=0;j<7;++j)
            {
                float a=Tau*j/7;
                ball.Bead(P(.158f*Cos(a),.053f*Sin(3*a),.158f*Sin(a)),.033f,SnowSky,7);
            }
            Finish(rig.snowBall,ball);
            return rig;
        }

        private static void SnowCap(Shape cap)
        {
            cap.Sew((P(0,.184f,0),.55f,.52f,SnowBerry),
                (P(0,.263f,0),.59f,.551f,SnowBerry),
                (P(.01f,.382f,0),.558f,.525f,SnowRose),
                (P(.03f,.469f,0),.522f,.473f,Red),
                (P(.065f,.552f,-.008f),.482f,.396f,SnowRose),
                (P(.113f,.63f,-.019f),.404f,.331f,Red),
                (P(.178f,.695f,-.034f),.281f,.224f,SnowBerry),
                (P(.263f,.725f,-.047f),.138f,.112f,Wine),
                (P(.292f,.739f,-.05f),0,0,SnowBerry));
            cap.Oval(P(0,.294f,0),.622f,.119f,.584f,SnowBerry,-2,24);
            for(int j=0;j<30;++j)
            {
                float a=Tau*j/30;
                cap.Oval(P(.576f*Cos(a),.289f-.021f*Cos(a),.54f*Sin(a)),.063f,.105f,.061f,
                    j%2==0?SnowRose:Red,12,8);
            }
            for(int j=-4;j<=4;++j)
            {
                float a=j*.295f;
                var centre=P(.03f+.521f*Sin(a),.475f,.481f*Cos(a));
                var edge=P(.064f*Cos(a),0,-.061f*Sin(a));
                var up=P(-.025f-.03f*Sin(a),.071f,-.043f*Cos(a));
                int colour=j%2==0?White:LightGold;
                cap.Stem(centre-edge,centre+up,.018f,colour);
                cap.Stem(centre+edge,centre+up,.018f,colour);
                cap.Stem(centre-edge,centre-up,.018f,colour);
                cap.Stem(centre+edge,centre-up,.018f,colour);
            }
            cap.Oval(P(-.49f,.389f,.352f),.071f,.173f,.049f,Pine,31);
            cap.Oval(P(-.348f,.418f,.441f),.063f,.133f,.045f,SnowMint,-27);
            cap.Bead(P(-.428f,.321f,.448f),.084f,Gold,12);
            cap.Bead(P(-.452f,.339f,.524f),.024f,White);
        }

        private Transform SnowTwig(Transform chest, int direction, out Transform glove)
        {
            var twig=Joint(chest,"Hazel branch",P(direction*.384f,SnowShoulder,.08f));
            var shape=new Shape();
            var elbow=P(direction*.302f,-.068f,.208f);
            var wrist=P(direction*SnowReach,0,SnowThrowPlane-twig.localPosition.z);
            shape.Curve(Vector3.zero,P(.19f*direction,.04f,.04f),elbow,.067f,.054f,0x6d3540);
            shape.Curve(elbow,P(.42f*direction,-.11f,.39f),wrist,.054f,.038f,0x924848);
            shape.Stem(elbow,P(direction*.419f,-.212f,.211f),.035f,0x663042,.012f);
            shape.Bead(elbow,.055f,0x7d3940);
            Finish(twig,shape);
            glove=Joint(twig,"Fair Isle mitten",wrist);
            var wool=new Shape();
            wool.Oval(P(-direction*.133f,-.043f,0),.082f,.146f,.128f,SnowFir,-direction*8);
            wool.Oval(P(-direction*.116f,-.044f,0),.06f,.15f,.135f,SnowMint,-direction*8);
            wool.Oval(Vector3.zero,.223f,.144f,.166f,SnowBerry,direction*8,18);
            wool.Oval(P(.069f*direction,.012f,.02f),.179f,.133f,.162f,Red,direction*9,16);
            wool.Oval(P(-.062f*direction,.066f,.114f),.074f,.112f,.084f,SnowRose,direction*31,12);
            wool.Flake(P(direction*.093f,.021f,.179f),.092f,White);
            Finish(glove,wool);
            return twig;
        }

        // A three-beat throw includes a short gathering movement in the
        // receiving hand. The airborne part follows gravity in metres.
        private static void AnimateSnowman(Rig actor,float clock,float beat,float hello,float side)
        {
            const float launchPart=.83f, flight=launchPart*3*60/128f;
            float cycle=Repeat(beat/(3*Tau),2);
            float direction=cycle<1?1:-1;
            float t=Repeat(cycle,1);
            float air=Clamp01(t/launchPart);
            float catchTime=InverseLerp(launchPart,1,t);
            float dip=4*catchTime*(1-catchTime);
            float weight=Sin(PI*air);
            float arc=4*air*(1-air);
            float rise=.1f*weight-.074f*dip;
            float windUp=22*Sin(PI*Min(air/.30f,1));
            float returnArm=SmoothStep(SnowThrowAngle,-18,InverseLerp(.2f,.81f,air))+windUp;
            float catchArm=SmoothStep(-18,SnowThrowAngle,InverseLerp(.23f,.86f,air))
                +11*Sin(PI*InverseLerp(.72f,1,air))-29*dip;
            actor.snowChest.localPosition=P(0,SnowWaist+rise,0);
            actor.snowChest.localRotation=Quaternion.Euler(0,Sin(Tau*air)*5*direction,weight*7*direction);
            void Arm(float sign,Transform twig,Transform glove)
            {
                float bend=sign*(sign==direction?returnArm:catchArm);
                twig.localRotation=Quaternion.Euler(0,0,bend);
                glove.localRotation=Quaternion.Euler(0,0,-bend+sign*weight*18);
            }
            Arm(-1,actor.left,actor.snowGloveL);
            Arm(1,actor.right,actor.snowGloveR);
            float angle=(t<launchPart?SnowThrowAngle:catchArm)/Rad2Deg;
            float along=direction*(1-2*air);
            float height=SnowBase+SnowWaist+SnowShoulder+SnowGrip+SnowReach*Sin(angle);
            float y=height+.5f*9.81f*flight*flight*air*(1-air)-.074f*dip;
            // Both mittens cup the ball in front of the cap and carrot.
            actor.snowBall.localPosition=P(along*(.384f+SnowReach*Cos(angle)),y,SnowThrowPlane);
            actor.snowBall.localRotation=Quaternion.Euler(0,180*clock,270*clock);
            actor.head.localRotation=Quaternion.Euler(-6-18*arc+7*dip,17*along+side*7*hello,-8*along);
            float blink=SmoothStep(.075f,1,InverseLerp(0,.13f,Abs(cycle-1.865f)));
            actor.snowEyes.localScale=P(1,blink,1);
            actor.snowEyes.localPosition=P(.021f*along,.014f+.036f*arc,.487f);
            actor.snowLaugh.localScale=P(1,.47f+.58f*arc,1);
            actor.snowPom.localRotation=Quaternion.Euler(0,0,24*Sin(beat*.66f-.4f));
            actor.snowScarf.localRotation=Quaternion.Euler(-9+8*Sin(clock*5),0,-12+10*Sin(beat*.67f));
        }
    }
}
