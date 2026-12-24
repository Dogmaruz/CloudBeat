using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    public sealed partial class SkyTrailImporter
    {
        static readonly Color CobaltTile=C(0x2165bc),ClayTile=C(0xe7572a), LimeWash=C(0xfff6dd);
        static readonly Color[] HarborPaint={ CobaltTile, ClayTile, C(0x00a5a9), C(0x2d8ecb), C(0xed8835) };
        static readonly int[] Lighthouses={43,-156,264,-376,483,-607,724};
        static readonly int[] SunClocks={-25,127,-221,347,-438,551,-664};

        static float TownSide(float s,int side)
            => Ease(-.56f,.59f,-side*Cos((s-43)*.0278f));

        static float TideEdge(float s,int side)
        {
            float wave=.32f*Sin(.54f*s+side*2)+.13f*Sin(1.48f*s)+.29f*Cos(.18f*s);
            return 4.93f+wave+TownSide(s,side)*11.8f+Ease(667,679,s)*2.65f;
        }

        static float TownHeight(float s,float x)
        {
            int side=x<0?-1:1;
            float v=Abs(x);
            float slope=Ease(3.92f+2.25f*Ease(667,679,s),18,v)*TownSide(s,side);
            float ground=(.018f*Sin(s*1.72f+x*3.1f)+.008f*Sin(.92f*s-x))*(1-Ease(681,691,s))
                + slope*(4.4f+1.15f*Sin(.123f*s)+.26f*Cos(3*x))
                - 1.56f*Ease(TideEdge(s,side)-.52f,TideEdge(s,side)+.42f,v);
            return Lerp(ground,-1.23f,Ease(TideEdge(s,side),TideEdge(s,side)+.39f,v));
        }

        Vector3 HarborPoint(float s,float x)
        {
            var f=route.Evaluate(s);
            return f.Position+f.Right*x+Up*TownHeight(s,x);
        }

        // Wide azure inlets facing clusters of leaning cottages. A low
        // sea wall and a submerged rock shelf share their contours with the bay.
        void HarborGround(float start,float end)
        {
            const int half=24, bank=17;
            for(float s=start;s<=end;s+=.5f)
            {
                var f=route.Evaluate(s);
                for(int j=-half;j<=half;j++)
                {
                    int side=j<0?-1:1;
                    float edge=TideEdge(s,side);
                    float v=Abs(j)<=12? Abs(j)*.34f : Lerp(4.08f,edge+.43f,(Abs(j)-12)/12f);
                    float x=side*v;
                    float n=.46f+.26f*Sin(2.17f*x+s*.82f)+.28f*Cos(.54f*s-x*1.33f);
                    float verge=Ease(2.22f,4.36f,v+.38f*n+.21f*Sin(s*.65f));
                    // Hard-packed honey sand fades toward rougher ochre shoulders.
                    float worn=1-Ease(1.48f,3.54f,v+.18f*Cos(.76f*s));
                    Color gold=Color.Lerp(C(0xac6537),C(0xf8c074),.145f+.39f*n+.36f*worn);
                    Color turf=Color.Lerp(C(0x439355),C(0xb9d649),n);
                    Color tint=Color.Lerp(gold,turf,verge);
                    tint=Color.Lerp(tint,C(0xf2bc76),Ease(.88f,-.21f,edge-v));
                    var p=f.Position+f.Right*x+Up*TownHeight(s,x);
                    int k=terrain.Vertex(p,tint);
                    if (s>start && j>-half) terrain.Quad(k-2*half-2,k-1,k,k-2*half-1);
                }
                for(int side=-1;side<=1;side+=2)
                {
                    float edge=TideEdge(s,side);
                    float wide=Max(22+2.4f*Cos(.12f*s+side*1.86f),edge+4);

                    for(int i=0;i<=bank;i++)
                    {
                        float t=Min(1,i/(bank-1f));
                        // Follow the outer lip with a submerged, rolling edge.
                        // Foam belongs to the same triangles as the water.
                        float x=i==bank?wide+.07f:i==bank-1?wide-.02f:Lerp(edge-.48f,wide-.37f,i/(bank-2f));
                        var p=f.Position+f.Right*side*x-Up*(i==bank?1.52f:i==bank-1?.52f:.39f);
                        // Arc UVs keep the wavelength continuous along bends.
                        float u=side*(1-t);
                        Color contact=i==bank-1 ? new Color(.01f,.383f,.5f,.46f) :
                            i==bank-2 ? new Color(.01f,.436f,.5f,.22f) : new Color(.01f,1,1,0);
                        int n=water.Vertex(p,contact,u,s);
                        if(i>0 && s>start) water.Quad(n-2*bank-3,n-1,n,n-2*bank-2);
                    }

                    float chisel=.16f*Sin(s*2.7f)+.22f*Cos(1.47f*s+side);
                    var rock=Color.Lerp(C(0x906366),C(0xe2bf89),.5f+.44f*Sin(.87f*s+side*2.34f));
                    Vector3 Stratum(float scale,float y) => f.Position+f.Right*(side*wide*scale)+Up*y;
                    int first=cliffs.Vertex(Stratum(.91f,-1.47f),rock*.67f);
                    cliffs.Vertex(Stratum(.993f,-.81f),C(0x337e85));
                    cliffs.Vertex(Stratum(1.008f,-1.26f+.17f*chisel),C(0x437a80));
                    cliffs.Vertex(Stratum(.98f,-2.36f),rock*.69f);
                    cliffs.Vertex(Stratum(.86f,-3.3f+chisel),rock);
                    cliffs.Vertex(Stratum(.76f,-6.2f),rock*.68f);
                    cliffs.Vertex(Stratum(.51f,-10.9f+chisel*2),rock*.51f);
                    cliffs.Vertex(Stratum(0,-18.5f+.79f*Sin(.32f*s)),rock*.39f);
                    if(s>start)
                        for(int i=0;i<7;i++) cliffs.Quad(first+i-16,first+i,first+i+1,first+i-15);
                }
            }
            if(start==0) HarborEnd(start,-1);
            if(end==length) HarborEnd(end,1);
        }

        void HarborEnd(float s,int direction)
        {
            var f=route.Evaluate(s);
            var toe=f.Position+f.Tangent*(direction*2.3f)-Up*(18.5f-.79f*Sin(.32f*s));
            int hub=cliffs.Vertex(toe,C(0x60455a));
            for(int j=-48;j<=48;j++)
            {
                int side=j<0?-1:1;
                float shore=TideEdge(s,side);
                float outer=Max(22+2.4f*Cos(.12f*s+side*1.86f),shore+4);
                float x=j*outer/48;
                float y=Abs(x)<shore ? TownHeight(s,x) : -.16f;
                var lip=f.Position+f.Right*x+Up*y;
                var shoulder=lip+f.Tangent*(direction*1.45f)-Up*2.3f;
                int n=cliffs.Vertex(lip,C(0xdec492));
                cliffs.Vertex(shoulder,C(0x936766));
                if(j==-48)continue;
                cliffs.Quad(n-2,n-1,n+1,n);
                cliffs.Tri(n-1,n+1,hub);
            }
        }

        partial void HarborSector(float start,float end)
        {
#if UNITY_EDITOR
            if(start==0)
            {
                context.DependsOnSourceAsset("Assets/RadioArchipelago/Editor/SkyTrailVillage.cs");
                context.DependsOnSourceAsset("Assets/RadioArchipelago/Editor/SkyTrailSunHarbor.cs");
                IslandJoinery.Apply(context,architecture.material,wood.material,cliffs.material,false);
                const string leaves="Assets/RadioArchipelago/Art/IslandTreeLeaves.shader";
                foliage.material.shader=IslandMaterialBindings.RequireShader(context,leaves);
                foliage.material.BindValue("_Cull",0);
                foliage.material.BindValue("_VeinStrength",.95f);
                foliage.material.BindValue("_WindStrength",.017f);
                foliage.material.BindValue("_MottleStrength",.19f);
            }
#endif
            HarborGround(start,end);
            MarineMeadow(start,end,true);
            HarborShells(start,end);
            foreach(int site in Lighthouses)
            {
                float s=Abs(site);
                if (s<start || s>=end) continue;
                int side=site<0?-1:1;
                var f=route.Evaluate(s);
                var p=f.Position+f.Right*side*(s>690?11.2f:9.12f);
                Lighthouse(p,f.Tangent,side,site==43?1.12f:1);
                LandingPier(f.Position+f.Right*side*(TideEdge(s,side)-.5f),f.Right*side,4.4f,1.98f,CobaltTile);
            }
            foreach(int site in SunClocks)
            {
                float s=Abs(site);
                if (s<start || s>=end) continue;
                var f=route.Evaluate(s);
                int side=site<0?-1:1;
                Dial(f.Position+f.Right*(side*7.61f),f.Tangent,side);
            }

            for(int side=-1;side<=1;side+=2)
            {
                bool Landmark(float s,float span) =>
                    System.Array.Exists(Lighthouses,a=>Sign(a)==side && Abs(Abs(a)-s)<span) ||
                    System.Array.Exists(SunClocks,a=>Sign(a)==side && Abs(Abs(a)-s)<span);
                for(float s=start+4;s<=end-2;s+=R(7.6f,9.3f))
                {
                    if (TownSide(s,side)<.52f || Landmark(s,6))continue;
                    var f=route.Evaluate(s);
                    var toward=(-f.Right*side-f.Tangent*R(.12f,.58f)).normalized;
                    float x=(s>677?10.7f:8.43f)+R(-.26f,.39f);
                    var foot=HarborPoint(s,x*side);
                    Cottage(foot,toward,R(3.98f,5.3f),R(3.51f,6.6f),random.Next(HarborPaint.Length),false);
                    if(TownSide(s,side)>.87f && s<677)
                        Cottage(HarborPoint(s+1.86f,side*13.62f),toward,R(4.2f,6.1f),R(5.3f,9.3f),random.Next(HarborPaint.Length),true);
                }

                for(float s=start+R(1,3);s<end;s+=R(6.6f,9.63f))
                {
                    if (TownSide(s,side)<.3f || Landmark(s,4.73f))continue;
                    float x=(s>677?8.21f:5.89f)+.23f*Sin(s);
                    Citrus(HarborPoint(s,x*side),R(2.74f,3.98f));
                }
                for(float s=start+R(8,21);s<end;s+=26)
                {
                    if(s<32 || TownSide(s,side)>.34f || Landmark(s,8.2f)) continue;
                    var f=route.Evaluate(s);
                    float edge=TideEdge(s,side);
                    float reach=Min(6.36f,14-edge);
                    var foot=f.Position+f.Right*side*(edge-.59f);
                    LandingPier(foot,f.Right*side,reach,1.77f,Turquoise);
                    var bow=(f.Tangent*.94f+f.Right*side*R(-.38f,.76f)).normalized;
                    Sailboat(foot + f.Right*side*(reach+1.98f)-Up*.44f,bow,R(5.2f,6.63f),
                        HarborPaint[random.Next(HarborPaint.Length)],false);
                }

                // Repeated low tufts and sunflower heads follow the scalloped
                // shore. The tallest petals stay outside the collection lanes.
                for(float s=start+.24f;s<end;s+=R(.37f,.87f))
                {
                    float margin=(s>677?6.46f:4.17f)+.22f*(1+Sin(.91f*s+side));
                    var f=route.Evaluate(s);
                    var foot=HarborPoint(s,side*margin);
                    var look=(-f.Tangent-f.Right*(side*.42f)).normalized;
                    ShoreTufts(foot,9,R(.21f,.54f),C(0x287a39),C(0xb7dc4d));
                    if (R(0,1)<.39f+.24f*Sin(.37f*s+side) && TideEdge(s,side)>margin+.32f)
                    {
                        Sunflower(foot,look,R(.72f,1.27f),R(.25f,.42f),C(0xffbb03));
                        Sunflower(foot+f.Tangent*.29f+f.Right*side*.17f,look,R(.55f,.81f),.25f,C(0xffd612));
                    }
                    if(TownSide(s,side)>.37f)continue;
                    float edge=TideEdge(s,side);
                    float r=R(.13f,.46f);
                    var p=f.Position+f.Right*(side*(edge+R(-.16f,.18f)))-Up*.31f;
                    HarborRock(p,r,
                        Color.Lerp(C(0x9a8672),C(0xf9cb94),R(0,1)));
                    if(R(0,1)<.47f)
                        ShoreTufts(p+Up*.04f,7,R(.31f,.68f),C(0x166a56),C(0xc8cb42));
                }
            }

            // Moorings deliberately visible in the wide opening bay, then a
            // staggered flotilla and a few small distant island silhouettes.
            foreach (int site in new[]{27,61,-178,-205,235,389,432,-549,-584,672,703})
            {
                float s=Abs(site);
                if (s<start || s>=end)continue;
                int side=site<0?-1:1;
                if(TownSide(s,side)>.42f)side=-side;
                var f=route.Evaluate(s);
                var bow=(f.Tangent*.34f+f.Right*.94f*side).normalized;
                var point=f.Position+f.Right*side*(s==27?8.27f:14.11f)-Up*.42f;
                Sailboat(point,bow,s==27?6.48f:R(6.6f,8.17f),s==27?ClayTile:Turquoise,false);
            }
            foreach (int site in new[]{74,-92,-226,292,443,-563,632,-741})
            {
                float s=Abs(site);
                if (s<start || s>=end)continue;
                var f=route.Evaluate(s);
                int side=site<0?-1:1;
                var p=f.Position+f.Right*(side*R(25,34))+Up*R(4.3f,11.3f);
                OutlyingRock(p,5.44f,C(0xe4b98e),C(0x81b44d));
                Cottage(p,-f.Tangent,4.51f,3.9f,0,true);
                Citrus(p+f.Right*3.18f,3.43f);
            }
        }

        void Cottage(Vector3 basePoint, Vector3 face,float width,float height,int paint,bool distant)
        {
            Vector3 axis=Vector3.Cross(Up,face);
            float depth=width*.78f;
            int facade=architecture.vertices.Count,timber=wood.vertices.Count,brass=metal.vertices.Count;
            int bloom=foliage.vertices.Count,lamps=light.vertices.Count;
            Color tile=HarborPaint[paint];
            float hand=Sin(basePoint.x*.68f+basePoint.z*.37f)<0 ? -1 : 1;
            Color biscuit=paint switch {
                0=>C(0xffcb77), 1=>C(0xea8b45), 2=>C(0xf9aa66), 3=>C(0xffdc9a), _=>C(0xffb875)
            };
            Color body=Color.Lerp(biscuit,LimeWash,R(.08f,.36f));
            var top=basePoint+Up*height;
            Block(architecture,basePoint+Up*(height*.5f-.92f),axis,width,height+1.84f,depth,body);
            Block(architecture,basePoint+Up*.04f,axis,width+.14f,.41f,depth+.13f,Teak);
            Block(architecture,top,axis,width+.31f,.23f,depth+.28f,LimeWash);
            Block(wood,top-Up*.25f,axis,width+.12f,.09f,depth+.11f,tile);
            HarborTileRoof(top,face,width,depth,tile,body,hand,distant);
            for (int sign=-1;sign<=1;sign+=2)
            {
                var joint=basePoint+axis*(sign*width*.49f)+face*(depth*.49f);
                Block(wood,joint+Up*(height*.49f),axis,.212f,height,.21f,C(0x9b4931));
                Rod(architecture,joint+face*.12f,joint+face*.12f+Up*height,.066f,SailIvory,5);
                var sill=joint+Up*(height-.24f);
                Rod(wood,sill-axis*(sign*width*.23f),sill-Up*(width*.214f),.085f,Teak,6);
                Rod(wood,sill-face*(width*.239f),sill-Up*(width*.237f),.085f,Teak,6);
            }
            void FinishFacade()
            {
                LeanCottage(architecture,facade,basePoint,axis,hand,width,height);
                LeanCottage(wood,timber,basePoint,axis,hand,width,height);
                LeanCottage(metal,brass,basePoint,axis,hand,width,height);
                LeanCottage(foliage,bloom,basePoint,axis,hand,width,height);
                LeanCottage(light,lamps,basePoint,axis,hand,width,height);
            }

            var wall=basePoint+face*(depth*.5f);
            var door=wall+Up*.19f;
            Block(architecture,door+Up*.92f,axis,1.3f,1.87f,.095f,tile);
            for (int i=0;i<7;i++)
            {
                float a=PI*i/7,b=PI*(i+1)/7;
                var p=door+Up*1.81f+face*.06f;
                var x=axis*Cos(a)+Up*Sin(a);
                var y=axis*Cos(b)+Up*Sin(b);
                int n=architecture.Vertex(p,tile*.64f);
                architecture.Vertex(p+x*.63f,tile); architecture.Vertex(p+y*.63f,tile);
                architecture.Tri(n,n+1,n+2);
                Panel(architecture,p+x*.61f,p+y*.61f,p+y*.78f,p+x*.78f,SailIvory,LimeWash);
            }
            Bead(metal,door+Up*.91f+axis*.41f+face*.082f,.064f,SunGold);
            if(!distant) HarborPorch(wall,face,tile);
            for(int s=-1;s<=1;s+=2)
            {
                HarborWindow(wall+Up*1.72f+axis*(s*width*.315f),face,tile,distant,s<0);
                if(height>4.47f) HarborWindow(wall+Up*(height-1.42f)+axis*(s*width*.215f),face,tile,distant,true);
                var side=top+axis*(s*width*.501f)-Up*1.46f;
                HarborWindow(side,axis*s,tile,true,false);
                if (height>4.47f)
                {
                    HarborWindow(side+Up*(2.94f-height),axis*s,tile,true,false);
                    Block(wood,side-Up*.81f,face,depth+.16f,.12f,.18f,Teak);
                }
            }
            if (distant) { FinishFacade(); return; }
            var lintel=wall+Up*2.85f;
            for(int j=0;j<7;j++)
            {
                var from=lintel+(j-3.5f)*axis*.284f;
                var to=from+face*.87f-Up*.32f;
                var tone=j%2==0?tile:SailIvory;
                Panel(architecture,from,from+axis*.29f,to+axis*.29f,to,tone*.86f,tone);
                var lower=to+axis*.145f-Up*.263f;
                for(int l=0;l<4;l++)
                {
                    float t=l*.25f;
                    var a=to+axis*(.29f*t);
                    var b=to+axis*(.29f*(t+.25f));
                    Panel(architecture,a,b,b-Up*(.12f+.14f*Sin(PI*(t+.25f))),
                        a-Up*(.12f+.14f*Sin(PI*t)),tone,tone*.82f);
                }
                Bead(metal,lower,.039f,SunGold,5);
            }
            // Bougainvillea cascades over the roof and the sun-facing corner.
            var corner=top+axis*width*.48f+face*depth*.48f;
            var previous=corner;
            for(int j=0;j<13;j++)
            {
                var p=corner-axis*(j<6?j*.246f:.1f)-Up*(j<6?R(.04f,.21f):(j-6)*.32f);
                if(j>0 && j!=6) Rod(wood,previous,p,.033f,C(0x607238),4);
                previous=p;
                for(int l=0;l<9;l++)
                {
                    var dir=Radial(j*.61f+l*2.39f);
                    var shoot=(dir+Up*(.69f*Sin(j+l)-.29f))*.34f;
                    Blade(p,shoot,Vector3.Cross(Up,dir)*.11f,C(0x125635),C(0x56aa49));
                }
                for(int k=0;k<4;k++)
                {
                    var flower=p+face*R(.12f,.3f)+Radial(k*2.4f)*.16f+Up*R(-.12f,.16f);
                    var size=R(.096f,.16f);
                    var hue=k==0?C(0xff95ac):C(0xf82978);
                    for(int i=0;i<4;i++)
                    {
                        float a=i*PI/2+j*1.17f;
                        var ray=axis*Cos(a)+Up*Sin(a);
                        Blade(flower,(ray+face*.45f)*size,Vector3.Cross(face,ray)*(.53f*size),C(0x9c174a),hue);
                    }
                }
            }
            FinishFacade();
        }

        void Citrus(Vector3 foot,float h)
        {
            // Reserve exactly the draws of the original five crowns. Changing
            // leaf density must never rearrange houses, flowers or moorings.
            var detail=new System.Random((int)(random.NextDouble()*int.MaxValue));
            const int layoutDraws=4+5*(2+6*3+18*5);
            for (int i=1;i<layoutDraws;i++) random.NextDouble();
            float Pick(float a,float b)=>Lerp(a,b,(float)detail.NextDouble());
            var bark=C(0x643424);
            float phase=Pick(0,Tau);
            var tilt=Radial(phase);
            var fork=foot+Up*h*.36f+tilt*h*.048f;
            Tube(barkMesh,foot-Up*.28f,foot-tilt*h*.11f+Up*h*.21f,fork,.071f*h,.043f*h,bark,Teak,6,9,true);
            for(int j=0;j<4;j++)
            {
                var ray=Radial(phase+j*1.61f);
                Tube(barkMesh,fork-Up*h*.13f,foot+ray*h*.05f,foot+ray*h*.21f-Up*.12f,
                    h*.041f,.029f,bark,Teak,4,5,true);
            }

            // Alternate long lateral and upward boughs. Each splits into
            // separate, overlapping sprays with a visible open underside.
            for(int j=0;j<5;j++)
            {
                var ray=Radial(phase+1.57f*j+Pick(-.26f,.26f));
                var side=Vector3.Cross(Up,ray);
                float rise=j==4?.78f:Pick(.49f,.65f);
                float spread=j==4?.033f:Pick(.16f,.215f);
                var elbow=foot+h*(ray*spread+Up*rise);
                var bend=Vector3.Lerp(fork,elbow,.62f)+side*h*Pick(-.082f,.082f)-Up*h*.08f;
                Tube(barkMesh,fork-Up*.085f,bend,elbow,.039f*h,.019f*h,bark,C(0xae6539),5,7,true);
                for(int k=-1;k<=1;k++)
                {
                    var aim=(ray*(k==0?1:.27f)+side*k).normalized;
                    var point=elbow+h*(aim*Pick(.076f,.121f)+Up*Pick(.024f,.122f));
                    var joint=Vector3.Lerp(bend,point,.53f)+aim*.089f;
                    Tube(barkMesh,elbow,joint,point,.022f*h,.010f*h,bark,C(0x996430),3,5);
                    float radius=h*Pick(.133f,.172f);
                    CitrusSpray(point,aim,radius,phase+k+2.35f*j,detail);
                }
            }
        }

        void CitrusSpray(Vector3 center,Vector3 aim,float r,float phase,System.Random detail)
        {
            float Pick(float a,float b)=>Lerp(a,b,(float)detail.NextDouble());
            var shade=Color.Lerp(C(0x074936),C(0x23672c),Pick(.09f,.76f));
            var green=Color.Lerp(C(0x16964e),C(0x7db82c),Pick(.12f,.78f));
            var gold=Color.Lerp(C(0x80ce4b),C(0xd2dc42),Pick(.03f,.71f));
            // Tightly folded inner leaves catch shade. The longer outside
            // leaves curl up or down with their own orientation and midrib.
            for(int i=0;i<27;i++)
            {
                float a=phase+i*2.39996f;
                float elevation=Pick(-.85f,.95f);
                var ray=Radial(a);
                var d=(ray*Sqrt(1-elevation*elevation)+Up*elevation).normalized;
                var wing=Vector3.Cross(Up,ray);
                var normal=Vector3.Cross(d,wing);
                var root=center+d*(r*Pick(.01f,.22f));
                float size=r*Pick(.81f,1.34f);
                var tip=root+d*size- Up*size*Pick(.06f,.34f);
                var lift=normal*size*Pick(.13f,.29f);
                var mid=root+d*size*.49f+lift*.76f;
                var end=Vector3.Lerp(mid,tip,.60f)+lift*.32f;
                var span=wing*(size*Pick(.203f,.342f));
                var tone=Color.Lerp(shade,green,.48f+.31f*elevation+Pick(-.15f,.23f));
                var rim=Color.Lerp(tone,gold,Clamp01(.17f+.29f*elevation+Pick(-.15f,.19f)));
                int n=foliage.Vertex(root,shade*.62f,.5f,0);
                foliage.Vertex(mid-span,tone*.78f,0,.49f);
                foliage.Vertex(mid+normal*.072f*size,tone*1.23f,.5f,.49f);
                foliage.Vertex(mid+span,tone,1,.49f);
                foliage.Vertex(end-span*.61f,tone*1.02f,0,.8f);
                foliage.Vertex(end+normal*.062f*size,rim*1.17f,.5f,.8f);
                foliage.Vertex(end+span*.61f,Color.Lerp(tone,rim,.52f),1,.8f);
                foliage.Vertex(tip,rim,.5f,1);
                foliage.Tri(n,n+1,n+2); foliage.Tri(n,n+2,n+3);
                foliage.Quad(n+1,n+4,n+5,n+2); foliage.Quad(n+2,n+5,n+6,n+3);
                foliage.Tri(n+4,n+7,n+5); foliage.Tri(n+5,n+7,n+6);
            }
            int fruit=detail.Next(1,3);
            for(int i=0;i<fruit;i++)
            {
                var dir=(aim+Radial(phase+i*2.72f)*.84f).normalized;
                var stem=center+dir*r*Pick(.55f,.81f);
                float size=Pick(.112f,.168f);
                var orange=stem-Up*(size+r*Pick(.21f,.54f));
                Rod(barkMesh,center,stem,.024f,C(0x6a4621),4);
                Rod(barkMesh,stem,orange,.018f,C(0x4e6929),4);
                var peel=Pick(0,1)<.27f?C(0xffcc18):C(0xff7809);
                Ellipsoid(foliage,orange,new Vector3(size,size*1.07f,size),peel,8,5);
                Blade(orange+Up*size,dir*.21f+Up*.089f,Vector3.Cross(Up,dir)*.074f,shade,green);
            }
        }

        void Lighthouse(Vector3 foot, Vector3 tangent,int side,float scale)
        {
            Vector3 floor=foot-Up*.06f,axis=Vector3.Cross(Up,tangent);
            Vector3 H(float y)=>floor+Up*y*scale;
            LanternGallery(floor,tangent,scale);
            Turned(cliffs,H(-2.2f),2.6f*scale,3.54f,2.77f,C(0xdac6a0),23);
            Turned(architecture,H(.08f),.61f*scale,2.54f,2.45f,LimeWash,24);
            Turned(architecture,H(.64f),.27f*scale,2.54f,2.54f,CobaltTile,24);
            for(int i=0;i<5;i++)
            {
                float v=.9f+2.01f*i;
                float r=2.14f-.163f*i;
                Turned(architecture,H(v),2.02f*scale,r,r-.163f,i%2==0?LimeWash:ClayTile,24);
                var eye=H(v+1.06f)-tangent*(r-.06f);
                Block(architecture,eye,axis,.45f,.85f,.12f,SeaInk);
                Block(architecture,eye-Up*.46f,axis,.62f,.095f,.28f,CobaltTile);
                Block(architecture,eye,axis,.056f,.94f,.18f,SailIvory);
            }
            Turned(architecture,H(10.91f),.51f*scale,1.41f,2.16f,LimeWash,24);
            Turned(metal,H(11.38f),.23f*scale,2.24f,2.24f,SunGold,24);
            for(int i=0;i<18;i++)
            {
                var d=Radial(Tau*i/18)*2.12f;
                Rod(metal,H(11.6f)+d,H(12.56f)+d,.04f,SeaInk);
                if(i%2==0)Rod(metal,H(11.6f)+d*.54f,H(14.09f)+d*.54f,.089f,SeaInk);
            }
            Hoop(metal,H(12.56f),Vector3.right,Vector3.forward,2.12f,.067f,SunGold);
            Hoop(metal,H(12.11f),Vector3.right,Vector3.forward,2.12f,.035f,SeaInk);
            Ellipsoid(light,H(12.84f),new Vector3(.95f,1.19f,.95f),C(0xffd251),24,13);
            for(int j=-2;j<=2;j++)
                Hoop(metal,H(12.84f+j*.296f),Vector3.right,Vector3.forward,.98f-.039f*j*j,.033f,SunGold);
            Halo(fx,H(12.86f)-tangent*1.19f,axis,4.4f);
            var lens=H(12.84f);
            var phase=new Color(0,Repeat(foot.z*.063f,1),0,0);
            for(int j=0;j<=16;j++)
            {
                float t=j/16f;
                var rim=Vector3.forward*Cos(t*Tau)+Up*Sin(t*Tau);
                int n=fx.Vertex(lens+rim*.44f,phase,0,t);
                fx.Vertex(lens+Vector3.right*12+rim*1.95f,phase,1,t);
                if(j>0)fx.Quad(n-2,n-1,n+1,n);
            }
            Turned(architecture,H(14.05f),.21f*scale,1.51f,1.51f,SeaInk);
            Turned(architecture,H(14.25f),1.49f*scale,1.55f,.08f,CobaltTile,24);
            Bead(metal,H(15.7f),.26f,SunGold,10);
            Rod(metal,H(15.71f),H(17.16f),.049f,SunGold);
            Pennant(H(17.19f),axis*side,2.41f,ClayTile);
        }

        void Dial(Vector3 foot, Vector3 tangent, int side)
        {
            var hub=foot+Up*4.32f;
            var face=(-tangent-Vector3.Cross(Up,tangent)*side*.37f).normalized;
            var right=Vector3.Cross(Up,face);
            Turned(architecture,foot-Up*.98f,1.42f,2.06f,1.82f,LimeWash);
            Turned(metal,foot+Up*.43f,.22f,1.76f,1.63f,SunGold);
            Turned(architecture,foot+Up*.64f,1.89f,1.28f,.76f,CobaltTile);
            Hoop(metal,hub,right,Up,2.17f,.145f,SunGold,40);
            Hoop(metal,hub,right,Up,1.75f,.081f,Copper,32);
            for(int i=0;i<24;i++)
            {
                float t=Tau*i/24;
                var ray=right*Cos(t)+Up*Sin(t);
                var cross=Vector3.Cross(face,ray);
                float reach=i%2==0?2.95f:2.55f;
                int n=metal.Vertex(hub+2.17f*ray-.18f*cross,Copper);
                metal.Vertex(hub+reach*ray,SunGold);
                metal.Vertex(hub+2.17f*ray+.18f*cross,Copper);
                metal.Vertex(hub+2.34f*ray+face*.12f,SunGold);
                metal.Tri(n,n+1,n+3); metal.Tri(n+1,n+2,n+3);
                Rod(metal,hub+ray*(i%2==0?1.39f:1.55f),hub+ray*2.12f,.049f,SunGold,5);
                if(i%3==0)Rod(metal,hub+ray*.45f,hub+ray*1.76f,.039f,SunGold,5);
            }
            Bead(light,hub,.51f,C(0xffc520),13);
            Halo(fx,hub+face*.42f,right,2.11f);
            Tube(metal,hub,hub+face*.94f+Up*.56f,hub+face*1.71f+Up*1.09f,.18f,.015f,SunGold,Copper,3,7);
        }
    }
}
