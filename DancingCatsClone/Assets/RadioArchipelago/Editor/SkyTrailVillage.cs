using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    public sealed partial class SkyTrailImporter
    {
        void Sunflower(Vector3 foot,Vector3 face,float h,float r,Color petal)
        {
            CoastalBloom(foot,face,h,r,petal,true);
            var centre=foot+Up*h+face*(h*.14f);
            var normal=(face+Up*.24f).normalized;
            var edge=Vector3.Cross(Up,face).normalized;
            var high=Vector3.Cross(normal,edge);
            // A second short row of turned petals and raised sunflower seeds.
            for(int j=0;j<7;j++)
            {
                float a=Tau*(j+.21f)/7;
                var d=edge*Cos(a)+high*Sin(a);
                var root=centre+r*(d*.29f+normal*.09f);
                Blade(root,r*(d*.45f+normal*.16f),Vector3.Cross(normal,d)*r*.108f,
                    C(0xf48809),C(0xffcb13));
            }
            if(r<.3f)return;
            for(int j=0;j<12;j++)
            {
                float a=j*2.39996f;
                float spread=.29f*Sqrt((j+.5f)/12);
                var seed=centre+r*((edge*Cos(a)+high*Sin(a))*spread+normal*(.262f-.29f*spread));
                int n=grass.Vertex(seed-edge*r*.052f,C(0x753120));
                grass.Vertex(seed+edge*r*.047f,C(0x864028));
                grass.Vertex(seed+high*r*.067f,C(0xf79d18));
                grass.Tri(n,n+1,n+2);
            }
        }

        // The tall pastry-shop gable is asymmetric. Its ridge sits off centre,
        // the hips dip, then curl up again at all four corners like a pagoda.
        // UV.y 5..6 keeps the glazed tiles in the existing joinery atlas.
        void HarborTileRoof(Vector3 top,Vector3 face,float width,float depth,Color tile,
            Color plaster,float hand,bool distant)
        {
            Vector3 axis=Vector3.Cross(Up,face);
            float peak=width*(.515f+.073f*Cos(top.z*.59f));
            float offset=hand*width*.115f;
            float half=width*.641f;
            float overhang=depth*.5f+.48f;
            Vector3 ridge=top+Up*.07f;
            Vector3 Surface(int sign,float slope,float along)
            {
                float v2=along*along;
                float r=slope*slope;
                float curl=(.33f+.27f*v2)*r*r*r;
                float x=Lerp(offset,sign*half,slope)+sign*.14f*r*v2;
                float height=peak*Pow(1-slope,2.1f)+.21f+curl+.22f*v2+.16f*sign*slope*hand;
                return ridge+axis*x+Up*height+face*(along*overhang);
            }

            Color icing=LimeWash;
            var caramel=Color.Lerp(Teak,tile,.26f);
            int steps=distant?8:12;
            int runs=distant?4:8;
            for(int sign=-1;sign<=1;sign+=2)
            {
                // Duplicate only the edge of each course to make the lower
                // edge of a tile cast a thin lip, all in one material batch.
                for (int i=0;i<steps;i++)
                {
                    float u=i/(float)steps,v=(i+1f)/steps;
                    var row=tile*(.97f+.11f*Sin(i*1.27f+top.x));
                    for (int j=0;j<=runs;j++)
                    {
                        float t=j/(float)runs;
                        float z=2*t-1;
                        var lower=Surface(sign,v,z);
                        var ledge=!distant && i%2==1 ? Up*.058f : Vector3.zero;
                        int k=architecture.Vertex(Surface(sign,u,z),row*.87f,t*2,6-u);
                        architecture.Vertex(lower+ledge,row*1.14f,t*2,6-v);
                        architecture.Vertex(lower,row*.63f,t*2,6-v);
                        if(j==0)continue;
                        architecture.Quad(k-3,k-2,k+1,k);
                        if(ledge.y>0) architecture.Quad(k-2,k-1,k+2,k+1);
                    }
                }
                for(int j=0;j<runs;j++)
                {
                    var a=Surface(sign,1,2*j/(float)runs-1);
                    var b=Surface(sign,1,2*(j+1f)/runs-1);
                    Rod(wood,a-Up*.071f,b-Up*.071f,.135f,caramel,5);
                    Rod(architecture,a,b,.084f,icing,5);
                    if (!distant)
                        Tube(architecture,a,b*.5f+a*.5f-Up*.44f,b,.044f,.044f,icing,icing,5,4);
                }

                for (int end=-1;end<=1;end+=2)
                {
                    var gable=ridge+face*(depth*.5f*end);
                    float plane=depth*.5f*end/overhang;
                    for(int i=0;i<steps;i++)
                    {
                        float u=i/(float)steps,v=(i+1f)/steps;
                        var a=Surface(sign,u,plane);
                        var b=Surface(sign,v,plane);
                        // Close the gable behind the overhang with darker
                        // biscuit edges. The front and rear walls are solid.
                        Panel(architecture,a-Up*(a.y-gable.y),b-Up*(b.y-gable.y),
                            b,a,plaster*.88f,plaster*.72f);
                        var lip=Surface(sign,u,end);
                        var next=Surface(sign,v,end);
                        Rod(wood,lip-Up*.063f,next-Up*.063f,.142f,caramel,6);
                        var rim=face*(end*.106f);
                        Rod(architecture,lip+rim,next+rim,.091f,icing,6);
                        if(end<0 || distant)continue;
                        if(i%2==0)
                        {
                            var drop=lip+rim-Up*.15f;
                            Ellipsoid(architecture,drop,new Vector3(.093f,.216f,.093f),icing,6,4);
                        }
                        if(i%3==1)
                            Bead(metal,lip+rim*1.94f,.088f,i%2==0?SunGold:tile,6);
                    }
                    var corner=Surface(sign,1,end);
                    Bead(metal,corner,.144f,SunGold,6);
                    if (end>0 && !distant)
                    {
                        Rod(wood,corner,corner-Up*.43f,.025f,Teak,4);
                        Turned(metal,corner-Up*.46f,.1f,.14f,.07f,Copper,7);
                        Ellipsoid(light,corner-Up*.59f,new Vector3(.124f,.18f,.124f),C(0xffbf43),7,4);
                        Bead(metal,corner-Up*.79f,.069f,SunGold,6);
                    }
                }
            }
            for(int i=0;i<runs;i++)
            {
                var a=Surface(1,0,2*i/(float)runs-1);
                var b=Surface(1,0,2*(i+1f)/runs-1);
                Rod(architecture,a,b,.164f,i%2==0 ? tile*1.23f : tile,8);
            }
            // Round cross-light and gilded trim in the sun-facing gable.
            var portal=top+face*(depth*.5f+.06f)+axis*(offset*.78f)+Up*(.37f+peak*.31f);
            var trim=tile*.31f;
            for(int i=0;i<16;i++)
            {
                Vector3 Edge(int j)=>axis*Cos(j*Tau/16)+Up*Sin(j*Tau/16);
                int n=architecture.Vertex(portal,C(0xffe691));
                architecture.Vertex(portal+Edge(i)*.426f,C(0xf48b22));
                architecture.Vertex(portal+Edge(i+1)*.426f,C(0xffbd3c));
                architecture.Tri(n,n+1,n+2);
            }
            Hoop(architecture,portal,axis,Up,.46f,.088f,icing,16);
            Rod(wood,portal-axis*.42f,portal+axis*.42f,.036f,trim,5);
            Rod(wood,portal-Up*.42f,portal+Up*.42f,.036f,trim,5);
            if(!distant)
            {
                var spire=Surface(1,0,1);
                Bead(metal,spire,.179f,SunGold);
                Hoop(metal,spire+Up*.28f,axis,Up,.18f,.04f,SunGold,12);
            }

            // Curved striped chimney on the longer of the two pitches.
            var stack=Surface(-(int)hand,.43f,-.41f)-Up*.29f;
            Vector3 Flue(float t)=>stack+Up*(t*2.02f)-axis*(hand*.42f*t*t);
            int courses=distant?4:7;
            for(int i=0;i<courses;i++)
                Rod(architecture,Flue(i/(float)courses),Flue((i+1f)/courses),.23f,
                    i%2==0?ClayTile:icing,8);
            var cap=Flue(1);
            Turned(architecture,cap-Up*.095f,.23f,.334f,.39f,tile,10);
            Turned(architecture,cap+Up*.135f,.105f,.317f,.322f,icing,10);
            Turned(architecture,cap+Up*.24f,.014f,.244f,.244f,SeaInk,10);
        }

        // Shear the entire assembled cottage as one piece, including the
        // shutters, planters and icing, so fittings never detach from the wall.
        void LeanCottage(Batch batch,int start,Vector3 foot,Vector3 axis,float hand,float width,float height)
        {
            for(int i=start;i<batch.vertices.Count;i++)
            {
                var p=batch.vertices[i];
                float x=Vector3.Dot(p-foot,axis);
                batch.vertices[i]=p+axis*(hand*.094f*width*(p.y-foot.y)/height)-Up*(hand*.079f*x);
            }
        }

        void HarborGlass(Vector3 center,Vector3 axis,float w,float h)
        {
            Vector3 x=axis*w*.5f, y=Up*h*.5f;
            int n=architecture.Vertex(center-x-y,SeaInk,0,10);
            architecture.Vertex(center+x-y,SeaInk,1,10);
            architecture.Vertex(center+x+y,SeaInk,1,11);
            architecture.Vertex(center-x+y,SeaInk,0,11);
            architecture.Quad(n,n+1,n+2,n+3);
        }

        void HarborWindow(Vector3 center,Vector3 face,Color tile,bool distant,bool planter)
        {
            var axis=Vector3.Cross(Up,face);
            // Recessed glazing and individual splayed louvers. Keep the dark
            // line of the reveals visible from the side as the camera passes.
            Block(architecture,center+face*.022f,axis,.96f,1.31f,.082f,tile*.61f);
            HarborGlass(center+face*.068f,axis,.79f,1.13f);
            Block(architecture,center+face*.09f,axis,.055f,1.17f,.044f,SailIvory);
            Block(architecture,center+face*.096f,axis,.81f,.068f,.047f,SailIvory);
            Block(architecture,center-Up*.68f+face*.096f,axis,1.3f,.11f,.41f,LimeWash);
            Block(architecture,center+Up*.685f+face*.06f,axis,1.16f,.12f,.25f,SailIvory);
            for (int s=-1;s<=1;s+=2)
            {
                Block(architecture,center+Up*(.579f*s)+face*.091f,axis,.89f,.054f,.055f,SailIvory);
                Block(architecture,center+axis*(s*.424f)+face*.093f,axis,.061f,1.22f,.054f,LimeWash);
                var shutter=center+axis*(s*.638f)+face*.115f;
                var direction=(axis+face*(.38f*s)).normalized;
                Block(wood,shutter,direction,.331f,1.24f,.091f,tile*.67f);
                if (distant)continue;
                for(int i=-1;i<=1;i+=2)
                {
                    Block(wood,shutter+direction*(.14f*i)+face*.054f,direction,.046f,1.24f,.048f,tile*1.19f);
                    Block(metal,shutter-axis*(.142f*s)+face*.07f+Up*.49f*i,direction,.118f,.065f,.068f,SeaInk);
                }
                for(int j=0;j<9;j++)
                {
                    var p=shutter+Up*(j*.127f-.577f)+face*.11f;
                    var half=direction*.129f;
                    var slope=Up*.112f-face*.061f;
                    Panel(wood,p-half,p+half,p+half+slope,p-half+slope,tile*.69f,tile*1.32f);
                }
            }
            if (!planter || distant)return;
            var ledge=center-Up*.56f+face*.205f;
            Block(architecture,ledge,axis,.94f,.205f,.28f,ClayTile);
            Block(architecture,ledge+Up*.076f,axis,1.03f,.074f,.315f,C(0xff9a5d));
            for(int i=0;i<7;i++)
            {
                var stem=ledge+axis*((i-3)*.125f)+Up*.07f;
                var d=face*.23f+axis*(.17f*Sin(i));
                Blade(stem,d+Up*.21f,Vector3.Cross(Up,d)*.33f,C(0x07503a),C(0x7db124));
                Bead(foliage,stem+d*.47f+Up*(.21f+.046f*Cos(i*3)),.084f,i%3==0?SailIvory:C(0xf53473),5);
            }
        }

        void HarborPorch(Vector3 wall,Vector3 face,Color tile)
        {
            var axis=Vector3.Cross(Up,face);
            Block(architecture,wall+face*.24f,axis,1.69f,.28f,.83f,SailIvory);
            Block(architecture,wall+face*.47f-Up*.12f,axis,1.83f,.18f,.89f,C(0xe4cfae));
            for(int i=-1;i<=1;i+=2)
            {
                var pillar=wall+axis*(i*.73f)+face*.045f;
                Block(architecture,pillar+Up*1.07f,axis,.13f,1.89f,.21f,LimeWash);
                Block(architecture,pillar+Up*2.03f,axis,.22f,.11f,.26f,SailIvory);
            }
            for(int i=-3;i<=3;i++)
                Block(wood,wall+axis*(.168f*i)+face*.067f+Up*1.07f,axis,.15f,1.74f,.042f,
                    tile*(1+.061f*Cos(i*2.78f)));
            for(int i=0;i<5;i++)
            {
                float a=PI*(i+1)/6;
                var root=wall+Up*2.01f+face*.10f;
                Rod(wood,root,root+(axis*Cos(a)+Up*Sin(a))*.61f,.031f,SailIvory,5);
            }
            Hoop(metal,wall+Up*1.34f+face*.108f,axis,Up,.117f,.018f,SunGold,10);
        }

        void HarborRock(Vector3 foot,float r,Color color)
        {
            float phase=foot.x*.371f+foot.z*.264f;
            var axis=Radial(phase);
            int top=cliffs.Vertex(foot+Up*.79f*r,color*1.09f);
            int bottom=cliffs.Vertex(foot-Up*.74f*r,color*.39f);
            const int steps=11;
            for(int i=0;i<steps;i++)
            {
                float a=i*Tau/steps;
                var d=Radial(a)*r*(.94f+.096f*Sin(3*a+phase)+.087f*Cos(4*a));
                float h=.71f+.086f*Cos(2*a+phase);
                var cap=Color.Lerp(color,C(0x92be66),.39f*Max(0,Cos(3*a+phase)));
                int n=cliffs.Vertex(foot+d*.82f-Up*r*.61f,color*.41f);
                cliffs.Vertex(foot+d+Up*r*.03f,color*.78f);
                cliffs.Vertex(foot+d*.94f+Up*r*h*.54f,color);
                cliffs.Vertex(foot+d*.67f+axis*.09f*r+Up*r*h,cap*1.17f);
                int next=bottom+1+4*((i+1)%steps);
                for(int j=0;j<3;j++)cliffs.Quad(n+j,n+j+1,next+j+1,next+j);
                cliffs.Tri(bottom,n,next);cliffs.Tri(top,next+3,n+3);
            }
        }

        void LanternGallery(Vector3 basePoint, Vector3 tangent,float scale)
        {
            Vector3 H(float y)=>basePoint+Up*y*scale;
            var axis=Vector3.Cross(Up,tangent);
            for(int i=0;i<16;i++)
            {
                var ray=Radial(i*Tau/16);
                Tube(metal,H(10.24f)+ray*1.39f,H(11.02f)+ray*1.64f,H(11.4f)+ray*2.13f,
                    .12f,.071f,SeaInk,SunGold,4,5);
                Rod(metal,H(14.25f)+ray*1.53f,H(15.71f)+ray*.084f,.041f,SunGold,5);
                if(i%2!=0)continue;
                var center=H(1.71f)+ray*2.14f;
                Hoop(metal,center,Vector3.Cross(Up,ray),Up,.21f,.047f,SunGold,12);
                Ellipsoid(architecture,center-ray*.038f,Vector3.one*.202f,SeaInk,8,5);
            }
            for(int i=0;i<5;i++)
            {
                var wall=H(1.94f+2.01f*i)-tangent*(2.15f-.163f*i);
                HarborGlass(wall-tangent*.019f,axis,.33f,.71f);
                for(int j=-1;j<=1;j+=2)
                    Block(architecture,wall+axis*.23f*j,axis,.082f,.97f,.21f,SailIvory);
                Block(architecture,wall+Up*.445f,axis,.59f,.094f,.22f,SailIvory);
            }
            for(int i=-2;i<=2;i++)
            {
                float angle=i*.51f;
                var p=H(.68f)+(axis*Cos(angle)-tangent*Sin(angle))*2.43f;
                Bead(metal,p,.119f,SunGold);
            }
            Hoop(metal,H(14.12f),Vector3.right,Vector3.forward,1.54f,.051f,SunGold);
            Hoop(metal,H(.96f),Vector3.right,Vector3.forward,2.17f,.064f,SunGold);
        }
    }
}
