using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    public sealed partial class SkyTrailImporter
    {
        static readonly float[] SnowTowers={42,-129,191,-262,375,483,-571,648};
        static readonly float[] SnowHouses={-34,62,-88,115,-162,-208,237,281,-311,344,-366,410,-443,471,-520,553,590,-621,-664};
        static readonly float[] SnowCarillons={26,182,363,562,667};
        // Signed route distances, kept clear of the skating guests and porches.
        static readonly float[] FestivalFirs={-19,39,-72,99,143,-173,211,-228,253,301,-332,373,
            -395,437,-466,514,534,-588,612,-652,678,-708};
        static readonly Color[] GarlandTints={C(0xff4856),C(0xffda60),C(0x43fada),C(0xff8664),C(0xa6caff)};
        static readonly (float start,float end)[] SnowLakes={
            (2,36),(177,216),(357,392),(550,583) };
        static readonly Color SnowBlue=C(0x466799), SnowShade=C(0x799acf), SnowIce=C(0x9beaff),
            SnowWhite=C(0xf3fbff), SnowGold=C(0xffbe54), SnowFire=C(0xffec9e), SnowOak=C(0x683640),
            SnowRed=C(0xc04134), SnowNeedle=C(0x154552), SnowTeal=C(0x197777);

        partial void SnowSector(float start,float end)
        {
            foreach (var lake in SnowLakes)
                if (lake.start>=start && lake.start<end) SnowLake(lake.start,lake.end);
            foreach (float s in SnowTowers)
                if (Abs(s)>=start && Abs(s)<end) SnowBelfry(Abs(s),(int)Sign(s));
            foreach (float s in SnowHouses)
                if (Abs(s)>=start && Abs(s)<end) SnowCottage(Abs(s),(int)Sign(s));
            foreach (float s in SnowCarillons)
                if (s>=start && s<end) SnowBells(s);

            for (int side=-1;side<=1;side+=2)
            {
                for (float s=start+R(1,3.8f);s<end;s+=R(2.35f,4.7f))
                {
                    bool building=System.Array.Exists(SnowHouses,q=>Sign(q)==side && Abs(Abs(q)-s)<5.4f) ||
                        System.Array.Exists(SnowTowers,q=>Sign(q)==side && Abs(Abs(q)-s)<4.4f) ||
                        System.Array.Exists(SnowCarillons,q=>Abs(q-s)<2.79f);
                    float x=building||s<27||s>676 ? R(11.9f,13.3f) : R(7.5f,12.76f);
                    float h=R(5.2f,13.4f);
                    if (s<28) h*=.86f;
                    SnowFir(SkyGround(s,side*x),h);
                    if (s<662 && R(0,1)<.47f)
                        SnowFir(SkyGround(s+1.11f,side*(x-1.42f)),h*.42f);
                }
                for (float s=start+R(.41f,1.46f);s<end;s+=R(1.07f,2.38f))
                {
                    float x=side*R(4.87f,6.83f);
                    if (s>=676) x+=side*2.35f;
                    var foot=SkyGround(s,x);
                    float size=R(.35f,1.05f);
                    SnowDrift(s,x,size);
                    if (R(0,1)<.31f)
                        SnowCrystal(foot,size);
                    else
                    {
                        for (int i=0;i<5;i++)
                        {
                            var ray=Radial(i*2.39996f+s);
                            var tip=foot+(ray*.68f+Up*.75f)*size;
                            Rod(wood,foot,tip,.027f,C(0x86454c),4);
                            Blade(tip-ray*.18f,ray*.41f+Up*.21f,Vector3.Cross(Up,ray)*.11f,SnowNeedle,SnowTeal);
                            if (i%2==0) Bead(foliage,tip,.096f,C(0xfc4853),5);
                        }
                    }
                }
            }

            // Both layers pass through camera height and settle at the road.
            // Positions are world-space, so the courier travels through them.
            for (int i=0;i<444;i++)
            {
                var f=route.Evaluate(R(start,end));
                bool crystal=i%5==1;
                var p=f.Position+f.Right*R(-11,11)+Up*R(8.7f,12.9f);
                SkySpark(p,crystal?.71f:.64f,crystal?R(.095f,.156f):R(.038f,.092f),R(0,1));
            }
            foreach (float station in FestivalFirs)
                if (Abs(station)>=start && Abs(station)<end) HolidayTree(Abs(station),(int)Sign(station));
            if (start%96==0) SnowAurora(start+30);
        }

        void HolidayTree(float station,int side)
        {
            var f=route.Evaluate(station);
            float lane=side*(station>=675?7.95f:6.43f);
            var front=(-f.Tangent-.57f*side*f.Right).normalized;
            Vector3 right=Vector3.Cross(Up,front).normalized;
            SnowFir(SkyGround(station,lane),R(5.3f,6.65f),right);
            void Gift(float offset,float edge,float h,Color paper,Color ribbon)
            {
                var basePoint=SkyGround(station+offset,lane-side*edge)-Up*.09f;
                var x=right*h;
                var z=front*h;
                var y=Up*h;
                var lid=basePoint+1.6f*y;
                SkyBox(architecture,basePoint+.75f*y,x,.75f*y,z,paper);
                SkyBox(architecture,lid,1.08f*x,.18f*y,1.08f*z,paper*1.12f);
                SkyBox(metal,basePoint+.9f*y,.16f*x,.91f*y,1.092f*z,ribbon);
                SkyBox(metal,basePoint+.9f*y,1.092f*x,.91f*y,.15f*z,ribbon);
                var knot=lid+.28f*y;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var end=knot+.56f*sign*x+.34f*y;
                    Tube(metal,knot,end+.28f*y,end,h*.085f,h*.104f,ribbon,SnowFire,7,5);
                    Tube(metal,end,end-.44f*y,knot,h*.104f,h*.085f,SnowFire,ribbon,6,5);
                }
                Bead(metal,knot,h*.21f,ribbon,9);
            }
            Gift(-1.26f,.58f,.48f,C(0xcf1935),SnowGold);
            Gift(-1.44f,1.58f,.32f,C(0x0b9692),SnowFire);
            if(station%3!=0) Gift(-.54f,1.42f,.36f,C(0xf79a34),SnowRed);
        }

        // Wind rounds the crest and stretches the lee side down the slope.
        // The entire lower rim follows the real bank, so large mounds merge
        // into one another without exposing a polygonal plinth underneath.
        void SnowDrift(float s,float x,float size)
        {
            const int count=14, rows=6;
            float phase=x+s*.76f;
            float drift=1.38f+.52f*Cos(phase);
            float height=size*(.43f+.089f*Sin(phase));
            for (int i=0;i<rows;i++)
            {
                float t=i/(float)rows;
                float r=Cos(t*PI*.5f);
                int ring=grass.vertices.Count;
                for (int j=0;j<count;j++)
                {
                    float a=Tau*j/count;
                    float roll=.54f*Cos(3*a+phase)+.36f*Sin(4*a+phase);
                    float w=r*size*(.92f+.12f*roll);
                    float along=s+w*Sin(a)*drift-size*t*.27f;
                    float across=x+w*Cos(a);
                    var p=SkyGround(along,across);
                    p.y+=height*Sin(t*PI*.5f)*(1+.18f*roll*r)-(i==0?.14f:0);
                    var tone=Color.Lerp(SnowShade,SnowWhite,.28f+.77f*t+.13f*roll);
                    int k=grass.Vertex(p,tone);
                    if (i==0) continue;
                    int next=ring+(j+1)%count;
                    grass.Quad(k-count,k,next,next-count);
                }
            }
            int cap=grass.Vertex(SkyGround(s-.27f*size,x)+Up*height,SnowWhite);
            for (int j=0;j<count;j++)
                grass.Tri(cap,cap-count+(j+1)%count,cap-count+j);
        }

        // Shared vertices across the curved shoulder, a rolled nose and
        // a cool shaded lip over the ends of the spruce needles.
        void SnowMantle(Vector3 joint,Vector3 tip,Vector3 side,float width,float rise,float load)
        {
            var start=joint+Up*(rise*.97f);
            var end=Vector3.Lerp(joint,tip,.93f)+Up*(rise*.074f);
            int hub=grass.Vertex(start,SnowWhite);
            const int columns=5;
            for (int i=1;i<=3;i++)
            {
                float t=i==1?.34f:i==2?.69f:.91f;
                float span=width*(i==1?.64f:i==2?.91f:.49f);
                float lift=rise*(.13f+.27f*load)*Sin(t*PI);
                var middle=Vector3.Lerp(start,end,t)+side*(span*.34f*load);
                for (int k=0;k<columns;k++)
                {
                    float a=(k*.25f-.5f)*PI;
                    float roll=Cos(a);
                    var p=middle+side*(Sin(a)*span)+Up*(lift*(roll+roll*.41f-.21f));
                    var tint=Color.Lerp(SnowShade,SnowWhite,.18f+.77f*roll+.09f*load);
                    int n=grass.Vertex(p,tint);
                    if (k==0) continue;
                    if (i==1) grass.Tri(hub,n-1,n);
                    else grass.Quad(n-columns-1,n-1,n,n-columns);
                }
            }
            int toe=grass.Vertex(end,Color.Lerp(SnowShade,SnowWhite,.36f+load));
            for (int k=0;k<columns-1;k++) grass.Tri(toe-columns+k,toe,toe-columns+k+1);
        }

        void SnowFir(Vector3 foot,float height,Vector3 ornamentAxis=default)
        {
            float turn=R(0,Tau);
            var tilt=Radial(turn)*R(.02f,.106f)*height;
            float radius=Min(height*R(.25f,.36f),3.18f);
            var trunk=foot-Up*.56f;
            Tube(barkMesh,trunk,foot+Up*(.57f*height),foot+Up*height+tilt,
                height*.061f,height*.009f,SnowOak,SnowBlue,7,10,true);
            var dark=Color.Lerp(SnowNeedle,C(0x173459),R(0,1));
            var green=Color.Lerp(SnowTeal,C(0x357ac0),R(.06f,.69f));
            int tiers=height>7?7:5;
            bool decorated=ornamentAxis!=Vector3.zero;
            if (decorated)
                StarJewel(foot+tilt+Up*(height*1.107f),ornamentAxis,.49f);
            for (int i=0;i<tiers;i++)
            {
                float t=i/(tiers-1f);
                var joint=foot+Up*(height*(.26f+.71f*t))+tilt*t*t;
                int count=12-i;
                float r=radius*(1-.79f*t);
                float rise=height*(.125f-.052f*t);
                float phase=turn+i*2.39996f;
                Vector3 first=default, previous=default;
                for (int k=0;k<count;k++)
                {
                    float a=phase+Tau*k/count+R(-.12f,.12f);
                    var ray=Radial(a);
                    var across=Vector3.Cross(Up,ray);
                    float reach=r*R(.83f,1.14f);
                    float drop=height*R(.087f,.163f);
                    var tip=joint+ray*reach-Up*drop;
                    var mid=Vector3.Lerp(joint,tip,.69f)+Up*(rise*.06f);
                    var branch=Color.Lerp(dark,green,R(.1f,.88f));
                    float half=reach*(PI/count)*1.32f;
                    int root=foliage.Vertex(joint+Up*rise*.7f,dark);
                    foliage.Vertex(mid-across*half,branch);
                    foliage.Vertex(mid+Up*rise*.05f,green);
                    foliage.Vertex(mid+across*half,branch);
                    foliage.Vertex(tip,green);
                    foliage.Tri(root,root+1,root+2); foliage.Tri(root,root+2,root+3);
                    foliage.Tri(root+1,root+4,root+2); foliage.Tri(root+2,root+4,root+3);
                    SnowMantle(joint,tip,across,half,rise,R(.07f,.45f));
                    if (decorated && i<tiers-1)
                    {
                        var hook=tip+ray*.035f;
                        if(k==0) first=hook;
                        else Garland(previous,hook,i+k);
                        if(k==count-1) Garland(hook,first,i);
                        previous=hook;
                        if ((i+k)%3==0)
                        {
                            var cap=hook-Up*.16f;
                            Rod(metal,hook,cap,.023f,SnowGold,5);
                            Rod(metal,cap,cap-Up*.08f,.06f,SnowGold);
                            var jewel=cap-Up*.18f;
                            Ellipsoid(metal,jewel,new Vector3(.139f,.155f,.139f),
                                (i+k)%2==0?C(0xf32032):SnowGold,10,7);
                            Bead(light,jewel+ray*.107f+Up*.07f,.032f,SnowFire,5);
                        }
                    }
                    if (i<4 && k%2==0)
                    {
                        if (height>8)
                            Tube(barkMesh,joint,mid-Up*rise*.12f,Vector3.Lerp(mid,tip,.82f),
                                .083f,.024f,SnowOak,dark,2,4);
                        for (int j=-1;j<=1;j+=2)
                            Blade(mid,ray*reach*.27f+across*(j*half*.92f)-Up*drop*.51f,
                                (across*.42f-ray*j)*half*.19f,dark,green);
                    }
                }
            }
        }

        void Garland(Vector3 a,Vector3 b,int index)
        {
            // Thread each short catenary between actual branch tips.
            var centre=(a+b)*.5f-Up*Mathf.Min(.265f,(a-b).magnitude*.24f);
            var bulb=(a+b)*.25f+centre*.5f-Up*.042f;
            Tube(wood,a,centre,b,.02f,.02f,SnowNeedle,SnowTeal,4,4);
            Bead(light,bulb,.092f,GarlandTints[index%GarlandTints.Length],7);
            SkySpark(bulb,index%3==2?.21f:.33f,.46f,bulb.y*.31f);
        }

        void SnowCrystal(Vector3 p,float height)
        {
            for (int i=0;i<4;i++)
            {
                var ray=Radial(i*2.39996f+p.x);
                var axis=(Up+ray*R(.09f,.48f)).normalized;
                var start=p+ray*.23f*height;
                var tip=start+axis*height*R(.67f,1.74f);
                SnowPrism(start,tip,height*.154f,i*1.76f);
            }
            SkySpark(p+Up*height,.19f,.86f,p.x);
        }

        void SnowPrism(Vector3 start,Vector3 end,float radius,float phase)
        {
            var axis=(end-start).normalized;
            var right=Vector3.Cross(axis,Vector3.forward).normalized;
            var forward=Vector3.Cross(right,axis);
            var apex=end+(axis*2.08f+forward*.24f)*radius;
            for (int i=0;i<6;i++)
            {
                Vector3 Ray(int j)
                {
                    float angle=phase+Tau*j/6;
                    return (right*Cos(angle)+forward*Sin(angle))*radius;
                }
                var a=Ray(i);
                var b=Ray((i+1)%6);
                var shoulder=end-axis*radius*.26f;
                var tint=Color.Lerp(SnowIce,SnowWhite,.51f+.45f*Sin(phase+i*1.6f));
                // Split normal islands where adjacent faces meet. The UV
                // gradient controls the internal reflections of each facet.
                int k=snowPrisms.Vertex(start+a,SnowBlue,0,0);
                snowPrisms.Vertex(shoulder+a,tint,0,.79f);
                snowPrisms.Vertex(shoulder+b,tint,1,.79f);
                snowPrisms.Vertex(start+b,SnowBlue,1,0);
                snowPrisms.Quad(k,k+1,k+2,k+3);
                k=snowPrisms.Vertex(shoulder+a,tint,0,.79f);
                snowPrisms.Vertex(end+a*.87f,SnowWhite,0,.85f);
                snowPrisms.Vertex(end+b*.87f,SnowWhite,1,.85f);
                snowPrisms.Vertex(shoulder+b,tint,1,.79f);
                snowPrisms.Quad(k,k+1,k+2,k+3);
                k=snowPrisms.Vertex(end+a*.87f,tint,0,.85f);
                snowPrisms.Vertex(apex,SnowWhite,.5f,1);
                snowPrisms.Vertex(end+b*.87f,tint,1,.85f);
                snowPrisms.Tri(k,k+1,k+2);
            }
        }

        void SnowLake(float start,float end)
        {
            const int columns=29;
            float mid=(start+end)*.5f;
            for (float s=start;s<=end;s+=.5f)
            {
                float t=(s-mid)/(mid-start);
                float width=.08f+6.85f*Sqrt(Max(0,1-t*t))*(.95f+.086f*Sin(.64f*s));
                var frame=route.Evaluate(s);
                for (int i=0;i<columns;i++)
                {
                    float u=2f*i/(columns-1)-1;
                    float x=width*u;
                    var p=frame.Position+frame.Right*x+Up*.029f;
                    float edge=Ease(.25f,1,Abs(u))+.66f*Ease(.67f,1,Abs(t));
                    var tint=Color.Lerp(C(0x568ec5),C(0xe1ffff),edge);
                    int n=water.Vertex(p,tint,x,s);
                    if (s>start && i>0) water.Quad(n-columns-1,n-1,n,n-columns);
                }
            }
        }

        void SnowAurora(float station)
        {
            // The curtain turns with the next vista. UVs retain a continuous
            // phase across all folds while the light travels along them.
            var f=route.Evaluate(Min(length,station));
            for (int j=0;j<2;j++)
            for (int i=0;i<=58;i++)
            {
                float t=i/58f;
                float wave=Sin(t*Tau*2+station*.03f+j);
                var p=f.Position+f.Right*Lerp(-62,62,t)+f.Tangent*(23+j*7+wave*8)+Up*(11+j*5+wave*2.1f);
                var payload=new Color(.83f,.2f+.61f*j,Repeat(station*.043f,1),1);
                int n=fx.Vertex(p,payload,t,0);
                fx.Vertex(p+Up*(17+wave*3)+f.Tangent*2.3f,payload,t,1);
                if (i>0) fx.Quad(n-2,n-1,n+1,n);
            }
        }

        void SnowCottage(float s,int side)
        {
            SnowPost(s-12,side);
            var f=route.Evaluate(s);
            var front=(-f.Tangent*.72f-f.Right*side).normalized;
            var right=Vector3.Cross(Up,front);
            float scale=R(.86f,1.13f);
            var origin=SkyGround(s,side*10.4f)-Up*.63f;
            Vector3 P(float x,float y,float z)=>origin+(x*right+y*Up+z*front)*scale;
            void Plank(Batch batch,float x,float y,float z,float w,float h,float d,Color c) =>
                SkyBox(batch,P(x,y,z),right*(w*scale),Up*(h*scale),front*(d*scale),c);
            var warm=R(0,1)<.57f?C(0xa8463c):C(0x227e8c);
            var roof=Color.Lerp(SnowBlue,SnowNeedle,.51f);
            Plank(architecture,0,1.74f,0,2.73f,2.35f,2.14f,warm);
            Plank(wood,0,.49f,0,2.91f,.28f,2.29f,SnowOak);
            for(int j=0;j<3;j++)
            {
                Plank(wood,0,.42f-j*.15f,2.58f+j*.29f,.92f+j*.22f,.13f,.24f,SnowOak);
                Plank(grass,0,.56f-j*.15f,2.58f+j*.29f,.92f+j*.22f,.04f,.25f,SnowWhite);
            }
            for (int i=0;i<11;i++)
            {
                float y=1+i*.28f;
                Plank(wood,0,y,2.16f,2.82f,.044f,.054f,Color.Lerp(warm,SnowOak,.38f));
                for(int sign=-1;sign<=1;sign+=2)
                    Plank(wood,sign*2.74f,y,0,.039f,.034f,2.18f,Color.Lerp(warm,SnowOak,.42f));
            }
            for (int sidePanel=-1;sidePanel<=1;sidePanel+=2)
            {
                Plank(wood,2.69f*sidePanel,2.21f,2.08f,.18f,1.91f,.19f,SnowOak);
                var along=(right*sidePanel*.73f-Up*.68f).normalized;
                var normal=(right*sidePanel*.68f+Up*.73f).normalized;
                SkyBox(wood,P(sidePanel*1.61f,5.23f,0),along*scale*2.34f,normal*scale*.23f,front*scale*2.61f,roof);
                SkyBox(grass,P(sidePanel*1.61f,5.23f,0)+normal*.33f*scale,
                    along*scale*2.34f,normal*scale*.19f,front*scale*2.76f,SnowWhite);
                var ridge=P(sidePanel*.08f,7.14f,2.71f);
                var eave=P(sidePanel*3.47f,3.98f,2.71f);
                var pillow=(ridge+eave)*.5f+front*.13f*scale+normal*.05f;
                Tube(grass,ridge,pillow,eave,.31f*scale,.19f*scale,SnowWhite,SnowShade,14,12);
                Ellipsoid(grass,eave,new Vector3(.23f,.23f,.24f)*scale,SnowWhite,10,5);
                var edge=P(sidePanel*3.49f,3.94f,0);
                Tube(grass,edge-front*2.69f*scale,edge+normal*.29f*scale,edge+front*2.69f*scale,
                    .2f*scale,.24f*scale,SnowShade,SnowWhite,12,10);
                var peak=P(sidePanel*.08f,6.69f,2.66f);
                Rod(wood,peak,P(sidePanel*3.19f,3.76f,2.66f),.11f*scale,SnowOak,8);
                Rod(metal,peak+front*.12f*scale,P(sidePanel*3.19f,3.76f,2.78f),.04f*scale,SnowGold,6);
                for (int k=0;k<6;k++)
                {
                    var q=P(sidePanel*(.47f+.47f*k),6.16f-.439f*k,2.77f);
                    Bead(light,q,.063f*scale,k%2==0?SnowGold:SnowIce,6);
                    SkySpark(q,.32f,.39f,s*.12f+k*.11f);
                }
            }
            Rod(grass,P(0,7.14f,-2.75f),P(0,7.14f,2.75f),.32f*scale,SnowWhite,12);
            Bead(grass,P(0,7.14f,2.74f),.322f*scale,SnowWhite,12);
            // Timber gables and a round, glowing attic window.
            for (int i=0;i<11;i++)
                Plank(wood,0,4.17f+i*.245f,0,2.8f-.253f*i,.128f,2.19f,Color.Lerp(SnowOak,warm,.6f));
            SkyTier(wood,P(0,5.27f,2.14f),P(0,5.27f,2.63f),.76f*scale,.64f*scale,SnowOak,SnowRed,18);
            SkyTier(wood,P(0,5.27f,2.63f),P(0,5.27f,2.66f),.64f*scale,.45f*scale,SnowRed,SnowOak,18);
            SkyTier(light,P(0,5.27f,2.66f),P(0,5.27f,2.96f),.48f*scale,.01f,SnowGold,SnowFire,18);
            SkySpark(P(0,5.27f,3.04f),.32f,1.66f,s);
            Plank(wood,0,5.26f,2.98f,.045f,.51f,.043f,SnowOak);
            Plank(wood,0,5.26f,2.98f,.53f,.044f,.043f,SnowOak);
            Plank(wood,0,1.81f,2.25f,.67f,1.31f,.1f,SnowOak);
            Plank(architecture,0,1.71f,2.36f,.51f,1.13f,.04f,roof);
            Plank(light,0,2.29f,2.43f,.31f,.28f,.044f,SnowGold);
            Plank(wood,0,2.29f,2.50f,.023f,.29f,.018f,SnowOak);
            Plank(wood,0,2.29f,2.50f,.32f,.023f,.018f,SnowOak);
            Plank(wood,0,1.29f,2.415f,.384f,.47f,.023f,SnowOak);
            Plank(architecture,0,1.29f,2.45f,.317f,.399f,.02f,roof);
            Bead(metal,P(.36f,1.72f,2.53f),.081f*scale,SnowGold,7);
            Plank(wood,0,3.19f,2.53f,.84f,.07f,.39f,SnowOak);
            Ellipsoid(grass,P(0,3.27f,2.58f),new Vector3(.92f,.16f,.48f)*scale,SnowWhite,13,6);
            for (int j=-1;j<=1;j+=2)
            {
                float x=j*1.68f;
                Plank(wood,x,2.47f,2.24f,.72f,.89f,.13f,SnowOak);
                Plank(light,x,2.47f,2.41f,.59f,.73f,.071f,SnowFire);
                Plank(wood,x,2.47f,2.52f,.053f,.79f,.04f,SnowOak);
                Plank(wood,x,2.47f,2.52f,.62f,.055f,.04f,SnowOak);
                Plank(wood,x,1.58f,2.39f,.81f,.113f,.27f,SnowOak);
                Ellipsoid(grass,P(x,1.69f,2.57f),new Vector3(.84f,.14f,.29f)*scale,SnowWhite,13,6);
                for(int k=-1;k<=1;k+=2)
                {
                    Plank(architecture,x+.69f*k,2.48f,2.43f,.05f,.91f,.07f,SnowWhite);
                    Plank(wood,x,2.47f+k*.82f,2.43f,.73f,.071f,.082f,SnowOak);
                    Plank(wood,2.83f*j,2.36f,k*.94f,.065f,.83f,.62f,SnowOak);
                    Plank(light,2.92f*j,2.36f,k*.94f,.025f,.71f,.49f,SnowFire);
                    Plank(wood,2.97f*j,2.36f,k*.94f,.027f,.74f,.042f,SnowOak);
                    Plank(wood,2.97f*j,2.36f,k*.94f,.027f,.04f,.53f,SnowOak);
                }
                SkySpark(P(x,2.56f,2.69f),.32f,2.16f,s);
                for (int i=0;i<6;i++)
                {
                    var ice=P(j*(.58f+.4f*i),6.36f-.37f*i,2.76f);
                    SkyTier(snowPrisms,ice,ice-Up*R(.22f,.69f),.09f,.012f,SnowWhite,SnowIce,6);
                }
            }
            Plank(architecture,1.72f,6.15f,-.79f,.42f,1.36f,.45f,SnowRed);
            Plank(wood,1.72f,7.53f,-.79f,.52f,.15f,.56f,SnowOak);
            for(int layer=0;layer<5;layer++)
                Plank(wood,1.72f,6.11f+layer*.28f,-.79f,.43f,.025f,.47f,SnowOak);
            Ellipsoid(grass,P(1.72f,7.72f,-.79f),new Vector3(.77f,.23f,.71f)*scale,SnowWhite,14,7);
            for (int j=0;j<5;j++) SkySpark(P(1.72f,7.93f,-.79f),.96f,1.16f,j*.2f);
        }

        // An iron hood and a little drift over a warm faceted lantern. These
        // mark each cottage approach, including the first frozen lake.
        void SnowPost(float s,int side)
        {
            var p=SkyGround(s,side*4.98f);
            void Tier(Batch b,float y0,float w0,float y1,float w1,Color dark,Color sun)
                =>SkyTier(b,p+Up*y0,p+Up*y1,w0,w1,dark,sun,8);
            Tier(wood,-.19f,.31f,.33f,.27f,SnowOak,SnowRed);
            Tier(wood,.32f,.162f,1.55f,.114f,SnowOak,SnowRed);
            Tier(metal,1.45f,.17f,1.61f,.33f,SnowBlue,SnowGold);
            Tier(light,1.6f,.28f,2.16f,.37f,SnowGold,SnowFire);
            for (int j=0;j<8;j+=2)
            {
                var ray=Radial(Tau*j/8f);
                Rod(wood,p+Up*1.6f+ray*.29f,p+Up*2.16f+ray*.38f,.035f,SnowOak,5);
            }
            Tier(metal,2.14f,.45f,2.25f,.46f,SnowBlue,SnowOak);
            Tier(architecture,2.22f,.48f,2.64f,.071f,SnowShade,SnowWhite);
            Ellipsoid(architecture,p+Up*2.38f,new Vector3(.45f,.18f,.45f),SnowWhite,11,5);
            Bead(metal,p+Up*2.65f,.093f,SnowGold);
            SkySpark(p+Up*1.9f-route.Evaluate(s).Tangent*.39f,.32f,1.76f,s);
            SnowDrift(s,side*4.98f,.77f);
        }

        void SnowBell(Vector3 point,float size)
        {
            void Band(float low,float r0,float high,float r1,Color a,Color b)
                =>SkyTier(metal,point+Up*(low*size),point+Up*(high*size),r0*size,r1*size,a,b,18);
            var gold=C(0xd67a29);
            Band(0,1,.12f,1.04f,gold,SnowFire);
            Band(.12f,1.04f,.37f,.78f,SnowGold,gold);
            Band(.37f,.78f,.98f,.58f,gold,SnowGold);
            Band(.19f,.99f,.24f,.94f,SnowFire,SnowGold);
            Band(.82f,.67f,.89f,.65f,SnowGold,SnowFire);
            Band(.98f,.62f,1.09f,.62f,SnowFire,gold);
            Band(1.09f,.58f,1.44f,.14f,gold,SnowGold);
            Rod(metal,point-Up*size*.14f,point+Up*size*1.63f,.056f*size,SnowGold);
            Bead(metal,point-Up*size*.14f,.22f*size,SnowGold);
            Bead(light,point+Up*size*1.48f,.19f*size,SnowFire);
            SkySpark(point,.32f,size*1.37f,point.x);
        }

        void SnowBelfry(float s,int side)
        {
            var p=SkyGround(s,9.17f*side)-Up*.9f;
            float size=R(.9f,1.14f);
            Vector3 At(float y)=>p+Up*(size*y);
            void Ring(Batch mesh,float h,float r,float y,float a,Color c0,Color c1,int sides=8)
                =>SkyTier(mesh,At(h),At(y),size*r,size*a,c0,c1,sides);
            Ring(cliffs,-1.7f,3.47f,1.27f,3.08f,SnowBlue,SnowShade);
            Ring(architecture,1.21f,3.13f,7.23f,2.38f,SnowShade,SnowWhite);
            Ring(wood,2.04f,3.17f,2.33f,3.13f,SnowOak,SnowRed);
            Ring(wood,6.54f,2.58f,7.22f,3.29f,SnowOak,SnowRed);
            Ring(architecture,7.21f,3.32f,7.57f,2.85f,SnowBlue,SnowWhite);
            Ring(wood,7.57f,2.86f,7.59f,.015f,SnowOak,SnowRed);
            for (int j=0;j<8;j++)
            {
                var d=Radial(j*Tau/8);
                var edge=Vector3.Cross(Up,d);
                var centre=At(4.44f)+d*(2.76f*size);
                var vertical=Up-d*.126f;
                SkyBox(wood,centre,edge*.49f*size,vertical*1.39f*size,d*.22f*size,SnowOak);
                SkyBox(light,centre+d*.22f*size,edge*.34f*size,vertical*1.18f*size,d*.069f*size,SnowGold);
                SkyBox(wood,centre+d*.31f*size,edge*.37f*size,vertical*.049f*size,d*.04f*size,SnowOak);
                SkyBox(wood,centre+d*.31f*size,edge*.041f*size,vertical*1.19f*size,d*.04f*size,SnowOak);
                SkyBox(wood,centre-vertical*1.44f*size+d*.19f*size,edge*.61f*size,
                    Up*.08f*size,d*.32f*size,SnowRed);
                Ellipsoid(grass,centre-vertical*1.36f*size+d*.31f*size,
                    new Vector3(.56f,.13f,.46f)*size,SnowWhite,10,5);
                var lintel=centre+vertical*1.39f*size+d*.16f*size;
                var crown=lintel+Up*.46f*size;
                Rod(wood,lintel-edge*.54f*size,crown,.1f*size,SnowRed,7);
                Rod(wood,lintel+edge*.54f*size,crown,.1f*size,SnowRed,7);
                Bead(metal,crown,.13f*size,SnowGold,7);
                SkySpark(centre+d*.42f,.31f,1.56f,s);
                var face=At(7.5f)+d*size*2.35f;
                Rod(wood,face,face+Up*size*3.93f,.216f*size,SnowRed,8);
                var next=At(7.5f)+Radial(Tau*(j+1)/8)*size*2.35f;
                var bar=Up*size*3.27f;
                Rod(wood,face+bar,next+bar,.092f*size,SnowOak);
                Tube(wood,face+Up*size*2.6f,(face+next)*.5f+Up*size*3.98f,
                    next+Up*size*2.6f,.093f*size,.093f*size,SnowRed,SnowOak,8,6);
                Rod(metal,face+Up*size*2.53f,face+Up*size*2.71f,.253f*size,SnowGold,10);
                Rod(metal,face+Up*size*.61f,face+Up*size*.73f,.251f*size,SnowGold,10);
                Bead(metal,face+Up*size*.43f,.31f*size,SnowGold);
            }
            SnowBell(At(8.43f),size*1.49f);
            Rod(metal,At(10.43f),At(11.62f),.096f*size,SnowGold);
            Ring(wood,11.31f,.012f,11.34f,3.59f,SnowOak,SnowRed);
            Ring(wood,11.33f,3.59f,11.57f,3.71f,SnowOak,SnowRed);
            Ring(grass,11.55f,3.77f,12.05f,2.95f,SnowShade,SnowWhite,24);
            Ring(grass,12.05f,2.95f,14.74f,1.04f,SnowWhite,SnowIce,24);
            for(int i=0;i<16;i++)
            {
                var d=Radial(i*Tau/16);
                Rod(metal,At(12.05f)+d*2.96f*size,At(14.74f)+d*1.04f*size,.039f*size,SnowGold,5);
                var lip=At(11.62f)+d*3.58f*size;
                SkyTier(snowPrisms,lip,lip-Up*(.27f+.15f*Sin(7*i)+.38f)*size,.12f*size,.013f,SnowWhite,SnowIce,6);
            }
            Ring(architecture,14.74f,1.04f,16.9f,.082f,SnowBlue,SnowTeal);
            Bead(metal,At(16.95f),size*.37f,SnowGold);
            StarJewel(At(17.91f),route.Evaluate(s).Right,.72f*size);
        }

        void SnowBells(float s)
        {
            var f=route.Evaluate(s);
            var crest=f.Position+Up*14.77f;
            for (int j=-1;j<=1;j+=2)
            {
                var p=f.Position+f.Right*(j*7.84f);
                Rod(wood,p-Up*1.45f,p+Up*15.25f,.53f,SnowOak,10);
                for (int i=0;i<5;i++)
                {
                    var q=p+Up*(2.6f+2.86f*i);
                    Rod(metal,q,q+Up*.27f,.633f,SnowGold,10);
                }
                Bead(architecture,p+Up*15.28f,.8f,SnowWhite);
                // Holly wreaths and snow-capped lanterns face the approach.
                var wreath=p+Up*4.8f-f.Tangent*.72f;
                for (int k=0;k<15;k++)
                {
                    float a=Tau*k/15;
                    var ray=f.Right*Cos(a)+Up*Sin(a);
                    var q=wreath+ray*.88f;
                    var branch=ray*.47f+Vector3.Cross(ray,f.Tangent)*.54f;
                    Blade(q,branch,ray*.22f,SnowNeedle,SnowTeal);
                    Bead(foliage,q,.27f,k%2==0?SnowNeedle:SnowTeal,6);
                    if (k%3==0) Bead(foliage,q-f.Tangent*.24f,.145f,C(0xee344a),6);
                }
                Bead(light,wreath,.35f,SnowGold);
                SkySpark(wreath-f.Tangent*.24f,.32f,1.56f,s);
            }
            Vector3 Cable(float t)=>crest+f.Right*(7.84f*t)-Up*(2.25f*(1-t*t));
            for (int j=-12;j<=12;j++)
            {
                var p=Cable(j/12f);
                if (j>-12) Rod(wood,Cable((j-1)/12f),p,.081f,SnowOak);
                if (j%4==0)
                {
                    float scale=j==0?.97f:.52f;
                    var q=p-Up*(.43f+1.54f*scale);
                    SnowBell(q,scale);
                    Rod(metal,p,q+Up*1.45f*scale,.047f,SnowGold);
                }
                else
                {
                    Bead(light,p,.109f,j%2==0?SnowIce:SnowGold);
                    SkySpark(p,j%2==0?.2f:.3f,.6f,j*.15f);
                }
            }
        }
    }
}
