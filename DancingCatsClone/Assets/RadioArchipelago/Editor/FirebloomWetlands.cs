using System;
using UnityEditor.AssetImporters;
using UnityEngine;
using static UnityEngine.Mathf;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    public sealed partial class FirebloomImporter
    {
        // The channel is sampled at 64 intervals per 50-metre terrace. Its last two
        // rows underwater and at the lip can move without changing the route, the
        // waterfalls, or the two nine-point sections read by IslandGrassField.
        const float BankStep = 50f/64f;
        const float WaterLevel = -.19f;
        // Outer tile centre at 1.30 * 1.8, radius .65, plus room for sway.
        const float OpenLane = 3.38f;

        static float Scallop(float s, int side)
        {
            float bay=PerlinNoise(s*.157f+42,21+side*7.31f);
            float small=PerlinNoise(s*.472f+71,33-side*3.13f);
            return SmoothStep(0,1,InverseLerp(.23f,.79f,.68f*bay+.32f*small));
        }

        float ForeshoreOffset(float s, int side, float offset, float width)
        {
            if (offset>0 || NearFalls(s,side,5)) return offset;
            // Pull the toe and the lip together so a convex point of land never
            // doubles back over the submerged triangle or opens a hole in the water.
            float spit=Scallop(s,side);
            float room=Max(0,width-3.85f);
            return offset-Min(room,spit*(.68f+.43f*Sin(.27f*s+side)));
        }

        float ForeshoreHeight(float s,int side,float x)
        {
            if (x>0 || NearFalls(s,side,5)) return BankRise(s,side,x);
            if (x<0) return -.78f;
            return Lerp(-.042f,.116f,PerlinNoise(31+side*.72f,.28f*s+21));
        }

        static Color ForeshoreTint(float s,int side,int row)
        {
            float moss=SmoothStep(0,1,InverseLerp(.25f,.76f,PerlinNoise(24+side*4.3f,s*.22f+47)));
            return row==0 ? Color.Lerp(C(0x86594b),C(0x475e42),moss)
                          : Color.Lerp(C(0xe4b481),C(0x8c9747),moss);
        }

        float AtWaterline(float s,int side,float width)
        {
            float toe=ForeshoreHeight(s,side,BankOffsets[0]);
            float rim=ForeshoreHeight(s,side,0);
            return width+ForeshoreOffset(s,side,0,width)+BankOffsets[0]*InverseLerp(rim,toe,WaterLevel);
        }

        Color ShoreContact(float s,float u,float width)
        {
            // Waterfall sheets own red > .5. The river can use the lower range
            // for the fraction of this cross-section covered by its wet beach.
            var contact=PoolContact(s,u);
            if (Abs(u)>.25f)
                contact.r=Clamp(1-AtWaterline(s,u>0 ? 1 : -1,width)/width,0,.45f);
            return contact;
        }

        void BakeWetlands(AssetImportContext ctx, Transform parent, Material material,
            Action<Object> store, int seed)
        {
            ctx.DependsOnSourceAsset("Assets/RadioArchipelago/Editor/FirebloomWetlands.cs");
            if (singing)
            {
                ctx.DependsOnSourceAsset("Assets/RadioArchipelago/Editor/SingingRiverbanks.cs");
                BakeSingingRiverbanks(parent, material, store, seed);
                return;
            }
            // A separate random sequence keeps changes in the decoration independent
            // of the chart, terrain, tree positions and waterfall sprays.
            var rng=new System.Random(seed ^ 0x7EEDD);
            float Pick(float min,float max) => Lerp(min,max,(float)rng.NextDouble());
            var batch=new Batch();
            float[] reeds={Pick(1,3),Pick(3,5)}, pads={Pick(3,6),Pick(6,9)}, stones={.33f,1.52f};
            // The final tile is at 701.5 m. From 707.5 m the raised coin meadow
            // covers the channel. Keep the last swaying seed heads below its lip.
            const float reedLimit=704;
            for (int section=0;section*25<reedLimit;section++)
            {
                float stop=Min((section+1)*25,reedLimit);
                for (int k=0;k<2;k++)
                {
                    int side=k==0 ? -1 : 1;
                    for (;stones[k]<stop;stones[k]+=Pick(1.05f,3.8f))
                    {
                        float s=stones[k];
                        if (NearFalls(s,side,3.8f)) continue;
                        int count=rng.Next(2,6);
                        float size=Pick(.13f,.365f);
                        for (int j=0;j<count;j++)
                        {
                            float station=Clamp(s+Pick(-.49f,.49f),.1f,RiverLength-.1f);
                            var bank=new Margin(this,station,side);
                            float radius=size*(j==0 ? 1 : Pick(.31f,.75f));
                            float at=Max(OpenLane+radius,bank.edge+Pick(-.23f,.19f));
                            bank.Pebble(batch,at,radius,Pick(0,2*PI));
                        }
                    }
                    for (;reeds[k]<stop;reeds[k]+=Pick(2.4f,6.6f))
                    {
                        float s=reeds[k];
                        if (NearFalls(s,side,5.6f)) continue;
                        float mass=Scallop(s,side);
                        int clumps=1+(mass>.38f?1:0)+(mass>.73f?1:0);
                        float scale=Pick(.70f,1.04f)+mass*.33f;
                        for (int j=0;j<clumps;j++)
                        {
                            float station=Clamp(s+j*Pick(.42f,.83f),.1f,RiverLength-.1f);
                            var bank=new Margin(this,station,side);
                            float at=Max(OpenLane+.33f,bank.edge-Pick(-.08f,.36f));
                            bank.Bulrush(batch,at,scale*(j==0 ? 1 : Pick(.55f,.89f)),rng);
                        }
                    }
                    for (;pads[k]<stop;pads[k]+=Pick(4.2f,8.35f))
                    {
                        float s=pads[k];
                        if (NearFalls(s,side,6.7f)) continue;
                        var margin=new Margin(this,s,side);
                        float space=margin.edge-OpenLane;
                        float r=Min(Pick(.345f,.536f),space*.36f);
                        if (r<.178f) continue;
                        // Larger pools host longer drifts. Never scatter a lone round
                        // leaf into the middle of the playable, brightly glazed discs.
                        float at=Lerp(OpenLane+1.23f*r,margin.edge-r*1.36f,Pick(.16f,.96f));
                        int cluster=space>1.5f ? rng.Next(3,6) : 2;
                        float angle=Pick(0,PI*2);
                        bool bloom=r>.238f && Pick(0,1)>.14f;
                        margin.Lily(batch,at,r,angle,bloom,true);
                        for (int j=1;j<cluster;j++)
                        {
                            int sign=(j&1)==0 ? -1 : 1;
                            float step=(j+1)/2;
                            float station=s+sign*step*(r*1.66f+.085f);
                            if (station>=RiverLength || NearFalls(station,side,5.8f)) continue;
                            var near=new Margin(this,station,side);
                            float radius=r*Pick(.42f,.75f);
                            float x=at+Pick(-.63f,.66f);
                            if (x+radius>near.edge-.07f || x-radius<OpenLane+.05f) continue;
                            near.Lily(batch,x,radius,angle+j*2.39f, j==2 && radius>.265f,false);
                        }
                    }
                }
                batch.Flush("Reed pools "+section,material,parent,store);
            }
        }

        // A tangent frame interpolated between the same two river rows as the water
        // mesh. A pond leaf follows even the steep reaches and the outside of bends.
        readonly partial struct Margin
        {
            readonly Vector3 centre, across, forward, turn;
            readonly float s, width, dw;
            readonly int side;
            public readonly float edge;
            public Margin(FirebloomImporter garden,float station,int shore)
            {
                s=station; side=shore;
                float start=Floor(s/BankStep)*BankStep, t=(s-start)/BankStep;
                var a=garden.route.Evaluate(start);
                var b=garden.route.Evaluate(start+BankStep);
                float wa=Width(start,shore),wb=Width(start+BankStep,shore);
                edge=Lerp(garden.AtWaterline(start,side,wa),garden.AtWaterline(start+BankStep,side,wb),t);
                width=Lerp(wa,wb,t); dw=(wb-wa)/BankStep;
                var low=a.Position;
                var high=b.Position;
                if(garden.singing)
                {
                    low.y=PoolLevel(start,low.y);
                    high.y=PoolLevel(start+BankStep,high.y);
                }
                centre=Vector3.Lerp(low,high,t)+Up*WaterLevel;
                across=(Vector3.Lerp(a.Right,b.Right,t)*shore).normalized;
                forward=(high-low)/BankStep;
                turn=(b.Right-a.Right)*(shore/BankStep);
            }

            public void Pebble(Batch batch,float x,float r,float a)
            {
                Vector3 p=centre+across*x;
                Vector3 along=(forward+turn*x).normalized;
                float peak=r*(.37f+.5f*Abs(Sin(2.3f*a)))+Clamp((x-edge)*.52f,-.08f,.14f);
                Color stone=Color.Lerp(C(0x6a5560),C(0xba8667),.50f+.48f*Sin(s+a*4.1f));
                int first=batch.vertices.Count;
                for (int i=0;i<6;i++)
                {
                    float angle=a+i*PI/3;
                    var ray=(across*(.74f*Cos(angle))+along*Sin(angle))*r*(.94f+.13f*Cos(angle*3.2f));
                    batch.Vertex(p+ray-Up*.25f,stone*.24f,0,-1);
                    batch.Vertex(p+ray*.94f+Up*(.018f+peak*.31f),stone*.58f,0,-1);
                    batch.Vertex(p+ray*(.49f+.1f*Sin(angle))+Up*peak,stone*1.24f,0,-1);
                }
                int tip=batch.Vertex(p+Up*(peak+.017f),stone*1.38f,0,-1);
                for (int i=0;i<6;i++)
                {
                    int j=first+i*3,k=first+(i+1)%6*3;
                    batch.Quad(j,j+1,k+1,k);
                    batch.Quad(j+1,j+2,k+2,k+1);
                    batch.Tri(k+2,j+2,tip);
                }
            }

            public void Bulrush(Batch b,float x,float scale,System.Random rng)
            {
                float Pick(float a,float z) => Lerp(a,z,(float)rng.NextDouble());
                Vector3 p=centre+across*x;
                Vector3 along=(forward+turn*x).normalized;
                float phase=-2-Pick(0,2*PI);
                Color shade=C(0x214936);
                int blades=rng.Next(8,13);
                for (int i=0;i<blades;i++)
                {
                    float a=2.39996f*i+phase;
                    Vector3 direction=along*Sin(a)+across*Cos(a);
                    Vector3 wide=Vector3.Cross(direction,Up).normalized * (scale*Pick(.042f,.082f));
                    float length=scale*Pick(.49f,1.18f);
                    float arc=Min(Pick(.23f,.57f)*scale,x-OpenLane-.095f);
                    var body=Color.Lerp(C(0x377c46),C(0xb9b738),Pick(.03f,.91f));
                    var foot=p+direction*(arc*.22f);
                    var middle=foot+Up*length*.49f+direction*(arc*.17f);
                    int n=b.Vertex(foot-Up*.165f,shade,0,phase);
                    b.Vertex(middle-wide,body*.72f,length*.26f,phase);
                    b.Vertex(middle+direction*.026f,body*1.18f,length*.26f,phase);
                    b.Vertex(middle+wide,body*.9f,length*.26f,phase);
                    b.Vertex(p+direction*arc+Up*length,Color.Lerp(body,C(0xffdf6c),.46f),length,phase);
                    b.Tri(n,n+1,n+2); b.Tri(n,n+2,n+3);
                    b.Tri(n+1,n+4,n+2); b.Tri(n+2,n+4,n+3);
                }
                int ears=rng.Next(1,4);
                for(int i=0;i<ears;i++)
                {
                    Vector3 start=p+along*(i-1)*scale*.141f+across*Pick(-.066f,.065f);
                    float h=Pick(.67f,1.14f)*scale;
                    var lean=along*Pick(-.13f,.21f)+across*Pick(-.085f,.085f);
                    float seed=phase-i*.21f;
                    int first=b.vertices.Count;
                    for(int j=0;j<5;j++)
                    {
                        Vector3 ray=Radial(j*PI*.4f)*scale;
                        var head=start+lean+Up*h;
                        b.Vertex(start-Up*.15f+ray*.019f,shade,0,seed);
                        b.Vertex(head+ray*.016f,C(0xd4b33f),h,seed);
                        b.Vertex(head+ray*.051f+Up*.023f,C(0x733125),h+.023f,seed);
                        b.Vertex(head+ray*.045f+Up*.26f*scale,C(0xc15d32),h+.26f*scale,seed);
                    }
                    int cap=b.Vertex(start+lean+Up*(h+.33f*scale),C(0xffca64),h+.33f*scale,seed);
                    for(int j=0;j<5;j++)
                    {
                        int a=first+j*4, z=first+(j+1)%5*4;
                        for (int k=0;k<3;k++) b.Quad(a+k,a+k+1,z+k+1,z+k);
                        b.Tri(a+3,cap,z+3);
                    }
                }
            }

            public void Lily(Batch batch,float x,float radius,float angle,bool bloom,bool main)
            {
                Vector3 p=centre+across*x;
                Vector3 direction=forward+turn*x;
                float stretch=1/Max(.55f,direction.magnitude);
                Vector3 along=direction*stretch, radial=across;
                float widthAtSite=width, slope=dw, station=s, sign=side;
                // UVs on all floating parts encode the same signed arc coordinates
                // as the water. Smooth the petal motion by sharing the root's phase.
                int V(Vector3 local,Color c,bool fixedPhase=false)
                {
                    float delta=fixedPhase?0:local.z*stretch;
                    float u=(x+(fixedPhase?0:local.x))/Max(1,widthAtSite+slope*delta);
                    return batch.Vertex(p+radial*local.x+along*local.z+Up*local.y,c,sign*u,station+delta);
                }
                int steps=main ? 16 : 11;
                var root=Color.Lerp(C(0x12634a),C(0x398442),.5f+.45f*Sin(angle));
                var rim=Color.Lerp(C(0x60b843),C(0xbdca47),.46f+.35f*Cos(angle+station));
                int centreIndex=V(Up*.037f,root*.77f);
                for (int j=0;j<=steps;j++)
                {
                    float a=angle+j*(2*PI-.48f)/steps;
                    var ray=Radial(a)*radius*(.977f+.042f*Sin(a*3));
                    int n=V(ray*.58f+Up*.036f,Color.Lerp(root,rim,j%2==0?.58f:.26f));
                    V(ray+Up*(.054f+.016f*Sin(4*a)),rim*(.78f+.16f*Cos(a*5)));
                    V(ray*.985f-Up*.031f,root*.46f);
                    if (j==0) continue;
                    batch.Tri(centreIndex,n,n-3);
                    batch.Quad(n-3,n,n+1,n-2);
                    batch.Quad(n-2,n+1,n+2,n-1);
                }
                if (main)
                {
                    // Broken, tapering wake on the downstream half of the leaf.
                    Color light=C(0xb7efe2); light.a=.28f;
                    for(int j=0;j<=11;j++)
                    {
                        float t=j/11f;
                        var dir=Radial(-2.87f+t*2.19f+Sin(angle)*.34f);
                        float r=radius*1.10f+.025f;
                        int n=V(dir*r+Up*.024f,light);
                        V(dir*(r+.030f*Sin(t*PI))+Up*.024f,light);
                        if(j>0) batch.Quad(n-2,n-1,n+1,n);
                    }
                }
                if (!bloom) return;
                var deep=Sin(angle)>-.17f ? C(0xe43876) : C(0xff8a52);
                var bright=Sin(angle)>-.17f ? C(0xffb7cf) : C(0xffead5);
                var origin=Up*.054f;
                for(int j=0;j<13;j++)
                {
                    bool inner=j>=8;
                    float a=angle+(inner?(j-8)*PI*.4f+.41f:j*PI*.25f);
                    var tip=Radial(a)*(inner?.36f:.64f)*radius;
                    var wing=Vector3.Cross(Radial(a),Up)*radius*(inner?.153f:.208f);
                    var middle=origin+tip*.61f+Up*(radius*(inner?.36f:.22f));
                    int n=V(origin,deep,true);
                    V(middle-wing,Color.Lerp(deep,bright,.54f),true);
                    V(middle-Up*(.077f*radius),bright,true);
                    V(middle+wing,Color.Lerp(deep,bright,.67f),true);
                    V(origin+tip+Up*(radius*(inner?.69f:.44f)),Color.Lerp(bright,Color.white,.72f),true);
                    batch.Tri(n,n+1,n+2); batch.Tri(n,n+2,n+3);
                    batch.Tri(n+1,n+4,n+2); batch.Tri(n+2,n+4,n+3);
                }
                int heart=V(origin+Up*radius*.58f,C(0xffed57),true);
                for(int j=0;j<7;j++)
                {
                    int n=V(origin+(Radial(j*2*PI/7)*.187f+Up*.36f)*radius,C(0xffa021),true);
                    batch.Tri(heart,n,heart+1+(j+1)%7);
                }
            }
        }
    }
}
