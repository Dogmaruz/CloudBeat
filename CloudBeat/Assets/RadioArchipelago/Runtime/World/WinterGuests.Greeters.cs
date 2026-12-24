using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.World
{
    public sealed partial class WinterGuests
    {
        private Transform Sleeve(Rig rig, int side, Vector3 socket, bool frost)
        {
            var arm = Joint(rig.body, "Sleeve", socket);
            var s = new Shape();
            int coat = frost ? 0x1672ed : Green;
            int edge = frost ? 0x064ebf : Pine;
            int glove = frost ? 0x26c9eb : Red;
            s.Sew((P(0,-.52f,0),.108f,.117f,edge),(P(0,-.446f,0),.158f,.164f,edge),
                (P(0,-.408f,0),.171f,.173f,Gold),(P(0,-.382f,0),.171f,.173f,LightGold),
                (P(0,-.372f,0),.16f,.165f,coat),(P(.006f*side,-.253f,0),.145f,.152f,edge),
                (P(.01f*side,-.202f,0),.153f,.16f,coat),(P(0,-.071f,0),.181f,.171f,coat),
                (P(0,.039f,0),.148f,.144f,coat),(P(0,.12f,0),.083f,.085f,coat),
                (P(0,.138f,0),0,0,coat));
            s.Braid(P(0,-.478f,0),.123f,.127f,.074f,White,12);
            for (int i=0;i<5;i++)
            {
                float a=PI*(i+.5f)/5;
                s.Oval(P(Cos(a)*.147f,-.314f,.16f*Sin(a)),.016f,.035f,.023f,Gold,-27);
            }
            Finish(arm,s);
            var hand = Joint(arm, "Embroidered mitten", P(0,-.49f,0));
            if (frost || side > 0) rig.wrist = hand;
            var mitten = new Shape();
            mitten.Oval(P(0,-.178f,.012f), .158f,.198f,.124f,glove, -8*side,16);
            mitten.Oval(P(-side*.108f,-.148f,.053f), .078f,.105f,.084f, glove, -39*side);
            mitten.Flake(P(0,-.186f,.136f),.084f,White);
            Finish(hand,mitten);
            return arm;
        }

        private Rig Elf()
        {
            var rig = Actor("Snowbell elf", .64f);
            const int hair=0x8c331e, ginger=0xd86a23, amber=0xffa942, shoes=0x733141;
            var boots = new Shape();
            for (int d=-1; d<=1; d+=2)
            {
                var ankle=P(.194f*d,.17f,0);
                boots.Stem(ankle,ankle+Vector3.up*.51f,.119f,White);
                for (int i=0;i<3;i++)
                    boots.Oval(ankle+Vector3.up*(.15f+.127f*i),.13f,.043f,.13f,Red);
                boots.Oval(ankle,.167f,.206f,.184f,shoes);
                boots.Oval(ankle+P(.031f*d,-.05f,.119f),.19f,.143f,.265f,shoes,0,16);
                boots.Oval(ankle+P(.031f*d,-.138f,.091f),.19f,.049f,.254f,Ink);
                boots.Curve(ankle+P(.025f*d,-.025f,.213f),ankle+P(.091f*d,0,.444f),
                    ankle+P(.091f*d,.15f,.343f),.139f,.027f,shoes);
                boots.Bead(ankle+P(.094f*d,.153f,.346f),.069f,Gold);
                boots.Oval(ankle+P(0,.114f,0),.176f,.056f,.172f,Wine);
            }
            Finish(Joint(rig.root,"Curled snow boots",Vector3.zero),boots);
            var body = new Shape();
            body.Sew((P(0,-.094f,0),0,0,Pine),(P(0,-.096f,0),.47f,.42f,Pine),
                (P(0,-.031f,0),.48f,.42f,Green),(P(0,.061f,0),.47f,.408f,Green),
                (P(0,.083f,0),.465f,.405f,Gold),(P(0,.109f,0),.452f,.398f,LightGold),
                (P(0,.123f,0),.446f,.394f,Green),(P(0,.29f,0),.355f,.31f,Pine),
                (P(0,.486f,0),.398f,.34f,Green),(P(0,.64f,0),.369f,.326f,Green),
                (P(0,.74f,0),.315f,.251f,Green));
            body.Braid(P(0,-.054f,0),.447f,.382f,.094f,White);
            body.Oval(P(0,.234f,0),.418f,.099f,.373f,shoes,0,16);
            body.Stem(P(0,.293f,.33f),P(0,.67f,.318f),.024f,Pine);
            body.Oval(P(0,.231f,.362f),.128f,.093f,.028f,Gold);
            body.Oval(P(0,.231f,.39f),.076f,.055f,.025f,Pine);
            for (int i=0;i<2;++i)
            {
                var button=P(0,.407f+.139f*i,.349f);
                body.Bead(button,.046f,Gold);
                body.Bead(button+P(-.014f,.019f,.031f),.016f,LightGold);
            }
            body.Oval(P(0,.692f,0),.467f,.142f,.413f,Wine,0,18);
            body.Oval(P(0,.759f,.04f),.441f,.135f,.394f,Red,0,18);
            body.Curve(P(-.35f,.715f,.245f),P(.013f,.535f,.59f),P(.371f,.708f,.241f),
                .013f,.02f,Gold,12);
            Finish(rig.body,body);
            rig.visitorScarf=Joint(rig.body,"Scarf with gold tassel",P(-.205f,.665f,.354f));
            var ribbon=new Shape();
            ribbon.Oval(P(0,-.159f,0),.113f,.23f,.053f,Red);
            ribbon.Oval(P(0,-.262f,.009f),.101f,.027f,.057f,White);
            for (int i=-1;i<=1;i++)
                ribbon.Curve(P(i*.052f,-.296f,0),P(i*.07f,-.366f,0),P(i*.074f,-.403f,.038f),
                    .031f,.019f,Gold,4,6);
            Finish(rig.visitorScarf,ribbon);
            rig.right=Sleeve(rig,1,P(.383f,.583f,.06f),false);
            rig.left=Sleeve(rig,-1,P(-.348f,.583f,0),false);

            rig.head=Joint(rig.body,"Snowbell and auburn curls",P(0,1.158f,0));
            var face=new Shape();
            face.Oval(P(0,0,-.099f),.601f,.565f,.498f,hair,0,22);
            // Full curved cheeks and a tapered chin.
            face.Sew((P(0,-.461f,.079f),0,0,Skin),(P(0,-.429f,.092f),.19f,.204f,Skin),
                (P(0,-.341f,.066f),.375f,.352f,Skin),(P(0,-.236f,.053f),.487f,.424f,Skin),
                (P(0,-.121f,.043f),.541f,.469f,Skin),(P(0,.02f,.031f),.554f,.497f,Skin),
                (P(0,.164f,.012f),.534f,.488f,Skin),(P(0,.274f,0),.508f,.461f,Skin),
                (P(0,.459f,0),.369f,.316f,Skin));
            VisitorEyes(rig,.208f,.004f,.487f,.107f,0x18927d);
            for (int d=-1;d<=1;d+=2)
            {
                face.Curve(P(d*.47f,-.06f,.022f),P(d*.652f,-.043f,.018f),
                    P(d*.804f,.165f,.081f),.166f,.008f,Skin,10,12);
                face.Curve(P(d*.527f,-.052f,.141f),P(d*.639f,-.024f,.127f),
                    P(d*.761f,.117f,.095f),.064f,.001f,Blush);
                face.Bead(P(d*.584f,-.154f,.135f),.075f,Gold);
                face.Bead(P(d*.571f,-.136f,.199f),.023f,LightGold);
                face.Oval(P(d*.327f,-.109f,.418f),.088f,.061f,.037f,Blush,0,14);
                for (int j=0;j<3;j++)
                    face.Bead(P(d*(.268f+.046f*j),-.119f+.031f*(j%2),.462f-.01f*j),.012f,0xb1482b);
                face.Curve(P(d*.125f,.162f,.469f),P(d*.194f,.209f,.463f),P(d*.307f,.153f,.407f),
                    .027f,.011f,hair);
                // Paired curls wrap the ear tips and turn back under the cap.
                for (int j=0;j<3;j++)
                {
                    float x=.404f+.041f*j, y=.094f-.122f*j, z=.272f-.14f*j;
                    var kink=P(d*(x+.079f),y-.136f,z);
                    face.Curve(P(d*(x-.077f),y+.22f,z),P(d*(x+.138f),y+.083f,z+.08f),kink,
                        .131f,.081f,j==0?ginger:hair);
                    face.Curve(kink,P(d*(x-.123f),y-.14f,z+.13f),
                        P(d*(x-.016f),y-.013f,z+.138f),.081f,.006f,j==0?amber:ginger);
                }
            }
            for (int i=-2; i<=2; ++i)
            {
                float x=.148f*i, y=.238f+.027f*i, z=.428f-.016f*i*i;
                var start=P(x-.087f,y+.154f,z-.035f);
                var bend=P(x+.049f,y+.034f,z+.064f);
                face.Curve(start,P(x-.048f,y+.049f,z+.081f),bend,.112f,.084f,ginger);
                face.Curve(bend,P(x+.151f,y+.017f,z+.074f),
                    P(x+.142f,y+.119f,z+.092f),.082f,.012f,ginger);
                face.Curve(start,P(x-.089f,y-.069f,z+.151f),P(x+.074f,y+.027f,z+.144f),
                    .018f,.007f,amber);
            }
            face.Bead(P(0,-.078f,.521f),.052f,Blush);
            face.Oval(P(0,-.201f,.484f),.119f,.059f,.031f,Wine);
            face.Smile(P(0,-.205f,.502f),.142f);
            face.Oval(P(0,-.236f,.501f),.069f,.023f,.019f,0xff7174);
            Finish(rig.head,face);

            rig.visitorCap=Joint(rig.head,"Crooked velvet cap",P(0,.32f,0));
            var cap=new Shape();
            cap.Sew((P(0,-.035f,0),.591f,.55f,Pine),(P(0,.121f,0),.567f,.526f,Green),
                (P(-.024f,.254f,0),.495f,.457f,Green),(P(-.041f,.273f,0),.484f,.448f,LightGold),
                (P(-.079f,.348f,0),.437f,.396f,Gold),(P(-.096f,.358f,0),.429f,.386f,Green),
                (P(-.131f,.444f,0),.39f,.342f,Green),(P(-.224f,.532f,0),.331f,.274f,Green),
                (P(-.367f,.605f,0),.278f,.212f,Pine),(P(-.48f,.637f,0),.201f,.141f,Green),
                (P(-.571f,.653f,0),.128f,.094f,Green),(P(-.611f,.666f,0),.037f,.034f,Green));
            cap.Curve(P(-.438f,.529f,0),P(-.806f,.73f,0),P(-.832f,.474f,.01f),.146f,.032f,Green,13,12);
            cap.Oval(P(0,.052f,0),.649f,.151f,.61f,Wine,0,22);
            for (int j=0;j<25;j++)
            {
                float a=Tau*j/25;
                cap.Oval(P(.588f*Cos(a),.049f,.544f*Sin(a)),.085f,.133f,.081f,Red,12,10);
            }
            cap.Flake(P(.021f,.235f,.511f),.104f,White);
            for (int d=-1;d<=1;d+=2)
                cap.Oval(P(-.472f+.074f*d,.136f,.421f),.054f,.137f,.043f,Pine,-44*d);
            cap.Bead(P(-.468f,.089f,.467f),.066f,Gold);
            cap.Bead(P(-.379f,.081f,.505f),.064f,Gold);
            Finish(rig.visitorCap,cap);
            rig.visitorBell=Joint(rig.visitorCap,"Chiming brass bell",P(-.832f,.477f,.01f));
            var bell=new Shape();
            bell.Stem(Vector3.zero,P(0,-.116f,0),.026f,Wine);
            bell.Bead(P(0,-.198f,0),.142f,Gold,16);
            bell.Oval(P(0,-.229f,0),.157f,.034f,.157f,LightGold,0,16);
            bell.Bead(P(0,-.279f,.114f),.032f,Wine);
            bell.Bead(P(-.037f,-.149f,.131f),.034f,LightGold);
            Finish(rig.visitorBell,bell);
            return rig;
        }
    }
}
