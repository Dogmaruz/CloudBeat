using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    public sealed partial class DrumValleyImporter
    {
        // Individual curved, twisted laminae with a raised midrib. They keep
        // their base still in the gust shader and fan out around the shoot.
        void ValleyLeaf(Vector3 root,Vector3 tip,Vector3 side,Color shade,Color glow,float curl)
        {
            Vector3 delta=tip-root;
            Vector3 normal=Vector3.Cross(side,delta).normalized;
            if (normal.y<0) normal=-normal;
            var fold=normal*(.42f*side.magnitude);
            shade.a=0;
            glow.a=.81f;
            int k=foliage.Vertex(root,shade,.5f,0);
            for (int i=1;i<=2;i++)
            {
                float t=i==1?.36f:.72f;
                var mid=root+delta*t+Up*(delta.magnitude*curl*(i==1?1:.76f));
                var tint=Color.Lerp(shade,glow,.26f+.68f*t);
                var edge=side*(i==1?1:.77f)+fold*(i==1?-.61f:.38f);
                foliage.Vertex(mid-edge,tint*.87f,0,t);
                foliage.Vertex(mid+fold,Color.Lerp(tint,glow,.66f),.5f,t);
                foliage.Vertex(mid+edge,tint,1,t);
            }
            foliage.Vertex(tip,glow,.5f,1);
            foliage.Tri(k,k+1,k+2);foliage.Tri(k,k+2,k+3);
            foliage.Quad(k+1,k+4,k+5,k+2);foliage.Quad(k+2,k+5,k+6,k+3);
            foliage.Tri(k+4,k+7,k+5);foliage.Tri(k+5,k+7,k+6);
        }

        void Bromeliad(Vector3 origin,Vector3 facing,float size,float phase)
        {
            var low=C(0x14452f);
            for(int i=0;i<11;i++)
            {
                var d=Radial(i*2.39996f+phase);
                var branch=origin+(d*.53f+facing*.29f+Up*(.25f+.54f*i/11))*size;
                var tint=Color.Lerp(C(0x329e4d),C(0xe4dd38),.39f+.32f*Cos(phase+i));
                ValleyLeaf(origin,branch,Vector3.Cross(Up,d)*(.14f*size),low,tint,.24f);
            }
            if (Sin(phase)<-.4f)return;
            var tip=origin+(facing*.18f+Up*1.14f)*size;
            Rod(wood,origin,tip,size*.024f,C(0x8e4823),5);
            for(int i=0;i<8;i++)
            {
                var d=Radial(phase+i*2.4f);
                var node=Vector3.Lerp(origin,tip,.45f+.069f*i);
                Blade(node,size*(d*.19f+Up*.26f),Vector3.Cross(Up,d)*(.119f*size),
                    C(0xbd2139),Color.Lerp(C(0xfa352b),C(0xffcc37),i/7f));
            }
        }

        void ArchCompanions(Vector3 p,Vector3 axis,Vector3 u,Vector3 v,float radius,float t,float phase)
        {
            var face=(v*.87f+u*.19f).normalized;
            var bud=p+face*radius*.86f;
            if(t<.35f||t>.65f) Bromeliad(bud,face,.78f+.27f*Cos(phase*3+t),phase+16*t);
            // Fine aerial roots branch below each knot to soften the vault.
            for(int j=0;j<3;j++)
            {
                float a=phase+j*1.71f;
                var foot=bud+axis*(.32f*(j-1));
                var last=foot;
                float length=.48f+.43f*(1+Cos(5*a+11*t));
                for(int k=1;k<=5;k++)
                {
                    float f=k*.2f;
                    var point=foot+axis*(.095f*Sin(6*f+a))-(Up*f+face*(.09f*f))*length;
                    Rod(barkMesh,last,point,.023f*(1-.64f*f),C(0x996c39),4);
                    if(k==2 || k==4)
                    {
                        var direction=axis*(j==2?-.31f:.31f)-Up*.39f+face*.14f;
                        ValleyLeaf(point,point+direction,Vector3.Cross(face,direction).normalized*.14f,
                            C(0x134934),C(0x87bf47),.11f);
                    }
                    last=point;
                }
            }
        }

        // Real bindings, relief daggers, a rolled hide rim and inset amber
        // studs. All parts use the same local slant as the instrument.
        void DrumCraft(Vector3 center,Vector3 axis,float scale,int count,int side)
        {
            var u=Vector3.Cross(axis,Up).normalized;
            var v=Vector3.Cross(u,axis);
            Vector3 D(float a)=>u*Cos(a)+v*Sin(a);
            Vector3 At(float y,float r,float a)=>center+scale*(axis*y+D(a)*r);
            Color amber=C(0xffbf4b), copper=C(0xd07121), brown=C(0x532610);
            for (int j=0;j<count;j++)
            {
                float a=j*Tau/count;
                var latch=At(2.83f,1.495f,a);
                var grip=At(1.71f,1.33f,a+.5f*Tau/count);
                var wing=D(a+PI*.5f);
                for (int i=-1;i<=1;i+=2)
                {
                    var q=latch+wing*(.048f*i*scale);
                    var other=i<0?At(1.71f,1.33f,a-.5f*Tau/count):grip;
                    Rod(drums,q,other+wing*(.039f*i*scale),.019f*scale,C(0xd39a53),5);
                    Rod(drums,q,q+D(a)*.079f+axis*.084f,.032f*scale,amber,5);
                }
                Bead(drums,grip+D(a+.5f*Tau/count)*.06f,.073f*scale,side<0?C(0x28c5be):C(0xff8330));
                var eye=At(2.12f,1.345f,a);
                int n=drums.Vertex(eye-axis*.25f*scale,copper);
                drums.Vertex(eye-wing*.124f*scale,amber);
                drums.Vertex(eye+axis*.25f*scale+D(a)*.03f,copper);
                drums.Vertex(eye+wing*.124f*scale,amber);
                drums.Vertex(eye+D(a)*.058f*scale,C(0xffdf7e));
                for(int i=0;i<4;i++)drums.Tri(n+i,n+(i+1)%4,n+4);
            }
            for(int j=0;j<48;j++)
            {
                float a=Tau*j/48;
                var q=At(2.946f,1.48f,a);
                Rod(drums,q,At(3.056f,1.311f,a+.015f),.017f*scale,C(0x996636),4);
                if (j%2==0)Bead(drums,At(.807f,1.128f,a),.044f*scale,amber,5);
                for(int band=0;band<3;band++)
                {
                    float y=band==0?.91f:band==1?1.52f:2.68f;
                    float radius=band==0?1.106f:band==1?1.253f:1.393f;
                    Rod(drums,At(y,radius,a),At(y,radius,a+Tau/48),.021f*scale,band==1?brown:amber,5);
                }
            }
        }
    }
}
