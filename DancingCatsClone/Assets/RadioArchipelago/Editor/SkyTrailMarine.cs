using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    // Geometry common to the coastal promenade and the airborne race.
    public sealed partial class SkyTrailImporter
    {
        static readonly Color SailIvory = C(0xfff0cf), SeaInk = C(0x243b62), SunGold = C(0xffbd36);
        static readonly Color Copper = C(0xc86329), Teak = C(0x894327), Turquoise = C(0x00a5a9);

        // Low, discontinuous transition from the worn centre to the taller
        // flower beds. Keep all these blades below the supporting ceramics.
        void MarineMeadow(float start,float end,bool harbor)
        {
#if UNITY_EDITOR
            if(start==0 && harbor) BakeHarborRelief();
#endif
            var bank=new System.Random(3983+(int)start);
            float Pick(float a,float b)=>Lerp(a,b,(float)bank.NextDouble());
            for(int side=-1;side<=1;side+=2)
            {
                for(float s=start+.1f; s<end; s+=Pick(.16f,.47f))
                {
                    if(!harbor && IslandRim(s)<.58f) continue;
                    float x=side*(Pick(2.67f,4.35f)+.32f*Sin(1.3f*s+side));
                    if(s>=677) x=side*Pick(5.89f,6.76f);
                    if (harbor && Abs(x)>TideEdge(s,side)-.16f)continue;
                    if (!harbor && Abs(x)>RegattaWidth(s,side)-.32f)continue;
                    var foot=harbor?HarborPoint(s,x):RegattaGround(route.Evaluate(s),s,x);
                    Color tone=harbor ? C(0xc3ce51) : C(0xe19fb9);
                    for(int j=0;j<6;j++)
                    {
                        float size=Pick(.086f,.24f);
                        var d=Radial(j*2.4f+s);
                        var p=foot+d*.077f-Up*.041f;
                        var tip=p+Up*size+d*(size*.63f);
                        var mid=Vector3.Lerp(p,tip,.6f)+Up*.04f;
                        var edge=Vector3.Cross(d,Up)*.026f;
                        int n=grass.Vertex(p,C(0x236650));
                        grass.Vertex(mid-edge,C(0x7eac49));
                        grass.Vertex(mid+edge,tone*.91f);
                        grass.Vertex(tip,tone);
                        grass.Quad(n,n+1,n+3,n+2);
                    }
                    if (Pick(0,1)<.29f)
                    {
                        var size=Pick(.051f,.145f);
                        Ellipsoid(grass,foot,new Vector3(size,.38f*size,.72f*size),
                            harbor?C(0xe9c082):C(0xd7b0bb),6,3);
                    }
                }
            }
        }

#if UNITY_EDITOR
        // Periodic shell grit baked into the sandstone promenade.
        void BakeHarborRelief()
        {
            const int resolution=1024;
            const int cells=9;
            var map=new Texture2D(resolution,resolution,TextureFormat.RGBA32,true,true)
                {name="Sun-worn sandstone and shell grit",wrapMode=TextureWrapMode.Repeat};
            var pixels=new Color32[resolution*resolution];
            var jitter=new Vector2[cells,cells];
            var rng=new System.Random(48213);
            float RandomUnit()=>(float)rng.NextDouble();
            for(int y=0;y<cells;y++)
                for(int x=0;x<cells;x++)
                    jitter[x,y]=new Vector2(.12f+.76f*RandomUnit(),.12f+.76f*RandomUnit());
            for(int y=0;y<resolution;y++)
            for(int x=0;x<resolution;x++)
            {
                float u=x*(cells/(float)resolution), v=y*(cells/(float)resolution);
                float gray=.42f+.077f*RandomUnit();
                // Wind gauges the sandstone in curved bands. The pattern
                // closes over exactly nine cells in each direction.
                float x0=Tau*u/cells,y0=Tau*v/cells;
                float shelf=Sin(3*x0+Sin(y0)+.46f*Cos(6*y0-2*x0));
                float eddy=Cos(4*y0-2*x0+1.6f*shelf);
                float dune=Sin(18*x0+23*y0+2.56f*eddy+6.6f*shelf);
                u+=.087f*eddy+.037f*dune;
                v+=.111f*shelf+.037f*Sin(16*x0-12*y0);
                int i=FloorToInt(u),j=FloorToInt(v);
                float rock=0;
                float first=9,next=9;
                for(int b=j-1;b<=j+1;b++)
                for(int a=i-1;a<=i+1;a++)
                {
                    var offset=jitter[(a+cells)%cells,(b+cells)%cells];
                    float dx=a+offset.x-u, dz=b+offset.y-v;
                    float sq=dx*dx+dz*dz;
                    if(sq<first){next=first;first=sq;rock=offset.y;}
                    else next=Min(next,sq);
                }
                float seam=Sqrt(next)-Sqrt(first);
                float worn=Ease(-.47f,.54f,shelf+.61f*eddy);
                float joint=1-Ease(.012f,.116f,seam);
                float rim=Ease(.02f,.086f,seam)*(1-Ease(.086f,.19f,seam));
                float grit=RandomUnit()-.5f;
                gray+=.094f*shelf+.061f*eddy+.041f*dune+
                      .108f*(rock-.5f)+.23f*grit-.245f*joint*worn+.133f*rim*worn;
                if(grit>.47f)gray+=.161f;
                byte k=(byte)(Clamp01(gray)*255);
                pixels[y*resolution+x]=new Color32(k,k,k,255);
            }
            AddShellGrit(pixels,resolution,rng);
            map.filterMode=FilterMode.Trilinear;
            map.anisoLevel=4;
            map.SetPixels32(pixels);
            map.Apply(true,false);
            context.AddObjectToAsset(map.name,map);
            terrain.material.BindMap("_DetailMap",map);
            terrain.material.BindValue("_DetailStrength",.94f);
            terrain.material.BindValue("_DetailScale",.154f);
            terrain.material.BindValue("_Smoothness",.1f);
        }
#endif

        static void Panel(Batch b, Vector3 a, Vector3 c, Vector3 d, Vector3 e, Color low, Color high)
        {
            int k=b.Vertex(a,low,0,0);
            b.Vertex(c,low,1,0); b.Vertex(d,high,1,1); b.Vertex(e,high,0,1);
            b.Quad(k,k+1,k+2,k+3);
        }

        static void Block(Batch b, Vector3 middle, Vector3 axis, float width, float height, float depth, Color color)
        {
            var a=axis*(width*.5f);
            var z=Vector3.Cross(axis,Up)*(depth*.5f);
            var y=Up*(height*.5f);
            var p=middle-y;
            Panel(b,p-a-z,p-a+z,p-a+z+2*y,p-a-z+2*y,color*.75f,color);
            Panel(b,p+a+z,p+a-z,p+a-z+2*y,p+a+z+2*y,color*.78f,color);
            Panel(b,p+a-z,p-a-z,p-a-z+2*y,p+a-z+2*y,color*.81f,color);
            Panel(b,p-a+z,p+a+z,p+a+z+2*y,p-a+z+2*y,color*.83f,color);
            Panel(b,p-a-z,p+a-z,p+a+z,p-a+z,color*.61f,color*.61f);
            p+=2*y;
            Panel(b,p-a-z,p-a+z,p+a+z,p+a-z,color*1.1f,color*1.1f);
        }

        static void Turned(Batch b, Vector3 basePoint, float height, float bottom, float top, Color color, int sides=18)
        {
            int floor=b.Vertex(basePoint,color*.66f);
            int cap=b.Vertex(basePoint+Up*height,color*1.1f);
            for (int i=0;i<sides;i++)
            {
                var ray=Radial(i*Tau/sides);
                int n=b.Vertex(basePoint+ray*bottom,color*.79f,i/(float)sides,0);
                b.Vertex(basePoint+Up*height+ray*top,color*1.09f,i/(float)sides,1);
                int next=cap+1+2*((i+1)%sides);
                b.Quad(n,n+1,next+1,next);
                b.Tri(floor,n,next); b.Tri(cap,next+1,n+1);
            }
        }

        static void Hoop(Batch b, Vector3 hub, Vector3 a, Vector3 z, float radius, float gauge, Color tint, int count=24)
        {
            var normal=Vector3.Cross(a,z);
            int first=b.vertices.Count;
            const int faces=7;
            for (int i=0;i<count;i++)
            {
                var ray=a*Cos(i*Tau/count)+z*Sin(i*Tau/count);
                for (int j=0;j<faces;j++)
                {
                    float t=j*Tau/faces;
                    int n=b.Vertex(hub+ray*(radius+gauge*Cos(t))+normal*(gauge*Sin(t)),
                        tint*(.88f+.22f*Cos(t)));
                    int next=first+((i+1)%count)*faces;
                    int k=(j+1)%faces;
                    b.Quad(n,next+j,next+k,first+i*faces+k);
                }
            }
        }

        static void Halo(Batch b, Vector3 point, Vector3 right, float size)
        {
            Panel(b,point-size*(right+Up),point+size*(right-Up),point+size*(right+Up),point+size*(Up-right),
                Color.white,Color.white);
        }

        void Firelight(Vector3 center,Vector3 wing,float size)
        {
            for(int i=0;i<12;i++)
            {
                float a=i*2.39996f;
                var p=center+size*(Radial(a)*(.55f+.25f*Cos(a*3))-Up*(.22f+.67f*Sin(a*4)));
                float r=.107f+.058f*Cos(a);
                Color data=new Color(.5f+.47f*Cos(a+.2f),i/12f,0,.5f);
                Panel(fx,p-(wing+Up)*r,p+(wing-Up)*r,p+(wing+Up)*r,p+(Up-wing)*r,data,data);
            }
        }

        // Stitched fabric bows between attachment points; a forked fly breaks
        // the silhouette of long mast-head banners against the clear sky.
        void Pennant(Vector3 root, Vector3 direction, float size, Color cloth)
        {
            var cross=Vector3.Cross(Up,direction);
            for(int i=0;i<=7;i++)
            {
                float t=i/7f;
                var m=root+size*(direction*t+cross*(.135f*Sin(t*7)) + Up*(.04f*Sin(7*t)-.066f*t));
                var tint=i==1 ? SunGold : cloth*(.84f+.18f*Cos(6*t));
                int n=architecture.Vertex(m,tint);
                architecture.Vertex(m-Up*(size*(.32f-.176f*t)),tint*.76f);
                if (i>0) architecture.Quad(n-2,n-1,n+1,n);
            }
        }

        void Bunting(Vector3 left,Vector3 right,float dip,int flags,float size,Color[] colors)
        {
            Vector3 Sag(float t) => Vector3.Lerp(left,right,t)-Up*(4*t*(1-t)*dip);
            var side=(right-left).normalized;
            var wind=Vector3.Cross(Up,side);
            for(int j=0;j<flags;j++)
            {
                float t=(j+.5f)/flags;
                var origin=Sag(t);
                var a=Sag((j+.08f)/flags); var b=Sag((j+.92f)/flags);
                Rod(wood,Sag(j/(float)flags),Sag((j+1f)/flags),.025f,Teak,4);
                var point=origin+size*(wind*R(.12f,.58f)-Up*R(.75f,1.1f)+side*R(-.12f,.18f));
                var color=colors[j%colors.Length];
                int n=architecture.Vertex(a,color);
                architecture.Vertex(b,color*1.17f);
                architecture.Vertex(point,color*.92f);
                architecture.Vertex(Vector3.Lerp(origin,point,.45f)+wind*.075f,color*1.19f);
                architecture.Tri(n,n+1,n+3); architecture.Tri(n+1,n+2,n+3); architecture.Tri(n+2,n,n+3);
            }
        }

        // Angled timbers, bollards with caps, and a draped mooring rope.
        void LandingPier(Vector3 p,Vector3 aim,float reach,float width,Color trim)
        {
            var tangent=Vector3.Cross(Up,aim);
            int boards=CeilToInt(reach/.49f);
            for (int i=0;i<boards;i++)
            {
                var middle=p+aim*(reach*(i+.5f)/boards);
                Block(wood,middle,tangent,width+R(-.09f,.09f),.21f,reach/boards-.016f,
                    Color.Lerp(C(0x9e582e),C(0xe4a860),R(.25f,.93f)));
            }
            for(int j=-1;j<=1;j+=2)
            {
                Vector3 Post(int n) => p+tangent*(j*width*.43f)+aim*Lerp(.19f,reach-.21f,n*.5f);
                Block(wood,Post(1)-Up*.18f,aim,reach,.25f,.21f,Teak*.71f);
                for(int i=0;i<3;i++)
                {
                    var q=Post(i);
                    Turned(wood,q-Up*1.45f,2.24f,.145f,.137f,Teak,9);
                    Turned(architecture,q+Up*.75f,.15f,.158f,.13f,trim,10);
                    Turned(metal,q+Up*.69f,.07f,.16f,.16f,SunGold,10);
                    if (i==0) continue;
                    var a=Post(i-1)+Up*.61f; var b=q+Up*.61f;
                    Tube(wood,a,(a+b)*.5f-Up*.7f,b,.042f,.042f,C(0xb68243),SailIvory,6,5);
                }
            }
        }

        static void HullSection(float t,out float beam,out float y)
        {
            beam=.032f*(1-t)+.167f*Pow(Max(0,Sin(PI*Pow(t,1.18f))),.65f);
            beam=Max(.005f,beam);
            y=.105f+.067f*Pow(Abs(2*t-1),3);
        }

        // Slender carvel hull, with variable beam, swept sheer and a gold strake.
        // The airborne ships also carry a keel fin and suspended lanterns.
        void Sailboat(Vector3 p, Vector3 bow, float size, Color sail, bool airborne)
        {
            var right=Vector3.Cross(Up,bow);
            Vector3 At(float x,float y,float z) => p+size*(x*right+y*Up+z*bow);
            Color hull=airborne ? Color.Lerp(sail,SeaInk,.64f) : SeaInk;
            const int steps=18;
            for(int i=0;i<=steps;i++)
            {
                float t=i/(float)steps,z=t-.5f;
                HullSection(t,out float beam,out float y);
                int n=architecture.Vertex(At(-beam,y,z),SunGold);
                architecture.Vertex(At(-beam,y-.021f,z),Copper);
                architecture.Vertex(At(-beam*.97f,y-.025f,z),hull);
                architecture.Vertex(At(-beam*.87f,-.035f,z*.94f),hull*.74f);
                architecture.Vertex(At(0,-.139f,z*.83f),Teak*.5f);
                architecture.Vertex(At(beam*.87f,-.035f,z*.94f),hull*.74f);
                architecture.Vertex(At(beam*.97f,y-.025f,z),hull);
                architecture.Vertex(At(beam,y-.021f,z),Copper);
                architecture.Vertex(At(beam,y,z),SunGold);
                if (i>0)
                {
                    for(int j=0;j<8;j++)architecture.Quad(n+j-9,n+j,n+j+1,n+j-8);
                    if(airborne) architecture.Quad(n-9,n-1,n+8,n);
                }
                if(i==0||i==steps)
                    for(int j=1;j<8;j++) architecture.Tri(n,n+j,n+j+1);
                if (airborne && i>=4 && i<=14 && i%2==0)
                {
                    for(int side=-1;side<=1;side+=2)
                    {
                        var loc=At(side*beam*.971f,y-.061f,z*.987f);
                        Ellipsoid(metal,loc,Vector3.one*(size*.024f),SunGold,8,4);
                        Bead(light,loc+right*(size*.013f*side),size*.017f,C(0xffda73));
                    }
                }
            }
            if (!airborne)
            {
                HarborRigging(p,right,bow,size,sail);
                return;
            }
            var mast=At(0,1.03f,.05f);
            Rod(wood,At(0,.1f,.05f),mast,size*.013f,Teak,8);
            Rod(wood,At(0,.25f,.06f),At(0,.25f,-.39f),size*.009f,Teak);
            Rod(wood,At(0,.13f,.41f),At(0,.22f,.64f),size*.009f,Teak);
            Rod(wood,mast,At(0,.22f,.64f),size*.0038f,SailIvory,4);
            Rod(wood,mast,At(0,.16f,-.46f),size*.004f,SailIvory,4);
            Bead(metal,mast,size*.027f,SunGold,8);
            Pennant(mast-Up*(.027f*size),-bow,size*.26f,sail);
            Bunting(mast-Up*.09f*size,At(0,.31f,-.49f),size*.084f,6,size*.057f,
                new[]{SunGold,sail,SailIvory});
            // Two fully modelled sails billow to the same side of the wind.
            for(int j=0;j<2;j++)
            {
                for(int row=0;row<8;row++)
                {
                    for(int col=0;col<=7;col++)
                    {
                        float u=col/7f;
                        float t=row/7f;
                        float z=j==0 ? .032f-u*.398f*(1-.941f*t) : .064f+u*.44f*(1-.954f*t);
                        float y=j==0 ? .27f+.69f*t+.024f*u : .23f+.58f*t+.062f*u;
                        var pos=At((.011f+.13f*Sin(PI*u)*(.81f+.25f*Sin(PI*t)))*(1-.9f*t),y,z);
                        Color color=j==1 ? Color.Lerp(SailIvory,sail,.15f) : sail;
                        if(row==2||row==5) color=j==0 ? SailIvory : sail;
                        int k=architecture.Vertex(pos,color*(.76f+.26f*Sin(u*PI)));
                        if(col>0 && row>0) architecture.Quad(k-9,k-8,k,k-1);
                    }
                }
            }
            // The flying cutters carry two overlapping feather fans aft, and
            // a copper navigation wheel above the lanterns on either beam.
            Rod(wood,At(0,.12f,-.27f),At(0,.57f,-.31f),size*.009f,Teak);
            Pennant(At(0,.57f,-.31f),-bow,size*.26f,SunGold);
            for(int side=-1;side<=1;side+=2)
            {
                var wheel=At(side*.171f,.071f,-.044f);
                Hoop(metal,wheel,bow,Up,size*.102f,size*.012f,SunGold,16);
                Bead(metal,wheel,size*.025f,Copper);
                for(int i=0;i<8;i++)
                {
                    var end=wheel+size*.119f*(bow*Cos(i*Tau/8)+Up*Sin(i*Tau/8));
                    Rod(metal,wheel,end,.006f*size,SunGold,5);
                }
                for(int i=0;i<5;i++)
                {
                    float t=i*.25f;
                    var joint=At(side*.118f,.065f-.017f*i,-.192f);
                    var end=At(side*(.31f-.084f*t),.31f-.34f*t,-.73f+.12f*t);
                    var middle=Vector3.Lerp(joint,end,.67f)+Up*size*.034f;
                    var edge=(Up+bow*.34f)*size*.038f;
                    int k=architecture.Vertex(joint,SeaInk);
                    architecture.Vertex(middle-edge,Turquoise);
                    architecture.Vertex(middle+right*side*size*.024f,SailIvory);
                    architecture.Vertex(middle+edge,SunGold);
                    architecture.Vertex(end,SailIvory);
                    architecture.Tri(k,k+1,k+2); architecture.Tri(k,k+2,k+3);
                    architecture.Tri(k+1,k+4,k+2); architecture.Tri(k+2,k+4,k+3);
                }
                var arm=At(side*.28f,.09f,-.12f);
                Rod(wood,At(0,.12f,-.12f),arm,size*.013f,Teak);
                var lantern=arm-Up*size*.14f;
                Rod(metal,arm,lantern,size*.005f,SunGold);
                Ellipsoid(light,lantern,new Vector3(.048f,.074f,.048f)*size,C(0xffb837),9,5);
                Hoop(metal,lantern,right,Up,size*.091f,size*.009f,SunGold,12);
                Halo(fx,lantern,side*bow,size*.21f);
                Firelight(lantern,bow,size*.166f);
            }
        }

        // A two-tier mineral shelf with trailing plants, used for the little
        // offshore islands as well as the detached crags above the regatta.
        void OutlyingRock(Vector3 top, float radius, Color rock, Color moss)
        {
            const int count=19;
            int center=cliffs.Vertex(top,moss);
            float phase=R(0,Tau);
            var toe=top-radius*(Up*1.73f+.3f*Radial(phase));
            int bottom=cliffs.Vertex(toe,rock*.42f);
            for (int j=0;j<count;j++)
            {
                float a=j*Tau/count;
                var d=Radial(a)*radius*(.94f+.068f*Sin(4*a+phase)+.059f*Cos(a*7));
                var ledge=top+d-Up*(radius*.036f);
                var sun=rock*R(.79f,1.13f);
                int n=cliffs.Vertex(ledge,moss);
                cliffs.Vertex(ledge-Up*.12f*radius,sun*.89f);
                cliffs.Vertex(ledge-d*.07f-Up*.27f*radius,sun);
                cliffs.Vertex(ledge-d*.19f-Up*.31f*radius,sun*.58f);
                cliffs.Vertex(ledge-d*.16f-Up*.48f*radius,sun);
                cliffs.Vertex(ledge-d*.45f-Up*R(.81f,1.12f)*radius,sun*.7f);
                cliffs.Vertex(ledge-d*.8f-Up*1.35f*radius,sun*.55f);
                int next=bottom+1+7*((j+1)%count);
                cliffs.Tri(center,next,n);
                for(int k=0;k<6;k++)cliffs.Quad(n+k,next+k,next+k+1,n+k+1);
                cliffs.Tri(n+6,next+6,bottom);
                if(j%2==0)continue;
                int steps=(int)R(4,10);
                var p=ledge;
                for(int i=0;i<steps;i++)
                {
                    var q=ledge+Radial(a)*.11f-Up*(i+1)*.27f;
                    Rod(wood,p,q,.024f,C(0x517431),4);
                    Blade(p,Vector3.Cross(Up,Radial(a))*(i%2==0?.23f:-.23f)-Up*.43f,Radial(a)*.16f,
                        C(0x1f634a),C(0xa6c953));
                    p=q;
                }
            }
        }

        // A petal folds around its centre line. The sunflowers turn towards
        // the approach, while the regatta's small poppies open upwards.
        void CoastalBloom(Vector3 foot,Vector3 facing,float h,float r,Color petal,bool sunflower)
        {
            var along=Vector3.Cross(Up,facing).normalized;
            var axis=(facing+Up*(sunflower?.24f:1.55f)).normalized;
            var high=Vector3.Cross(axis,along);
            var top=foot+Up*h+facing*(h*.14f);
            var leaf=C(0x418749);
            Rod(grass,foot-Up*.052f,top,r*.074f,leaf,5);
            for (int i=0;i<3;i++)
            {
                var d=Radial(i*2.39f+foot.x);
                Blade(Vector3.Lerp(foot,top,.18f+.16f*i),(d+Up*.53f)*r*1.16f,Vector3.Cross(d,Up)*r*.35f,
                    C(0x136b44),C(0x9abf37));
            }
            int petals=sunflower ? 14 : 6;
            for(int i=0;i<petals;i++)
            {
                float a=i*Tau/petals;
                var d=along*Cos(a)+high*Sin(a);
                var edge=Vector3.Cross(d,axis)*r*(sunflower?.152f:.37f);
                var joint=top+d*(r*.69f)+axis*r*.12f;
                int n=grass.Vertex(top+d*r*.18f,Color.Lerp(petal,C(0x963622),.35f));
                grass.Vertex(joint-edge,petal*.85f);
                grass.Vertex(joint-axis*r*.075f,petal*1.15f);
                grass.Vertex(joint+edge,petal);
                grass.Vertex(top+d*r*(1+.034f*Cos(5*a))+axis*r*(sunflower?.13f:.49f),Color.Lerp(petal,SailIvory,.29f));
                grass.Tri(n,n+1,n+2);grass.Tri(n,n+2,n+3);grass.Tri(n+1,n+4,n+2);grass.Tri(n+2,n+4,n+3);
            }
            float radius=r*(sunflower?.394f:.27f);
            int middle=grass.Vertex(top+axis*r*.24f,sunflower ? C(0x8d4723) : C(0xffcc34));
            for(int i=0;i<12;i++)
            {
                float a=i*Tau/12;
                var ray=along*Cos(a)+high*Sin(a);
                int n=grass.Vertex(top+ray*radius+axis*r*.104f,sunflower ? C(0x47211d) : C(0xf38116));
                grass.Tri(middle,n,middle+1+(i+1)%12);
            }
        }

        void ShoreTufts(Vector3 ground,int count,float h, Color baseColor,Color tipColor)
        {
            for(int j=0;j<count;j++)
            {
                var ray=Radial(ground.x+j*2.4f);
                var root=ground-Up*.078f+ray*.045f;
                var edge=Vector3.Cross(Up,ray)*h*.105f;
                var tip=Up*R(.57f,1.23f)*h+ray*R(.27f,.79f)*h;
                int n=grass.Vertex(root,baseColor);
                grass.Vertex(root+tip*.61f-edge+Up*.065f,Color.Lerp(baseColor,tipColor,.46f));
                grass.Vertex(root+tip*.61f+edge+Up*.065f,Color.Lerp(baseColor,tipColor,.66f));
                grass.Vertex(root+tip,tipColor);
                grass.Tri(n,n+1,n+2); grass.Tri(n+1,n+3,n+2);
            }
        }
    }
}
