using System;
using System.Collections.Generic;
using V = System.Numerics.Vector3;

namespace RadioArchipelago.Editor
{
    // One parametric model supplies the three rigid meshes and the transparent UI icon.
    // The courier camera looks along +Z, so negative Z is the decorated face.
    internal static class WingedStarModel
    {
        public sealed class Part
        {
            public readonly List<V> Positions = new List<V>();
            public readonly List<V> Colors = new List<V>();
            public readonly List<int> Triangles = new List<int>();
            public readonly V Pivot;
            public Part(V pivot) { Pivot = pivot; }
            public void Add(V position, V rgb)
            {
                Positions.Add(position - Pivot);
                Colors.Add(V.Clamp(rgb, V.Zero, new V(255)));
            }

            public void Band(int a, int b, int count, bool reverse = false)
            {
                for (int i = 0; i < count; ++i)
                {
                    int j = (i + 1) % count;
                    int x = reverse ? j : i, y = reverse ? i : j;
                    Triangles.Add(a + x); Triangles.Add(b + x); Triangles.Add(b + y);
                    Triangles.Add(a + x); Triangles.Add(b + y); Triangles.Add(a + y);
                }
            }
        }

        const float Tau = 2 * (float)Math.PI;
        static float Sin(float a) => (float)Math.Sin(a);
        static float Cos(float a) => (float)Math.Cos(a);
        static float Sat(float a) => Math.Max(0, Math.Min(a, 1));
        static float Spot(float x, float y, float w, float h) =>
            (float)Math.Exp(-x * x / (w * w) - y * y / (h * h));
        static V Mix(V a, V b, float t) => V.Lerp(a, b, Sat(t));

        public static Part[] Create()
        {
            var body = new Part(V.Zero);
            Crown(body);
            foreach (int side in new [] { -1, 1 })
            {
                float x = side * .118f;
                Pearl(body, new V(x, .099f, -.151f), new V(.054f, .088f, .037f),
                    new V(8, 15, 44), new V(40, 54, 91), 20);
                Pearl(body, new V(x - .013f, .135f, -.183f), new V(.015f, .019f, .007f),
                    new V(255, 242, 188), new V(255), 10);
                Pearl(body, new V(side*.222f, -.020f, -.139f), new V(.070f,.060f,.026f),
                    new V(245, 73, 37), new V(255, 145, 103), 22);
            }
            Smile(body);
            return new [] { body, Wing(-1), Wing(1) };
        }

        static V Silhouette(int sample)
        {
            // Each pair of cubic arcs joins a rounded tip to its neighbouring valleys.
            const int half = 12;
            int index = (sample + 10 * half) % (10 * half);
            int k = (index + half) / (2 * half);
            int j = index - k * 2 * half;
            float t = Math.Abs(j) / (float)half, u = 1 - t;
            float a = k * Tau / 5;
            float x = Math.Sign(j) * (3*u*u*t*.127f + 3*u*t*t*.143f + t*t*t*.207f);
            float y = u*u*u*.563f + 3*u*u*t*.563f + 3*u*t*t*.332f + t*t*t*.285f;
            return new V(x * Cos(a) + y * Sin(a), y * Cos(a) - x * Sin(a), 0);
        }

        static void Crown(Part part)
        {
            // Concentric sections of a plump, rolled gold edge. Baked studio reflections
            // keep the face readable in daylight and in the moonlit level alike.
            float[] radius = { 0, .22f,.43f,.58f,.67f,.73f,.78f,.82f,.86f,.90f,.93f,.96f,.98f,.992f,1,.987f,.935f,.79f,.50f,0 };
            float[] depth = { .155f,.154f,.150f,.145f,.14f,.135f,.128f,.121f,.112f,.100f,.088f,.072f,.055f,.035f,.002f,-.044f,-.084f,-.118f,-.135f,-.14f };
            const int count = 120;
            for (int r = 0; r < radius.Length; ++r)
            {
                int from = part.Positions.Count;
                for (int i = 0; i < count; ++i)
                {
                    V v = Silhouette(i);
                    V tangent = V.Normalize(Silhouette(i+1) - Silhouette(i-1));
                    V normal = new V(-tangent.Y,tangent.X,0);
                    V p = radius[r] * v - depth[r] * V.UnitZ;
                    float f = radius[r];
                    float light = .51f + .47f * normal.Y - .27f * normal.X;
                    float edge = Sat((f - .74f) / .26f);
                    V tint = Mix(new V(247,133,2), new V(255,225,73), p.Y*1.14f + .56f);
                    tint = Mix(tint, new V(255,237,117), Spot(p.X+.16f,p.Y-.24f,.28f,.22f)*.7f);
                    tint = Mix(tint, new V(215,101,4), edge * edge * (1.72f - light));
                    tint += new V(8,28,21) * (edge * light);
                    tint += new V(23,35,19) * (Spot(p.X, p.Y+.25f,.31f,.23f) - .55f*edge);
                    tint = Mix(tint, new V(254,182,32),.58f*Spot(f-.975f,0,.032f,1));
                    float band = Spot(f-.789f,0,.082f,1);
                    float gleam = Spot(normal.X+.58f, normal.Y-.79f, .47f,.48f);
                    tint = Mix(tint,new V(255,255,234),band*(gleam*.99f + Sat(light-.65f)*.53f));
                    tint += new V(0,31,34) * Spot(f-.84f,normal.X-.90f,.078f,.26f);
                    tint += new V(4,38,34) * Spot(f-.82f,normal.Y+.88f,.076f,.46f);
                    tint = Mix(tint,new V(139,53,4),Sat((f-.955f)/.045f)*.63f);
                    tint = Mix(tint,new V(255,240,136),Sat((f-.958f)/.038f)*Sat(light)*.87f);
                    if (r>14) tint=Mix(new V(172,64,3),new V(255,183,17),light);
                    part.Add(p,tint);
                }
                if (r>0) part.Band(from-count,from,count);
            }
        }

