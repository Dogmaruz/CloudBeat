using System;
using System.Collections.Generic;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    public static partial class CourierCloudHats
    {
        sealed class Tailor
        {
            const int Cream=0xFFF4DC, White=0xFFFCF5, Cherry=0xEE3048, Cranberry=0xB4163C;
            const int Ink=0x362638, Bark=0x723931, Fawn=0xCC7F48, Toffee=0xF5AE61, Blush=0xFF9296;
            const int Gold=0xFFD044, Leaf=0x269E60, Lime=0x8ACE53, Mint=0x76EAAA, Violet=0x9E6ADB, Iris=0xCC9AFF;
            const float Pi=Mathf.PI, Tau=2*Mathf.PI;
            readonly Head head;
            readonly float w,d,h,unit;
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<List<int>> groups = new List<List<int>>();
            readonly List<(int start,int count)> seams = new List<(int,int)>();
            public readonly List<int> Colours = new List<int>();
            public Tailor(Head cut)
            {
                head=cut; w=cut.width; d=cut.depth; h=cut.rise;
                unit=Mathf.Clamp((w+d+h)/1.66f,.84f,1.15f);
            }

            public Mesh Make(Style style)
            {
                switch (style)
                {
                    case Style.Reindeer: Reindeer(); break;
                    case Style.Santa: Santa(); break;
                    case Style.Frog: Frog(); break;
                    case Style.Kitten: Kitten(); break;
                    case Style.Berry: Berry(); break;
                    case Style.Bear: Bear(); break;
                }
                // Leave the rear of the crown seated. The three shorter foreheads
                // need extra clearance at the front for the upper edge of the eyes.
                if (style!=Style.Reindeer)
                    for (int i=0; i<vertices.Count; ++i)
                    {
                        float z=vertices[i].z;
                        float lift=head.forehead*Mathf.Clamp((z/d+1)*.55f,0,1);
                        vertices[i]+=Vector3.up*(z*.1f+lift);
                    }
                var mesh=new Mesh();
                mesh.SetVertices(vertices); mesh.SetUVs(0,uv);
                mesh.subMeshCount=groups.Count;
                for (int i=0; i<groups.Count; ++i) mesh.SetTriangles(groups[i],i,false);
                mesh.RecalculateNormals();
                var normals=mesh.normals;
                foreach (var seam in seams)
                {
                    int first=seam.start, end=first+seam.count;
                    if ((vertices[first]-vertices[first+1]).sqrMagnitude<1e-12f)
                    {
                        Vector3 average=Vector3.zero;
                        for (int i=first;i<=end;i++) average+=normals[i];
                        average.Normalize();
                        for (int i=first;i<=end;i++) normals[i]=average;
                    }
                    else normals[first]=normals[end]=(normals[first]+normals[end]).normalized;
                }
                mesh.normals=normals;
                mesh.RecalculateBounds();
                return mesh;
            }

            // u follows the circumference, v follows the knit rows. Duplicate the
            // seam to wrap the stitch pattern while sharing shaded normals there.
            void Surface(int colour,int rings,int steps,Func<float,float,Vector3> point)
            {
                int slot=Colours.IndexOf(colour);
                if (slot<0) { slot=Colours.Count; Colours.Add(colour); groups.Add(new List<int>()); }
                var indices=groups[slot];
                int first=vertices.Count;
                float length=0, circumference=0;
                for (int i=0;i<8;i++)
                {
                    length+=Vector3.Distance(point(i/8f,0),point((i+1)/8f,0));
                    circumference+=Vector3.Distance(point(.5f,i*Tau/8),point(.5f,(i+1)*Tau/8));
                }
                float loops=Mathf.Max(1,Mathf.Round(circumference/.19f)), rows=Mathf.Max(.45f,length/.17f);
                for (int i=0;i<=rings;i++)
                {
                    seams.Add((vertices.Count,steps));
                    for (int j=0;j<=steps;j++)
                    {
                        vertices.Add(point(i/(float)rings, j==steps ? 0 : j*Tau/steps));
                        uv.Add(new Vector2(loops*j/steps,rows*i/rings));
                    }
                }
                for (int i=0;i<rings;i++)
                for (int j=0;j<steps;j++)
                {
                    int a=first+i*(steps+1)+j, b=a+steps+1;
                    Triangle(a,b,a+1); Triangle(a+1,b,b+1);
                }
                void Triangle(int a,int b,int c)
                {
                    if (Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]).sqrMagnitude<1e-18f) return;
                    indices.Add(a); indices.Add(b); indices.Add(c);
                }
            }

            Vector3 N(float x,float y,float z) => new Vector3(x*w,y*h,z*d);
            static float Radius(float y) => Mathf.Pow(Mathf.Max(0,1-Mathf.Pow(Mathf.Max(0,(y-.155f)/.845f),2.2f)),.45f);
            Vector3 Front(float x,float y,float relief=0)
            {
                float r=Radius(y);
                return N(x,y,Mathf.Sqrt(Mathf.Max(0,r*r-x*x))) + Vector3.forward*relief;
            }
            void Dome(int colour)
            {
                Surface(colour,20,48,(t,a)=>{
                    float y=Mathf.Sin(t*Pi*.5f), r=Radius(y);
                    return N(r*Mathf.Cos(a),y,r*Mathf.Sin(a));
                });
            }
            // Radially rolled hem. A small periodic relief gives the cuff actual ribs.
            void Cuff(int colour,float radius,float y,float height,float thickness,int ribs=0)
            {
                Surface(colour,12,ribs>0 ? ribs*4 : 56,(t,a)=>{
                    float b=Tau*(t-.5f);
                    float r=radius+thickness*Mathf.Cos(b);
                    if (ribs>0) r+=.009f*Mathf.Cos(a*ribs)*Mathf.Max(0,Mathf.Cos(b));
                    return N(r*Mathf.Cos(a),y+height*Mathf.Sin(b),r*Mathf.Sin(a));
                });
            }
            void Ball(int colour,Vector3 centre,Vector3 radii,float angle=0,int steps=16,float fluff=0)
            {
                var rotation=Quaternion.AngleAxis(angle,Vector3.forward);
                Surface(colour,Mathf.Max(6,steps/2),steps,(t,a)=>{
                    float r=Mathf.Sin(t*Pi);
                    var p=new Vector3(r*Mathf.Cos(a),-Mathf.Cos(t*Pi),r*Mathf.Sin(a));
                    float f=1+fluff*r*(Mathf.Sin(7*a+4*t)*Mathf.Cos(5*Pi*t)+.45f*Mathf.Sin(12*a-7*t));
                    return centre + rotation*Vector3.Scale(radii,p)*f;
                });
            }
            void Bead(int colour,Vector3 centre,float size,int steps=12) => Ball(colour,centre,Vector3.one*size,0,steps);
            void Stroke(int colour,Func<float,Vector3> path,float start,float end,int rings=10,int sides=8)
            {
                Surface(colour,rings,sides,(t,a)=>{
                    Vector3 tangent=(path(Mathf.Min(1,t+.002f))-path(Mathf.Max(0,t-.002f))).normalized;
                    Vector3 x=Vector3.Cross(tangent,Vector3.forward).normalized, z=Vector3.Cross(x,tangent);
                    return path(t)+Mathf.Lerp(start,end,t)*(Mathf.Cos(a)*x+Mathf.Sin(a)*z);
                });
                Bead(colour,path(0),start,8); Bead(colour,path(1),end,8);
            }
            void Holly(Vector3 centre,float scale)
            {
                foreach (int side in new[]{-1,1})
                {
                    Ball(Leaf,centre+new Vector3(side*.07f,.04f,0)*scale,new Vector3(.047f,.102f,.035f)*scale,-side*53);
                    Ball(Lime,centre+new Vector3(side*.077f,.043f,.025f)*scale,new Vector3(.011f,.069f,.013f)*scale,-side*53,10);
                    Bead(Cranberry,centre+new Vector3(side*.037f,0,.048f)*scale,.049f*scale);
                }
                Bead(Cherry,centre+new Vector3(0,.05f,.058f)*scale,.044f*scale);
            }

            void Reindeer()
            {
                var cut=head;
                Vector3 Arch(float a,float offset)
                {
                    float s=Mathf.Sin(a), c=Mathf.Cos(a);
                    return new Vector3(s*(cut.earX+.092f+cut.flare*c+offset),
                        c*(cut.arch+offset),cut.lean*c*c);
                }
                // The path goes from left cup to right cup. Reverse the section's
                // depth direction so the outside of the arch is front-facing.
                void Band(int colour,float offset,float width,float depth)
                {
                    Surface(colour,40,14,(t,a)=>Arch((t-.5f)*Pi,offset+width*Mathf.Cos(a))-
                        Vector3.forward*(depth*Mathf.Sin(a)));
                }
                Band(Cream,-.026f,.050f,.092f);
                Band(Cherry,.025f,.045f,.096f);
                Band(Cranberry,.060f,.016f,.046f);
                foreach (int s in new[]{-1,1})
                {
                    float pad=cut.pad;
                    Vector3 Cup(float x,float y,float z) => new Vector3(s*(cut.earX+pad*x),pad*y,pad*z);
                    Ball(Cream,Cup(.31f,0,0),new Vector3(.55f,1.04f,1.04f)*pad,0,28,.045f);
                    Ball(Cherry,Cup(.68f,0,0),new Vector3(.36f,.88f,.88f)*pad,0,26,.017f);
                    Ball(Cranberry,Cup(.92f,0,0),new Vector3(.18f,.61f,.61f)*pad);
                    // Raised snowflake on each outside cup.
                    for (int i=0;i<3;i++)
                    {
                        float a=i*Pi/3;
                        Stroke(Cream,t=>Cup(1.075f,(t-.5f)*.92f*Mathf.Cos(a),(t-.5f)*.92f*Mathf.Sin(a)),
                            .060f*pad,.060f*pad,3,7);
                    }
                    Bead(Gold,Cup(1.095f,0,0),.126f*pad);
                    var basePoint=Arch(s*.69f,.036f);
                    Vector3 Branch(float x,float y,float z=0) => basePoint+new Vector3(s*x,y,z)*unit;
                    Vector3 Stem(float t) => Branch(.066f*t+.106f*t*t,.477f*t,.018f*t);
                    Stroke(Fawn,Stem,.057f*unit,.039f*unit,14,12);
                    Stroke(Fawn,t=>Stem(.31f)+new Vector3(s*(.19f*t-.034f*t*t),.06f*t+.115f*t*t,0)*unit,
                        .044f*unit,.035f*unit);
                    Stroke(Fawn,t=>Stem(.57f)+new Vector3(-s*.104f*t,.143f*t*t,.016f*t)*unit,
                        .041f*unit,.032f*unit);
                    Ball(Fawn,Branch(.108f,.036f,.013f),new Vector3(.086f,.166f,.061f)*unit,-s*56);
                    Ball(Blush,Branch(.123f,.045f,.052f),new Vector3(.052f,.111f,.032f)*unit,-s*56);
                    if (s==1) Holly(basePoint+Vector3.forward*.086f,unit*.85f);
                    else Bead(Gold,Branch(0,0,.082f),.056f*unit);
                }
            }

            void Santa()
            {
                // Cross sections follow the folded point of the cap in a gradual
                // half turn. The first rings surround the whole tucked crown.
                var profile=new (float x,float y,float z,float r,float a)[] {
                    (0,.025f,0,1,0),(0,.28f,0,1,0),(0,.52f,0,.974f,0),
                    (0,.71f,0,.907f,0),(-.012f,.87f,0,.804f,.025f),
                    (-.034f,1.02f,.012f,.664f,.065f),(-.073f,1.13f,.043f,.529f,.14f),
                    (-.14f,1.218f,.08f,.398f,.30f),(-.252f,1.27f,.119f,.324f,.62f),
                    (-.394f,1.308f,.16f,.274f,1.07f),(-.56f,1.303f,.20f,.22f,1.51f),
                    (-.718f,1.263f,.26f,.182f,1.93f),(-.852f,1.169f,.313f,.156f,2.25f),
                    (-.95f,1.049f,.37f,.131f,2.58f),(-1.021f,.916f,.425f,.105f,2.78f),
                    (-1.069f,.77f,.474f,.061f,2.96f),(-1.086f,.678f,.49f,.011f,3.10f)
                };
                Surface(Cherry,profile.Length-1,44,(t,a)=>{
                    var p=profile[Mathf.RoundToInt(t*(profile.Length-1))];
                    float x=p.r*Mathf.Cos(a);
                    return N(p.x+x*Mathf.Cos(p.a),p.y+x*Mathf.Sin(p.a),p.z+p.r*Mathf.Sin(a));
                });
                Cuff(Cream,.988f,.137f,.169f,.109f,24);
                Cuff(White,1.006f,.251f,.059f,.075f);
                Holly(N(.52f,.196f,.963f),unit);
                var bobble=N(-1.082f,.656f,.495f);
                Ball(White,bobble,Vector3.one*(unit*.166f),0,32,.077f);
                for (int i=0;i<10;i++)
                {
                    float a=Tau*i/10;
                    Bead(Cream,bobble+new Vector3(.128f*Mathf.Cos(a),.128f*Mathf.Sin(a),.028f*Mathf.Cos(3*a))*unit,.050f*unit);
                }
            }

            void Frog()
            {
                Dome(0x54C988);
                Surface(0x54C988,7,48,(t,a)=>{
                    float r=Mathf.Lerp(1.195f,.978f,t);
                    return N(r*Mathf.Cos(a),.019f+.255f*t-.025f*Mathf.Sin(t*Pi),r*Mathf.Sin(a));
                });
                // The turned-under fabric remains visible at a low camera angle.
                Surface(Leaf,4,48,(t,a)=>{
                    float r=Mathf.Lerp(.96f,1.187f,t);
                    return N(r*Mathf.Cos(a),.081f-.073f*t,r*Mathf.Sin(a));
                });
                Cuff(Mint,1.18f,.025f,.045f,.046f);
                Cuff(Leaf,1.004f,.252f,.037f,.029f);
                foreach (int s in new[]{-1,1})
                {
                    var eye=N(s*.456f,.877f,.34f);
                    Ball(0x54C988,eye,new Vector3(.183f,.187f,.154f)*unit,0,24);
                    Ball(White,eye+Vector3.forward*(.103f*unit),new Vector3(.146f,.141f,.092f)*unit,0,20);
                    Ball(Ink,eye+new Vector3(-s*.014f,.004f,.177f)*unit,new Vector3(.074f,.081f,.041f)*unit);
                    Bead(White,eye+new Vector3(.024f,.039f,.213f)*unit,.022f*unit,10);
                    Ball(Blush,Front(s*.46f,.433f,.012f),new Vector3(.078f,.033f,.039f)*unit);
                }
                Stroke(Ink,t=>Front(.42f*(t-.5f),.405f+.076f*Mathf.Pow(2*t-1,2),.012f),.015f*unit,.015f*unit,16);
            }

            void Kitten()
            {
                Dome(Iris);
                Cuff(Violet,1,.122f,.157f,.075f,28);
                Cuff(Cream,1.071f,.172f,.029f,.025f);
                foreach (int s in new[]{-1,1})
                {
                    void Ear(int colour,float size,float z)
                    {
                        Surface(colour,18,22,(t,a)=>{
                            float rise=Mathf.Max(0,(t-.22f)/.78f);
                            float foot=Mathf.Min(1,t/.22f)*Pi*.5f;
                            float radius=Mathf.Sin(foot)*Mathf.Pow(1-rise,.56f)*size;
                            return N(s*(.654f+.17f*rise)+.35f*radius*Mathf.Cos(a),
                                .606f+(.742f*rise-.17f*Mathf.Cos(foot))*size,z+.277f*radius*Mathf.Sin(a));
                        });
                    }
                    Ear(Violet,1,.083f); Ear(Blush,.722f,.232f);
                    Stroke(Ink,t=>Front(s*(.22f+.218f*t),.547f+.073f*Mathf.Sin(t*Pi),.011f),.015f*unit,.015f*unit);
                    for (int line=0;line<2;line++)
                    {
                        float y=.432f+line*.071f;
                        Stroke(Cream,t=>Front(s*(.48f+.207f*t),y+.067f*t*(line==0 ? -1 : 1),.01f),.012f*unit,.009f*unit);
                    }
                    Stroke(Ink,t=>Front(s*.131f*t,.462f-.053f*Mathf.Sin(t*Pi),.012f),.010f*unit,.010f*unit);
                }
                Ball(0xD44983,Front(0,.49f,.02f),new Vector3(.052f,.035f,.023f)*unit);
            }

            void Berry()
            {
                Dome(0xF53C69);
                Cuff(Cranberry,1,.087f,.111f,.064f,30);
                Cuff(Blush,1.025f,.17f,.028f,.03f);
                for (int row=0;row<3;row++)
                {
                    int count=14-row*2;
                    float y=.305f+.205f*row;
                    for (int i=0;i<count;i++)
                    {
                        float a=Tau*(i+.48f*(row%2))/count, r=Radius(y);
                        var seed=N(r*Mathf.Cos(a),y,r*Mathf.Sin(a));
                        Ball(0xFFE395,seed,new Vector3(.025f,.043f,.025f)*unit,7*Mathf.Sin(3*a),10);
                    }
                }
                for (int i=0;i<7;i++)
                {
                    float a=i*Tau/7;
                    Surface(i%2==0?Leaf:Lime,12,10,(t,b)=>{
                        float r=.73f*t, side=.227f*Mathf.Sqrt(Mathf.Max(0,Mathf.Sin(Pi*t)))*Mathf.Cos(b);
                        float y=.155f+.845f*Mathf.Pow(1-Mathf.Pow(r,1/.45f),1/2.2f);
                        return N(r*Mathf.Cos(a)-side*Mathf.Sin(a),y+.012f+.040f*Mathf.Sin(b)*Mathf.Sin(t*Pi),
                            r*Mathf.Sin(a)+side*Mathf.Cos(a));
                    });
                }
                Stroke(Leaf,t=>N(.161f*t*t,1+.274f*t,0),.055f*unit,.038f*unit);
            }

            void Bear()
            {
                Dome(Toffee);
                Cuff(Fawn,.992f,.106f,.135f,.075f,25);
                Cuff(Cream,1.054f,.194f,.030f,.027f);
                foreach (int s in new[]{-1,1})
                {
                    var ear=N(s*.712f,.868f,.02f);
                    Ball(Fawn,ear,new Vector3(.202f,.203f,.126f)*unit,0,22,.022f);
                    Ball(0xFAC896,ear+Vector3.forward*(.088f*unit),new Vector3(.134f,.136f,.065f)*unit);
                    var eye=Front(s*.38f,.589f,.013f);
                    Ball(Ink,eye,new Vector3(.033f,.043f,.027f)*unit);
                    Bead(White,eye+new Vector3(.01f,.016f,.024f)*unit,.01f*unit,8);
                    Ball(Blush,Front(s*.497f,.469f,.008f),new Vector3(.062f,.032f,.037f)*unit);
                }
                var muzzle=Front(0,.477f,.004f);
                Ball(Cream,muzzle,new Vector3(.145f,.101f,.07f)*unit,0,22);
                Ball(Bark,muzzle+new Vector3(0,.026f,.067f)*unit,new Vector3(.053f,.035f,.027f)*unit);
                foreach (int s in new[]{-1,1})
                    Stroke(Bark,t=>muzzle+new Vector3(s*.056f*t,-.006f-.025f*Mathf.Sin(t*Pi),.067f-.004f*t)*unit,
                        .009f*unit,.008f*unit);
            }
        }
    }
}
