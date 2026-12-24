using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.World
{
    public sealed partial class WinterGuests
    {
        private const int Velvet=0x24458c, Royal=0x165eae, Brocade=0x158bb8,
            Silver=0xbadef2, Lace=0xfffae7, Arctic=0x74e6ee, Copper=0xcb7921,
            Curl=0xe3f0fc, Highlight=0xfff7ee, BeardShade=0x90accd;
        private sealed partial class Rig
        {
            public Transform frostBeard, frostBrows, frostEyes, frostSmile, frostForearm;
            public Transform staff, starburst, frostSash;
            public Transform[] snowDust;
        }

        private sealed partial class Shape
        {
            // A flared kaftan with long folds and a scalloped hem. More
            // fullness at the feet than at the waist, with a soft front pleat.
            public void Kaftan()
            {
                const int n=48;
                for (int k=0;k<=22;k++)
                {
                    float t=k/22f;
                    float waist=SmoothStep(0,1,InverseLerp(0,.58f,t));
                    float shoulder=SmoothStep(0,1,InverseLerp(.57f,.92f,t));
                    float rx=.728f-.216f*waist+.089f*shoulder;
                    float rz=.578f-.137f*waist+.02f*shoulder;
                    if (k==22) {rx=.34f;rz=.24f;}
                    int start=vertices.Count;
                    for (int j=0;j<n;j++)
                    {
                        float a=j*Tau/n;
                        float fold=Cos(a*9f+t*1.35f)+.47f*Cos(5*a-.5f);
                        float fullness=1+fold*(.054f-.04f*waist);
                        var p=P(rx*Cos(a)*fullness,-.117f+1.64f*t+.018f*fold*(1-waist),rz*Sin(a)*fullness);
                        vertices.Add(p);
                        var c=Color.Lerp(Dye(Velvet),Dye(Royal),.24f+.44f*t+.16f*fold);
                        colours.Add(c*(.9f+.1f*fold));
                        if(k==0)continue;
                        int b=start+j, next=start+(j+1)%n;
                        indices.Add(b-n);indices.Add(b);indices.Add(next);
                        indices.Add(b-n);indices.Add(next);indices.Add(next-n);
                    }
                }
            }

            public void Fur(Vector3 centre,float rx,float rz,float width,int count)
            {
                // Three lengths of fleece overlap, with cool shadows at the roots.
                for(int i=0;i<count;++i)
                {
                    float a=i*Tau/count;
                    var outwards=P(Sin(a),0,Cos(a));
                    var edge=P(Cos(a),0,-Sin(a));
                    var p=centre+P(rx*outwards.x,.017f*Cos(a*4),rz*outwards.z);
                    Oval(p,width*1.07f,width*.88f,width,Silver,0,8);
                    for (int j=-1;j<=1;j++)
                    {
                        float r=width*(.48f+.13f*Sin(i*7.2f+j*2));
                        var root=p+edge*(j*width*.35f)+outwards*width*.47f;
                        Curve(root+Vector3.up*width*.44f,root+outwards*width*.84f+edge*(.35f*width),
                            root+outwards*.34f*width-Vector3.up*width*(.72f+.27f*Cos(i+j)),
                            r,r*.09f,j==0 ? Lace : Curl,4,5);
                    }
                }
            }
        }

        private Rig Frost()
        {
            var rig=Actor("Grandfather Frost",.32f);
            var coat=new Shape();
            var boots=new Shape();
            for(int d=-1;d<=1;d+=2)
            {
                boots.Oval(P(.278f*d,.164f,.082f),.213f,.156f,.324f,0x263459,0,15);
                boots.Oval(P(.278f*d,.067f,.085f),.226f,.058f,.333f,0x5e3443);
                boots.Curve(P(d*.275f,.15f,.171f),P(d*.306f,.128f,.425f),P(d*.338f,.29f,.449f),.153f,.025f,Navy);
            }
            Finish(Joint(rig.root,"Felt boots",Vector3.zero),boots);
            coat.Kaftan();
            coat.Fur(P(0,-.046f,0),.697f,.552f,.115f,29);
            coat.Fur(P(0,1.406f,-.025f),.473f,.394f,.163f,22);
            for(int d=-1;d<=1;d+=2)
            {
                coat.Curve(P(d*.09f,.015f,.601f),P(d*.069f,.568f,.507f),P(d*.086f,1.4f,.46f),.035f,.025f,Gold);
                coat.Curve(P(d*.141f,.015f,.615f),P(d*.098f,.598f,.492f),P(d*.137f,1.35f,.441f),.014f,.017f,Silver);
                // Embroidered sprays grow up the sweep of each panel.
                for(int k=0;k<2;k++)
                {
                    float y=.132f+k*.273f;
                    float z=.539f-.055f*k;
                    coat.Curve(P(d*.154f,y,z+.033f),P(.336f*d,y+.22f,z+.037f),P(d*.491f,y+.128f,z-.114f),
                        .015f,.009f,LightGold,9,5);
                    coat.Curve(P(d*.491f,y+.128f,z-.114f),P(d*.50f,y+.003f,z-.114f),P(d*.366f,y+.08f,z-.042f),
                        .009f,.017f,LightGold,7,5);
                    coat.Flake(P(d*.265f,y+.063f,z+.026f),.085f,Silver);
                    coat.Bead(P(d*.266f,y+.063f,z+.032f),.034f,Lace);
                }
                for(int i=0;i<8;i++)
                    coat.Bead(P(.132f*d,.12f+.075f*i,.62f-.011f*i),.018f,Lace,6);
            }
            coat.Curve(P(0,-.06f,.613f),P(0,.55f,.515f),P(0,1.36f,.43f),.077f,.088f,White);
            // Folded silk sash, clasp and hanging ends.
            coat.Oval(P(0,.771f,0),.591f,.136f,.501f,0x631441,4,22);
            for(int i=-1;i<=1;i++)
                coat.Oval(P(0,.766f+.054f*i,0),.59f-.005f*i,.041f,.512f,i==0 ? 0xe43554 : 0xb62553,4,22);
            coat.Oval(P(.233f,.795f,.475f),.133f,.142f,.046f,Copper,0,18);
            coat.Oval(P(.226f,.798f,.511f),.112f,.12f,.031f,Gold,0,18);
            coat.Oval(P(.228f,.795f,.533f),.071f,.086f,.021f,Arctic,0,16);
            rig.frostSash=Joint(rig.body,"Silk tassels",P(.238f,.734f,.5f));
            var sash=new Shape();
            for (int d=-1;d<=1;d+=2)
            {
                var tip=P(.138f+.067f*d,-.416f+.09f*d,.068f-.028f*d);
                sash.Curve(Vector3.zero,P(.092f,-.05f,.068f),tip,.064f,.053f,d<0?Wine:Red);
                sash.Bead(tip,.063f,Gold);
                for(int n=-2;n<=2;n++)
                    sash.Stem(tip,tip+P(.039f+.032f*n,-.132f,.017f),.018f,LightGold,.009f);
            }
            Finish(rig.frostSash,sash);
            Finish(rig.body,coat);
            FrostHatAndFace(rig);
            FrostCane(rig);
            FrostWave(rig);
            return rig;
        }

        private void FrostHatAndFace(Rig rig)
        {
            rig.head=Joint(rig.body,"Winter crown",P(0,1.97f,0));
            var face=new Shape();
            face.Oval(P(0,0,-.113f),.564f,.584f,.492f,Silver,0,24);
            face.Oval(P(0,0,.041f),.488f,.486f,.454f,0xffc598,0,26);
            rig.frostEyes=Joint(rig.head,"Laugh lines",P(0,.038f,.457f));
            rig.frostBrows=Joint(rig.head,"Snowy brows",P(0,.138f,.416f));
            var eyes=new Shape();var brows=new Shape();
            for(int d=-1;d<=1;d+=2)
            {
                // Peach cheeks, eyelids and crow's feet.
                face.Oval(P(d*.292f,-.072f,.394f),.118f,.083f,.038f,0xf99377,14*d,14);
                face.Curve(P(d*.345f,.011f,.372f),P(d*.389f,.046f,.333f),P(d*.422f,.051f,.281f),.011f,.002f,0xb96455);
                face.Curve(P(d*.369f,.179f,.298f),P(d*.59f,-.078f,.383f),P(d*.45f,-.451f,.288f),.088f,.016f,Curl);
                for(int i=0;i<4;i++)
                    face.Curve(P(d*(.393f+i*.032f),.236f,.29f-.07f*i),P(.65f*d,-.23f,.276f-.08f*i),
                        P(d*(.37f+.038f*i),-.47f-.057f*Sin(i*2),.369f-.068f*i),.053f,.013f,i%2==0?White:Curl);
                float x=.182f*d;
                eyes.Oval(P(x,0,0),.104f,.103f,.042f,0xffedd9,0,18);
                eyes.Oval(P(x,-.003f,.032f),.079f,.095f,.039f,0x294557,0,18);
                eyes.Oval(P(x,.004f,.061f),.062f,.079f,.025f,0x192131,0,18);
                eyes.Bead(P(x-.022f,.036f,.084f),.023f,White,10);
                eyes.Bead(P(x+.025f,-.023f,.083f),.01f,Ice,8);
                brows.Curve(P(.074f*d,.011f,.094f),P(.169f*d,.145f,.076f),P(.363f*d,.075f,-.05f),.053f,.011f,White,12,9);
                brows.Curve(P(.082f*d,.017f,.13f),P(.171f*d,.11f,.126f),P(.33f*d,.074f,-.019f),.023f,.005f,Lace);
            }
            Finish(rig.frostEyes,eyes);
            Finish(rig.frostBrows,brows);
            face.Oval(P(0,-.052f,.494f),.137f,.106f,.114f,0xf98b72,0,22);
            face.Oval(P(-.024f,-.029f,.6f),.039f,.019f,.012f,0xffb995);
            // Soft velvet hat with a raised embroidered front and fur welt.
            face.Sew((P(0,.255f,-.04f),.546f,.495f,Velvet),(P(0,.424f,-.04f),.545f,.496f,Velvet),
                (P(0,.559f,-.046f),.472f,.438f,Royal),(P(0,.668f,-.062f),.369f,.39f,Royal),
                (P(0,.736f,-.059f),.232f,.265f,Brocade),(P(0,.768f,-.059f),.086f,.087f,Royal),
                (P(0,.791f,-.059f),.001f,.001f,Gold));
            face.Fur(P(0,.337f,-.027f),.535f,.488f,.111f,26);
            for(int j=-1;j<=1;j++)
            {
                float a=j*.64f;
                var ray=P(Sin(a),0,Cos(a));
                face.Curve(P(0,.405f,-.042f)+.556f*ray,P(0,.741f,-.021f)+.367f*ray,P(0,.778f,-.062f),.019f,.012f,Gold);
            }
            face.Bead(P(0,.786f,-.05f),.064f,Gold,12);
            face.Flake(P(0,.55f,.439f),.135f,LightGold);
            face.Bead(P(0,.552f,.464f),.061f,Arctic);
            Finish(rig.head,face);
            FrostBeard(rig);
        }

        private void FrostBeard(Rig rig)
        {
            rig.frostBeard=Joint(rig.head,"Windblown curls",P(0,-.136f,.12f));
            var beard=new Shape();
            beard.Sew((P(-.036f,-.986f,.57f),.002f,.002f,BeardShade),
                (P(-.03f,-.837f,.539f),.217f,.127f,Silver),(P(0,-.625f,.472f),.335f,.176f,Curl),
                (P(0,-.31f,.394f),.482f,.187f,White),(P(0,-.12f,.292f),.488f,.124f,Curl),
                (P(0,.026f,.229f),.407f,.091f,White));
            for(int j=-7;j<=7;j++)
            {
                float t=j/7f;
                float u=Abs(t);
                float y=-.97f+.58f*u+.044f*Sin(13*t);
                float z=.655f-.21f*u+.026f*Cos(15*t);
                float x=.465f*t-.065f*(1-u);
                float bend=.123f*Sin(j*1.7f);
                var a=P(t*.426f,-.21f+.16f*u,.459f-.16f*u*u);
                var b=P(t*.495f+bend,-.392f+.149f*u,.655f-.231f*u*u);
                var c=P(x,y+.146f,z);
                int tone=j%3==0 ? 0xc3deef : j%3==1 ? Highlight : Curl;
                beard.Curve(a,b,c,.083f,.057f,tone,10,8);
                beard.Curve(c,P(x-.026f,y-.015f,z-.015f),P(x-.088f,y+.005f,z+.038f),.059f,.001f,tone,7,7);
                beard.Curve(a+P(-.018f,0,.07f),b+P(-.031f,0,.077f),c+P(-.013f,0,.053f),.017f,.006f,Lace,7,5);
            }
            rig.frostSmile=Joint(rig.head,"Smile",P(0,-.261f,.633f));
            var smile=new Shape();
            smile.Oval(Vector3.zero,.11f,.06f,.029f,0x65182f,0,14);
            smile.Oval(P(0,-.024f,.026f),.061f,.023f,.01f,0xf16f86);
            for(int d=-1;d<=1;d+=2)
            {
                var a=P(.045f*d,-.026f,.437f);
                var b=P(.186f*d,-.161f,.63f);
                var c=P(.389f*d,-.101f,.489f);
                beard.Curve(a,b,c,.074f,.067f,White,11,10);
                beard.Curve(c,P(.463f*d,-.079f,.46f),P(.494f*d,.022f,.393f),.068f,.007f,White,9,8);
                beard.Curve(a+P(0,.029f,.064f),b+P(0,.023f,.069f),c+P(0,.021f,.06f),.021f,.009f,Lace);
            }
            Finish(rig.frostSmile,smile);
            Finish(rig.frostBeard,beard);
        }

        private void FrostWave(Rig rig)
        {
            // The arm bends at the elbow first, then the wrist follows it.
            rig.left=Joint(rig.body,"Shoulder",P(-.492f,1.329f,.016f));
            var upper=new Shape();
            upper.Oval(P(0,-.092f,0),.223f,.267f,.226f,Royal);
            upper.Stem(P(0,-.108f,0),P(0,-.423f,0),.219f,Velvet,.186f);
            upper.Oval(P(0,-.387f,0),.181f,.172f,.188f,Royal);
            Finish(rig.left,upper);
            rig.frostForearm=Joint(rig.left,"Bell sleeve",P(0,-.383f,0));
            var sleeve=new Shape();
            sleeve.Sew((P(0,-.416f,0),.223f,.221f,Royal),(P(0,-.314f,0),.226f,.217f,Brocade),
                (P(0,-.275f,0),.218f,.213f,Gold),(P(0,-.24f,0),.212f,.207f,LightGold),
                (P(0,-.22f,0),.208f,.2f,Royal),(P(0,0,0),.184f,.183f,Velvet));
            sleeve.Fur(P(0,-.398f,0),.186f,.185f,.083f,14);
            sleeve.Flake(P(0,-.145f,.202f),.102f,Silver);
            Finish(rig.frostForearm,sleeve);
            rig.wrist=Joint(rig.frostForearm,"Silver mitten",P(0,-.437f,0));
            var mitten=new Shape();
            mitten.Oval(P(0,-.19f,0),.164f,.224f,.117f,Brocade,-6,19);
            mitten.Oval(P(.15f,-.138f,.004f),.083f,.131f,.09f,Arctic,32,14);
            mitten.Flake(P(0,-.213f,.114f),.097f,Lace);
            Finish(rig.wrist,mitten);
        }

        private void FrostCane(Rig rig)
        {
            rig.staff=Joint(rig.body,"Ice staff",P(1,.907f,.211f));
            var stick=new Shape();
            stick.Stem(P(0,-1.23f,0),P(0,1.53f,0),.041f,Ice,.057f);
            for(int i=0;i<36;i++)
            {
                Vector3 At(int n)=>P(.048f*Cos(n*.68f),-1.189f+n*.074f,.048f*Sin(n*.68f));
                stick.Stem(At(i),At(i+1),.012f,i%2==0?Gold:LightGold);
            }
            for(int i=0;i<4;i++)
                stick.Oval(P(0,1.17f+i*.084f,0),.074f+.011f*i,.063f,.074f+.011f*i,Gold,0,12);
            for(int d=-1;d<=1;d+=2)
            {
                stick.Curve(P(0,1.29f,0),P(d*.636f,1.76f,0),P(.167f*d,2.019f,0),.052f,.015f,LightGold,17,7);
                stick.Curve(P(0,1.28f,0),P(.42f*d,1.73f,0),P(.083f*d,1.863f,0),.04f,.014f,Silver,16,6);
                stick.Bead(P(.167f*d,2.019f,0),.048f,Ice);
            }
            stick.Flake(P(0,1.799f,0),.449f,Lace);
            stick.Oval(P(0,1.797f,.055f),.14f,.177f,.109f,Arctic,0,14);
            stick.Bead(P(0,1.804f,.162f),.063f,White);
            stick.Oval(Vector3.zero,.188f,.162f,.174f,Brocade,0,18);
            stick.Oval(P(-.082f,.094f,.074f),.126f,.086f,.083f,Arctic,19,12);
            Finish(rig.staff,stick);
            rig.right=Joint(rig.body,"Staff sleeve",P(.43f,1.339f,.023f));
            var sleeve=new Shape();
            sleeve.Oval(P(.095f,-.058f,0),.213f,.237f,.208f,Royal,0,16);
            sleeve.Curve(P(.08f,-.051f,0),P(.332f,-.449f,-.088f),P(.481f,-.457f,.108f),.197f,.19f,Velvet,12,10);
            sleeve.Fur(P(.435f,-.4f,.093f),.145f,.149f,.077f,14);
            Finish(rig.right,sleeve);
            rig.starburst=Joint(rig.staff,"Snow spell",P(0,1.791f,0));
            rig.snowDust=new Transform[9];
            for(int i=0;i<rig.snowDust.Length;i++)
            {
                var t=rig.snowDust[i]=Joint(rig.starburst,"Crystal glint",Vector3.zero);
                var glint=new Shape();
                glint.Oval(Vector3.zero,.019f,.098f,.022f,Lace,0,6);
                glint.Oval(Vector3.zero,.067f,.016f,.021f,Ice,0,6);
                Finish(t,glint);
            }
        }

        private static void AnimateFrost(Rig rig,float clock,float beat,float hello,float side,float ahead)
        {
            float sway=Sin(.5f*beat), salute=Sin(.5f*beat-.8f);
            float greet=SmoothStep(0,1,InverseLerp(18,9,ahead));
            float bow=SmoothStep(0,1,InverseLerp(16,12,ahead))*SmoothStep(0,1,InverseLerp(7,11,ahead));
            float lift=hello*Pow(Max(0,Cos(.25f*beat)),3);
            // Feet remain planted while the bearer leans forward and shifts weight.
            rig.body.localRotation=Quaternion.Euler(1+7*bow,side*6*greet+3*Cos(beat*.25f),3.7f*salute-4*greet);
            rig.body.localPosition=P(-.035f*salute,.322f+.019f*Cos(.5f*beat)-.024f*bow,0);
            rig.head.localRotation=Quaternion.Euler(-14+9*bow+3*Sin(.5f*beat-.5f),side*8*hello+5*sway,5*Sin(.25f*beat));
            float blink=Pow(Max(0,Cos(clock*2.7f)),155);
            rig.frostEyes.localScale=P(1,1-.94f*blink,1);
            rig.frostBrows.localPosition=P(0,.132f+.039f*hello+.026f*salute,.416f);
            rig.frostSmile.localScale=P(1+.05f*sway,.54f+.7f*hello+.38f*Cos(beat),1);
            rig.frostBeard.localRotation=Quaternion.Euler(-6+6*bow+2.7f*Sin(.5f*beat-1.5f),0,6*Sin(.5f*beat-1.1f));
            rig.left.localRotation=Quaternion.Euler(-7,9,-21-46*hello-12*sway);
            rig.frostForearm.localRotation=Quaternion.Euler(-7,-6,-12-hello*(56+24*salute));
            rig.wrist.localRotation=Quaternion.Euler(12,5,-27*hello*Sin(.5f*beat-1.5f));
            rig.frostSash.localRotation=Quaternion.Euler(-6,0,6+10*Sin(beat*.5f-1.2f));
            rig.right.localRotation=Quaternion.Euler(-lift*18,0,8*lift);
            rig.staff.localPosition=P(1.0f,.907f+.145f*lift,.211f+.08f*lift);
            rig.staff.localRotation=Quaternion.Euler(0,0,-6*lift-3*salute);
            for(int i=0;i<rig.snowDust.Length;i++)
            {
                float t=Repeat(.67f*clock+i*.394f,1);
                float a=i*2.4f+2.3f*t;
                var mote=rig.snowDust[i];
                mote.localPosition=P(Cos(a),Sin(a),.28f)*(.23f+.58f*t)+Vector3.up*(t*t*.36f);
                mote.localScale=Vector3.one*(Sin(PI*t)*hello*(.76f+lift*.54f));
                mote.localRotation=Quaternion.Euler(0,0,55*t);
            }
        }
    }
}
