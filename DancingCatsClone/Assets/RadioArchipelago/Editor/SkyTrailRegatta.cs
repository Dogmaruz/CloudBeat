using UnityEngine;
using RadioArchipelago.World;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    public sealed partial class SkyTrailImporter
    {
        static readonly Color Cassis=C(0x553064), CoralSilk=C(0xf63764), AzureSilk=C(0x1664c4), PeachSilk=C(0xff875c);
        // Avoid relying on initializer order across partial classes.
        static readonly Color[] RacingFlags={CoralSilk,C(0xffbd36),C(0x00a5a9),C(0xfff0cf),AzureSilk,PeachSilk};
        static readonly int[] RaceGates={26,102,192,292,376,474,566,663};
        static readonly int[] SkyPorts={-37,85,-151,218,-269,305,353,-398,454,485,-536,587,651,-697,729};

        static float IslandRim(float s)
        {
            float nearest=Min(s,765-s);
            foreach(var valley in RegattaLayout.Crossings)
                nearest=Min(nearest,Max(valley.x-s,s-valley.y));
            return nearest;
        }

        static float RegattaWidth(float s,int side)
        {
            float curve=Sin(s*.135f+side*2.74f);
            float shelf=10.4f+1.6f*Sin(.059f*s+side)+curve*.68f+.31f*Sin(.534f*s);
            return Lerp(s>675?7.51f:5.48f,shelf,Ease(0,7,IslandRim(s)));
        }

        static Vector3 RegattaGround(IslandRoute.Frame frame,float s,float x)
        {
            float edge=RegattaWidth(s,x>0?1:-1);
            float meadow=Ease(3.55f+2.18f*Ease(667,678,s),edge,Abs(x));
            float drift=Sin(.47f*s+2.64f*x);
            float y=.015f*drift+.011f*Cos(.88f*s+x)+meadow*(.49f+.27f*Cos(.48f*s)+.17f*drift);
            return frame.Position+x*frame.Right+Up*y;
        }

        void RegattaMeadow(float start,float end)
        {
            const int columns=37;
            int previousWall=-1;
            for(float s=start;s<=end;s+=.5f)
            {
                float rim=IslandRim(s);
                if (rim<0)continue;
                bool join=s>start && IslandRim(s-.5f)>=0;
                var frame=route.Evaluate(s);
                int row=terrain.vertices.Count;
                for(int j=-18;j<=18;j++)
                {
                    float edge=RegattaWidth(s,j>0?1:-1);
                    float v=Abs(j)<=9 ? Abs(j)*.4f : Lerp(3.6f,edge,(Abs(j)-9)/9f);
                    float x=Sign(j)*v;
                    float patch=PerlinNoise(s*.173f+17,x*.41f+26);
                    float stray=.5f+.25f*Sin(s*.32f+x*1.3f)+.21f*Cos(3.54f*x+s*.82f);
                    float shoulder=v-2.28f*Ease(662,680,s);
                    float verge=Ease(1.97f,3.98f,shoulder+.61f*patch+.34f*Sin(.41f*s+1.64f*x));
                    var path=Color.Lerp(C(0xb77b73),C(0xf4cb92),patch*.79f+stray*.32f);
                    var heather=Color.Lerp(C(0x3c8475),C(0xb780c4),Ease(.19f,.86f,patch*.79f+stray*.27f));
                    var color=Color.Lerp(path,heather,verge);
                    color=Color.Lerp(color,C(0xed999f),.46f*Ease(1.3f,.04f,Min(edge-v,rim)));
                    // Store the true verge coverage and metric coordinates so
                    // the courses bend with the route and match at sector cuts.
                    color.a=1-verge;
                    float across=x+.19f*Sin(.43f*s)+.14f*Sin(.18f*s+.74f*x);
                    float along=s+.13f*Sin(.23f*s+1.27f*x)+.12f*Sin(.5f*s);
                    int k=terrain.Vertex(RegattaGround(frame,s,x),color,across,along);
                    if(join && j>-18)terrain.Quad(k-columns-1,k-1,k,k-columns);
                }

                int wall=cliffs.vertices.Count;
                for(int side=-1;side<=1;side+=2)
                {
                    var lip=terrain.vertices[row+(side>0?36:0)];
                    var outward=frame.Right*side;
                    float wobble=Cos(.89f*s+side)*.25f+Sin(2.84f*s)*.14f;
                    Color tone=Color.Lerp(C(0x784c78),C(0xd99787),.48f+.37f*Cos(.82f*s+side));
                    int first=cliffs.Vertex(lip,C(0x9b947c));
                    cliffs.Vertex(lip+outward*(wobble+.08f)-Up*.44f,tone*1.3f);
                    cliffs.Vertex(lip+outward*(wobble-.23f)-Up*(1.12f+.34f*Sin(.54f*s)),tone);
                    cliffs.Vertex(lip+outward*(wobble-.72f)-Up*1.35f,tone*.67f);
                    cliffs.Vertex(lip+outward*(wobble-.43f)-Up*1.78f,tone*1.11f);
                    cliffs.Vertex(Vector3.Lerp(lip,frame.Position,.23f)-Up*(3.46f+wobble*.96f),tone*.79f);
                    cliffs.Vertex(Vector3.Lerp(lip,frame.Position,.35f)-Up*(4.67f+wobble*1.35f),tone);
                    cliffs.Vertex(Vector3.Lerp(lip,frame.Position,.71f)-Up*(8.4f+.83f*Cos(.57f*s)),tone*.46f);
                    cliffs.Vertex(frame.Position-Up*(10.3f+Sin(s*.36f)),C(0x443255));
                    if(join)
                    {
                        // The end-cap vertices may sit between successive wall rows.
                        int prev=previousWall+(side>0?9:0);
                        for(int k=0;k<8;k++)cliffs.Quad(prev+k,first+k,first+k+1,prev+k+1);
                    }
                }
                previousWall=wall;
                if(rim>.01f)continue;
                // Close both ends of each island with a rounded hanging lip.
                var toward=IslandRim(s+.5f)<0 ? frame.Tangent : -frame.Tangent;
                var basePoint=frame.Position-Up*(10.3f+Sin(s*.36f));
                int endIndex=cliffs.Vertex(basePoint,C(0x443255));
                for(int k=0;k<columns;k++)
                {
                    var p=terrain.vertices[row+k];
                    float arc=Sin(k*PI/36)*1.13f;
                    var tint=Color.Lerp(C(0x936183),C(0xe99d9e),.42f+.34f*Sin(k*.66f));
                    int n=cliffs.Vertex(p,C(0xde9d87));
                    cliffs.Vertex(p+toward*arc*.44f-Up*.51f,tint*1.22f);
                    cliffs.Vertex(p+toward*arc-Up*(1.45f+.21f*Sin(k)),tint);
                    cliffs.Vertex(Vector3.Lerp(p,basePoint,.44f)+toward*arc*.48f,tint*.74f);
                    if (k==0)continue;
                    for (int j=0;j<3;j++)cliffs.Quad(n-4+j,n+j,n+j+1,n-3+j);
                    cliffs.Tri(n-1,n+3,endIndex);
                }
                for(int side=0;side<2;side++)
                {
                    int lip=wall+side*9;
                    int face=endIndex+1+side*(columns-1)*4;
                    var corner=Vector3.Lerp(cliffs.vertices[lip],basePoint,.34f)+toward*.48f;
                    int hub=cliffs.Vertex(corner,C(0x986589));
                    for(int i=0;i<8;i++)cliffs.Tri(hub,lip+i,lip+i+1);
                    for(int i=0;i<3;i++)cliffs.Tri(hub,face+i+1,face+i);
                    cliffs.Tri(hub,endIndex,face+3);
                }
            }
        }

        partial void RegattaSector(float start,float end)
        {
#if UNITY_EDITOR
            if(start==0)context.DependsOnSourceAsset("Assets/RadioArchipelago/Runtime/World/RegattaLayout.cs");
#endif
            RegattaMeadow(start,end);
            MarineMeadow(start,end,false);
            RegattaPetals(start,end);
            foreach(int s in RaceGates)
                if(s>=start && s<end) VictoryArc(s);
            foreach(int port in SkyPorts)
            {
                float s=Abs(port);
                if (s<start||s>=end)continue;
                var f=route.Evaluate(s);
                float side=Sign(port);
                float width=RegattaWidth(s,(int)side);
                var p=RegattaGround(f,s,side*(width-1.6f))+Up*.084f;
                LandingPier(p,f.Right*side,7.56f,3.54f,Cassis);
                for(int j=-1;j<=1;j+=2)
                {
                    var origin=p+f.Right*side*6.86f+f.Tangent*j*1.36f;
                    Rod(wood,origin,origin+Up*4.68f,.083f,Teak,9);
                    Bead(metal,origin+Up*4.73f,.19f,SunGold,10);
                    Pennant(origin+Up*4.54f,f.Right*side,1.95f,j>0?CoralSilk:Turquoise);
                }
                var facing=(-f.Tangent-f.Right*(side*.26f)).normalized;
                MooringLight(p-f.Right*side*.54f,facing,1);
            }
            for(int side=-1;side<=1;side+=2)
            {
                for(float s=start+.24f;s<end;s+=R(.39f,.79f))
                {
                    if (IslandRim(s)<.48f)continue;
                    var f=route.Evaluate(s);
                    float edge=RegattaWidth(s,side);
                    float x=(s>677?6.48f:4.29f)+R(.02f,.41f)+.39f*(1+Cos(.53f*s+side));
                    if(x>edge-.23f)continue;
                    var p=RegattaGround(f,s,x*side);
                    var look=(-f.Tangent-f.Right*side*.48f).normalized;
                    Color hue=Sin(.64f*s+side)>.18f ? CoralSilk : C(0x7947cc);
                    ShoreTufts(p,10,R(.21f,.54f),C(0x216f62),C(0xe7be6d));
                    if (R(0,1)<.56f+.21f*Sin(.89f*s-side))
                    {
                        CoastalBloom(p,look,R(.37f,.82f),R(.19f,.34f),hue,false);
                        CoastalBloom(p+f.Right*.32f*side+f.Tangent*.15f,look,R(.3f,.65f),R(.13f,.29f),SailIvory,false);
                    }
                    if(R(0,1)<.51f)
                    {
                        var lip=RegattaGround(f,s,side*edge);
                        var rock=Color.Lerp(C(0x745372),C(0xe79884),R(0,1));
                        Ellipsoid(cliffs,lip-Up*.39f,new Vector3(R(.29f,.95f),R(.48f,1.12f),R(.59f,1.29f)),rock,8,5);
                        var prev=lip;
                        int trail=random.Next(5,14);
                        for (int k=0;k<trail;k++)
                        {
                            var q=lip+side*f.Right*(.43f+.13f*Sin(k*2))+f.Tangent*(.17f*Cos(k)) -Up*((k+1)*.29f);
                            Rod(wood,prev,q,.018f,C(0x57713e),4);
                            Blade(prev,f.Tangent*(k%2==0?.23f:-.23f)-Up*.5f,f.Right*.147f,
                                C(0x4f5970),k%3==0?C(0xfdb3af):C(0xa486cc));
                            prev=q;
                        }
                    }
                }
                for(float s=start+R(2,7);s<end;s+=R(7.5f,11))
                {
                    if(IslandRim(s)<3.5f || System.Array.Exists(RaceGates,g=>Abs(g-s)<4.2f))continue;
                    float x=RegattaWidth(s,side)-1.21f;
                    var f=route.Evaluate(s);
                    if(x<(s>675?8.21f:6.42f))continue;
                    var point=RegattaGround(f,s,x*side);
                    if(R(0,1)<.27f)
                        MooringLight(point,-f.Tangent,.85f);
                    else
                        FloweringTree(point,R(2.76f,4.66f));
                }
            }

            // Each gap has a different leading craft. The narrow end of the
            // ship faces the approach at an angle so both sails remain legible.
            for(int i=0;i<RegattaLayout.Crossings.Length;i++)
            {
                var range=RegattaLayout.Crossings[i];
                float side=i%2==0?-1:1;
                float station=Lerp(range.x,range.y,.43f);
                if(station>=start && station<end)
                {
                    var f=route.Evaluate(station);
                    var bow=(-f.Tangent*.44f+f.Right*(side*.9f)).normalized;
                    Sailboat(f.Position+f.Right*(side*12.61f)+Up*(1.68f+Sin(station)*1.34f),
                        bow,10.36f,RacingFlags[(i*2)%RacingFlags.Length],true);
                    var q=f.Position-f.Right*side*16.8f+Up*1.8f;
                    Aerostat(q,4.22f,i);
                }
                float second=range.y-2.67f;
                if(second<start || second>=end)continue;
                var gust=route.Evaluate(second);
                Aerostat(gust.Position+gust.Right*(side*22.48f)+Up*R(4.5f,12.6f),R(2.76f,4.71f),i+2);
                Sailboat(gust.Position-gust.Right*(side*24.6f)+Up*R(3.36f,9),
                    (gust.Tangent-1.31f*gust.Right*side).normalized,R(5.3f,8.7f),PeachSilk,true);
                var top=gust.Position+gust.Right*(side*29.31f)-Up*1.76f;
                OutlyingRock(top,5.28f,C(0xad7395),C(0x68a587));
                FloweringTree(top,5.29f);
            }

            foreach(int site in new[]{-32,109,-175,204,-300,365,466,548,-566,659,-686,698,734,-745})
            {
                int s=Abs(site);
                if (s<start||s>=end)continue;
                var f=route.Evaluate(s);
                var offset=Sign(site);
                var foot=f.Position+f.Right*offset*(s==32?11.27f:R(17,29))+Up*R(3.5f,9.3f);
                if(s==32)foot-=Up*3.1f;
                Aerostat(foot,s==32?2.36f:R(2.62f,4.87f),s);
            }
        }

        void MooringLight(Vector3 p,Vector3 face,float size)
        {
            var axis=Vector3.Cross(Up,face);
            Turned(architecture,p-Up*.35f,size*.56f,.41f*size,.36f*size,SeaInk,12);
            Turned(metal,p+Up*.2f,size*2.51f,.134f*size,.089f*size,SunGold,12);
            var bulb=p+Up*2.65f*size;
            Turned(architecture,bulb-Up*size*.43f,.16f*size,.22f*size,.42f*size,Cassis,10);
            Ellipsoid(light,bulb,new Vector3(.28f,.42f,.28f)*size,C(0xffcb76),9,7);
            Turned(architecture,bulb+Up*size*.32f,.39f*size,.43f*size,.047f*size,CoralSilk,10);
            Halo(fx,bulb+face*.36f*size,axis,1.35f*size);
        }

        void VictoryArc(float s)
        {
            var f=route.Evaluate(s);
            var right=f.Right; var p=f.Position;
            var forward=f.Tangent; var color=RacingFlags[(int)(s*.19f)%RacingFlags.Length];
            Vector3 Arch(float t,float spread,float back=0)
                => p+forward*back+right*(Cos(PI*t)*(6.77f+spread))+Up*(7.62f+Sin(PI*t)*(5.37f+spread));
            for(int side=-1;side<=1;side+=2)
            {
                var post=p+right*(6.77f*side);
                Turned(cliffs,post-Up*.86f,1.56f,1.17f,.96f,C(0x875576));
                Turned(architecture,post+Up*.68f,6.99f,.64f,.47f,SeaInk,16);
                for(int j=0;j<5;j++)
                {
                    float y=.68f+1.66f*j;
                    Turned(metal,post+Up*y,.22f,.73f-j*.039f,.73f-j*.039f,SunGold,16);
                    Turned(architecture,post+Up*(y+.22f),.34f,.666f-j*.039f,.66f-j*.039f,color,16);
                }
                var head=post+Up*7.61f;
                Rod(wood,head,head+Up*4.86f,.112f,Teak,10);
                Bead(metal,head+Up*4.91f,.27f,SunGold);
                Pennant(head+Up*4.75f,right*side,3.54f,side>0?CoralSilk:AzureSilk);
                Bunting(head+Up*3.86f,p+Up*12.01f,.81f,8,1.03f,RacingFlags);
                Bunting(head+Up*.42f,post+forward*7.3f+Up*3.06f+side*right*.43f,.73f,7,.96f,RacingFlags);
                MooringLight(post+forward*7.3f+side*right*.43f,-f.Tangent,1.01f);
                for(int k=0;k<4;k++)
                {
                    var q=post-forward*.58f+Up*(2.18f+k*.46f);
                    var tip=q+right*.66f*(k%2==0?1:-1);
                    Panel(architecture,q-Up*.27f,q+Up*.27f,tip+Up*.66f,tip+Up*.28f,color,SunGold);
                }
                Halo(fx,head-forward*.55f,right,1.49f);
            }

            // Offset ribs and a gilt frame leave a clear view of the next
            // landfall underneath the compass rose.
            for(int j=0;j<3;j++)
            {
                float offset=(j-1)*.52f;
                var prev=Arch(0,offset);
                for(int k=1;k<=32;k++)
                {
                    float t=k/32f;
                    var current=Arch(t,offset);
                    Rod(j==1?architecture:metal,prev,current,j==1?.34f:.12f,j==1?Cassis:SunGold,9);
                    if (j==1&&k%2==0)
                        Rod(metal,Arch(t,-.6f),Arch(t,.6f),.091f,Copper,7);
                    prev=current;
                }
            }
            var hub=p+Up*12.81f-forward*.61f;
            Hoop(metal,hub,right,Up,1.54f,.146f,SunGold,32);
            Hoop(architecture,hub,right,Up,1.29f,.174f,Turquoise,32);
            for(int i=0;i<8;i++)
            {
                float a=i*Tau/8;
                var ray=right*Cos(a)+Up*Sin(a);
                var tip=hub+ray*1.97f;
                Rod(metal,hub,tip,.084f,SunGold);
                Ellipsoid(architecture,tip,Vector3.one*.13f,CoralSilk,7,4);
                var normal=Vector3.Cross(forward,ray);
                int n=metal.Vertex(hub+normal*.29f-forward*.14f,Copper);
                metal.Vertex(hub+ray*(i%2==0?1.64f:.96f),SunGold);
                metal.Vertex(hub-normal*.29f-forward*.14f,Copper);
                metal.Vertex(hub-forward*.41f,SunGold);
                metal.Tri(n,n+1,n+3);metal.Tri(n+1,n+2,n+3);
            }
            Ellipsoid(light,hub-forward*.43f,Vector3.one*.38f,C(0xffdf6d),14,8);
            Halo(fx,hub-forward*.83f,right,2.1f);
        }

        static readonly (float h,float r)[] Envelope={
            (0,.23f),(.13f,.29f),(.35f,.48f),(.56f,.71f),(.79f,.89f),
            (1.01f,.983f),(1.24f,1),(1.44f,.948f),(1.63f,.83f),
            (1.78f,.67f),(1.898f,.48f),(1.98f,.26f),(2.02f,.092f) };

        void Aerostat(Vector3 basket,float radius,int style)
        {
            Color main=RacingFlags[style%RacingFlags.Length];
            if (main==SailIvory) main=C(0x9b48bc);
            Color stripe=RacingFlags[(style+2)%RacingFlags.Length];
            Vector3 top=basket+Up*radius*.71f;
            int panels=14;
            float rotation=R(0,Tau);
            // Convex lobes, narrow sewn gores, alternating panels and a
            // zig-zag on the upper envelope instead of a printed balloon.
            for(int j=0;j<panels;j++)
            {
                var cloth=j%2==0?main:SailIvory;
                const int cols=5;
                for(int i=0;i<Envelope.Length;i++)
                {
                    var ring=Envelope[i];
                    for(int k=0;k<cols;k++)
                    {
                        float t=k/(cols-1f);
                        var ray=Radial(rotation+Tau*(j+t)/panels);
                        float ridge=Sin(t*PI);
                        float y=ring.h+((i==6||i==7)?(.11f*ridge-.047f):0);
                        var point=top+radius*(Up*y+ray*(ring.r*(.983f+.034f*ridge)));
                        var tint=i==0 || i==10 ? SunGold : i==6 || i==7 ? stripe : cloth;
                        int n=architecture.Vertex(point,tint*(.63f+.24f*ridge+.19f*ring.h));
                        if(i>0&&k>0) architecture.Quad(n-cols-1,n-1,n,n-cols);
                    }
                }
                var dir=Radial(rotation+j*Tau/panels);
                if (j%2==0)
                {
                    var foot=basket+dir*(radius*.16f)+Up*(radius*.19f);
                    Rod(wood,foot,top+dir*(radius*.235f),radius*.009f,Teak,5);
                    Rod(wood,top+dir*(radius*.235f),top+(Up*.56f+dir*.704f)*radius,radius*.008f,Copper,5);
                }
                var from=top+(dir*.708f+Up*.56f)*radius;
                var to=top+(Radial(rotation+(j+1)*Tau/panels)*.708f+Up*.56f)*radius;
                Tube(metal,from,(from+to)*.5f-Up*radius*.19f+dir*radius*.08f,to,.014f*radius,.015f*radius,
                    SunGold,SunGold,5,4);
                Bead(metal,from,radius*.027f,SunGold,7);
            }
            Turned(metal,top+Up*(radius*2.013f),radius*.035f,.101f*radius,.089f*radius,SunGold);
            Turned(architecture,top-Up*.036f*radius,.079f*radius,.249f*radius,.236f*radius,Cassis);
            Turned(wood,basket,.236f*radius,.16f*radius,.207f*radius,C(0xad5829),11);
            for(int i=0;i<4;i++)
                Turned(metal,basket+Up*(radius*i*.065f),radius*.019f,(.17f+.015f*i)*radius,
                    (.17f+.015f*i)*radius,i==3?SunGold:Teak,11);
            Ellipsoid(light,basket+Up*.37f*radius,new Vector3(.087f,.15f,.087f)*radius,C(0xff9a27),7,6);
            Halo(fx,basket+Up*.37f*radius,Radial(rotation),radius*.43f);
            Firelight(basket,Radial(rotation),radius*.55f);
        }

        void FloweringTree(Vector3 foot,float h)
        {
            // Keep the original draw counts for tree colour, limb size and
            // nine pairs of variations per limb. Reuse those samples
            // so that docks, balloons and the other trees keep their positions.
            var bark=C(0x633849);
            var hue=Color.Lerp(C(0xe03673),C(0xff778d),R(.04f,.67f));
            var shade=Color.Lerp(C(0x902759),hue,.25f);
            var sun=Color.Lerp(hue,C(0xffdfcc),.55f);
            var wind=Radial(foot.x);
            var start=foot-Up*.25f;
            var bend=foot+(Up*.44f-wind*.115f)*h;
            var top=foot+(Up*.93f+Radial(foot.z)*.08f)*h;
            Tube(wood,start,bend,top,.103f*h,.018f*h,bark,Teak,9,11,true);
            for (int i=0;i<4;i++)
            {
                var d=Radial(foot.x+i*PI*.5f);
                Tube(wood,Curve(start,bend,top,.22f),foot+d*h*.12f,foot+(d*.21f-Up*.12f)*h,
                    .058f*h,.015f,bark,Teak,3,5);
            }

            for(int i=0;i<7;i++)
            {
                float a=foot.z+i*2.4f;
                var dir=Radial(a);
                float height=i==0?.93f:R(.57f,.86f);
                float reach=i==0?.08f:R(.17f,.29f);
                var bud=foot+(dir*reach+Up*height)*h;
                float r=h*Min(R(.19f,.32f),.514f-reach);
                var joint=Curve(start,bend,top,.39f+.042f*i);
                var elbow=Vector3.Lerp(joint,bud,.56f)+h*(dir*.065f-Up*.125f);
                if (i!=0) Tube(wood,joint,elbow,bud,.046f*h,.012f*h,bark,Copper,5,7,true);

                // Three staggered, slightly drooping forks at each branch tip.
                for(int j=0;j<3;j++)
                {
                    var ray=Radial(a+j*2.39996f);
                    var tip=bud+r*(ray*.31f+Up*(.24f*j-.23f));
                    var fork=i==0?Curve(start,bend,top,.83f):Curve(joint,elbow,bud,.68f);
                    Tube(wood,fork,tip-Up*r*.32f,tip,.019f*h,.005f*h,bark,Teak,3,5);
                    var tint=Color.Lerp(hue,sun,.08f+.22f*j);
                    for(int k=0;k<9;k++)
                    {
                        float angle=foot.x+j+k*2.39996f;
                        var d=Radial(angle);
                        var side=Vector3.Cross(Up,d);
                        float lift=k%3==0?R(-.29f,.41f):.33f*Sin(angle-a);
                        float spread=k%3==0?R(.39f,.58f):.48f+.1f*Cos(angle+j);
                        var vector=(d*spread+Up*lift)*r;
                        var wing=side*(r*.266f);
                        var centre=tip+vector*.52f+Up*(r*.145f);
                        var bright=Color.Lerp(tint,sun,.47f+lift);
                        int n=foliage.Vertex(tip,shade);
                        foliage.Vertex(centre-wing,tint);
                        foliage.Vertex(centre+Up*r*.08f,bright);
                        foliage.Vertex(centre+wing,tint*.70f);
                        foliage.Vertex(tip+vector,bright);
                        foliage.Tri(n,n+1,n+2); foliage.Tri(n,n+2,n+3);
                        foliage.Tri(n+1,n+4,n+2); foliage.Tri(n+2,n+4,n+3);
                        Blade(tip,(d*.29f-side*.34f-Up*.24f)*r,wing*.66f,shade,tint);
                        if (k%3==0)
                            Blossom(centre+Up*r*.08f,d,side,r*.158f,tint);
                    }
                }
            }

            void Blossom(Vector3 p,Vector3 facing,Vector3 side,float radius,Color blush)
            {
                var normal=(facing+Up*.63f).normalized;
                var across=Vector3.Cross(normal,side);
                var petal=Color.Lerp(blush,SailIvory,.71f);
                int hub=foliage.Vertex(p,SunGold);
                for(int i=0;i<5;i++)
                {
                    float a=Tau*i/5;
                    var d=(side*Cos(a)+across*Sin(a))*radius;
                    var wing=Vector3.Cross(normal,d)*.43f;
                    var mid=p+d*.68f+normal*radius*.21f;
                    int n=foliage.Vertex(mid-wing,petal);
                    foliage.Vertex(p+d+normal*radius*.34f,SailIvory);
                    foliage.Vertex(mid+wing,petal);
                    foliage.Tri(hub,n,n+1); foliage.Tri(hub,n+1,n+2);
                }
            }
        }
    }
}
