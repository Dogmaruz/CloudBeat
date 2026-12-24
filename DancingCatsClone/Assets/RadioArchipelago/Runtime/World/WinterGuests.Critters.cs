using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.World
{
    public sealed partial class WinterGuests
    {
        private Rig Fawn()
        {
            const int fur=0xcb682e, caramel=0xf59a4c, cocoa=0x5e2a36, cream=0xffe6be;
            var rig=Actor("Pine fawn",.96f);
            var coat=new Shape();
            coat.Oval(P(0,.067f,0),.38f,.395f,.692f,fur,0,24);
            coat.Oval(P(0,-.048f,.058f),.336f,.287f,.582f,cream,0,20);
            coat.Curve(P(0,.08f,.323f),P(0,.262f,.583f),P(0,.733f,.557f),.365f,.217f,caramel,10,16);
            coat.Oval(P(0,.244f,.572f),.236f,.395f,.197f,cream,0,16);
            for (int j=-2;j<=2;j++)
            {
                float x=.062f*j, tip=.065f*Abs(j);
                coat.Curve(P(x,.332f,.671f),P(x*1.25f,.141f,.827f),
                    P(x*1.36f,-.132f+tip,.725f),.075f,.007f,cream);
            }
            for (int d=-1;d<=1;d+=2)
            {
                for (int i=0;i<5;i++)
                {
                    float z=.102f-i*.119f;
                    float y=i%2==0?.182f:.291f;
                    float x=.378f*Sqrt(1-Pow(z/.692f,2)-Pow((y-.067f)/.395f,2));
                    coat.Bead(P(d*x,y,z),i%2==0?.043f:.059f,cream);
                }
            }
            coat.Oval(P(0,.4f,.464f),.401f,.142f,.393f,Wine,4,16);
            coat.Oval(P(0,.492f,.469f),.375f,.118f,.367f,Red,-4,16);
            coat.Curve(P(-.327f,.444f,.641f),P(.019f,.373f,1.076f),P(.307f,.427f,.658f),
                .018f,.018f,LightGold,14);
            Finish(rig.body,coat);

            rig.visitorScarf=Joint(rig.body,"Scarf with barley stitch",P(-.159f,.405f,.803f));
            var ribbon=new Shape();
            ribbon.Oval(P(0,-.193f,0),.106f,.247f,.049f,Red);
            for(int j=0;j<2;j++)
                ribbon.Oval(P(0,-.272f-j*.058f,.003f),.107f-j*.01f,.019f,.058f,j==0?Gold:White);
            for (int j=-2;j<=2;j++)
                ribbon.Stem(P(.032f*j,-.358f,0),P(.04f*j,-.486f+.02f*Abs(j),.024f),.021f,Red);
            Finish(rig.visitorScarf,ribbon);
            rig.visitorBell=Joint(rig.body,"Tiny sleigh bell",P(.055f,.412f,.847f));
            var bell=new Shape();
            bell.Stem(Vector3.zero,P(0,-.137f,0),.019f,Gold);
            bell.Bead(P(0,-.175f,.009f),.137f,Gold,16);
            bell.Oval(P(0,-.184f,.009f),.15f,.022f,.151f,LightGold,0,14);
            bell.Bead(P(0,-.233f,.13f),.032f,cocoa);
            bell.Bead(P(-.033f,-.112f,.126f),.029f,LightGold);
            Finish(rig.visitorBell,bell);

            rig.head=Joint(rig.body,"Hazel eyes and antlers",P(0,.839f,.582f));
            var face=new Shape();
            face.Sew((P(0,-.436f,.047f),0,0,cream),(P(0,-.367f,.048f),.228f,.223f,cream),
                (P(0,-.257f,.023f),.372f,.356f,caramel),(P(0,-.11f,0),.462f,.426f,caramel),
                (P(0,.021f,0),.478f,.461f,caramel),(P(0,.163f,-.002f),.438f,.426f,caramel),
                (P(0,.295f,-.019f),.361f,.332f,fur),(P(0,.397f,-.026f),.241f,.227f,fur),
                (P(0,.458f,-.032f),.109f,.106f,fur),(P(0,.479f,-.029f),0,0,fur));
            VisitorEyes(rig,.233f,.024f,.401f,.111f,0x985326);
            face.Oval(P(0,-.149f,.339f),.292f,.205f,.236f,cream,0,16);
            face.Smile(P(0,-.211f,.579f),.113f);
            face.Oval(P(0,-.051f,.554f),.149f,.103f,.094f,cocoa,0,16);
            face.Oval(P(-.036f,-.019f,.641f),.038f,.017f,.012f,White,17);
            face.Oval(P(0,.204f,.38f),.063f,.084f,.041f,cream);
            for(int j=-1;j<=1;j++)
            {
                float x=.08f*j;
                face.Curve(P(x,.398f,.054f),P(x-.062f,.615f,.106f),
                    P(x+.113f,.529f+.036f*j,.261f),.094f,.008f,0xe88135);
                face.Curve(P(x,.402f,.132f),P(x-.029f,.568f,.207f),
                    P(x+.101f,.508f+.036f*j,.257f),.032f,.005f,0xffc476);
            }
            for (int d=-1;d<=1;d+=2)
            {
                var ear=Joint(rig.head,"Listening ear",P(.363f*d,.118f,-.022f));
                if(d<0) rig.visitorLeftEar=ear;
                else rig.visitorRightEar=ear;
                var shell=new Shape();
                shell.Sew((P(0,-.034f,0),.067f,.059f,fur),(P(d*.078f,.025f,0),.131f,.098f,caramel),
                    (P(d*.177f,.109f,0),.164f,.105f,fur),(P(d*.248f,.197f,0),.124f,.076f,fur),
                    (P(d*.353f,.262f,0),.073f,.041f,cocoa),(P(d*.436f,.307f,0),0,0,cocoa));
                shell.Oval(P(.188f*d,.134f,.076f),.192f,.069f,.041f,cream,32*d,14);
                shell.Curve(P(d*.075f,.047f,.101f),P(d*.184f,.151f,.134f),
                    P(d*.313f,.208f,.069f),.03f,.009f,Blush,7,6);
                Finish(ear,shell);
                face.Curve(P(d*.149f,.185f,.387f),P(d*.246f,.232f,.327f),
                    P(d*.325f,.136f,.284f),.027f,.009f,cocoa);
                face.Oval(P(.326f*d,-.113f,.309f),.077f,.049f,.035f,Blush);
                face.Bead(P(.104f*d,.278f,.301f),.033f,cream);
                face.Bead(P(.089f*d,-.073f,.624f),.016f,Ink);
                var a=P(.206f*d,.326f,-.09f);
                var fork=a+P(.134f*d,.233f,-.02f);
                var tip=fork+P(.193f*d,.211f,.016f);
                face.Curve(a,a+P(.047f*d,.153f,0),fork,.079f,.067f,cocoa,7,10);
                face.Curve(fork,fork+P(.169f*d,.072f,0),tip,.069f,.039f,cocoa,8,10);
                face.Bead(tip,.041f,0xa35b34);
                var tine=fork+P(-.04f*d,.221f,.035f);
                face.Curve(fork,fork+P(-.061f*d,.122f,-.011f),tine,.059f,.037f,cocoa);
                face.Bead(tine,.038f,0xa35b34);
                face.Curve(a+P(.048f*d,.064f,0),a+P(.017f*d,.105f,0),a+P(-.036f*d,.138f,0),
                    .048f,.018f,cocoa,5,6);
                face.Bead(a+P(.055f*d,.087f,0),.089f,Green);
                face.Bead(a+P(.11f*d,.115f,.047f),.055f,Gold);
            }
            Finish(rig.head,face);

            rig.tail=Joint(rig.body,"Brush",P(0,.156f,-.563f));
            var tail=new Shape();
            tail.Curve(Vector3.zero,P(0,.183f,-.217f),P(0,.317f,-.17f),.091f,.123f,caramel,7,12);
            for (int j=-2;j<=2;j++)
                tail.Curve(P(.041f*j,.236f,-.157f),P(.054f*j,.387f,-.188f),
                    P(.06f*j,.473f-.038f*Abs(j),-.14f),.066f,.007f,cream,6,6);
            Finish(rig.tail,tail);
            rig.thighs=new Transform[4];
            rig.calves=new Transform[4];
            rig.hooves=new Transform[4];
            for (int i=0;i<4;i++)
            {
                int side=i%2==0?1:-1;
                rig.thighs[i]=Joint(rig.body,"Leg",P(.205f*side,-.06f,(i<2?.37f:-.36f)));
                var thigh=new Shape();
                thigh.Sew((P(0,-.436f,0),.08f,.083f,fur),(P(0,-.354f,0),.094f,.098f,caramel),
                    (P(0,-.223f,0),.133f,.149f,fur),(P(0,-.04f,0),.149f,.168f,fur),
                    (P(0,.081f,0),.122f,.134f,fur),(P(0,.133f,0),0,0,fur));
                Finish(rig.thighs[i],thigh);
                rig.calves[i]=Joint(rig.thighs[i],"Knee",P(0,-.43f,0));
                var calf=new Shape();
                calf.Bead(Vector3.zero,.095f,fur);
                calf.Stem(Vector3.zero,P(0,-.375f,0),.085f,caramel,.069f);
                calf.Stem(P(0,-.311f,0),P(0,-.448f,0),.084f,cream);
                Finish(rig.calves[i],calf);
                rig.hooves[i]=Joint(rig.calves[i],"Hoof",P(0,-.43f,0));
                var hoof=new Shape();
                hoof.Oval(P(0,-.025f,.039f),.103f,.085f,.133f,cocoa);
                hoof.Curve(P(0,.021f,.136f),P(0,-.019f,.191f),P(0,-.073f,.141f),
                    .008f,.009f,Ink,5,5);
                Finish(rig.hooves[i],hoof);
            }
            return rig;
        }

        // A violet snow puff with two high ears and a bobble cap. It springs
        // up to greet the courier; the large striped tail swings behind it.
        private Rig Puff()
        {
            const int plum=0x713bc2, velvet=0x4936b6, iris=0xb88ef9, cotton=0xff559e, plumRose=0xbd2069;
            var rig=Actor("Plum puff",.83f);
            var body=new Shape();
            body.Sew((P(0,-.624f,0),0,0,velvet),(P(0,-.537f,0),.314f,.314f,velvet),
                (P(0,-.41f,0),.498f,.443f,plum),(P(0,-.213f,0),.589f,.524f,plum),
                (P(0,-.061f,0),.596f,.531f,plum),(P(0,.177f,0),.537f,.469f,iris),
                (P(0,.406f,0),.396f,.351f,plum),(P(0,.496f,0),0,0,velvet));
            body.Oval(P(0,-.054f,.315f),.379f,.439f,.267f,Ice,0,18);
            body.Flake(P(0,-.114f,.582f),.172f,White);
            for (int d=-1;d<=1;d+=2)
            {
                var joint=Joint(rig.body,"Spring paw",P(.263f*d,-.472f,.015f));
                if(d<0) rig.visitorLeftFoot=joint;
                else rig.visitorRightFoot=joint;
                var foot=new Shape();
                foot.Oval(P(.013f*d,-.157f,.108f),.208f,.217f,.28f,velvet,-13*d,16);
                for (int i=-1;i<=1;i++)
                    foot.Oval(P(.026f*d+.098f*i,-.192f,.272f),.084f,.126f,.136f,iris,8*i,10);
                Finish(joint,foot);
            }
            body.Oval(P(0,.291f,.044f),.599f,.141f,.492f,0xe68123,6,18);
            body.Oval(P(0,.348f,.061f),.615f,.157f,.489f,Gold,3,18);
            body.Curve(P(-.429f,.363f,.393f),P(0,.164f,.729f),P(.429f,.375f,.396f),
                .024f,.024f,LightGold,14);
            Finish(rig.body,body);

            rig.visitorScarf=Joint(rig.body,"Fluttering yellow tassels",P(-.292f,.324f,.481f));
            var ribbon=new Shape();
            ribbon.Oval(P(0,-.127f,0),.103f,.222f,.057f,Gold);
            ribbon.Oval(P(0,-.238f,.002f),.103f,.028f,.056f,plumRose);
            for (int i=-1;i<=1;i++)
                ribbon.Stem(P(i*.052f,-.27f,0),P(i*.062f,-.375f,.024f),.026f,LightGold);
            Finish(rig.visitorScarf,ribbon);

            rig.head=Joint(rig.body,"Berry cap",P(0,.798f,0));
            var face=new Shape();
            face.Oval(Vector3.zero,.638f,.553f,.532f,plum,0,24);
            VisitorEyes(rig,.217f,-.004f,.553f,.109f,0x3535ae);
            for (int d=-1;d<=1;d+=2)
            {
                var ear=Joint(rig.head,"Lynx tuft",P(.42f*d,.239f,-.116f));
                if(d<0) rig.visitorLeftEar=ear;
                else rig.visitorRightEar=ear;
                var shell=new Shape();
                shell.Sew((P(0,-.146f,0),.098f,.109f,plum),(P(.047f*d,.014f,0),.219f,.149f,velvet),
                    (P(.108f*d,.208f,0),.195f,.143f,velvet),(P(.171f*d,.407f,0),.157f,.105f,plum),
                    (P(.234f*d,.562f,0),.083f,.071f,plum),(P(.253f*d,.665f,0),.009f,.009f,iris));
                shell.Oval(P(.166f*d,.239f,.109f),.092f,.281f,.061f,cotton,-18*d,16);
                shell.Curve(P(.182f*d,.136f,.139f),P(.24f*d,.246f,.207f),
                    P(.241f*d,.411f,.133f),.034f,.009f,0xffc7ba,7,6);
                shell.Curve(P(.169f*d,.413f,0),P(.223f*d,.673f,0),P(.341f*d,.709f,.019f),
                    .062f,.005f,iris);
                Finish(ear,shell);
                // Sweep the tufts off the silhouette in three different arcs.
                for (int i=0;i<4;++i)
                {
                    float y=.146f-.124f*i;
                    int tint=i==1 ? plum : iris;
                    Vector3 origin=P(.424f*d,y,.132f), outside=P((.731f-.029f*i)*d,y+.104f-.072f*i,.177f);
                    face.Curve(origin,P(.637f*d,y-.025f,.19f),outside,.166f,.006f,tint,8,9);
                    face.Curve(origin+P(.006f*d,.021f,.118f),P(.56f*d,y-.014f,.317f),
                        outside+P(-.039f*d,.003f,.029f),.053f,.009f,i==0?Ice:0x9d6fe3,7,6);
                }
                face.Oval(P(.204f*d,-.05f,.366f),.303f,.293f,.201f,White,-21*d,18);
                face.Oval(P(.339f*d,-.133f,.539f),.074f,.046f,.024f,cotton);
                face.Curve(P(.144f*d,.155f,.531f),P(.27f*d,.249f,.491f),
                    P(.329f*d,.147f,.454f),.032f,.009f,velvet);
                face.Oval(P(.079f*d,-.164f,.506f),.134f,.108f,.091f,0xfdf6ff,0,14);
                for (int i=0;i<2;++i)
                    face.Bead(P((.198f+.054f*i)*d,-.134f-.029f*i,.56f),.009f,velvet);
            }
            face.Oval(P(0,-.101f,.587f),.078f,.057f,.055f,velvet,0,14);
            face.Bead(P(-.017f,-.079f,.633f),.016f,Ice);
            face.Oval(P(.011f,-.236f,.55f),.111f,.072f,.033f,Wine);
            face.Smile(P(.011f,-.224f,.589f),.166f);
            face.Oval(P(.076f,-.235f,.59f),.032f,.06f,.024f,White,17);
            face.Oval(P(0,.474f,0),.526f,.371f,.458f,cotton,9,20);
            face.Oval(P(0,.37f,0),.573f,.141f,.521f,plumRose,10,20);
            face.Oval(P(0,.395f,.014f),.581f,.043f,.526f,Gold,10,20);
            for (int i=0;i<15;i++)
            {
                float a=PI*(i+.5f)/15;
                float x=.549f*Cos(a), z=.51f*Sin(a);
                face.Oval(P(x,.311f+x*.166f,z),.039f,.059f,.035f,cotton,-18,8);
            }
            face.Flake(P(0,.569f,.444f),.113f,White);
            Finish(rig.head,face);
            rig.visitorBell=Joint(rig.head,"Fluffy bobble",P(.043f,.762f,0));
            var bobble=new Shape();
            bobble.Bead(P(.018f,.17f,0),.211f,White,14);
            for(int i=0;i<7;i++)
                bobble.Bead(P(.146f*Cos(i*Tau/7),.179f+.146f*Sin(i*Tau/7),.046f),.092f,White);
            Finish(rig.visitorBell,bobble);
            rig.tail=Joint(rig.body,"Violet plume",P(.274f,-.316f,-.233f));
            var tail=new Shape();
            tail.Curve(Vector3.zero,P(.476f,-.051f,-.19f),P(.656f,.329f,-.208f),.158f,.261f,velvet,10,14);
            tail.Oval(P(.654f,.357f,-.21f),.26f,.303f,.252f,iris,-29,16);
            tail.Curve(P(.739f,.401f,-.215f),P(.833f,.694f,-.206f),
                P(.597f,.815f,-.182f),.235f,.009f,Ice,10,14);
            for(int j=0;j<3;j++)
                tail.Curve(P(.496f+.098f*j,.196f,-.008f),P(.586f+.094f*j,.406f,.097f),
                    P(.608f+.114f*j,.541f,.012f),.094f,.008f,iris,8,8);
            Finish(rig.tail,tail);
            for (int d=-1;d<=1;d+=2)
            {
                var joint=Joint(rig.body,"Paw",P(.412f*d,.188f,0));
                var paw=new Shape();
                paw.Oval(P(0,-.221f,0),.151f,.304f,.159f,plum);
                paw.Oval(P(0,-.492f,0),.162f,.174f,.125f,Ice);
                paw.Bead(P(0,-.482f,.109f),.077f,cotton);
                for (int i=-1;i<=1;i++)
                {
                    var finger=P(.089f*i,-.611f+.023f*Abs(i),.028f);
                    paw.Bead(finger,.078f,Ice);
                    paw.Bead(finger+P(0,-.015f,.074f),.031f,cotton);
                }
                Finish(joint,paw);
                if (d<0) rig.left=joint;
                else rig.right=joint;
            }
            return rig;
        }
    }
}
