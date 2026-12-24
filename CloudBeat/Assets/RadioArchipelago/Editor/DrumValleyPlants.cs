using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    public sealed partial class DrumValleyImporter
    {
        static readonly Color Jade=C(0x14613e), Lime=C(0xa6d64b), Pine=C(0x14372c);
        static readonly Color Bark=C(0x482623), Russet=C(0x9d6136), Ochre=C(0xb78a41);

        // A folded blade. The leaf shader reads the central vein from UVs and
        // bends the tip with vertex alpha. The joint remains fixed on its stem.
        void Blade(Vector3 start, Vector3 reach, Vector3 width, Color baseTint, Color tipTint)
        {
            var mid=start+reach*.46f;
            var shade=Color.Lerp(baseTint,tipTint,.56f);
            baseTint.a=0; shade.a=.41f; tipTint.a=.91f;
            int k=foliage.Vertex(start,baseTint,.5f,0);
            foliage.Vertex(mid-width,shade,0,.46f);
            foliage.Vertex(mid+Up*(width.magnitude*.41f),tipTint,.5f,.46f);
            foliage.Vertex(mid+width,shade*.82f,1,.46f);
            foliage.Vertex(start+reach,tipTint,.5f,1);
            foliage.Tri(k,k+1,k+2); foliage.Tri(k,k+2,k+3);
            foliage.Tri(k+1,k+4,k+2); foliage.Tri(k+2,k+4,k+3);
        }

        // Cut sides on broad foreground leaves. Each notch reaches towards
        // the raised spine and catches a thin sliver of light from behind.
        void SplitLeaf(Vector3 p, Vector3 ray, float size, Color shade, Color sun)
        {
            var edge=Vector3.Cross(Up,ray);
            float slope=R(.38f,1.08f);
            const int rows=11;
            for (int i=0;i<rows;i++)
            {
                float t=i/(float)(rows-1);
                var spine=p+size*(ray*t+Up*(slope*t+.35f*Sin(t*PI)));
                float half=size*(.018f+.308f*Pow(Max(0,Sin(PI*Pow(t,.76f))),.57f));
                var tint=Color.Lerp(shade,sun,t*.83f+.1f);
                tint.a=.87f*t;
                for (int j=-1;j<=1;j++)
                {
                    bool notch=j!=0 && i>=3 && i<=8 && (i+(j>0?1:0))%2==0;
                    var point=spine;
                    if (j!=0)
                        point+=half*(edge*j+ray*(.48f-.58f*t)-Up*(.32f+.18f*Sin(i+2*j)))*(notch?.42f:1);
                    int n=foliage.Vertex(point,tint*(j==0?1.19f:notch?.65f:.93f),.5f+.5f*j,t);
                    if (i>0 && j>-1) foliage.Quad(n-4,n-1,n,n-3);
                }
            }
        }

        void Fern(Vector3 root, float size, bool broad)
        {
            float phase=R(0,Tau);
            int count=broad?6:5;
            for (int i=0;i<count;i++)
            {
                var ray=Radial(phase+i*2.39996f);
                float r=size*R(.68f,1.2f);
                var tint=Color.Lerp(Jade,Lime,R(.29f,.95f));
                if (broad) SplitLeaf(root,ray,r,Pine,tint);
                else Frond(root,ray,r,.95f,.25f,tint,6);
            }
        }

        void Frond(Vector3 foot, Vector3 ray, float size, float rise, float tip, Color hue, int leaves)
        {
            var side=Vector3.Cross(ray,Up);
            var elbow=foot+size*(ray*.36f+Up*rise);
            var end=foot+size*(ray+Up*tip);
            Tube(wood,foot,elbow,end,size*.016f,size*.004f,Jade,hue,5,4);
            for (int i=0;i<leaves;i++)
            {
                float t=.1f+.82f*i/leaves;
                var point=Curve(foot,elbow,end,t);
                float width=.23f*Sin(PI*(.86f*t+.1f));
                for (int j=-1;j<=1;j+=2)
                {
                    var vector=size*(side*width*j+ray*.21f+Up*(.12f-.36f*t));
                    Blade(point,vector,size*(ray-side*j*.37f)*(.38f/leaves),Jade,
                        Color.Lerp(hue,Lime,.3f*t+.12f*Sin(i*3+j)));
                }
            }
        }

        void Palm(Vector3 foot, float height, bool distant=true)
        {
            float phase=R(0,Tau);
            var d=Radial(phase);
            var top=foot+height*(Up+d*.15f);
            var bend=foot+height*(Up*.49f-d*.14f);
            var basePoint=foot-Up*.26f;
            int rings=distant?8:13;
            Tube(barkMesh,basePoint,bend,top,height*.056f,height*.022f,Bark,Ochre,rings,8,true);
            for (int i=1;i<rings;i++)
            {
                float t=i/(float)rings;
                var p=Curve(basePoint,bend,top,t);
                var axis=Vector3.Lerp(bend-basePoint,top-bend,t).normalized;
                float r=height*Lerp(.064f,.028f,Pow(t,.73f));
                Rod(barkMesh,p-axis*r*.17f,p+axis*r*.12f,r,Color.Lerp(Bark,Ochre,.41f*t),7);
            }
            if (!distant)
                for (int j=0;j<4;j++) Bead(wood,top+Radial(1.57f*j)*.22f-Up*.24f,.2f,C(0x997134));
            for (int i=0;i<10;i++)
            {
                var ray=Radial(phase+i*2.39996f);
                var side=Vector3.Cross(Up,ray);
                float u=i/9f;
                float size=height*R(.4f,.63f);
                var hue=Color.Lerp(C(0x1b6843),C(0xc3d743),u);
                var root=Color.Lerp(Pine,Jade,u*.7f);
                var elbow=top+size*(ray*.44f+Up*(.32f+u*.56f));
                var end=top+size*(ray+Up*(u*.96f-.7f));
                int sections=distant?7:11;
                // Two combs of individual, bending leaflets share a curved rib.
                int prev=foliage.Vertex(top,root,.5f,0);
                for (int k=1;k<=sections;k++)
                {
                    float t=k/(float)sections;
                    var p=Curve(top,elbow,end,t);
                    var tangent=(p-foliage.vertices[prev]).normalized;
                    var colour=Color.Lerp(root,hue,.45f+.55f*t);
                    colour.a=t*.85f;
                    int next=foliage.Vertex(p,colour,.5f,t);
                    for (int sign=-1;sign<=1;sign+=2)
                    {
                        float w=size*(.105f+.177f*Sin(PI*t))*(1-.57f*t*t);
                        w*=1+.17f*Sin(k*7.31f+sign*i);
                        var across=side*(w*sign);
                        var hook=across+tangent*(.82f*w)-Up*w*(.43f+.41f*t);
                        var tip=Color.Lerp(colour,Lime,.17f+.21f*Cos(k+i));
                        tip.a=.68f+.3f*t;
                        float x=sign<0?0:1;
                        int n=foliage.Vertex(foliage.vertices[prev]+hook*.48f+Up*w*.2f,colour,x,t-.07f);
                        foliage.Vertex(p+hook,tip,x,t);
                        foliage.Vertex(p+hook*.56f+Up*w*.17f,tip,x,t+.07f);
                        foliage.Tri(prev,n,n+1); foliage.Tri(prev,n+1,next); foliage.Tri(next,n+1,n+2);
                        if (!distant && k>1 && k<sections)
                            ValleyLeaf(p,p+hook*.89f-tangent*w*.31f-Up*w*.11f,
                                tangent*(.123f*w),colour,tip,.097f);
                    }
                    prev=next;
                }
            }
        }

        void Bamboo(Vector3 foot, float height, bool distant=true)
        {
            var nodeColor=C(0x496b2c);
            float phase=R(0,Tau);
            int count=distant?6:9;
            for (int i=0;i<count;i++)
            {
                var ray=Radial(phase+i*2.39996f);
                float h=height*R(.62f,1.19f), width=R(.084f,.16f);
                var basePoint=foot+ray*R(.14f,.95f)-Up*.44f;
                var stem=h*(Up+ray*R(.025f,.24f));
                var colour=Color.Lerp(C(0x5ca033),C(0xe5ca56),R(.06f,.89f));
                var sway=Vector3.Cross(Up,ray)*(.045f*h);
                var elbow=basePoint+stem*.5f+sway;
                Tube(wood,basePoint,elbow,basePoint+stem,width,width*.48f,nodeColor,colour,distant?3:7,7);
                int joints=distant?3:7;
                for (int k=1;k<=joints;k++)
                {
                    float f=k/(float)joints;
                    var at=Curve(basePoint,elbow,basePoint+stem,f);
                    Rod(wood,at-Up*.069f,at+Up*.037f,width*(1.14f-.50f*f),nodeColor,6);
                    if(f<.99f) Rod(wood,at+Up*.04f,at+Up*.083f,width*(1.14f-.50f*f),C(0xb2c568),6);
                    if (f<.47f) continue;
                    var twig=Radial(phase+k*2.3f+i);
                    for (int j=-1;j<=1;j++)
                    {
                        var dir=twig+Vector3.Cross(twig,Up)*j*.68f;
                        var branch=(dir+Up*(j==0?.97f:.27f))*R(.56f,1.49f);
                        var hue=Color.Lerp(Lime,colour,R(.1f,.68f));
                        var start=at+branch*.37f;
                        Rod(wood,at,start,.021f,nodeColor,4);
                        ValleyLeaf(start,at+branch,Vector3.Cross(Up,dir)*.135f,Jade,hue,.16f);
                        var opposite=Vector3.Cross(Up,dir);
                        Blade(start,(dir*.24f-opposite*.31f-Up*.26f)*(.66f+f*.42f),dir*.086f,Jade,hue);
                        if (j==0)
                        {
                            var side=Vector3.Cross(Up,dir);
                            for (int leaf=-1;leaf<=1;leaf+=2)
                                Blade(at+branch*.58f,(dir+side*leaf-Up*.29f)*.51f,
                                    (side-dir*leaf)*.085f,Jade,colour);
                        }
                    }
                }
            }
        }

        void Ivy(Vector3 root, Vector3 facing, float length, float size)
        {
            float phase=R(0,Tau);
            var edge=Vector3.Cross(Up,facing);
            int n=CeilToInt(length/(size*.37f));
            var p=root;
            for (int j=1;j<=n;j++)
            {
                float t=j/(float)n;
                var q=root-length*t*Up+size*(edge*.19f*(Sin(t*7+phase)-Sin(phase))+facing*(.15f*Sin(3*t)));
                Rod(wood,p,q,.029f*size,C(0x5e7629),4);
                float sign=j%2==0?1:-1;
                float h=size*R(.45f,.87f)*(1-.4f*t);
                ValleyLeaf(p,p+(edge*.56f*sign-Up*.75f+facing*.26f)*h,
                    (edge*.79f+Up*.45f*sign)*h*.38f,Jade,Color.Lerp(C(0x68b649),Lime,t),.12f);
                p=q;
            }
        }

        void Hibiscus(Vector3 root, Vector3 forward, float size, bool cream)
        {
            var axis=(forward+Up*.65f).normalized;
            var right=Vector3.Cross(Up,axis).normalized;
            var high=Vector3.Cross(axis,right);
            var centre=root+size*(Up*.72f+forward*.26f);
            Rod(wood,root-Up*.12f,centre,.034f*size,Jade,5);
            for (int j=0;j<6;j++)
            {
                var ray=Radial(j*2.4f+size);
                Blade(root,(ray+Up*R(.31f,1))*size*.76f,
                    Vector3.Cross(Up,ray)*size*.22f,Pine,Color.Lerp(Jade,Lime,R(.22f,.55f)));
            }
            var throat=C(cream?0xe09b2d:0x9a1028);
            var tip=C(cream?0xfff6d5:0xff2746);
            float turn=R(0,Tau);
            for (int i=0;i<5;i++)
            {
                float a=turn+Tau*i/5;
                var ray=right*Cos(a)+high*Sin(a);
                var edge=high*Cos(a)-right*Sin(a);
                for (int row=0;row<5;row++)
                {
                    float t=row*.25f;
                    for (int col=-3;col<=3;col++)
                    {
                        float u=col/3f;
                        float width=(.033f+.69f*Sin(t*2.09f))*u;
                        float reach=.063f+t*(1-.31f*u*u+.058f*Sin(7*u+i));
                        float ruffle=.38f*Sin(2.68f*t)+.21f*u*t+.084f*t*Sin(8*u+i);
                        var p=centre+(ray*reach+edge*width+axis*ruffle)*(size*.64f);
                        var tint=Color.Lerp(throat,tip,Min(1,t*1.21f-.11f*Cos(11*u)))*(.88f+.10f*Cos(8*u+i));
                        if(row==4) tint=Color.Lerp(tint,C(cream?0xfffed1:0xff7c68),.34f);
                        tint.a=.17f;
                        int k=foliage.Vertex(p,tint,.5f+.5f*u,t);
                        if (row>0 && col>-3) foliage.Quad(k-8,k-1,k,k-7);
                    }
                }
            }
            var pollen=centre+axis*(size*.56f)+high*(size*.12f);
            var yolk=C(0xffc42c);
            Tube(wood,centre,pollen-high*.18f*size,pollen,size*.041f,size*.02f,throat,yolk,4,6);
            for (int j=0;j<7;j++)
            {
                var tipPos=pollen-axis*(.026f*size*j)+size*.042f*(right*Cos(j*2.4f)+high*Sin(j*2.4f));
                Bead(wood,tipPos,.039f*size,yolk,5);
            }
        }

        void Tuft(Vector3 p, float size)
        {
            var low=C(0x347439);
            low.a=0;
            var tip=Color.Lerp(C(0x90d648),C(0xebeb72),R(.1f,.83f));
            tip.a=.68f;
            for (int j=0;j<6;j++)
            {
                var d=Radial(j*2.4f+p.x);
                var edge=Vector3.Cross(d,Up)*(.117f*size);
                int k=grass.Vertex(p-edge,low);
                grass.Vertex(p+edge,low);
                grass.Vertex(p+(d*.51f+Up*R(.57f,1.2f))*size,tip);
                grass.Tri(k,k+1,k+2);
            }
        }

        void Understory(float start, float end, int side)
        {
            for (float s=start+.18f;s<end;s+=R(.43f,1.05f))
            {
                float x=side*R(3.83f,6.7f);
                if (s>693) x=side*R(5.9f,7.2f);
                if (Marsh(s,x)>0) continue;
                var f=route.Evaluate(s);
                var foot=Ground(s,x);
                for (int i=0;i<3;i++)
                    Tuft(foot+f.Tangent*(.28f*i)-Up*.049f,R(.18f,.61f));
                if (R(0,1)<.20f)
                    Boulder(foot-Up*.14f,Min(R(.32f,.92f),.73f*(Abs(x)-3.54f)),R(.37f,.89f));
            }
            for (float s=start+R(.37f,2.1f);s<end;s+=R(1.6f,3.8f))
            {
                float x=side*(s>693 ? R(7.5f,8.5f) : R(5.1f,6.52f));
                if (Marsh(s,x)>0) x=side*6.21f;
                float span=Min(R(.75f,1.51f),(Abs(x)-3.72f)/1.26f);
                Fern(Ground(s,x)-Up*.065f,span,R(0,1)<.47f);
            }
            for (float s=start+R(.51f,3.7f);s<end;s+=R(4.1f,8.7f))
            {
                float x=side*(s>693 ? R(6.6f,7.48f) : R(4.85f,5.74f));
                if (Marsh(s,x)>0) x=side*6.1f;
                var f=route.Evaluate(s);
                var look=(-f.Tangent-f.Right*(side*.88f)).normalized;
                bool cream=R(0,1)<.18f;
                int count=cream?3:2;
                for (int i=0;i<count;i++)
                {
                    var p=Ground(Min(length,s+i*.33f),x-.39f*i*side);
                    Hibiscus(p-Up*.075f,look,R(.51f,1.11f)*(i==0?1:.61f),cream);
                }
            }

            // Fine tufts fringe the pools all the way to the camera. Inside
            // the steering corridor all stems stay well below the tile lip.
            for (float s=start+.18f;s<end && s<692;s+=R(.46f,1.05f))
            {
                float x=side*R(1.63f,4.35f);
                var f=route.Evaluate(s);
                if (Marsh(s,x)>0) continue;
                var foot=Ground(s,x);
                float rise=Ease(1.64f,4.3f,Abs(x));
                for (int i=0;i<4;i++)
                {
                    var q=foot+f.Tangent*(.085f*i)+f.Right*R(-.12f,.12f);
                    Tuft(q-Up*.021f,R(.07f,.13f)+.115f*rise);
                }
                if (rise>.38f && R(0,1)<.35f)
                    Boulder(foot-Up*.055f,R(.084f,.23f),R(.09f,.17f));
            }
            if (start==0)
            {
                float s=side<0 ? 13.9f : 11.4f;
                var f=route.Evaluate(s);
                var look=(-f.Tangent-f.Right*(side*.89f)).normalized;
                var foot=Ground(s,side*4.43f);
                Hibiscus(foot,look,.94f,false);
                Fern(foot+f.Right*side*.54f-Up*.09f,1.09f,true);
                Fern(foot-f.Tangent*.72f+f.Right*side*.42f,.93f,false);
            }
        }
    }
}
