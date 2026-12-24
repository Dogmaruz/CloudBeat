using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    public sealed partial class DrumValleyImporter
    {
        void Forest(float start, float end)
        {
            foreach (float s in grove.arches)
                if (s>=start && s<end)
                {
                    Kapok(s,-1,true,true);
                    Kapok(s,1,true,true);
                    RootVault(s);
                }
            foreach (float s in grove.drums)
                if (Abs(s)>=start && Abs(s)<end)
                    Kapok(Abs(s),(int)Sign(s),false,true);
            for (int side=-1;side<=1;side+=2)
            {
                Understory(start,end,side);
                for (float s=start+R(1,5);s<end;s+=R(4,8))
                {
                    bool fixture=System.Array.Exists(grove.arches,a=>Abs(a-s)<6) ||
                        System.Array.Exists(grove.drums,a=>Sign(a)==side && Abs(Abs(a)-s)<5);
                    float open=Vista(s);
                    if (open>.45f && R(0,1)<open*.80f) continue;
                    float x=Radius(s,side)*R(.69f,.93f);
                    if (fixture && x<12) continue;
                    Vector3 foot=Ground(s,side*x);
                    if (!fixture && open<.45f && R(0,1)<.25f)
                        Kapok(s,side,false,false);
                    else if (R(0,1)<.57f)
                        Bamboo(foot,R(5.1f,11.8f));
                    else
                        Palm(foot,Min(R(5.1f,10.2f),(x-4.1f)*1.10f),x>14);
                }
            }
        }

        // Roots split into two tall buttresses around the drum. Their ends
        // follow the terrain, even when the path banks steeply beyond the tree.
        void Kapok(float s, int side, bool arch, bool instrument)
        {
            var frame=route.Evaluate(s);
            var outward=frame.Right*side;
            var back=frame.Tangent;
            float offset=arch ? 8.85f : instrument ? 7.72f : R(8.9f,10.5f);
            if (!arch && instrument && s<50) offset=9.18f;
            var basePoint=Ground(s,side*offset);
            float width=arch ? 2.54f : instrument ? 1.94f : R(.88f,1.35f);
            float height=arch ? R(14.4f,17.1f) : instrument ? R(11.5f,14.7f) : R(9.4f,14.5f);
            var low=basePoint-Up*1.38f;
            var bend=basePoint+Up*height*.56f+back*R(-1.6f,2.1f);
            var top=basePoint+Up*height+outward*R(.25f,2.7f);
            Tube(barkMesh,low,bend,top,width*1.18f,width*.30f,Bark,Russet,23,29,true);
            // Thin ochre seams and deeper, interrupted flutes lead the eye
            // from the buttresses to the first forks high above the route.
            for (int j=0;j<9;j++)
            {
                float a=j*Tau/9+s;
                var radial=outward*Cos(a)+back*Sin(a);
                var cross=Vector3.Cross(Up,radial);
                float from=.12f+.21f*(.5f+.5f*Sin(j*3.1f+s));
                float to=.63f+.24f*Cos(j*3.7f+s);
                var p=Curve(low,bend,top,from)+radial*width*Lerp(1.09f,.24f,Pow(from,.73f));
                var q=Curve(low,bend,top,to)+radial*width*Lerp(1.11f,.24f,Pow(to,.73f));
                var handle=Curve(low,bend,top,(from+to)*.5f)+(radial*.99f+cross*.36f)*width;
                Tube(barkMesh,p,handle,q,.096f*width,.026f*width,Bark,Russet,6,6,true);
                if (j%2==1)
                {
                    var rosette=Curve(p,handle,q,.39f);
                    if (arch || instrument) Bromeliad(rosette,radial,.86f+.13f*Cos(j+s),s+j);
                    for (int k=0;k<6;k++)
                    {
                        var tip=Radial(j+k*2.4f);
                        Blade(rosette,(tip*.61f+Up*.44f+radial*.32f)*(.66f+.18f*Cos(k+s)),
                            Vector3.Cross(Up,tip)*.14f,Pine,Lime);
                    }
                }
            }
            for (int j=0;j<7;j++)
            {
                float a=Tau*j/7+.29f*side;
                float reach=width*R(1.38f,2.18f);
                float lateral=side*Max(4.62f,offset+reach*Cos(a));
                var foot=Ground(Clamp(s+reach*Sin(a),0,length),lateral)-Up*R(.2f,.74f);
                var joint=Curve(low,bend,top,R(.27f,.52f));
                var toe=Vector3.Lerp(foot,basePoint,.15f)+Up*R(.19f,.88f);
                Tube(barkMesh,joint,toe,foot,width*.49f,width*.078f,Russet,Bark,8,10,true);
                if (j%2==0)
                {
                    var p=Curve(joint,toe,foot,.65f);
                    for (int k=0;k<4;k++)
                    {
                        var ray=Radial(j+k*1.72f);
                        Blade(p+Up*width*.16f,(ray+Up*.44f)*R(.5f,1.08f),
                            Vector3.Cross(Up,ray)*.28f,Jade,Lime);
                    }
                }
            }
            if (instrument)
            {
                float scale=arch ? 1.16f : R(.78f,1.06f);
                var facing=(-back-outward*.6f).normalized;
                var pivot=basePoint+facing*(width*.97f)-outward*.41f+Up*(scale*.56f);
                var axis=(Up+facing*.33f).normalized;
                Drum(pivot,axis,scale,s,side);
                // A loose helix of heart-shaped leaves spirals up the trunk.
                Vector3 previous = default;
                for (int j=0;j<=27;j++)
                {
                    float t=.19f+.62f*j/27f;
                    float angle=1.38f+j*.19f;
                    var d=outward*Cos(angle)-back*Sin(angle);
                    var p=Curve(low,bend,top,t)+d*width*Lerp(1.21f,.31f,Pow(t,.73f));
                    if (j>0) Rod(wood,previous,p,.054f,C(0x56722d),5);
                    if (j>6 || j<3)
                        HeartLeaf(p,d,.63f+.24f*Cos(3.2f*j+s),j%2==0?1:-1);
                    previous=p;
                }
                var wing=Vector3.Cross(Up,facing);
                for (int j=-1;j<=1;j+=2)
                {
                    var support=basePoint+Up*5.4f;
                    var shoulder=pivot+axis*(scale*1.61f)+wing*(j*scale*1.58f)+facing*.42f;
                    var root=pivot+facing*1.12f+wing*(j*.62f)-Up*1.06f;
                    Tube(barkMesh,support,shoulder+wing*(j*.87f)+facing*.92f,root,
                        .54f,.28f,Bark,Russet,10,9,true);
                }
            }
            float phase=R(0,Tau);
            for (int i=0;i<6;i++)
            {
                var joint=Curve(low,bend,top,.61f+i*.052f);
                var d=Radial(phase+i*2.39996f);
                var bud=top+d*R(2.4f,4.7f)+Up*(i*.69f-2.23f);
                if (Vector3.Dot(bud-frame.Position,outward)<8.7f) bud.y=Max(bud.y,frame.Position.y+13.8f);
                var wrist=joint+d*2.28f+Up*.44f;
                Tube(barkMesh,joint,wrist,bud,width*.41f,.105f,Bark,Russet,6,8,true);
                Canopy(bud,R(2.45f,3.54f),arch || instrument);
                if (i%2==1)
                {
                    var drop=bud+d*1.34f;
                    var fork=Curve(joint,wrist,bud,.6f);
                    Tube(barkMesh,fork,drop-Up*1.05f,drop,.17f,.051f,Bark,Ochre,4,6,true);
                    if (Vector3.Dot(drop-frame.Position,outward)>5)
                        Ivy(drop,d,R(1.85f,4.3f),1.22f);
                }
            }
        }

        // Fork each bough into loose, overlapping sprays. There is deliberately
        // no opaque ball inside: even from underneath we see branches and leaves.
        void Canopy(Vector3 centre, float radius, bool close)
        {
            float tint=R(0,1), phase=R(0,Tau);
            var low=Color.Lerp(C(0x0b382e),C(0x156443),tint);
            var young=Color.Lerp(C(0x207341),C(0xb7d32a),tint);
            int shoots=close?4:3;
            int blades=close?13:10;
            // Keep the landscape stream at the original 44 / 22 draws per
            // crown. Additional detail draws use a local seed.
            var detail=new System.Random(random.Next());
            for(int i=1;i<(close?42:20);i++) random.NextDouble();
            float Sample(float min,float max)=>Lerp(min,max,(float)detail.NextDouble());
            for (int i=0;i<shoots;i++)
            {
                float t=i/(shoots-1f);
                var dir=Radial(phase+i*2.39996f);
                float reach=radius*Sample(.48f,.76f);
                var end=centre+dir*reach+Up*(radius*Lerp(-.27f,.47f,t));
                var fork=Vector3.Lerp(centre,end,.54f)-Up*(.19f*radius);
                Tube(barkMesh,centre,fork,end,radius*.057f,.031f,Bark,Ochre,3,5,true);
                var sun=Color.Lerp(young,Lime,t*.52f);
                for (int j=0;j<blades;j++)
                {
                    float v=j/(blades-1f);
                    var ray=Radial(phase+i+2.39996f*j);
                    float size=radius*Sample(.44f,.83f);
                    var side=Vector3.Cross(Up,ray);
                    var start=Vector3.Lerp(end,fork,.42f*(1-v));
                    var blade=ray*(size*Lerp(1.09f,.76f,v));
                    float lift=size*(v-.58f)*.92f;
                    var kink=Up*(size*Sample(.17f,.37f));
                    var rim=Color.Lerp(low,sun,Sample(.56f,1)+.19f*t);
                    var width=side*Sample(.18f,.337f)*size;
                    var light=Color.Lerp(low,rim,.79f);
                    low.a=0; light.a=.41f; rim.a=.94f;
                    int n=foliage.Vertex(start,low,.5f,0);
                    var delta=blade+Up*lift;
                    for (int k=1;k<=2;k++)
                    {
                        float f=k==1?.36f:.72f;
                        var mid=start+delta*f+kink*(k==1?1:.77f);
                        var wing=width*(k==1?1:.72f)+Up*(.079f*size*Sin(3*i+2*j+k));
                        mid+=side*(.14f*size*Sin(2.3f*j+1.6f*k));
                        foliage.Vertex(mid-wing,light,0,f);
                        foliage.Vertex(mid+Up*(.083f*size),rim,.5f,f);
                        foliage.Vertex(mid+wing,light*.87f,1,f);
                    }
                    foliage.Vertex(start+delta,rim,.5f,1);
                    foliage.Tri(n,n+1,n+2); foliage.Tri(n,n+2,n+3);
                    foliage.Quad(n+1,n+4,n+5,n+2); foliage.Quad(n+2,n+5,n+6,n+3);
                    foliage.Tri(n+4,n+7,n+5); foliage.Tri(n+5,n+7,n+6);
                    if (j%2==0)
                        Blade(start,(ray+side*.62f-Up*.57f)*size*.87f,width*.76f,low,light);
                }
                if(close)
                {
                    for(int k=0;k<2;k++)
                    {
                        var d=Radial(phase+i*1.47f+k*2.39f);
                        var origin=Vector3.Lerp(fork,end,.52f);
                        var bud=origin+radius*(d*.58f+Up*(.09f+.23f*Sin(3.21f*k+i)));
                        Tube(barkMesh,origin,origin+d*radius*.42f,bud,.074f,.029f,Bark,Ochre,3,5);
                        var color=Color.Lerp(C(0x3a9d42),C(0xc9d73e),.39f+.34f*Cos(phase+i+k));
                        for(int j=0;j<6;j++)
                        {
                            var ray=Radial(phase+2.4f*j);
                            ValleyLeaf(bud,bud+radius*(ray*(.34f+.052f*Cos(j))+Up*(.072f*j-.27f)),
                                Vector3.Cross(Up,ray)*(.109f*radius),Jade,color,.18f);
                        }
                    }
                }
                // A spray below the fork breaks the silhouette of the limb.
                var joint=Curve(centre,fork,end,.62f);
                for (int j=0;j<5;j++)
                {
                    var r=Radial(phase+j*1.257f+i);
                    Blade(joint,(r+Up*(.22f-.13f*j))*radius*.52f,
                        Vector3.Cross(r,Up)*radius*.16f,low,Color.Lerp(Jade,sun,.49f));
                }
            }
        }

        // Multiple twisted roots cross a single broad vault. The hanging
        // greenery stays above the eight-metre camera orbit in the centre.
        void RootVault(float s)
        {
            var f=route.Evaluate(s);
            var origin=f.Position;
            const int segments=48, sides=21;
            for (int strand=0;strand<4;strand++)
            {
                float phase=strand*Tau/4;
                Vector3 Arch(float t)
                {
                    float a=PI*t;
                    float knot=phase+7*a;
                    return origin+f.Right*(-9.1f*Cos(a)+.98f*Cos(knot)*Cos(a))+
                        Up*(3.25f+10.87f*Sin(a)+.92f*Cos(knot)*Sin(a))+f.Tangent*(.83f*Sin(knot));
                }
                for (int i=0;i<=segments;i++)
                {
                    float t=i/(float)segments;
                    var p=Arch(t);
                    var axis=(Arch(t+.001f)-Arch(t-.001f)).normalized;
                    var u=Vector3.Cross(f.Tangent,axis).normalized;
                    var v=Vector3.Cross(u,axis);
                    float width=(strand==0?1.12f:strand==1?.86f:.61f)*(1.26f-.38f*Sin(t*PI));
                    int ring=barkMesh.vertices.Count;
                    for (int j=0;j<sides;j++)
                    {
                        float a=Tau*j/sides;
                        var d=u*Cos(a)+v*Sin(a);
                        float ridge=Sin(4*a+11*t);
                        var hue=Color.Lerp(Bark,C(0xb17b43),.52f+.28f*ridge+.23f*d.y);
                        hue=Color.Lerp(hue,C(0x849e31),Ease(.42f,.96f,d.y));
                        barkMesh.Vertex(p+d*width*(1+.09f*ridge+.038f*Cos(7*a-14*t)),hue);
                        if (i==0) continue;
                        int next=ring+(j+1)%sides;
                        barkMesh.Quad(ring+j-sides,ring+j,next,next-sides);
                    }
                    if (i%9==2 && i>4 && i<segments-4)
                        ArchCompanions(p,axis,u,v,width,t,phase);
                    // Preserve the original spacing and sequence of hanging plants.
                    int sample=RoundToInt(t*36);
                    if (sample<2 || sample>34 || sample%4!=strand || i!=RoundToInt(sample*segments/36f)) continue;
                    var edge=p-f.Tangent*(width*.78f);
                    for (int k=-1;k<=1;k++)
                        HeartLeaf(edge+f.Right*.32f*k,-f.Tangent,1.12f+.25f*Cos(sample*1.1f+k),k);
                    for (int k=0;k<6;k++)
                    {
                        var ray=Radial(k*2.4f+phase);
                        Blade(edge,(ray+Up*R(-1.08f,.51f))*R(.66f,1.45f),Vector3.Cross(Up,ray)*.41f,Jade,Lime);
                    }
                    if (R(0,1)<.57f)
                        Ivy(edge,-f.Tangent,Min(R(1.25f,3.7f),Max(.7f,p.y-origin.y-9.85f)),1.18f);
                }
            }

            // Amber shafts are narrow at the break in the canopy and spread
            // towards the ground. Their soft edges fade before the camera.
            for (int i=0;i<6;i++)
            {
                var start=origin-f.Right*R(4.2f,8.15f)+Up*R(11.4f,15.2f)-f.Tangent*R(2.4f,8.2f);
                var tip=start+f.Right*R(4,8)-Up*R(9.4f,12);
                float width=R(.28f,.86f);
                var data=new Color(.91f,R(.18f,.95f),0,1);
                int n=notes.Vertex(start-f.Right*width,data,-1,1);
                notes.Vertex(start+f.Right*width,data,1,1);
                notes.Vertex(tip+f.Right*width*2.7f,data,1,-1);
                notes.Vertex(tip-f.Right*width*2.7f,data,-1,-1);
                notes.Quad(n,n+1,n+2,n+3);
            }
        }

        void HeartLeaf(Vector3 p, Vector3 facing, float length, int side)
        {
            var right=Vector3.Cross(Up,facing);
            var d=(right*side*.53f-Up).normalized;
            var wing=Vector3.Cross(facing,d);
            const int rows=11;
            for (int i=0;i<rows;i++)
            {
                float t=i/(rows-1f);
                var middle=p+length*(d*t+facing*(.27f*Sin(t*PI)+.17f*t));
                float width=.016f+.39f*Pow(Max(0,Sin(PI*Pow(t,.59f))),.71f);
                width*=1+.06f*Cos(12*t);
                var hue=Color.Lerp(Jade,Lime,.14f+.74f*t);
                hue.a=t*.71f;
                for (int k=-1;k<=1;k++)
                {
                    var point=middle;
                    if (k!=0) point+=length*width*(wing*k-facing*(.28f+.14f*Cos(6*t+k))-d*(.18f+.13f*Cos(3*t)));
                    int n=foliage.Vertex(point,hue*(k==0?1.24f:.91f),k*.5f+.5f,t);
                    if (i>0 && k>-1) foliage.Quad(n-4,n-1,n,n-3);
                }
            }
        }

        // Barrel, bindings and relief all use the same local tilted axis.
        // Section breaks at the leather rim and the engraved waist keep the
        // skin and the wooden staves on separate normal islands.
        void Drum(Vector3 start, Vector3 axis, float scale, float station, int side)
        {
            const int sides=48;
            var u=Vector3.Cross(axis,Up).normalized;
            var v=Vector3.Cross(u,axis);
            Color honey=C(0xffbf54), cedar=C(0x994718), walnut=C(0x56240f), cord=C(0xffd480), hide=C(0xffedb5);
            Vector3 D(float a) => u*Cos(a)+v*Sin(a);
            Vector3 P(float t,float radius,float a) => start+scale*(axis*t+D(a)*radius);
            void Band(float y0,float r0,float y1,float r1,Color low,Color high,bool staves=false)
            {
                int first=drums.vertices.Count;
                for (int j=0;j<sides;j++)
                {
                    float a=j*Tau/sides;
                    float tint=staves ? j%3==0?.58f:1+.16f*Sin(j*2.1f) : 1;
                    int k=drums.Vertex(P(y0,r0,a),low*tint,2f*j/sides,y0*.49f-3);
                    drums.Vertex(P(y1,r1,a),high*tint,2f*j/sides,y1*.49f-3);
                    int next=first+2*((j+1)%sides);
                    drums.Quad(k,k+1,next+1,next);
                }
            }
            Band(-.18f,.74f,.79f,1.06f,walnut,cedar,true);
            Band(.79f,1.06f,1.66f,1.24f,cedar,walnut);
            Band(1.66f,1.24f,2.83f,1.39f,walnut,C(0xc16a28),true);
            Band(.74f,1.03f,.78f,1.12f,walnut,cedar);
            Band(.78f,1.12f,.87f,1.14f,cedar,honey);
            Band(.87f,1.14f,.90f,1.07f,honey,cedar);
            Band(1.54f,1.21f,1.57f,1.29f,walnut,honey);
            Band(1.57f,1.29f,1.68f,1.31f,honey,cedar);
            Band(1.68f,1.31f,1.71f,1.23f,cedar,walnut);
            Band(2.73f,1.37f,2.77f,1.45f,cedar,C(0xc99253));
            Band(2.77f,1.45f,2.93f,1.47f,C(0xc99253),hide);
            Band(2.93f,1.47f,3.04f,1.35f,hide,C(0xfff6d5));
            int hub=drums.Vertex(start+scale*axis*3.07f,hide,.5f,5.5f);
            for (int k=0;k<sides;k++)
            {
                float a=Tau*k/sides;
                int n=drums.Vertex(P(3.04f,1.35f,a),C(0xffd98b),.5f+.5f*Cos(a),5.5f+.5f*Sin(a));
                drums.Tri(hub,hub+1+(k+1)%sides,n);
            }

            int count=side>0?10:12;
            for (int j=0;j<count;j++)
            {
                float a=Tau*j/count, b=Tau*(j+.5f)/count;
                var joint=P(1.71f,1.31f,b);
                var rim=P(2.83f,1.49f,a);
                var next=P(2.83f,1.49f,Tau*(j+1)/count);
                Rod(drums,rim,joint,.042f*scale,cord);
                Rod(drums,joint,next,.042f*scale,cord);
                Bead(drums,joint,.094f*scale,honey);
                Bead(drums,rim,.091f*scale,walnut);
                Bead(drums,rim+D(a)*.07f*scale,.068f*scale,cord);
                var pin=P(1.04f,1.155f,b);
                Bead(drums,pin,.069f*scale,honey,5);
            }
            // Alternating wave and chevron relief on the sloping lower band.
            for (int j=0;j<sides*2;j++)
            {
                float a=Tau*j/(sides*2);
                float wave=side>0 ? Abs(Sin(a*5)) : .5f+.5f*Sin(a*8);
                float h=.986f+.389f*wave;
                float r=.925f+.21f*h;
                int n=drums.Vertex(P(h,r,a),C(0xd38a2c));
                drums.Vertex(P(h+.102f,r+.026f,a),honey);
                int next=j==sides*2-1?n-2*j:n+2;
                drums.Quad(n,n+1,next+1,next);
            }
            DrumCraft(start,axis,scale,count,side);
            var head=P(3.17f,0,0);
            for (int i=0;i<25;i++)
            {
                bool note=i<3;
                var p=head+u*scale*R(-.88f,.88f)+v*R(-.62f,.62f)+Up*.07f;
                var data=new Color(note?.55f:.1f,Repeat(station*.071f+(note?i*.3333f:R(0,1)),1),R(.18f,1),1);
                int n=notes.Vertex(p+new Vector3(-.02f,-.02f,0),data,-1,-1);
                notes.Vertex(p+new Vector3(-.02f,.02f,0),data,-1,1);
                notes.Vertex(p+new Vector3(.02f,.02f,0),data,1,1);
                notes.Vertex(p+new Vector3(.02f,-.02f,0),data,1,-1);
                notes.Quad(n,n+1,n+2,n+3);
            }
        }
    }
}
