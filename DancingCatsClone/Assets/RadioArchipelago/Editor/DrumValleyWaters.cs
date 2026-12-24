using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    public sealed partial class DrumValleyImporter
    {
        // Shallow hollows in the level parts of the path. Each wet edge is
        // sampled by both the terrain and the rippling sheet. Leave the final
        // collection meadow and the dry climbs clear.
        readonly struct Hollow
        {
            public readonly float station, reach, center, radius;
            public Hollow(float station, float center, float reach, float radius)
            {
                this.station = station;
                this.center = center;
                this.reach = reach;
                this.radius = radius;
            }

            public float Bank(float s, float x)
            {
                float t = (s - station) / reach;
                float middle = center + .23f * Sin(4*t + station) + .13f * Cos(7*t - station);
                float w = radius * Sqrt(Max(0, 1-t*t)) * (.93f + .11f * Sin(8*t + center) + .06f * Cos(12*t));
                return Min(w - Abs(x - middle), Min(Abs(x) - 1, 5.9f - Abs(x)));
            }
        }

        static readonly Hollow[] Hollows =
        {
            new(6, 2.48f, 4.7f, 1.36f), new(10,-2.62f,5.4f,1.39f),
            new(16, 3.14f, 4.1f, 1.87f), new(22,-3.27f,5.3f,2.1f),
            new(29, 3.65f, 6.7f, 2.07f), new(33,-4.18f,3.8f,1.56f),
            new(182,-3.8f,5.5f,1.98f), new(189,3.5f,7.2f,2.12f),
            new(195,-4.3f,4.7f,1.6f), new(204,3.14f,6.1f,2.2f), new(210,-3.59f,6.7f,2.11f),
            new(362,3.63f,5.3f,1.82f), new(368,-3.5f,7.5f,2.17f),
            new(377,4.16f,6.5f,1.64f), new(386,-3.27f,5.8f,2.17f),
            new(555,-3.38f,6.6f,2.11f), new(562,4.03f,5.3f,1.7f),
            new(572,-3.75f,7.4f,1.91f), new(577,3.26f,5.8f,2.24f),
            new(680,3.7f,5.4f,1.9f), new(688,-3.69f,4.9f,1.96f)
        };

        partial void Basin(float s, float x, ref float depth)
        {
            if (Abs(x) <= 1 || Abs(x) >= 5.9f) return;
            foreach (var pond in Hollows)
            {
                if (pond.station - pond.reach > s) break;
                if (s >= pond.station + pond.reach || x * pond.center < 0) continue;
                float bank = pond.Bank(s, x);
                if (bank > 0) depth = Max(depth, .22f * Ease(0, .67f, bank));
            }
        }

        partial void WaterGardens(float start, float end)
        {
            foreach (var pond in Hollows)
            {
                if (pond.station < start || pond.station >= end) continue;
                float side = Sign(pond.center);
                int rows = CeilToInt(pond.reach * 2) + 1;
                // The submerged skirt extends one terrain cell beyond each lip.
                // Keep water vertices on exactly the same half-metre lattice.
                const int columns = 13;
                var bankRandom = new System.Random((int)pond.station * 8707);
                Vector3? lastInner = null, lastOuter = null;
                for (int i = -rows; i <= rows; i++)
                {
                    float s = pond.station + i * .5f;
                    var f = route.Evaluate(s);
                    Vector3? inner = null, outer = null;
                    var previous = f.Position;
                    float level = f.Position.y - .105f;
                    for (int j = 0; j < columns; j++)
                    {
                        float x = side * (.5f + .5f * j);
                        // Intersect the sampled banks with the still water plane.
                        // Plants remain rooted as the surface moves around them.
                        var bed = Ground(s,x);
                        if (j > 0 && (bed.y < level) != (previous.y < level))
                        {
                            var edge = Vector3.Lerp(previous,bed,InverseLerp(previous.y,bed.y,level));
                            if (bed.y < level) inner = edge;
                            else outer = edge;
                        }
                        previous = bed;
                        float bank = pond.Bank(s, x) - .32f;
                        int n = water.Vertex(f.Position + f.Right * x - Up * .105f, Color.white, bank, 0);
                        if (j == 0 || i == -rows) continue;
                        water.Quad(n - columns - 1, n - 1, n, n - columns);
                    }
                    if (inner.HasValue && outer.HasValue)
                    {
                        if (lastInner.HasValue && lastOuter.HasValue)
                        {
                            WetMargin(lastInner.Value, inner.Value, true, bankRandom);
                            WetMargin(lastOuter.Value, outer.Value, false, bankRandom);
                        }
                        else WetMargin(inner.Value,outer.Value,true,bankRandom);
                    }
                    else if (lastInner.HasValue && lastOuter.HasValue)
                        WetMargin(lastInner.Value,lastOuter.Value,true,bankRandom);
                    lastInner = inner;
                    lastOuter = outer;
                }

                for (int j = -2; j <= 2; j++)
                {
                    float s = pond.station + pond.reach * (.34f * j + R(-.1f,.1f));
                    float x = Abs(pond.center);
                    while (x < 5.87f && pond.Bank(s, side * x) > .27f) x += .09f;
                    bool nearStart = pond.station <= 10;
                    if (nearStart) x = Clamp(x,3.54f,3.91f);
                    if (j % 2 == 0)
                    {
                        float size = R(.31f,.68f);
                        var rock = Ground(s, side * Max(x,3.61f+size*1.25f));
                        Boulder(rock - Up * .12f, size, R(.25f,.53f));
                    }
                    var foot = route.Evaluate(s + .35f);
                    var rush = foot.Position + foot.Right * (side * (nearStart ? 3.99f : Max(4.34f,x-.39f)));
                    MarshReeds(rush, R(.72f,1.21f), nearStart);
                    if (j == 0 || j == 1) MarshReeds(rush + foot.Tangent * .32f, R(.5f,.82f), nearStart);
                }
                int pads = RoundToInt(pond.reach * 1.6f);
                for (int j = 0; j < pads; j++)
                {
                    float s = pond.station + pond.reach * Lerp(-.69f,.69f,j/(float)(pads-1));
                    float x = pond.center + R(-.43f,.63f);
                    float radius = Min(R(.17f,.38f), pond.Bank(s,x) - .62f);
                    if (radius < .14f) continue;
                    var frame = route.Evaluate(s);
                    var point = frame.Position + frame.Right * x - Up * .105f;
                    LotusPad(point, radius, R(0,Tau), j % 4 == 2 && radius > .22f);
                }
            }
        }

        void WetMargin(Vector3 a, Vector3 b, bool inside, System.Random rng)
        {
            float Pick(float min,float max) => Lerp(min,max,(float)rng.NextDouble());
            float distance = Vector3.Distance(a,b);
            int sites = Max(1,RoundToInt(distance / (inside ? .29f : .45f)));
            var along = (b-a).normalized;
            var normal = Vector3.Cross(Up,along);
            for (int j=0;j<sites;j++)
            {
                var p = Vector3.Lerp(a,b,(j+Pick(.14f,.86f))/sites) + normal*Pick(-.064f,.066f);
                if (Pick(0,1)<.25f)
                {
                    float r = Pick(.088f,.209f);
                    ShoreStone(p,r,Pick(0,Tau));
                    ShoreStone(p+along*r*1.11f+normal*.037f,r*Pick(.42f,.76f),Pick(0,Tau));
                }
                else if (Pick(0,1)<.86f)
                {
                    float size = Pick(.17f,.344f);
                    var dark = C(0x295a31);
                    dark.a = 0;
                    var green = Color.Lerp(C(0x438728),C(0xb9c953),Pick(.15f,.95f));
                    green.a = .21f;
                    int count = rng.Next(5,10);
                    for(int i=0;i<count;i++)
                    {
                        var d = Radial(i*2.4f+j);
                        float h = size * Pick(.57f,1);
                        var foot = p + d*Pick(.01f,.095f);
                        var knee = foot + Up*h*.6f + d*h*.15f;
                        var width = Vector3.Cross(d,Up)*Pick(.014f,.037f);
                        int k = grass.Vertex(foot-Up*.087f,dark);
                        grass.Vertex(knee-width,green*.78f);
                        grass.Vertex(knee+width,green);
                        grass.Vertex(foot+Up*h+d*h*Pick(.25f,.76f),Color.Lerp(green,C(0xf6ef79),.37f));
                        grass.Tri(k,k+1,k+2); grass.Tri(k+1,k+3,k+2);
                    }
                }
            }
        }

        // Flattened pebbles with dark wet undersides and softly rounded shoulders.
        void ShoreStone(Vector3 p, float r, float phase)
        {
            var stone = Color.Lerp(C(0x627674),C(0xc39d74),.5f+.48f*Sin(phase));
            var moss = Color.Lerp(stone,C(0xadc56e),.42f+.38f*Cos(3*phase));
            var axis = Radial(phase);
            var across = Vector3.Cross(axis,Up);
            int first = cliffs.vertices.Count;
            const int count = 8;
            for (int i=0;i<count;i++)
            {
                float a=i*Tau/count;
                var d=(axis*Cos(a)+across*Sin(a)*.74f)*(r*(1+.08f*Sin(phase+3*a)));
                int n=cliffs.Vertex(p+d*.76f-Up*.13f,stone*.26f);
                cliffs.Vertex(p+d+Up*r*.28f,stone*.78f);
                cliffs.Vertex(p+d*.68f+Up*r*(.61f+.08f*Cos(a)),moss);
                int next = first+3*((i+1)%count);
                cliffs.Quad(n,n+1,next+1,next); cliffs.Quad(n+1,n+2,next+2,next+1);
            }
            int cap=cliffs.Vertex(p+Up*r*.77f,moss*1.22f);
            for(int i=0;i<count;i++)
                cliffs.Tri(first+3*i+2,cap,first+3*((i+1)%count)+2);
        }

        void MarshReeds(Vector3 root, float size, bool narrow)
        {
            Color baseColor = C(0x18492c);
            baseColor.a = 0;
            float phase = R(0,Tau);
            for (int i=0; i<10; i++)
            {
                var ray = Radial(phase + 2.39f * i);
                float h = size * R(.51f,1.07f);
                var edge = Vector3.Cross(Up,ray) * size * R(.045f,.084f);
                var spread = ray * (size * R(.24f,narrow ? .32f : .61f));
                var mid = root + spread * .27f + Up * (h * .52f);
                var body = Color.Lerp(C(0x248441),C(0xb4bd3c),R(0,1));
                body.a = .45f;
                int n = grass.Vertex(root - Up * .29f,baseColor);
                grass.Vertex(mid - edge,body);
                grass.Vertex(mid + ray * .034f,body * 1.31f);
                grass.Vertex(mid + edge,body * .81f);
                grass.Vertex(root + spread + Up * h,Color.Lerp(body,C(0xffed75),.46f));
                grass.Tri(n,n+1,n+2); grass.Tri(n,n+2,n+3);
                grass.Tri(n+1,n+4,n+2); grass.Tri(n+2,n+4,n+3);
            }
            for (int j=0; j<2; j++)
            {
                var axis = (Up + Radial(phase + PI * j) * R(.09f,narrow ? .17f : .23f)).normalized;
                var head = root + axis * size * R(.87f,1.23f);
                Rod(wood,root-Up*.25f,head,.018f,C(0x89a331),5);
                var end = head + axis * size * .24f;
                Tube(wood,head,Vector3.Lerp(head,end,.5f),end,.06f,.048f,C(0x874624),C(0xdf9037),2,7);
                Bead(wood,end,.051f,C(0xffc15b),6);
            }
        }

        void LotusPad(Vector3 foot, float radius, float phase, bool bloom)
        {
            int V(Vector3 v, Color c) => water.Vertex(foot + v, c, 1, 1);
            Color heart = C(0x26834b), rim = Color.Lerp(C(0x80c64a), C(0xc3d64e), .5f+.47f*Sin(phase));
            int hub = V(Up*.037f,heart);
            for (int i=0; i<=14; i++)
            {
                float a = phase + (Tau-.51f)*i/14;
                var outer = Radial(a) * radius * (1+.059f*Sin(3*a));
                int n = V(outer*.64f + Up*.041f,Color.Lerp(heart,rim,i%2==0?.62f:.29f));
                V(outer+Up*(.059f+.013f*Cos(a*4)),rim);
                V(outer*.98f-Up*.021f,heart*.58f);
                if (i==0) continue;
                water.Tri(hub,n,n-3);
                water.Quad(n-3,n,n+1,n-2); water.Quad(n-2,n+1,n+2,n-1);
            }
            if (!bloom) return;
            var top = Up*.049f;
            for (int i=0;i<11;i++)
            {
                var ray = Radial(phase + i*2.39f);
                var wing = Vector3.Cross(Up,ray)*(.21f*radius);
                var tip = top + radius*(i<7 ? ray*.74f+Up*.44f : ray*.38f+Up*.74f);
                var bend = Vector3.Lerp(top,tip,.6f);
                int n=V(top,C(0xf53c82));
                V(bend-wing,C(0xff88a7)); V(bend-Up*.022f,C(0xffbac9)); V(bend+wing,C(0xffafbf));
                V(tip,C(0xfff4e3));
                water.Tri(n,n+1,n+2); water.Tri(n,n+2,n+3);
                water.Tri(n+1,n+4,n+2); water.Tri(n+2,n+4,n+3);
            }
            int eye=V(top+Up*(radius*.68f),C(0xffeb7c));
            for(int i=0;i<8;i++)
            {
                int n=V(top+radius*(Radial(i*Tau/8)*.21f+Up*.25f),C(0xffa021));
                water.Tri(eye,n,eye+1+(i+1)%8);
            }
        }

        partial void SkyIslets()
        {
            // Alternating near and far groups frame each broad opening in the
            // canopy. Their cliffs and streams have no collision or game logic.
            AerialGrove(65,-7.3f,6.52f,1.56f,false);
            AerialGrove(72,-11.85f,7.6f,3.25f,true);
            AerialGrove(86,12.7f,6.4f,3.8f,true);
            AerialGrove(85,-35,7.2f,6.5f,true);
            AerialGrove(243,22,6.1f,5.2f,true);
            AerialGrove(266,39,7.3f,6.52f,true);
            AerialGrove(282,-29,13,4.2f,false);
            AerialGrove(412,27,13.8f,4.7f,false);
            AerialGrove(430,43,14,7.65f,true);
            AerialGrove(452,-48,12.6f,6.35f,true);
            AerialGrove(612,20,13.4f,5.9f,true);
            AerialGrove(634,39,12.8f,5.1f,false);
            AerialGrove(739,23,9.3f,5.6f,true);
            AerialGrove(747,-21,11.3f,6.65f,true);
        }

        void AerialGrove(float s, float x, float lift, float radius, bool spring)
        {
            var frame = route.Evaluate(s);
            var position = frame.Position + frame.Right * x + Up * lift;
            var toward = (frame.Right * Sign(x) * (Abs(x)<26?1:-1) - frame.Tangent * .66f).normalized;
            var across = Vector3.Cross(Up,toward);
            float phase = R(0,Tau);
            const int count = 27;
            int hub = cliffs.Vertex(position,C(0x83b947));
            for (int j=0;j<count;j++)
            {
                float a = phase + j*Tau/count;
                var d = Radial(a);
                float n = .96f + .07f*Sin(3*a) + .046f*Cos(5*a+phase) + R(-.04f,.04f);
                float lean = Sin(a+phase);
                var rock = Color.Lerp(C(0x766464),C(0xc1ac8d),.5f+.43f*Sin(a*5));
                Vector3 At(float w,float y) => position + radius * (d * (w*n) + Up*y - across*(y*.16f));
                int k = cliffs.Vertex(At(.64f,0),C(0xabd550));
                cliffs.Vertex(At(.96f,-.015f),C(0x6ba939));
                cliffs.Vertex(At(1,-.09f+.03f*lean),C(0x487743));
                cliffs.Vertex(At(1.02f,-.19f),rock);
                cliffs.Vertex(At(.84f,-.43f+.11f*lean),rock*.75f);
                cliffs.Vertex(At(.71f,-.54f),rock);
                cliffs.Vertex(At(.45f,-.87f+.07f*lean),rock*.61f);
                cliffs.Vertex(At(.19f,-1.23f+.16f*lean),rock*.44f);
                int next=hub+1+8*((j+1)%count);
                cliffs.Tri(hub,next,k);
                for (int i=0;i<7;i++) cliffs.Quad(k+i,next+i,next+i+1,k+i+1);
            }
            int toe=cliffs.Vertex(position-radius*(Up*1.52f-across*.32f),C(0x484452));
            for (int j=0;j<count;j++)
            {
                int a=hub+1+j*8, b=hub+1+((j+1)%count)*8;
                cliffs.Tri(toe,a+7,b+7);
                float angle=phase+j*Tau/count;
                var ray=Radial(angle);
                if (spring && Vector3.Dot(ray,toward)>.90f) continue;
                if (j%2==0)
                {
                    var stone=cliffs.vertices[a+3];
                    float width=radius*R(.12f,.29f);
                    Boulder(stone-Up*width*.84f,width,width*R(1.28f,2.2f),j%3!=0);
                }
                if (j%3==0)
                {
                    var foot=cliffs.vertices[a+1];
                    var p=foot+ray*.15f;
                    int steps=(int)R(4,11);
                    for (int i=0; i<steps; i++)
                    {
                        var q=foot+ray*(.24f+.19f*Sin(.6f*i)) - Up*(.31f*(i+1));
                        Rod(wood,p,q,.041f,C(0x4f8135),4);
                        var tilt=Vector3.Cross(Up,ray)*((i%2==0?1:-1)*.32f);
                        var tint=Color.Lerp(C(0x4e913a),C(0xbeda67),R(.06f,.94f));
                        int n=foliage.Vertex(p,tint*.42f);
                        foliage.Vertex(q+tilt*.46f+ray*.16f,tint);
                        foliage.Vertex(q+tilt-Up*.28f,tint*1.16f);
                        foliage.Vertex(q+tilt*.49f-ray*.14f,tint*.73f);
                        foliage.Quad(n,n+1,n+2,n+3);
                        p=q;
                    }
                }
            }
            Palm(position - toward*radius*.32f, radius * R(1.24f,1.67f));
            Palm(position + across*radius*.54f, radius * .92f);
            if(radius > 5)
            {
                Bamboo(position - across*radius*.49f, radius * 1.09f);
                Bamboo(position - toward*radius*.37f - across*radius*.3f, radius * 1.26f);
            }
            if (spring)
            {
                // Angle the spillway across the approaching view. At the second
                // arch the stream otherwise presents only its thin side wall.
                var approach = route.Evaluate(Max(0,s-58));
                var face = Vector3.Cross(Up,position-approach.Position).normalized;
                if (Vector3.Dot(face,across)<0) face = -face;
                SkySpring(position,toward,Vector3.Lerp(across,face,.54f).normalized,radius);
            }
            Flush("Sky Islet " + s);
        }

        void SkySpring(Vector3 top, Vector3 outward, Vector3 across, float radius)
        {
            float drop = 19 + radius*2.68f;
            float flight = Sqrt(2*drop/9.81f);
            float width = Max(1.05f,radius*.266f);
            const int cols=12, rows=30;
            const int stride=2*(cols+1);
            // The profile stores flight time so the falling foam stretches
            // under gravity as it passes the tapered underside of the island.
            for (int i=-4;i<=rows;i++)
            {
                float t=Max(0,i/(float)rows);
                float run=radius*(1.13f + Min(0,i)*.136f) + 1.9f*t;
                for (int j=0; j<=cols; j++)
                {
                    float u=j/(float)cols, v=2*u-1;
                    float end=1-.16f*Ease(.68f,1,t)*(.5f+.47f*Sin(v*9));
                    float spread=1-.73f*Ease(.54f,1,t)+.082f*Cos(18*t + v*3);
                    var point=top+outward*(run+.12f*Sin(7*v)+.11f*Cos(11*v)) +
                        across*(width*v*spread + .12f*Sin(t*9)) + Up*(.12f-drop*t*t*end);
                    Color color=new Color(1,t,Ease(.71f,1,Abs(v)),1);
                    float elapsed=flight*t + Min(0,i)*.148f;
                    var back=Vector3.Lerp(-Up,-outward,Ease(0,.23f,t)) * (.39f*spread);
                    int n=waterfall.Vertex(point,color,u,elapsed);
                    waterfall.Vertex(point+back,color,u,elapsed);
                    if (i==-4 || j==0) continue;
                    waterfall.Quad(n-stride-2,n-stride,n,n-2);
                    waterfall.Quad(n-stride-1,n-1,n+1,n-stride+1);
                    if(j==1) waterfall.Quad(n-stride-2,n-2,n-1,n-stride-1);
                    if(j==cols) waterfall.Quad(n-stride,n-stride+1,n+1,n);
                }
            }
            // Fine droplets at the lip and along both sides of the falling sheet.
            // Use an independent stream so extra spray never moves the palms.
            var spray = new System.Random(RoundToInt(radius*317));
            float Pick(float a,float b) => Lerp(a,b,(float)spray.NextDouble());
            for (int i=0;i<106;i++)
            {
                bool haze=i<18;
                float t=Pick(.025f,.92f);
                float side=i%2==0?1:-1;
                var p=top+outward*(1.13f*radius+1.9f*t+Pick(-.16f,.31f))
                    +across*(width*side*Pick(.58f,1.22f))-Up*(drop*t*t);
                if(i<12)
                    p=top+outward*(1.12f*radius+1.9f)+across*R(-1.6f,1.6f)-Up*(drop*R(.77f,1));
                Color data=new Color(haze?0:1,Pick(0,1),Pick(.08f,.99f),haze?.31f:.96f);
                int n=mist.Vertex(p,data,-1,-1);
                mist.Vertex(p,data,-1,1); mist.Vertex(p,data,1,1); mist.Vertex(p,data,1,-1);
                mist.Quad(n,n+1,n+2,n+3);
            }
        }
    }
}
