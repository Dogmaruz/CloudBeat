using System;
using RadioArchipelago.World;
using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    public sealed partial class FirebloomImporter
    {
        // Only the Singing Cliffs import invokes this. Geometry is static and batched
        // with the gorge, with no extra renderers, colliders or per-frame updates.
        private void SingingBridges()
        {
            new Crossing(this,86,139,7.72f,13,4.76f,Emblem.Bell).Build();
            new Crossing(this,302,366,8.00f,16,5.08f,Emblem.Harp).Build();
            new Crossing(this,529,593,8.24f,18,5.36f,Emblem.Sun).Build();
        }

        private enum Emblem { Bell, Harp, Sun }

        private sealed class Crossing
        {
            const float Deck=-.26f, Tau=2*PI;
            readonly IslandRoute route;
            readonly Batch solid, trim;
            readonly float from, to, half, height;
            readonly int bays;
            readonly Emblem motif;
            readonly System.Random seed;
            readonly Color pine, cedar, enamel;
            static readonly Color Ivory=C(0xffedc4), Biscuit=C(0xd0a571), Gold=C(0xffbb39), Glint=C(0xffed84),
                Bronze=C(0xa65221), Cord=C(0xc18147), Brown=C(0x653c32), Petrol=C(0x11615c), Jade=C(0x10c2b2),
                Coral=C(0xfa4f45), Lawn=C(0x3aa448), Fern=C(0x126044), Lime=C(0xc0df4d);

            public Crossing(FirebloomImporter importer,float from,float to,float width,int bays,float height,Emblem motif)
            {
                route=importer.route; solid=importer.cliffs; trim=importer.foliage;
                this.from=from; this.to=to; half=width*.5f;
                this.bays=bays; this.height=height; this.motif=motif;
                seed=new System.Random(39173+(int)from);
                pine=C(motif==Emblem.Harp?0xffce8a:motif==Emblem.Bell?0xf5b777:0xefa36c);
                cedar=C(motif==Emblem.Harp?0xd09054:motif==Emblem.Bell?0xc87b49:0xb56643);
                enamel=motif==Emblem.Harp?C(0x187d97):motif==Emblem.Sun?C(0xc83934):Petrol;
            }

            float Pick(float min,float max) => Lerp(min,max,(float)seed.NextDouble());
            float At(float t) => Lerp(from,to,t);
            Vector3 Point(float station,float lateral,float rise)
            {
                var f=route.Evaluate(station);
                return f.Position+f.Right*lateral+Up*(Deck+rise);
            }
            float Sag(float t)
            {
                // Normalized catenary, with a higher centre for the chime rack.
                double q=Math.Cosh(1.6*(2*t-1));
                return Lerp(motif==Emblem.Harp?1.98f:1.55f,height,(float)((q-1)/(Math.Cosh(1.6)-1)));
            }
            Vector3 Cable(float t,int side) => Point(At(t),side*(half+.08f),Sag(t));

            public void Build()
            {
                // Taper the stone abutments into the bank before the gorge
                // descends. Their ends overlap the underside of the first board.
                Landing(from,-1);
                Landing(to,1);
                // Evaluate both ends of every board on the route so the inside
                // of a bend has shorter seams and the deck follows the true grade.
                int boards=RoundToInt((to-from)/.735f);
                for(int i=0;i<boards;i++)
                {
                    float a=At(i/(float)boards), b=At((i+1f)/boards);
                    Plank(a,b,i);
                    for(int side=-1;side<=1;side+=2)
                    {
                        float x=side*(half-.14f);
                        Beam(a,b,x,.16f,-.41f,-.13f,Brown);
                        Beam(a,b,x,.115f,-.12f,.081f,cedar*.85f);
                    }
                }
                for(int side=-1;side<=1;side+=2)
                {
                    int sign=side;
                    Tube(t=>Cable(t,sign),CeilToInt((to-from)*5),.105f,Cord,9,true);
                    for(int i=0;i<=bays;i++)
                    {
                        float t=i/(float)bays;
                        if(i==0 || i==bays) Portal(At(t),side);
                        else Hanger(t,side,i);
                        if(i<bays) Rail(i,side);
                    }
                }
            }

            private void Landing(float at,int direction)
            {
                int first=solid.vertices.Count;
                for(int i=0;i<8;i++)
                {
                    float t=i/7f;
                    float s=at+direction*Lerp(-.33f,3.8f,t);
                    float span=half+Lerp(-.06f,.94f,t);
                    float rise=Lerp(-.036f,.083f,Sin(PI*t))-.19f*SmoothStep(0,1,InverseLerp(.6f,1,t));
                    var top=Color.Lerp(Biscuit,Ivory,.44f+.09f*Sin(i));
                    int n=solid.Vertex(Point(s,-span,-4.5f),Brown);
                    solid.Vertex(Point(s,-span,rise-.12f),Biscuit*.67f);
                    solid.Vertex(Point(s,-span+.14f,rise),top);
                    solid.Vertex(Point(s,span-.14f,rise),top);
                    solid.Vertex(Point(s,span,rise-.12f),Biscuit*.67f);
                    solid.Vertex(Point(s,span,-4.5f),Brown);
                    if(i==0)continue;
                    for(int j=0;j<5;j++)
                    {
                        int k=n+j;
                        if(direction>0) solid.Quad(k-6,k,k+1,k-5);
                        else solid.Quad(k-5,k+1,k,k-6);
                    }
                }
                solid.Quad(first,first+1,first+4,first+5);
                solid.Quad(first+1,first+2,first+3,first+4);
            }

            void Plank(float a,float b,int index)
            {
                var wood=Color.Lerp(cedar,pine,Pick(.16f,.92f));
                float x=half+Pick(-.014f,.029f);
                const float cut=.044f;
                // The very narrow dark seam lies on a continuous solid underside.
                int baseIndex=solid.vertices.Count;
                void Row(float s,float y,Color colour,bool join=true)
                {
                    int n=solid.Vertex(Point(s,-x,y),colour);
                    solid.Vertex(Point(s,x,y),colour);
                    if(join && n!=baseIndex) solid.Quad(n-2,n,n+1,n-1);
                }
                Row(a,-.187f,Brown*.72f); Row(a,-.048f,Brown);
                Row(a+cut,0,wood*1.14f); Row(b-cut,0,wood,false);
                Row(b,-.048f,wood*.56f); Row(b,-.187f,Brown*.72f);
                solid.Quad(baseIndex,baseIndex+1,baseIndex+11,baseIndex+10);
                // Split the broad planed face from the bevel, avoiding a rounded
                // log highlight across the flat playing surface.
                Row(a+cut,0,wood*1.08f,false); Row(b-cut,0,wood);
                for(int sign=0;sign<2;sign++)
                {
                    int n=baseIndex+sign;
                    solid.Quad(n,n+2,n+8,n+10);
                    solid.Quad(n+2,n+4,n+6,n+8);
                }
                float centre=(a+b)*.5f;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    // Recessed pins and tapered strokes following the grain.
                    float nail=sign*(half-.41f);
                    int p=trim.Vertex(Point(centre,nail,.024f),Gold);
                    for(int j=0;j<5;j++)
                    {
                        int k=trim.Vertex(Point(centre+.062f*Sin(j*Tau/5),nail+.062f*Cos(j*Tau/5),.008f),Bronze);
                        trim.Tri(p,p+1+(j+1)%5,k);
                    }
                    float start=sign*Pick(.42f,2), length=sign*Pick(.66f,1.42f);
                    float s=centre+Pick(-.20f,.20f);
                    int r=solid.Vertex(Point(s,start,.008f),wood*.84f);
                    solid.Vertex(Point(s-.021f,start+length*.45f,.008f),wood*.60f);
                    solid.Vertex(Point(s+.032f,start+length,.008f),wood*.84f);
                    solid.Vertex(Point(s+.019f,start+length*.49f,.008f),wood*.72f);
                    solid.Quad(r,r+1,r+2,r+3);
                    if(index%4!=1) continue;
                    int d=trim.Vertex(Point(centre-.205f,nail,.014f),enamel);
                    trim.Vertex(Point(centre,nail+.13f,.014f),enamel);
                    trim.Vertex(Point(centre+.205f,nail,.014f),enamel);
                    trim.Vertex(Point(centre,nail-.13f,.014f),enamel);
                    trim.Quad(d,d+1,d+2,d+3);
                }
            }

            void Beam(float a,float b,float x,float r,float bottom,float top,Color colour)
            {
                int first=solid.vertices.Count;
                for(int i=0;i<2;i++)
                {
                    float s=i==0?a:b;
                    solid.Vertex(Point(s,x-r,bottom),colour*.49f);
                    solid.Vertex(Point(s,x-r,top),colour);
                    solid.Vertex(Point(s,x+r,top),colour*1.11f);
                    solid.Vertex(Point(s,x+r,bottom),colour*.49f);
                }
                for (int j=0;j<4;j++)
                {
                    int p=first+j,q=first+(j+1)%4;
                    solid.Quad(p,p+4,q+4,q);
                }
            }

            void Hanger(float t,int side,int i)
            {
                float station=At(t);
                var foot=Point(station,side*(half-.085f),0);
                var top=Cable(t,side);
                Turned(solid,foot,7,(-.48f,.132f,Brown),(.68f,.117f,cedar),(.805f,.092f,pine));
                Turned(trim,foot,7,(.56f,.141f,enamel),(.662f,.145f,enamel),(.69f,.144f,Gold),(.72f,.125f,Gold));
                Rod(foot+Up*.712f,top,.033f,Cord);
                Turned(trim,top,7,(-.126f,.113f,Bronze),(-.08f,.127f,Gold),(.08f,.127f,Glint),(.125f,.111f,Gold));
                if(i%3==1 || motif==Emblem.Sun && i%3==2)
                    Garden(station,side,.88f);
            }

            void Rail(int bay,int side)
            {
                float T(float u) => (bay+u)/bays;
                Tube(u=>Point(At(T(u)),side*(half-.085f),.685f-.16f*4*u*(1-u)),9,.059f,Cord,6);
                if(motif==Emblem.Harp)
                {
                    // A tuned bank of suspended pipes, with the bottom line
                    // rising and falling independently of the suspension cable.
                    for(int j=0;j<5;j++)
                    {
                        float t=T(.208f+.146f*j);
                        var top=Cable(t,side);
                        float length=.405f+.42f*(.5f+.5f*Cos((j+bay*2)*.90f));
                        var end=top-Up*(length+.32f);
                        Rod(top,end+Up*length,.019f,Brown);
                        Turned(trim,end,6,(0,.075f,Bronze),(.04f,.080f,Glint),(.08f,.057f,Gold),
                            (length-.04f,.057f,Glint),(length,.069f,Gold));
                    }
                    if(bay%3==0) Pennant(T(.05f),T(.16f),side,Coral,.60f);
                    return;
                }
                int n=motif==Emblem.Bell?3:4;
                for(int j=0;j<n;j++)
                {
                    float u=(j+.5f)/n, t=T(u);
                    if(motif==Emblem.Bell && j==1)
                    {
                        var top=Cable(t,side);
                        Rod(top,top-Up*.25f,.022f,Brown);
                        Bell(top-Up*.245f,.61f);
                        continue;
                    }
                    int pattern=(j+bay*2+(side==1?1:0))%4;
                    Color tone=pattern==0 ? Coral : pattern==1 ? Gold : pattern==2 ? Jade : Ivory;
                    Pennant(T(u-.32f/n),T(u+.32f/n),side,tone,Pick(.46f,.78f));
                }
            }

            void Pennant(float a,float b,int side,Color tone,float drop)
            {
                var left=Cable(a,side);
                var right=Cable(b,side);
                var frame=route.Evaluate(At((a+b)*.5f));
                var wind=(frame.Right*side*.58f+frame.Tangent*.15f)*Pick(.78f,1.34f);
                var tip=(left+right)*.5f-Up*drop+wind;
                int first=trim.vertices.Count;
                // A gold hem and a folded cloth triangle, billowing out over the gorge.
                for(int i=0;i<4;i++)
                {
                    float x=i/3f;
                    var p=Vector3.Lerp(left,right,x);
                    var fold=frame.Right*side*(i==1?.076f:i==2?-.043f:0);
                    int n=trim.Vertex(p,Gold);
                    trim.Vertex(Vector3.Lerp(p,tip,.23f)+fold*.5f,Gold);
                    trim.Vertex(Vector3.Lerp(p,tip,.27f)+fold*.56f,tone*.74f);
                    trim.Vertex(Vector3.Lerp(p,tip,.56f)+fold,tone*(i==1?1.25f:.94f));
                    if(i==0) continue;
                    for(int j=0;j<3;j++) trim.Quad(n-4+j,n+j,n+j+1,n-3+j);
                }
                int end=trim.Vertex(tip,tone*1.24f);
                for(int j=0;j<3;j++) trim.Tri(first+3+j*4,first+7+j*4,end);
            }

            void Portal(float station,int side)
            {
                var f=route.Evaluate(station);
                Vector3 right=f.Right, ahead=f.Tangent;
                var basePoint=Point(station,side*(half+.29f),0);
                var crown=basePoint+Up*height;
                Turned(solid,basePoint,8,(-3.46f,.67f,C(0x786061)),(-.84f,.77f,Biscuit),
                    (-.25f,.78f,Ivory),(.02f,.76f,Biscuit),(.18f,.63f,Ivory),
                    (.96f,.55f,Biscuit),(1.05f,.56f,Ivory),(1.23f,.45f,Biscuit),
                    (height-.63f,.348f,Ivory),(height-.39f,.50f,Biscuit),
                    (height-.20f,.52f,Ivory),(height,.457f,Ivory));
                Turned(trim,basePoint,8,(.68f,.61f,enamel),(.81f,.603f,enamel),(.85f,.615f,Gold));
                Turned(trim,crown,8,(-.49f,.495f,Gold),(-.42f,.537f,Glint),
                    (-.38f,.55f,enamel),(-.22f,.572f,enamel),(-.17f,.549f,Gold),(.087f,.455f,Bronze),(.115f,.403f,Gold));
                // Tie the actual suspension cable into the cap, entirely outside the play lane.
                Rod(crown-right*side*.28f,crown+right*side*.53f,.137f,Bronze);
                var anchor=Point(station+(station==from?-2.8f:2.8f),side*(half+1.25f),0);
                Turned(solid,anchor,8,(-2.72f,.60f,Biscuit),(.33f,.49f,Ivory),(.50f,.35f,Biscuit));
                Turned(trim,anchor,8,(.43f,.39f,enamel),(.53f,.401f,Gold),(.57f,.23f,Glint));
                Tube(t=>Vector3.Lerp(crown+right*side*.34f,anchor+Up*.52f,t),20,.081f,Cord,9,true);
                for(int face=-1;face<=1;face+=2)
                {
                    var z=ahead*face;
                    var centre=basePoint+Up*2.15f+z*.412f;
                    var head=centre-right*.118f;
                    Orb(head,new Vector3(.16f,.118f,.148f),Gold);
                    Rod(head+right*.105f,head+right*.105f+Up*.63f,.042f,Bronze);
                    Rod(head+right*.105f+Up*.59f,head+right*.31f+Up*.50f,.068f,Gold);
                }
                if(motif==Emblem.Bell)
                {
                    var centre=crown+Up*.635f;
                    Tube(t=>centre+(right*Cos(Tau*t)+Up*Sin(Tau*t))*.668f,30,.094f,Petrol,9);
                    Rod(centre+Up*.59f,centre+Up*.34f,.057f,Bronze);
                    Bell(centre+Up*.41f,1.26f);
                    Orb(centre+Up*.716f,Vector3.one*.153f,Gold);
                }
                else if(motif==Emblem.Harp)
                {
                    var foot=crown+Up*.06f;
                    var outer=right*side;
                    Vector3 Neck(float u) => foot+outer*(u*1.42f-.31f)+Up*(1.22f+.58f*u+.22f*Sin(Tau*u));
                    var heel=foot-outer*.31f;
                    Vector3 Bow(float t) => Vector3.Lerp(heel,Neck(1),t)+(outer*.18f-Up*.32f)*Sin(PI*t);
                    Tube(t=>Neck(t),18,.103f,Gold,8);
                    Rod(heel,Neck(0),.132f,enamel);
                    Tube(t=>Bow(t),12,.135f,enamel,8);
                    for(int j=0;j<7;j++)
                    {
                        float u=.10f+.107f*j;
                        Rod(Bow(u*.76f),Neck(u),.028f,Glint);
                    }
                    Orb(Neck(1),Vector3.one*.186f,Coral);
                }
                else
                {
                    var sun=crown+Up*.845f;
                    Rod(crown,sun,.139f,Bronze);
                    for(int j=0;j<12;j++)
                    {
                        float angle=Tau*j/12;
                        var ray=right*Cos(angle)+Up*Sin(angle);
                        var cross=right*Sin(angle)-Up*Cos(angle);
                        var c=j%2==0?Coral:Gold;
                        int a=trim.Vertex(sun+ray*.39f-cross*.133f,c);
                        trim.Vertex(sun+ray*.39f+cross*.133f,c);
                        trim.Vertex(sun+ray*(j%2==0?1f:.791f),Glint);
                        trim.Vertex(sun+ray*.53f-ahead*.116f,c*.91f);
                        trim.Tri(a,a+1,a+3); trim.Tri(a+1,a+2,a+3); trim.Tri(a+2,a,a+3);
                    }
                    Tube(t=>sun+(right*Cos(Tau*t)+Up*Sin(Tau*t))*.448f,24,.083f,Gold,8);
                    Orb(sun,new Vector3(.436f,.436f,.436f),Jade);
                }
                // Hanging planters on the outward shoulders frame the arch without
                // trailing over the approach, the music relief or the running line.
                for(int face=-1;face<=1;face+=2)
                {
                    var box=crown+right*side*.22f+ahead*face*.406f-Up*.51f;
                    Turned(trim,box,7,(-.19f,.151f,Bronze),(-.02f,.26f,enamel),(.058f,.27f,Gold));
                    var down=Up*Pick(1.13f,1.87f);
                    Vector3 Ivy(float t) => box+ahead*face*(.106f+.133f*Sin(t*PI))
                        +right*side*(.06f+.13f*Sin(t*6.4f))-down*t;
                    Tube(t=>Ivy(t),9,.027f,Fern,5);
                    for(int i=0;i<14;i++)
                    {
                        float t=i/14f;
                        var p=Ivy(t);
                        var u=right*(i%2==0?1:-1);
                        var step=(.41f-.20f*t)*(u-Up*.73f+ahead*face*.36f);
                        var mid=p+step*.52f;
                        int k=trim.Vertex(p,Fern);
                        trim.Vertex(mid-Up*.144f,Lawn);
                        trim.Vertex(mid+ahead*face*.078f,Lime);
                        trim.Vertex(mid+Up*.135f,Fern);
                        trim.Vertex(p+step,i%3==0?Lime:Lawn);
                        trim.Tri(k,k+1,k+2); trim.Tri(k,k+2,k+3);
                        trim.Tri(k+1,k+4,k+2); trim.Tri(k+2,k+4,k+3);
                    }
                }
                Garden(station+.90f,side,1.4f);
                Garden(station-.88f,side,1.27f);
            }

            void Bell(Vector3 hook,float size)
            {
                var lip=hook-Up*(.521f*size);
                Turned(trim,lip,10,(-.04f*size,.309f*size,Bronze),(.014f*size,.336f*size,Gold),
                    (.072f*size,.318f*size,Glint),(.129f*size,.224f*size,Bronze),
                    (.32f*size,.215f*size,Gold),(.41f*size,.153f*size,Glint),
                    (.47f*size,.066f*size,Gold),(.53f*size,.062f*size,Bronze));
                Orb(lip-Up*(.057f*size),Vector3.one*(.098f*size),Gold);
            }

            void Garden(float station,int side,float size)
            {
                var frame=route.Evaluate(station);
                Vector3 outward=frame.Right*side;
                var p=Point(station,side*(half+.046f),.085f);
                Vector3 Vine(float t) => p+outward*(.23f*Min(1,t*5)+.185f*Sin(t*5.2f))*size
                    +frame.Tangent*(.28f*Sin(t*5.4f))*size-Up*t*(1.67f*size);
                Tube(t=>Vine(t),8,.030f*size,Fern,5);
                for(int i=0;i<17;i++)
                {
                    bool trailing=i>=8;
                    Vector3 root=trailing ? Vine((i-8)/9f) : p;
                    float sign=i%2==0 ? -1 : 1;
                    Vector3 offset=frame.Tangent*(sign*Pick(.26f,.58f))+outward*Pick(-.19f,.32f);
                    var bud=root+(offset+Up*(trailing?-.29f:Pick(.09f,.47f)))*size;
                    var back=Vector3.Lerp(root,bud,.53f)+Up*(size*.128f);
                    var broad=Vector3.Cross(offset,Up).normalized*(size*.131f);
                    int k=trim.Vertex(root,Fern);
                    trim.Vertex(back-broad,Lawn);
                    trim.Vertex(back+Up*(.056f*size),Lime);
                    trim.Vertex(back+broad,Fern);
                    trim.Vertex(bud,i%3==0 ? Lime : Lawn);
                    trim.Tri(k,k+1,k+2); trim.Tri(k,k+2,k+3);
                    trim.Tri(k+1,k+4,k+2); trim.Tri(k+2,k+4,k+3);
                }
                var flower=p+Up*(.36f*size);
                Rod(p,flower,.026f*size,Fern);
                for(int j=0;j<5;j++)
                {
                    var ray=Radial(j*Tau/5)*size;
                    var cross=Vector3.Cross(ray,Up);
                    int n=trim.Vertex(flower,Gold);
                    trim.Vertex(flower+ray*.114f+cross*.079f,Coral);
                    trim.Vertex(flower+ray*.214f+Up*.11f*size,Ivory);
                    trim.Vertex(flower+ray*.114f-cross*.079f,Coral);
                    trim.Quad(n,n+1,n+2,n+3);
                }
            }

            void Rod(Vector3 start,Vector3 end,float radius,Color colour)
                => Tube(t=>Vector3.Lerp(start,end,t),1,radius,colour,6);

            // Parallel-transport the section round each bend. The main cable has
            // three twisted shoulders and recessed darker seams between strands.
            void Tube(Func<float,Vector3> path,int segments,float radius,Color tint,int sides,bool braided=false)
            {
                Vector3 x=Vector3.zero;
                // Split long structural cables from the small ornaments so both
                // bridge meshes fit 16-bit indices when flushed as a pair.
                var batch=braided?solid:trim;
                int first=batch.vertices.Count;
                for(int i=0;i<=segments;i++)
                {
                    float t=i/(float)segments;
                    var axis=(path(Min(1,t+.001f))-path(Max(0,t-.001f))).normalized;
                    if(i==0) x=Vector3.Cross(axis,Abs(axis.y)<.85f?Up:Vector3.forward).normalized;
                    var z=Vector3.Cross(x,axis).normalized;
                    x=Vector3.Cross(axis,z).normalized;
                    var centre=path(t);
                    for(int j=0;j<sides;j++)
                    {
                        float a=Tau*j/sides+(braided?i*.544f:0);
                        bool groove=braided && j%3==0;
                        var normal=x*Cos(a)+z*Sin(a);
                        var colour=tint*(groove?.47f:1+.18f*normal.y);
                        batch.Vertex(centre+normal*(radius*(groove?.81f:1)),colour);
                    }
                }
                Stitch(batch,first,segments+1,sides);
            }

            void Orb(Vector3 centre,Vector3 size,Color colour)
            {
                int first=trim.vertices.Count;
                for(int i=0;i<=5;i++)
                {
                    float a=(i/5f-.5f)*PI;
                    for(int j=0;j<8;j++)
                        trim.Vertex(centre+Vector3.Scale(size,Radial(Tau*j/8)*Max(.025f,Cos(a))+Up*Sin(a)),
                            colour*(.94f+.27f*Sin(a)));
                }
                Stitch(trim,first,6,8);
                Cap(trim,first,6,8);
            }

            static void Turned(Batch b,Vector3 centre,int sides,params (float y,float radius,Color tone)[] profile)
            {
                int first=b.vertices.Count;
                foreach(var ring in profile)
                    for(int i=0;i<sides;i++)
                        b.Vertex(centre+Up*ring.y+Radial((i+.5f)*Tau/sides)*ring.radius,ring.tone);
                Stitch(b,first,profile.Length,sides);
                Cap(b,first,profile.Length,sides);
            }

            static void Stitch(Batch b,int first,int rings,int sides)
            {
                for(int i=1;i<rings;i++)
                for(int j=0;j<sides;j++)
                {
                    int a=first+(i-1)*sides+j,k=first+(i-1)*sides+(j+1)%sides;
                    b.Quad(a,a+sides,k+sides,k);
                }
            }
            static void Cap(Batch b,int first,int rings,int sides)
            {
                int top=first+(rings-1)*sides;
                for(int j=1;j+1<sides;j++)
                {
                    b.Tri(first,first+j,first+j+1);
                    b.Tri(top,top+j+1,top+j);
                }
            }
        }
    }
}
