using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    public sealed partial class SkyTrailImporter
    {
        // Shell fragments with a shadow edge and a sun-facing chip. Wrap the
        // footprint as well as its centre so the filtered sand has no seams.
        static void AddShellGrit(Color32[] pixels,int size,System.Random random)
        {
            for(int i=0;i<3550;i++)
            {
                int x=random.Next(size),y=random.Next(size);
                float r=i%11==0 ? 5.38f : i%5==0 ? 3.28f : 1.94f;
                float angle=i*2.39996f,dx=Cos(angle),dy=Sin(angle);
                int reach=CeilToInt(r);
                for(int a=-reach;a<=reach;a++)
                for(int b=-reach;b<=reach;b++)
                {
                    float u=(a*dx+b*dy)/r, v=(b*dx-a*dy)*1.61f/r;
                    float d=u*u+v*v;
                    if(d>=1)continue;
                    int at=((y+b+size)%size)*size+(x+a+size)%size;
                    float grit=i%4==0 ? .29f : .63f;
                    float tone=Lerp(pixels[at].r/255f,grit+.29f*(b/r)-.17f*d,1-Ease(.54f,1,d));
                    byte c=(byte)(Clamp01(tone)*255);
                    pixels[at]=new Color32(c,c,c,255);
                }
            }
        }

        // Tiny fan shells and golden grains along the actual curve of the verge.
        // Leave the central jump and finish lanes entirely clear.
        void HarborShells(float start,float end)
        {
            var rng=new System.Random(218+(int)start);
            float Pick(float a,float b)=>Lerp(a,b,(float)rng.NextDouble());
            for(int side=-1;side<=1;side+=2)
            for(float s=start+Pick(.13f,1.14f);s<Min(676,end);s+=Pick(1.05f,2.1f))
            {
                float x=(2.51f+.16f*Sin(.78f*s)+Pick(-.33f,.46f))*side;
                var center=HarborPoint(s,x);
                var dir=Radial(s*5);
                var axis=Vector3.Cross(Up,dir);
                Color shell=side>0 ? C(0xfeb498) : C(0xffe6c1);
                if(rng.Next(3)==0)
                {
                    float length=Pick(.17f,.27f);
                    int n=grass.Vertex(center+Up*.04f,C(0xb6754f));
                    for(int i=0;i<=12;i++)
                    {
                        float a=-.84f+1.68f*i/12;
                        var d=(axis*Sin(a)+dir*Cos(a))*length;
                        float crest=i%2==0?0:1;
                        int k=grass.Vertex(center+d*.63f+Up*(.071f+.022f*crest),shell*(.65f+.35f*crest));
                        grass.Vertex(center+d*(1+.064f*crest)+Up*.038f,shell*(.89f+.26f*crest));
                        if(i==0)continue;
                        grass.Tri(n,k-2,k);
                        grass.Quad(k-2,k-1,k+1,k);
                    }
                }
                for(int j=0;j<4;j++)
                {
                    var p=center+Radial(j*2.39f)*Pick(.13f,.46f);
                    var r=Pick(.026f,.073f);
                    Ellipsoid(grass,p+Up*.012f,new Vector3(r*1.35f,r*.52f,r*.79f),
                        j%2==0 ? SailIvory : C(0xc6763e),5,3);
                }
            }
        }

        // The hull is common to the vessels. On the water the deck boards
        // follow its exact shear and beam with brass rails above the bulwark.
        void HarborRigging(Vector3 p,Vector3 right,Vector3 bow,float size,Color sail)
        {
            Vector3 At(float x,float y,float z)=>p+size*(x*right+y*Up+z*bow);
            void Spar(Vector3 a,Vector3 b,float radius,Color tint)=>
                Rod(wood,a,b,radius*size,tint,6);
            void Rope(Vector3 a,Vector3 b,float r=.003f)=>
                Rod(wood,a,b,r*size,C(0xffd791),4);
            var trim=Color.Lerp(sail,SeaInk,.25f);
            var ochre=C(0xffab43);
            const int strips=18;
            for(int i=0;i<strips;i++)
            {
                float a=i/(float)strips,b=(i+1f)/strips;
                HullSection(a,out float first,out float h0);
                HullSection(b,out float last,out float h1);
                float z0=a-.5f,z1=b-.5f;
                var board=Color.Lerp(Teak,ochre,i%2==0?.48f:.64f);
                Panel(wood,At(-first,h0,z0),At(first,h0,z0),At(last,h1,z1),At(-last,h1,z1),
                    board*.82f,board);
                for(int side=-1;side<=1;side+=2)
                {
                    var x0=side*first;
                    var x1=side*last;
                    var foot=At(x0,h0,z0);
                    var edge=At(x1,h1,z1);
                    var post=foot+Up*size*.062f;
                    var next=edge+Up*size*.062f;
                    Rod(metal,foot,edge,.007f*size,SunGold,5);
                    Spar(post,next,.0061f,trim);
                    Rope(foot+Up*size*.031f,edge+Up*size*.031f);
                    Spar(foot,post,.0056f,Teak);
                    if (i%3==0) Bead(metal,post,.009f*size,SunGold,5);
                    var lower=At(x0*.934f,h0-.089f,z0*.976f);
                    var lowerEnd=At(x1*.934f,h1-.089f,z1*.976f);
                    Rod(architecture,lower,lowerEnd,.0066f*size,sail,5);
                    if(i>=4 && i<=14 && i%2==0)
                    {
                        var center=At(x0*.961f,h0-.055f,z0*.981f);
                        Hoop(metal,center,bow,Up,size*.021f,size*.0055f,SunGold,10);
                        Bead(light,center-right*(side*.006f*size),.017f*size,C(0xffd453),7);
                    }
                }
            }

            // Slatted aft cabin, striped life buoys and glazed quarter lights.
            var house=At(0,.202f,-.292f);
            Block(wood,house,bow,size*.194f,size*.163f,size*.197f,Teak);
            Block(architecture,house+Up*.078f*size,bow,size*.223f,size*.017f,size*.231f,SailIvory);
            Block(architecture,house+Up*.092f*size,bow,size*.239f,size*.018f,size*.247f,trim);
            for (int side=-1;side<=1;side+=2)
            {
                for(int i=-1;i<=1;i++)
                {
                    var glass=house+size*(right*.1f*side+Up*.023f+bow*i*.057f);
                    HarborGlass(glass,bow,.045f*size,.055f*size);
                    Spar(glass+Up*.031f*size-bow*.026f*size,glass+Up*.031f*size+bow*.026f*size,.004f,SailIvory);
                }
                var buoy=At(.182f*side,.138f,-.126f);
                Hoop(architecture,buoy,bow,Up,.048f*size,.012f*size,ClayTile,16);
                for (int i=0;i<4;i++)
                {
                    float a=PI*.5f*i+.48f;
                    Vector3 OnHoop(float v)=>buoy+(bow*Cos(v)+Up*Sin(v))*(.048f*size);
                    Rod(architecture,OnHoop(a-.19f),OnHoop(a+.19f),.013f*size,SailIvory,7);
                }
                Rope(buoy+Up*.048f*size,At(.157f*side,.17f,-.197f));
            }

            var mast=At(0,1.07f,.05f);
            Spar(At(0,.1f,.05f),mast,.015f,Teak);
            Spar(At(0,.32f,.06f),At(0,.32f,-.438f),.009f,Teak);
            Spar(At(0,.133f,.39f),At(0,.244f,.653f),.011f,Teak);
            Rope(mast,At(0,.244f,.653f));
            Rope(mast,At(0,.18f,-.46f));
            Bead(metal,mast,size*.028f,SunGold,8);
            Pennant(mast-Up*(.018f*size),-bow,size*.26f,sail);
            Bunting(mast-Up*.078f*size,At(0,.257f,-.494f),size*.047f,6,size*.061f,
                new[]{SunGold,sail,SailIvory,Turquoise});
            for(int side=-1;side<=1;side+=2)
            {
                var joint=At(side*.17f,.112f,.082f);
                var top=At(side*.012f,.789f,.05f);
                var a=joint-bow*size*.081f;
                var b=joint+bow*size*.083f;
                Rope(a,top,.0037f);
                Rope(b,top,.0037f);
                for(int i=1;i<=7;i++)
                    Rope(Vector3.Lerp(a,top,i*.092f),Vector3.Lerp(b,top,i*.092f),.0025f);
            }

            // A bowed main and a smaller jib. Separate cloth panels keep
            // the hems and cream borders crisp when seen from either beam.
            for(int wing=0;wing<=1;wing++)
            {
                Vector3 Sail(float u,float t)
                {
                    float z=wing==0 ? .032f-u*.452f*(1-.844f*t) : .064f+u*.48f*(1-.96f*t);
                    float y=wing==0 ? .336f+.632f*t+.016f*u : .241f+.572f*t+.063f*u;
                    float curve=Sin(u*PI)*(.88f+.12f*Sin(t*PI));
                    float x=(.004f+.138f*curve+.007f*Sin(u*5*PI))*(1-.87f*t);
                    return At(x,y,z);
                }
                for(int row=0;row<8;row++)
                {
                    Color fabric=wing==0 ? row==0 || row==6 ? SailIvory : sail
                        : row==1 || row==5 ? sail : SailIvory;
                    float t=row/8f;
                    for(int i=0;i<=10;i++)
                    {
                        float u=i*.1f;
                        float shade=.74f+.3f*Sin(u*PI)+.086f*Sin(u*5*PI);
                        int n=architecture.Vertex(Sail(u,t),fabric*(shade*.91f));
                        architecture.Vertex(Sail(u,t+.125f),fabric*shade);
                        if(i>0) architecture.Quad(n-2,n-1,n+1,n);
                    }
                    Rope(Sail(1,t),Sail(1,t+.125f));
                    if(row==0 || row==7)
                    {
                        float edge=row==0 ? 0 : 1;
                        for(int i=0;i<8;i++)Rope(Sail(i*.125f,edge),Sail((i+1)*.125f,edge));
                    }
                }
                if(wing!=0)continue;
                // Two-sided stitched sun following the curvature of the main.
                for (int side=-1;side<=1;side+=2)
                {
                    Vector3 Sun(float a,float r)=>Sail(.49f+r*Cos(a),.404f+r*.49f*Sin(a))+right*(side*size*.006f);
                    int hub=architecture.Vertex(Sun(0,0),SailIvory);
                    for(int i=0;i<24;i++)
                    {
                        float a=i*Tau/24,b=(i+1)*Tau/24;
                        int n=architecture.Vertex(Sun(a,.127f),SunGold);
                        architecture.Vertex(Sun(b,.127f),SunGold);
                        architecture.Tri(hub,n,n+1);
                        if(i%2==0)
                        {
                            architecture.Vertex(Sun(a,.162f),SailIvory);
                            architecture.Vertex(Sun((a+b)*.5f,.258f),SunGold);
                            architecture.Vertex(Sun(b,.162f),SailIvory);
                            architecture.Tri(n+2,n+3,n+4);
                        }
                    }
                }
            }
        }
    }
}
