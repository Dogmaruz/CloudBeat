using System;
using RadioArchipelago.World;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    public sealed partial class FirebloomImporter
    {
        private void MakeReceiver(Transform parent, Material clay, Material glow, Action<Object> save)
        {
            var shell = new Batch();
            var brass = C(0xf4af42);
            var bone = C(0xffe6af);
            var ink = C(0x432132);
            void Ring(Vector3 center,Vector3 up,Vector3 right,Vector3 axis,float radius,float inner,float height,Color color)
            {
                for(int j=0;j<=48;j++)
                {
                    float a=PI*j/24;
                    Vector3 ray=right*Cos(a)+up*Sin(a);
                    int n=shell.Vertex(center+ray*inner+axis*height,color);
                    shell.Vertex(center+ray*radius+axis*height,color);
                    shell.Vertex(center+ray*radius,color*.7f);
                    shell.Vertex(center+ray*inner,color*.57f);
                    if (j==0) continue;
                    for(int i=0;i<4;i++)
                    {
                        int k=n+i, next=n+(i+1)%4;
                        shell.Quad(k-4,next-4,next,k);
                    }
                }
            }
            void Tier(float y,float r,float h,Color c) => Ring(Up*y,Vector3.back,Vector3.right,Up,r,0,h,c);
            void Dial(float z,float r,float inside,Color c) =>
                Ring(Up*2.88f+Vector3.back*z,Up,Vector3.left,Vector3.back,r,inside,.19f,c);
            Tier(0,3.54f,.39f,C(0xbe7150)); Tier(.39f,3.19f,.32f,bone);
            Tier(.71f,2.77f,.32f,brass); Tier(1,2.45f,.34f,ink);
            Tier(1.34f,2.28f,2.94f,bone);
            Tier(4.28f,2.33f,.21f,brass); Tier(4.49f,2.11f,.29f,bone);
            Tier(4.78f,1.83f,.22f,bone); Tier(5,1.46f,.23f,brass);
            Tier(5.23f,.69f,.32f,ink); Tier(5.55f,.5f,1.1f,brass);
            Dial(2.15f,1.42f,0,brass); Dial(2.36f,1.22f,0,ink);
            for (int i=0;i<5;i++) Dial(2.57f,.44f+i*.145f,.39f+i*.145f,C(0xa56538));
            Dial(2.58f,.29f,0,brass);
            for(int i=0;i<2;i++)
            {
                float x=(i==0?-1:1)*1.76f;
                Ring(new Vector3(x,2.83f,-1.28f),Up,Vector3.left,Vector3.back,.25f,0,.33f,brass);
            }
            shell.Flush("Radio in porcelain and brass",clay,parent,save);
            var receiver=parent.gameObject.AddComponent<FirebloomReceiver>();
            receiver.petals=new Transform[3];
            for(int k=0;k<3;k++)
            {
                var joint=new GameObject("Petal "+k).transform;
                joint.SetParent(parent,false);
                joint.localPosition=6.1f*Up;
                joint.localRotation=Quaternion.Euler(-14,0,(k-1)*58);
                receiver.petals[k]=joint;
                float size=k==1?4.7f:3.85f;
                for(int j=0;j<=28;j++)
                for(int i=0;i<=12;i++)
                {
                    float t=j/28f,u=(i-6)/6f;
                    float w=Pow(Max(.001f,Sin(t*PI)),.72f)*size*(.275f+.083f*t);
                    var p=new Vector3(w*u+Sin(PI*t)*.29f,
                        size*t-.22f*u*u*Sin(t*PI),-w*(.27f*u*u+.37f*t)+.25f*Sin(t*5));
                    Color c=Color.Lerp(C(0xffe037),C(0xff2a0a),SmoothStep(0,1,t*1.22f));
                    int n=shell.Vertex(p,c,u,t);
                    if(i>0 && j>0) shell.Quad(n-14,n-1,n,n-13);
                }
                shell.Flush("Glowing flame "+k,glow,joint,save);
            }
            Cloud(shell,6.3f*Up-Vector3.forward*.32f,Vector3.one*.59f,C(0xfff794),18);
            shell.Flush("Light",glow,parent,save);
        }
    }
}
