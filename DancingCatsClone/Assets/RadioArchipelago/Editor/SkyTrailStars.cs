using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    public sealed partial class SkyTrailImporter
    {
        static readonly float[] StarTowers={38,76,-132,204,-263,337,-393,451,-517,577,-637,666};
        static readonly float[] StarGates={24,110,184,287,374,480,555,664};
        static readonly Color StarMint=C(0x55efcf), StarBlue=C(0x2053a4), StarDeep=C(0x192151);
        static readonly Color StarBrass=C(0xf8af47), StarGold=C(0xffeb83), StarRose=C(0xff75b1);

        partial void StarSector(float start,float end)
        {
            if (start==0) BeginMushrooms();
            foreach (float s in StarTowers)
                if (Abs(s)>=start && Abs(s)<end) StarObservatory(Abs(s),(int)Sign(s));
            foreach (float s in StarGates)
                if (s>=start && s<end) StarConstellation(s);
            for (int side=-1;side<=1;side+=2)
            {
                for (float s=start+R(.37f,4);s<end;s+=R(4.5f,8.5f))
                {
                    bool tower=System.Array.Exists(StarTowers,a=>Sign(a)==side && Abs(Abs(a)-s)<7);
                    float x=tower ? SkyWidth(s,side,false)-.75f : R(7.7f,11.44f);
                    if (s<43) x=Max(x,13.2f);
                    if (s>676) x=Max(x,13.4f);
                    StarWillow(SkyGround(s,side*x),R(8.7f,14.4f),side*route.Evaluate(s).Right);
                }
                for (float s=start+R(1,4);s<end;s+=R(5.2f,9.3f))
                {
                    float x=R(5.65f,6.8f)+(s>676?2.45f:0);
                    var root=SkyGround(s,side*x);
                    var toward=(-route.Evaluate(s).Tangent-route.Evaluate(s).Right*side*.77f).normalized;
                    if (R(0,1)<.54f)
                    {
                        var tint=R(0,1)<.45f ? StarRose : StarMint;
                        QueueMushroom(s,side,root,R(1.33f,2.52f),tint);
                        StarToadstool(SkyGround(s+1.06f,side*(x-.35f)),R(.65f,1.15f),tint);
                        StarToadstool(SkyGround(s-.78f,side*(x+.47f)),.75f,tint);
                    }
                    else StarBloom(root,toward,R(1.27f,2.25f),R(0,1)<.54f ? C(0xbd74ff) : StarRose);
                }
                for (float s=start+.42f;s<end;s+=R(.62f,1.82f))
                {
                    float x=side*R(4.46f,6.5f);
                    if (s>676) x+=side*2.7f;
                    var root=SkyGround(s,x);
                    var colour=Color.Lerp(C(0x16705f),StarMint,R(.06f,.64f));
                    for (int j=0;j<8;j++)
                    {
                        var d=Radial(j*2.39996f+s);
                        float h=R(.38f,1.06f);
                        Blade(root-Up*.08f,(d*.64f+Up*.89f)*h,Vector3.Cross(d,Up)*h*.19f,C(0x163154),colour);
                    }
                    if (R(0,1)<.34f) StarToadstool(root,.36f,StarGold);
                    if (R(0,1)<.62f)
                        SkySpark(root+Up*R(.12f,2.1f),.2f,R(.23f,.58f),R(0,1));
                }
                for (float s=start+.25f;s<end;s+=R(.44f,1.1f))
                {
                    var p=SkyGround(s,side*(s>676?R(6.23f,7.2f):R(3.99f,4.92f)));
                    int k=grass.Vertex(p-Up*.04f,C(0x134e6d));
                    for (int j=0;j<7;j++)
                    {
                        var ray=Radial(s+Tau*j/7);
                        int n=grass.Vertex(p+ray*.15f,C(0x3eac89));
                        grass.Vertex(p+ray*.38f+Up*R(.14f,.38f),C(0x82e0aa));
                        grass.Tri(k,n,n+1);
                    }
                }
            }

            for (float s=start+.42f;s<end && s<676;s+=R(.5f,1.12f))
            {
                var p=SkyGround(s,(R(0,1)<.5f?-1:1)*R(2.4f,4.6f));
                var tint=Color.Lerp(StarMint,StarGold,R(0,1));
                for (int j=0;j<5;j++)
                {
                    var d=Radial(j*1.25664f+s);
                    var root=p+d*.14f;
                    var r=R(.045f,.138f);
                    int n=grass.Vertex(root-Up*.032f,StarDeep);
                    grass.Vertex(root+Vector3.Cross(d,Up)*r,Color.Lerp(StarDeep,tint,.38f));
                    grass.Vertex(root+(d+Up)*r,tint);
                    grass.Tri(n,n+1,n+2);
                }
                if (R(0,1)<.13f)
                    SkySpark(p+Up*.089f,.18f,.18f,s);
            }

            // Bluebell clusters mark the edge of the moss below the larger
            // blooms. A few lanterns shine through the overlapping petals.
            for (float s=start+1.6f;s<end && s<676;s+=3.8f)
            {
                var bellFrame=route.Evaluate(s);
                float side=Sign(Sin(s*.61f));
                var foot=SkyGround(s,side*(4.59f+.46f*Sin(s*.39f)));
                var top=foot+Up*(.69f+.24f*Cos(s));
                Tube(wood,foot-Up*.08f,top+bellFrame.Right*side*.17f,top,.048f,.028f,StarDeep,StarMint,4,5);
                for (int j=0;j<4;j++)
                {
                    var ray=Radial(j*2.39996f+s);
                    var shoulder=top+ray*.39f-Up*.083f*j;
                    Rod(wood,Vector3.Lerp(foot,top,1-.08f*j),shoulder,.019f,StarMint,4);
                    var hue=Color.Lerp(StarBlue,StarRose,.52f+.42f*Sin(s+j));
                    SkyTier(foliage,shoulder-Up*.24f,shoulder,.19f,.044f,hue,StarMint,7);
                    Bead(light,shoulder-Up*.245f,.071f,StarGold,5);
                    Blade(foot,(ray+Up)*.52f,Vector3.Cross(ray,Up)*.21f,StarDeep,StarMint);
                }
                SkySpark(top-Up*.27f,.20f,.61f,s);
            }

            // Gold meteors travel down through the outer sky, away from the
            // playable lane. Phase offsets make each opening a different shower.
            var f=route.Evaluate((start+end)*.5f);
            for (int j=0;j<9;j++)
                SkySpark(f.Position+f.Right*((j%2==0?1:-1)*R(9,27))+Up*R(12,23)+f.Tangent*R(-14,14),
                    .48f,R(.47f,.88f),R(0,1));
            if (start==0)
            {
                var left=route.Evaluate(16);
                var right=route.Evaluate(18);
                StarBloom(SkyGround(16,-5.37f),(-left.Tangent+.53f*left.Right).normalized,2.25f,StarRose);
                StarBloom(SkyGround(18,5.63f),(-right.Tangent-.58f*right.Right).normalized,2.13f,C(0xb169ff));
            }
            FinishMushrooms(start);
        }

        void StarWillow(Vector3 p,float height,Vector3 outward)
        {
            float phase=R(0,Tau), width=height*.088f;
            var lean=outward*R(.68f,1.96f);
            var low=p-Up*.81f;
            var bend=p+Up*height*.42f+Radial(phase)*1.71f;
            var crown=p+Up*height+lean;
            var bark=C(0x684570);
            var heart=C(0x392946);
            Tube(barkMesh,low,bend,crown,width*1.41f,width*.23f,heart,bark,17,18,true);
            for (int i=0;i<5;i++)
            {
                var ray=Radial(phase+i*1.25664f);
                var heel=Curve(low,bend,crown,.26f);
                var foot=p+ray*width*2.35f-Up*1.27f;
                var toe=p+ray*width*1.31f;
                Tube(barkMesh,heel,toe,foot,width*.57f,.061f,bark,heart,5,7,true);
                var tuft=Curve(heel,toe,foot,.46f)+ray*width*.24f;
                for(int j=0;j<4;j++)
                {
                    var d=Radial(i+2.4f*j);
                    Blade(tuft,(d*.63f+Up*.75f)*width,Vector3.Cross(Up,d)*.18f*width,
                        C(0x176c74),StarMint);
                }
            }
            // Tight climbing vines spiral up the exposed bole. Smaller,
            // lighter leaves grow towards the breaks in the canopy.
            Vector3 last=p;
            for (int j=0;j<16;j++)
            {
                float t=.11f+.039f*j;
                var d=Radial(phase+j*.37f);
                var side=Vector3.Cross(Up,d);
                var point=Curve(low,bend,crown,t)+d*width*Lerp(1.38f,.27f,Pow(t,.73f));
                if (j>0) Rod(barkMesh,last,point,.041f,C(0x3c696c),4);
                Blade(point,(d*.34f+side*(j%2==0?.58f:-.58f)-Up*.69f)*width,
                    (side+Up*.42f)*width*.21f,StarDeep,Color.Lerp(C(0x287a8a),StarMint,t));
                last=point;
            }
            float radius=Min(height*.32f,3.55f);
            var hue=Color.Lerp(C(0x116c56),C(0x128299),R(0,1));
            if (R(0,1)<.26f) hue=C(0x575ec1);
            for (int i=0;i<7;i++)
            {
                float t=i/6f;
                var ray=Radial(phase+i*2.39996f);
                var fork=Curve(low,bend,crown,.42f+.35f*t);
                var end=crown+radius*(ray*(1.07f-.41f*t)+Up*(1.20f*t-.76f));
                if (Vector3.Dot(end-p,outward)<1.36f) end.y=Max(end.y,p.y+13.81f);
                var wrist=Vector3.Lerp(fork,end,.57f)+ray*radius*.32f-Up*radius*.41f;
                Tube(barkMesh,fork,wrist,end,width*(.58f-.26f*t),.095f,bark,heart,7,8,true);
                for (int j=0;j<3;j++)
                {
                    var d=Radial(phase+i+j*2.39996f);
                    var bud=end+radius*(d*.45f+Up*(.25f*j-.2f));
                    var shoulder=Vector3.Lerp(end,bud,.44f)+Up*radius*.19f;
                    Tube(barkMesh,end,shoulder,bud,.133f,.045f,bark,C(0x248277),3,5);
                    for (int k=0;k<11;k++)
                    {
                        float a=phase+j+k*2.39996f;
                        var r=Radial(a);
                        var edge=Vector3.Cross(r,Up);
                        float w=radius*R(.45f,.79f);
                        var tip=Color.Lerp(hue,StarMint,R(.12f,.64f));
                        float lift=R(.08f,.51f);
                        var mid=bud+w*(r*.52f+Up*lift);
                        var point=bud+w*(r+Up*(k*.074f-.65f));
                        var spread=edge*w*.34f;
                        var root=Curve(end,shoulder,bud,.82f+.18f*Cos(k));
                        // Fold a broad blade over its midrib. Curl the free
                        // edges down and give each sprig a different handedness.
                        var vane=mid+Up*(w*.14f);
                        var outer=Vector3.Lerp(vane,point,.51f)+Up*(w*.061f);
                        var sideLight=Color.Lerp(tip,hue,.34f);
                        int n=foliage.Vertex(root,StarDeep,.5f,0);
                        foliage.Vertex(mid-spread,hue,0,.4f);
                        foliage.Vertex(vane,tip,.5f,.4f);
                        foliage.Vertex(mid+spread,hue*.82f,1,.4f);
                        foliage.Vertex(outer-spread*.82f-Up*w*.078f,sideLight,0,.72f);
                        foliage.Vertex(outer,tip,.5f,.72f);
                        foliage.Vertex(outer+spread*.71f-Up*w*.104f,hue,1,.72f);
                        foliage.Vertex(point,sideLight,.5f,1);
                        foliage.Tri(n,n+1,n+2); foliage.Tri(n,n+2,n+3);
                        foliage.Quad(n+1,n+4,n+5,n+2); foliage.Quad(n+2,n+5,n+6,n+3);
                        foliage.Tri(n+4,n+7,n+5); foliage.Tri(n+5,n+7,n+6);
                        if (k%2==0) Blade(vane,(r+edge*.63f-Up*.56f)*w*.77f,edge*w*.22f,hue,tip);
                    }
                }
                if (Vector3.Dot(end-p,outward)<-.68f) continue;
                // The trailing, luminous seed pods hang from the real forks.
                var prev=end;
                int links=(int)R(5,11);
                for (int k=1;k<=links;k++)
                {
                    var next=end-Up*(.45f*k)+ray*(.25f*Sin(.79f*k+i));
                    Rod(barkMesh,prev,next,.037f,hue,4);
                    var side=Vector3.Cross(Up,ray)*(k%2==0?1:-1);
                    Blade(prev,side*.44f-Up*.62f,(side+Up)*.23f,hue,StarMint);
                    prev=next;
                }
                SkyGem(prev,.19f,StarGold);
            }
        }

        void StarToadstool(Vector3 foot,float h,Color hue,float[] spots=null,float beat=-1)
        {
            bool moving=beat>=0;
            var surface=moving ? springs : architecture;
            var luminous=moving ? springs : light;
            var top=foot+Up*h*.81f;
            var stem=foot+Radial(foot.x)*(.13f*h)+Up*h*.31f;
            Tube(surface,foot-Up*.12f,stem,top,h*.19f,h*.086f,C(0x734e94),C(0xffd49f),5,8);
            if (moving) BindMushroom(foot,h,beat,0);
            float r=h*.48f;
            bool small=h<1;
            var shade=Color.Lerp(hue,StarDeep,.66f);
            int sides=small ? 10 : 20;
            SkyTier(surface,top-Up*.06f*h,top,h*.09f,r,C(0xb059a1),hue,sides);
            if (moving) BindMushroom(foot,h,beat,1);
            SkyTier(luminous,top,top+Up*.043f*h,r,r*.995f,hue,StarGold,sides);
            if (moving) BindMushroom(foot,h,beat,2);
            Vector3 p=top+Up*.043f*h;
            float w=r*.995f;
            for (int i=1;i<=4;i++)
            {
                float t=i*.25f;
                var q=top+Up*h*(.043f+.33f*Sin(t*PI*.5f));
                float a=r*Max(.022f,Cos(t*PI*.5f));
                SkyTier(surface,p,q,w,a,Color.Lerp(shade,hue,t*.67f),Color.Lerp(shade,hue,t),sides);
                w=a;p=q;
            }
            Bead(surface,p,.041f*h,hue);
            if (small) return;
            if (moving) BindMushroom(foot,h,beat,1);
            for (int j=0;j<18;j++)
            {
                float t=j/18f;
                float a=Tau*j*.381966f;
                float y=t*1.15f+.13f;
                var d=Radial(a);
                var dot=top+Up*h*(.04f+.326f*Sin(y))+d*r*Cos(y);
                Bead(luminous,dot,h*(spots==null ? R(.029f,.061f) : spots[j]),Color.Lerp(StarGold,StarMint,t),6);
                if (!moving && j%3==0) SkySpark(dot,.18f,.31f,a);
            }
            if (moving)
            {
                BindMushroom(foot,h,beat,2);
                MushroomBurst(foot,h,beat,hue);
                SkySpark(foot+Up*h*.42f,.11f,h*.78f,foot.z);
            }
            else SkySpark(top+Up*h*.25f,.11f,h*.81f,foot.z);
        }

        void StarBloom(Vector3 p,Vector3 facing,float size,Color hue)
        {
            var top=p+(Up+facing*.19f)*size;
            Tube(wood,p-Up*.06f,top-facing*.64f*size,top,.09f,.048f,C(0x155f6c),C(0x4ab781),7,6);
            var axis=(facing+Up*.51f).normalized;
            var x=Vector3.Cross(axis,Up).normalized;
            var y=Vector3.Cross(x,axis);
            for (int j=0;j<12;j++)
            {
                float a=j*2.39996f;
                var ray=x*Cos(a)+y*Sin(a);
                var edge=Vector3.Cross(axis,ray);
                float r=size*(j<7?.57f:.37f);
                for (int i=0;i<6;i++)
                {
                    float t=i/5f;
                    var mid=top+r*(ray*(.08f+t)+axis*(.33f*Sin(PI*t)+(j<7?.05f:.58f)*t));
                    var tint=Color.Lerp(C(0x583793),hue,Min(1,t*1.48f));
                    for (int k=-1;k<=1;k++)
                    {
                        float w=r*(.015f+.35f*Sin(PI*t));
                        var v=mid+edge*(k*w)+axis*(Abs(k)*.28f*w);
                        int n=foliage.Vertex(v,k==0?Color.Lerp(tint,StarGold,.17f*t):tint);
                        if (i>0 && k>-1) foliage.Quad(n-4,n-1,n,n-3);
                    }
                }
                var leaf=Radial(a);
                Blade(p,(leaf*.65f+Up*R(.21f,.74f))*size,Vector3.Cross(Up,leaf)*.184f*size,StarDeep,StarMint);
            }
            SkyGem(top+axis*.17f*size,size*.18f,StarGold);
        }

        void SkyGem(Vector3 point,float size,Color tint)
        {
            Bead(light,point,size,tint,7);
            SkySpark(point,.1f,size*3.1f,point.x);
        }

        // Two convex faces share a five-point outline and bevelled rim.
        void StarJewel(Vector3 p,Vector3 right,float r)
        {
            var front=Vector3.Cross(Up,right).normalized;
            int hub=light.Vertex(p+front*.24f*r,StarGold);
            light.Vertex(p-front*.24f*r,StarBrass);
            for (int j=0;j<10;j++)
            {
                float a=j*PI*.2f;
                var d=Up*Cos(a)+right*Sin(a);
                int n=light.Vertex(p+d*(r*(j%2==0?1:.47f)),j%2==0?StarGold:StarBrass);
                int next=hub+2+(j+1)%10;
                light.Tri(hub,n,next);light.Tri(hub+1,next,n);
            }
            SkySpark(p,.10f,r*2.14f,p.x);
        }

        void StarConstellation(float s)
        {
            var f=route.Evaluate(s);
            var root=f.Position;
            Vector3 Node(int i,float r,float y)
            {
                float a=PI*i/14f;
                return root+Up*(4.4f+y+8.64f*Sin(a))-f.Right*(r*Cos(a));
            }
            for (int side=-1;side<=1;side+=2)
            {
                var p=root+f.Right*side*7.75f;
                SkyTier(architecture,p-Up,p+Up*3.84f,1.11f,.63f,StarDeep,StarBlue,8);
                SkyTier(metal,p+Up*3.74f,p+Up*4.22f,.64f,.98f,StarBrass,StarGold,8);
                SkyTier(metal,p+Up*4.22f,p+Up*4.47f,.98f,.15f,StarGold,StarBrass,8);
                for (int j=1;j<=3;j++) SkyTier(metal,p+Up*j,p+Up*(j+.11f),1.01f-j*.07f,1.01f-j*.07f,StarBrass,StarGold,8);
            }
            for (int i=0;i<=14;i++)
            {
                var p=Node(i,7.75f,0);
                if (i>0)
                {
                    Rod(light,p,Node(i-1,7.75f,0),.043f,StarGold,5);
                    Rod(metal,Node(i,8.36f,.56f),Node(i-1,8.36f,.56f),.072f,StarBrass,6);
                    Rod(metal,p,Node(i-1,8.36f,.56f),.032f,StarBrass,4);
                }
                if (i%2==1) StarJewel(p,f.Right,i==7?.96f:.52f);
                else SkyGem(p,.14f,StarMint);
                if (i==4 || i==10)
                {
                    var drop=p-Up*1.02f;
                    Rod(metal,p,drop,.029f,StarBrass,5);
                    StarJewel(drop,f.Right,.35f);
                }
            }
        }

        void StarObservatory(float station,int side)
        {
            var f=route.Evaluate(station);
            float scale=R(.88f,1.22f);
            var p=SkyGround(station,side*10.48f)-Up*1.25f;
            Vector3 At(float h)=>p+Up*(scale*h);
            void Band(Batch batch,float y0,float r0,float y1,float r1,Color a,Color b)
                =>SkyTier(batch,At(y0),At(y1),r0*scale,r1*scale,a,b,28);
            var jade=C(0x288595);
            var ivory=C(0xffdfae);
            Band(architecture,-2,3.8f,1.71f,3.51f,StarDeep,jade);
            Band(metal,1.69f,3.59f,1.97f,3.46f,StarBrass,StarGold);
            Band(architecture,1.94f,3.44f,6.08f,2.77f,C(0x765590),C(0xe5ccbb));
            Band(wood,6.06f,2.77f,6.57f,3.86f,StarDeep,StarBlue);
            Band(metal,6.56f,3.86f,6.8f,3.9f,StarBrass,StarGold);
            Band(architecture,6.78f,3.89f,7,3.11f,StarBlue,StarDeep);
            Band(architecture,7,3.11f,8.52f,3.11f,StarDeep,jade);
            Band(metal,8.49f,3.34f,8.77f,3.36f,StarBrass,StarGold);
            Band(metal,2.42f,3.47f,2.57f,3.44f,StarBrass,StarGold);
            Band(metal,5.96f,2.94f,6.11f,2.96f,StarGold,StarBrass);
            Band(metal,7.08f,3.26f,7.19f,3.22f,StarBrass,StarGold);
            Band(metal,8.16f,3.18f,8.26f,3.27f,StarGold,StarBrass);
            for (int j=0;j<12;j++)
            {
                var ray=Radial(j*Tau/12);
                var edge=Vector3.Cross(Up,ray);
                var niche=At(4.31f)+ray*3.175f*scale;
                var vertical=(Up-ray*.16f)*scale;
                SkyBox(wood,niche,edge*.49f*scale,vertical*1.29f,ray*.17f*scale,StarDeep);
                SkyBox(light,niche+ray*.19f*scale,edge*.36f*scale,vertical*1.12f,ray*.045f*scale,ivory);
                SkyBox(metal,niche+ray*.25f*scale,edge*.036f*scale,vertical*1.14f,ray*.04f*scale,StarBrass);
                for(int k=-1;k<=1;k+=2)
                {
                    var frame=niche+edge*(k*.472f*scale)+ray*.19f*scale;
                    SkyBox(metal,frame,edge*.053f*scale,vertical*1.32f,ray*.053f*scale,StarBrass);
                    SkyBox(wood,niche+vertical*(.56f*k)+ray*.244f*scale,edge*.4f*scale,vertical*.037f,
                        ray*.061f*scale,StarDeep);
                }
                SkyBox(metal,niche-vertical*1.3f+ray*.17f*scale,edge*.59f*scale,
                    vertical*.064f,ray*.17f*scale,StarGold);
                // Copper eyebrows and a diamond of luminous glass.
                var lintel=niche+vertical*1.25f+ray*.17f*scale;
                Tube(metal,lintel-edge*.5f*scale,lintel+vertical*.61f,lintel+edge*.5f*scale,
                    .072f*scale,.072f*scale,StarGold,StarBrass,6,6);
                Bead(light,lintel+vertical*.106f,.104f*scale,StarMint);
                var corbel=At(6.85f)+ray*(3.76f*scale);
                Rod(metal,corbel,corbel+Up*scale*.78f,.05f*scale,StarBrass);
                Bead(metal,corbel+Up*.79f*scale,.09f*scale,StarGold);
                Rod(metal,corbel+Up*.72f*scale,At(7.57f)+Radial(Tau*(j+1)/12)*3.76f*scale,
                    .037f*scale,StarBrass);
                SkyGem(At(7.76f)+ray*3.16f*scale,.24f*scale,StarMint);
                SkySpark(niche+ray*.29f*scale,.28f,1.65f*scale,j*.12f);
            }
            Vector3 Dome(float a,float t)
                =>At(8.76f)+scale*(Radial(a)*3.29f*Cos(t*PI*.5f)+Up*3.47f*Sin(t*PI*.5f));
            for (int i=0;i<8;i++)
            {
                float t=i*.125f,k=(i+1)*.125f;
                Band(architecture,8.76f+3.47f*Sin(t*PI*.5f),3.29f*Cos(t*PI*.5f),
                    8.76f+3.47f*Sin(k*PI*.5f),Max(.018f,3.29f*Cos(k*PI*.5f)),
                    Color.Lerp(StarBlue,jade,t),Color.Lerp(StarBlue,jade,k));
                for (int j=0;j<12;j++)
                    Rod(metal,Dome(j*Tau/12,t),Dome(j*Tau/12,k),.072f*scale,StarBrass);
            }
            for (int j=0;j<12;j++)
            {
                float a=(j+.5f)*Tau/12;
                var d=Radial(a);
                var edge=Vector3.Cross(Up,d);
                var stone=Dome(a,.28f)+d*.059f*scale;
                var height=(Up*.89f-d*.45f)*scale;
                var broad=edge*.185f*scale;
                var apex=stone+(d*.89f+Up*.45f)*scale*.14f;
                int center=light.Vertex(apex,StarGold);
                light.Vertex(stone-height*.32f,StarMint);
                light.Vertex(stone+broad,jade);
                light.Vertex(stone+height*.32f,StarGold);
                light.Vertex(stone-broad,jade);
                for (int k=0;k<4;k++) light.Tri(center,center+1+k,center+1+(k+1)%4);
            }
            Band(metal,11.97f,.61f,12.77f,.16f,StarBrass,StarGold);
            StarJewel(At(13.44f),f.Right,.81f*scale);

            // The brass telescope points out of a dark circular port towards
            // the approaching player. A turquoise lens sits inside its hood.
            var axis=(-f.Tangent*.72f-f.Right*(side*.67f)+Up*.76f).normalized;
            var basePoint=At(9.26f);
            Vector3 Scope(float t)=>basePoint+axis*(t*scale);
            SkyTier(architecture,Scope(2.42f),Scope(3.47f),1.25f*scale,1.15f*scale,StarDeep,StarBlue);
            SkyTier(metal,Scope(3.41f),Scope(3.74f),1.16f*scale,.76f*scale,StarBrass,StarGold);
            SkyTier(architecture,Scope(3.7f),Scope(5.39f),.74f*scale,.91f*scale,StarDeep,jade);
            SkyTier(metal,Scope(5.34f),Scope(5.75f),1.01f*scale,1.08f*scale,StarBrass,StarGold);
            var u=Vector3.Cross(Up,axis).normalized;
            var v=Vector3.Cross(u,axis);
            for (int j=0;j<16;j++)
            {
                var ray=u*Cos(j*Tau/16)+v*Sin(j*Tau/16);
                Bead(metal,Scope(5.68f)+ray*1.062f*scale,scale*.061f,StarGold,5);
            }
            SkyTier(metal,Scope(3.99f),Scope(4.13f),.843f*scale,.87f*scale,StarBrass,StarGold);
            SkyTier(metal,Scope(4.87f),Scope(4.98f),.934f*scale,.945f*scale,StarBrass,StarGold);
            SkyTier(metal,Scope(5.75f),Scope(5.79f),1.08f*scale,.92f*scale,StarGold,StarDeep);
            SkyTier(architecture,Scope(5.79f),Scope(5.745f),.92f*scale,.815f*scale,StarDeep,jade);
            SkyTier(light,Scope(5.745f),Scope(5.93f),.814f*scale,.013f,StarMint,C(0xd5ffff));
            SkySpark(Scope(5.95f),.21f,2.1f*scale,station);
        }
    }
}