        static void Pearl(Part part, V center, V size, V bottom, V top, int count)
        {
            int rings = count/2;
            for (int j=0;j<=rings;++j)
            {
                float a=j*Tau/(2*rings);
                int from=part.Positions.Count;
                for (int i=0;i<count;++i)
                {
                    float b=i*Tau/count;
                    V n=new V(Sin(a)*Sin(b),Sin(a)*Cos(b),-Cos(a));
                    V tint=Mix(bottom,top,.54f+.44f*n.Y-.21f*n.X);
                    tint=Mix(tint,bottom,.75f*Sat(1+n.Z));
                    if (bottom.X<10) tint+=new V(30,48,68)*Spot(n.X-.1f,n.Y+.64f,.60f,.26f);
                    tint=Mix(tint,new V(255,243,210),.84f*Spot(n.X+.40f,n.Y-.60f,.21f,.17f)*Sat(-n.Z*2));
                    part.Add(center + n*size,tint);
                }
                if (j>0) part.Band(from-count,from,count);
            }
        }

        static void Smile(Part part)
        {
            // A rounded tube along an upturned arc with pill-shaped ends.
            const int count=10;
            for (int i=0;i<=18;++i)
            {
                float a=(i/18f-.5f)*2.12f;
                V up=new V(-Sin(a),Cos(a),0);
                V center=new V(0,.028f,-.155f)-up*.085f;
                int from=part.Positions.Count;
                for(int j=0;j<count;++j)
                {
                    float b=j*Tau/count;
                    V n=up*Cos(b)-V.UnitZ*Sin(b);
                    part.Add(center + .018f*n, Mix(new V(88,22,6),new V(162,56,4),.45f+.55f*n.Y));
                }
                if(i>0) part.Band(from-count,from,count);
                if(i==18)
                    foreach(int s in new []{-1,1})
                        Pearl(part,new V(s*Sin(a)*.085f,.028f-Cos(a)*.085f,-.155f),
                            new V(.018f),new V(88,22,6),new V(155,49,6),10);
            }
        }

        static Part Wing(int side)
        {
            var wing=new Part(new V(.38f*side,.025f,.055f));
            Feather(wing,side,.342f,.097f,.836f,.318f,.095f,.095f,.058f);
            Feather(wing,side,.345f,.020f,.830f,.098f,.094f,.075f,.036f);
            Feather(wing,side,.352f,-.044f,.762f,-.089f,.089f,.060f,.031f);
            Feather(wing,side,.345f,-.086f,.625f,-.221f,.078f,.049f,.018f);
            // Three little coverts soften the transition from body to flight feathers.
            Feather(wing,side,.313f,.048f,.618f,.127f,.076f,-.012f,.026f);
            Feather(wing,side,.312f,.008f,.601f,.008f,.072f,-.025f,.017f);
            Feather(wing,side,.309f,-.038f,.552f,-.109f,.068f,-.026f,.008f);
            return wing;
        }

        static void Feather(Part part,int side,float x0,float y0,float x1,float y1,float width,float z,float arc)
        {
            const int steps=14, count=12;
            V start=new V(side*x0,y0,z), delta=new V(side*(x1-x0),y1-y0,0);
            for (int i=0;i<=steps;++i)
            {
                float a=Tau*.5f*i/steps, t=.5f-.5f*Cos(a);
                V center=start+delta*t-V.UnitY*(arc*4*t*(1-t));
                V tangent=V.Normalize(delta-V.UnitY*(4*arc*(1-2*t)));
                V up=side*new V(-tangent.Y,tangent.X,0);
                int from=part.Positions.Count;
                float r=(float)Math.Pow(Math.Max(0,Sin(a)),.82)*width;
                for (int k=0;k<count;++k)
                {
                    float b=k*Tau/count;
                    V normal=up*Cos(b)-V.UnitZ*Sin(b);
                    V p=center+normal*r;
                    float lit=.44f+.25f*normal.Y-.27f*normal.Z+.35f*t-.32f*(1-t);
                    V tint=Mix(new V(223,160,103),new V(255,248,232),lit);
                    tint=Mix(tint,new V(255,254,248),Sat((lit-.68f)*2.7f));
                    tint=Mix(tint,new V(147,66,34),.27f*Sat((.56f-Math.Abs(p.X))/.12f));
                    part.Add(p,tint);
                }
                if(i>0) part.Band(from-count,from,count,side<0);
            }
        }
    }
}
