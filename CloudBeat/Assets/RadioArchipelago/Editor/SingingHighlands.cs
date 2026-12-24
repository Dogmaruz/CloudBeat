using System;
using UnityEngine;
using RadioArchipelago.World;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    // One closed island. The grade of the chart comes from Elevation.json;
    // the ravines drop away independently beneath the bridge decks.
    public sealed partial class FirebloomImporter
    {
        private static readonly (int heart,int mid,int rim)[] LaurelColours={
            (0x123e52,0x0d8578,0x78ddb0),(0x163f54,0x268456,0xbade63),
            (0x1d5158,0x42a450,0xcfec78),(0x184664,0x188c89,0x54dfba),
            (0x692d52,0xd95680,0xffccb9),(0x15404f,0x237957,0x9de884),
            (0x583563,0xb06bc3,0xffc7ea),(0x274343,0x68a956,0xe3ed86)
        };
        private static readonly (float station,int side,float drop,float width,float branch)[] CliffFalls={
            (32,-1,10.6f,6.1f,1.3f),(65,1,7.6f,5.6f,0),
            (114,-1,13.2f,7.2f,1.7f),(327,1,19.5f,6.6f,2.1f),
            (557,-1,14.4f,6.8f,1.5f),(612,1,8.5f,5.1f,0),
            (662,-1,13.6f,7.2f,1.8f)
        };
        static float Soft(float a,float b,float s)=>SmoothStep(0,1,InverseLerp(a,b,s));
        static float Canyon(float s,float a,float b) => Soft(a-2,a+13,s)*(1-Soft(b-13,b+2,s));
        // The bridge profile follows the music. Below it each independent pool
        // has a single water datum and the rising bed buries both ends.
        static float PoolLevel(float s,float original)
        {
            if(s>=83 && s<=142)return -5.5f;
            if(s>=299 && s<=369)return 14.25f;
            if(s>=526 && s<=596)return -3.5f;
            return original;
        }
        static float BedDepth(float s,float height)
        {
            float blend=Canyon(s,86,139)+Canyon(s,302,366)+Canyon(s,529,593);
            return (height-PoolLevel(s,height))*blend;
        }
        float BedDepth(float s)=>BedDepth(s,route.Evaluate(s).Position.y);
        static bool WetPocket(float s) => s<79 || s>601 && s<698 ||
            s>103 && s<122 || s>319 && s<349 || s>546 && s<576;

        static float Trail(float s)
        {
            if(s>697) return Soft(697,706,s);
            // Wide wet approaches and three streams in the gorges. The dry trail
            // crosses above the waterline on the approach to each span.
            return Soft(68,82,s)*(1-Soft(596,607,s))*
                (1-Soft(85,89,s)*(1-Soft(136,140,s)))*
                (1-Soft(301,305,s)*(1-Soft(363,367,s)))*
                (1-Soft(528,532,s)*(1-Soft(590,594,s)));
        }

        static readonly (float x,float z,float rx,float rz,float h)[] Crags={
            (-44,-225,53,60,25),(72,-186,48,60,37),(-45,-140,62,52,23),
            (68,-85,47,55,21),(-24,-51,35,27,28),(-83,-24,36,35,12),
            (22,6,40,29,26),(85,26,41,46,17),(-85,88,48,64,28),
            (32,103,63,59,32),(44,183,60,71,37),(-83,165,36,43,19),
            (10,249,58,70,14)
        };

        // A weighted blend at the ridgelines keeps the opposite arms of either
        // hairpin from creating a vertical seam. Keep both camera verges open.
        static float CliffHeight(IslandRoute.Frame[] samples,Vector3 p,float s,float height,
            float bank,float rim,out Color tint)
        {
            float depth=BedDepth(s,height);
            float coarse=PerlinNoise(88+p.x*.027f,p.z*.021f+41);
            float fine=PerlinNoise(34+p.x*.112f,50+p.z*.111f);
            if(bank>6)
            {
                float sum=0,n=0;
                for(int i=0;i<samples.Length;i+=4)
                {
                    var q=samples[i].Position;
                    float x=p.x-q.x,z=p.z-q.z;
                    float w=1/(14+x*x+z*z);
                    sum+=w*w*q.y;n+=w*w;
                }
                height=Lerp(height,sum/n,Soft(6,15,bank));
            }
            float relief=0;
            foreach(var mountain in Crags)
            {
                float x=(p.x-mountain.x+6*(fine-.5f))/mountain.rx;
                float z=(p.z-mountain.z+8*(coarse-.5f))/mountain.rz;
                float crown=Max(0,1-x*x-z*z);
                relief+=mountain.h*crown*crown;
            }
            float wall=Soft(5,24,bank);
            float steps=Sin(1.37f*relief+coarse);
            float terrace=relief*(.83f+.29f*coarse)+12*coarse+4*fine+steps*.59f-3;
            float y=height+Lerp(-1.85f,.7f+.38f*fine,Soft(1.6f,6.5f,bank))
                   -depth*(1-Soft(6,20,bank))+wall*terrace;
            // Carve the three side valleys in world space. They open out onto
            // the sea of clouds and expose the ends of the bridge piers.
            float gully=Max(Soft(28,9,Abs(p.z+147)),Soft(29,9,Abs(p.z-91)));
            gully=Max(gully,Soft(41,16,Abs(p.x))*Soft(28,10,Abs(p.z+24)));
            float outside=Max(Soft(54,86,Abs(p.x))*Soft(115,40,Abs(p.z)),gully);
            y=Lerp(y,-9+coarse*9,Soft(4.8f,18,bank)*outside);
            // Beyond the finish the camera faces an uninterrupted horizon.
            y=Lerp(y,-8f-5*coarse,Soft(250,281,p.z)*Soft(62,23,Abs(p.x+42)));
            float edge=Soft(16,0,rim);
            y=Lerp(y,-3-7*fine,edge);
            tint=Color.Lerp(C(0x27826a),C(0xa6ce62),Soft(.25f,.76f,.6f*coarse+.4f*fine));
            tint=Color.Lerp(tint,Color.Lerp(C(0x839da0),C(0xe4c69f),fine),
                Max(edge,Soft(8,21,wall*terrace)));
            return y;
        }

        private void BuildSingingPass(Action<string> flush)
        {
            // Two offshore stacks frame the encore without entering the
            // collection meadow, the celebration or the return camera.
            var end=route.Evaluate(748);
            foreach(int side in new[]{-1,1})
            {
                var axis=end.Right*side;
                var top=end.Position+axis*(side<0?15.6f:19.2f)+end.Tangent*(side<0?10:17)+Up*(side<0?2.45f:4.7f);
                Pillar(top,6.6f,28,C(0x9ca49a));
                Pillar(top+axis*4-Up*2,4.6f,23,C(0x8c9391));
                Tree(top,side<0?6.6f:7.8f,-axis);
                Tree(top+axis*2.7f-Up*.20f,3.7f,axis);
            }
            flush("Encore headlands");
            for(int j=0;j<15;j++)
            {
                float from=j*50;
                CliffBankRows(from);
                foreach(int side in new[]{-1,1})
                {
                    for(float s=from;s<from+50;s+=R(1.3f,3.3f))
                        if(BedDepth(s)<.01f && !NearFalls(s,side,7))GardenEdge(s,side);
                    for(float s=from+1;s<from+50;s+=R(6,13))
                    {
                        if(s>700 || NearFalls(s,side,13) || BedDepth(s)>.1f || NearMill(s,side))continue;
                        var f=route.Evaluate(s);
                        float shift=R(2.4f,4.35f),x=Width(s,side)+shift;
                        var root=f.Position+f.Right*side*x+Up*(BankRise(s,side,shift)-.23f);
                        Tree(root,Min(R(4.5f,8.1f),.85f*(x-3.85f)),-f.Right*side);
                    }
                    // Outcrops occupy the uphill side only. Trees, bells and the
                    // far shore stay visible from the open side of the pass.
                    for(float s=from+R(1,8);s<from+50;s+=R(4,9))
                    {
                        int inside=s<310?1:-1;
                        if(s<176||s>496||side!=inside||NearMill(s,side)||BedDepth(s)>.15f)continue;
                        var f=route.Evaluate(s);
                        float x=Width(s,side)+R(7,10);
                        float h=R(6,15)+6*(1-Soft(10,31,Min(Abs(s-263),Abs(s-409))));
                        var p=f.Position+f.Right*side*x;
                        var noise=DetailStream(4);
                        WeatheredStone(p-Up*4,f.Tangent,4.9f,4.55f,h+4,2,C(0xacc5b4),
                            false,true,false,ref noise);
                        if(random.Next(3)==0) Tree(p+Up*(h-.32f),R(2.3f,4.5f),f.Tangent);
                    }
                }
                flush("Terrace "+j);
            }
            // Side streams end in tiered stone bowls. Keep the highest tier
            // below the timber and well outside the lane at both approaches.
            RockPool(86,139,-5.5f,-1,114);
            RockPool(302,366,14.25f,1,327);
            RockPool(529,593,-3.5f,-1,557);
            flush("Gorge gardens");
            foreach(int s in new[]{153,184,199,230,252,297,373,409,438,456,474,503,514,604,633,686})
            {
                var f=route.Evaluate(s);
                int side=s%3==0?-1:1;
                if(NearMill(s,side) || NearFalls(s,side,9))side*=-1;
                for(int j=0;j<3;j++)
                {
                    float station=s+j*1.76f;
                    f=route.Evaluate(station);
                    float offset=2.14f+1.01f*j;
                    var root=f.Position+f.Right*side*(Width(station,side)+offset)+Up*(BankRise(station,side,offset)-.26f);
                    Cypress(root,j==0?6.6f:R(3.9f,5.6f),f.Tangent);
                }
            }
            flush("Cypress bends");
        }

        void RockPool(float start,float end,float waterY,int fallSide,float fall)
        {
            foreach(int side in new[]{-1,1})
            {
                // Split the bare corners of the pool with staggered, mossy
                // limestone. Vary the reach along the waterline in each cove.
                for(float s=start+4;s<end-3;s+=R(2.1f,3.8f))
                {
                    if(side==fallSide && Abs(s-fall)<6) continue;
                    var f=route.Evaluate(s);
                    float lip=Min(s-start,end-s);
                    float x=Width(s,side)+R(-.65f,1.8f);
                    var root=f.Position+side*f.Right*x;
                    root.y=waterY-.95f;
                    float h=R(1.7f,4.4f)+2.4f*(1-Soft(8,16,lip));
                    float radius=R(1.5f,3.5f);
                    Crag(root,f.Tangent,radius,radius*.77f,h,C(0x718c8a));
                    Crag(root-side*f.Right*1.52f+f.Tangent*1.53f,f.Tangent,1.9f,1.55f,R(1.1f,2.1f),C(0x95afb0));
                    var crown=root+Up*(h-.53f);
                    if(h>2.5f && lip>11 && s<end-8) Cypress(crown,R(2.2f,3.65f),f.Tangent);
                    for(int j=0;j<14;j++)
                    {
                        var d=Radial(j*2.39f);
                        Blade(grass,crown+d*.34f,d*.68f+Up*R(.25f,.82f),
                            Vector3.Cross(Up,d)*.15f,C(0x237856),C(0x9ed94b));
                    }
                }
                foreach(int direction in new[]{1,-1})
                {
                    float at=direction>0?start:end;
                    for(int i=0;i<5;i++)
                    {
                        float s=at+direction*(6+i*1.85f);
                        var f=route.Evaluate(s);
                        float bed=f.Position.y-BedDepth(s,f.Position.y);
                        float h=Min(f.Position.y-bed-1.6f, R(2.6f,6.6f));
                        if(h<1)continue;
                        var p=f.Position+f.Right*(side*(i==4?3.5f:R(.9f,3.8f)));
                        p.y=bed-1.55f;
                        Crag(p,f.Right,R(2.8f,4.6f),R(2,3.2f),h+1,C(0xa6c2ab));
                    }
                }
            }
        }

        static bool NearMill(float s,int side)
        {
            return side>0 ? Abs(s-47)<10 || Abs(s-283)<11 || Abs(s-494)<10 || Abs(s-692)<9 :
                            Abs(s-171)<10 || Abs(s-398)<14 || Abs(s-623)<9;
        }

        private readonly Batch meadow = new Batch();

        void CliffBankRows(float from)
        {
            for(int i=0;i<=64;i++)
            {
                float s=from+i*BankStep;
                var frame=route.Evaluate(s);
                float left=Width(s,-1),right=Width(s,1);
                var p=frame.Position-Up*BedDepth(s,frame.Position.y);
                var surface=frame.Position;
                surface.y=PoolLevel(s,surface.y);
                float trail=Trail(s);
                for(int k=0;k<=20;k++)
                {
                    float u=k*.1f-1;
                    float w=u>0?right:left;
                    var contact=ShoreContact(s,u,w);
                    int n=water.Vertex(surface+frame.Right*u*w-Up*(.19f+.62f*trail),contact,u,s);
                    if(k>0 && i>0 && (trail<.99f || Trail(s-BankStep)<.99f))
                        water.Quad(n-22,n-1,n,n-21);
                }
                for(int side=-1;side<=1;side+=2)
                {
                    float w=side<0?left:right;
                    for(int k=0;k<BankOffsets.Length;k++)
                    {
                        float x=BankOffsets[k];
                        float z=ForeshoreOffset(s,side,x,w)+w;
                        float y=ForeshoreHeight(s,side,x);
                        var shade=Color.Lerp(C(0x297e62),C(0x92c960),PerlinNoise(.078f*s+side*7.5f,k*.24f));
                        var tint=k<2?Color.Lerp(SingingShoreTint(s,side,k),C(0x97be75),trail):shade;
                        int n=terrain.Vertex(p+frame.Right*(side*z)+Up*y,tint);
                        if(k>0&&i>0)
                        {
                            if(side>0)terrain.Quad(n-19,n-1,n,n-18);
                            else terrain.Quad(n-19,n-18,n,n-1);
                        }
                    }
                }
            }
            var bed = from >= 700 ? meadow : cliffs;
            // Independent batch keeps the 18-vertex bank rows available to the
            // runtime wind and touch-responsive grass sampler.
            for(int i=0;i<=64;i++)
            {
                float s=from+i*BankStep;
                var f=route.Evaluate(s);
                float trail=Trail(s);
                var p=f.Position-Up*BedDepth(s,f.Position.y);
                for(int k=0;k<=18;k++)
                {
                    float u=(k-9)/9f;
                    float w=Width(s,u<0?-1:1);
                    float noise=PerlinNoise(.33f*k,.22f*s);
                    float verge=Soft(.38f,.9f,Abs(u)+.25f*(noise-.5f));
                    float y=Lerp(-.98f,-.27f+.075f*noise+.52f*verge,trail);
                    // The last bar opens into a grassy shore. The whole steering
                    // range meets the land at the same elevation as the courier.
                    float meadow=Soft(699,706,s);
                    if (meadow>0)
                    {
                        float vergeWeight=Soft(3.35f,5.45f,Abs(u)*(w+.51f));
                        y=Lerp(y,-.20f+vergeWeight*(.14f+noise*.16f),meadow);
                    }
                    Color sand=Color.Lerp(C(0xd29964),C(0xf7cb84),noise);
                    sand=Color.Lerp(sand,Color.Lerp(C(0x75b653),C(0xb8d966),noise),meadow);
                    int n=bed.Vertex(p+f.Right*(u*(w+.51f))+Up*y,Color.Lerp(sand,C(0x74b552),verge));
                    if(k>0 && i>0)bed.Quad(n-20,n-1,n,n-19);
                }
            }
            for(float s=from+1.5f;s<from+50;s+=2.6f)
            {
                if(Trail(s)<.99f || BedDepth(s)>.01f) continue;
                var f=route.Evaluate(s);
                foreach(int side in new[]{-1,1})
                {
                    float x=Max(3.64f,.77f*Width(s,side));
                    var foot=f.Position+side*f.Right*x;
                    float n=PerlinNoise(s*.14f,side*3.2f);
                    if(n>.4f)
                        Crag(foot-Up*.1f,f.Tangent,.48f+n*.48f,.32f,.21f+n*.26f,C(0xe2ca96));
                    for(int j=0;j<7;j++)
                    {
                        var p=foot+f.Tangent*(.28f*j-1)+f.Right*side*.17f*Sin(j);
                        var col=j%3==0?C(0x7fba4e):C(0x479444);
                        for(int k=0;k<4;k++)
                        {
                            var along=Radial(j+k*1.72f);
                            Blade(grass,p-Up*.14f,Up*(.28f+n*.34f)+along*.21f,
                                Vector3.Cross(Up,along)*.075f,col*.56f,col*1.28f);
                        }
                    }
                }
            }
        }
    }
}
