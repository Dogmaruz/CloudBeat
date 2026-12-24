using System;
using System.Collections.Generic;
using RadioArchipelago.World;
using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    public sealed partial class FirebloomImporter
    {
        // The channel is sampled only along the visible path. The rest of the closed
        // spline is the mathematical return leg for the chart, outside the island.
        private const float RiverLength = 750;
        private static readonly float[] BankOffsets = { -.92f, 0, .74f, 1.65f, 2.8f, 4, 5.25f, 6.8f, 8.6f };

        private static float BankRise(float s, int side, float offset)
        {
            if (offset < 0) return -.95f;
            float hummock = PerlinNoise(s * .103f + 48, 9.1f * side + offset * .28f);
            float slope = .09f + .155f * offset + .54f * (hummock - .5f) * Clamp01(offset);
            // Sink the outer lip under the broad valley mesh. The fine shore grid
            // follows the exact moving waterline, even where the river doubles back.
            return slope - 3.2f * SmoothStep(0, 1, InverseLerp(5.1f, 8.6f, offset));
        }

        // Shaped ridgelines alternate between the two banks. Leave pockets of open
        // sky in the big bends and a low valley beyond the final flower station.
        private static readonly (float x, float z, float rx, float rz, float height)[] Peaks =
        {
            (-48,-201,43,33,26), (58,-215,34,41,23), (81,-135,46,74,37),
            (-80,-109,53,64,43), (-36,-61,34,28,13), (55,-40,47,51,31),
            (-8,-1,35,35,24), (-67,42,38,54,24), (53,57,51,65,41),
            (-86,119,38,71,22), (54,132,52,36,19), (-29,220,68,64,39),
            (79,270,37,48,14)
        };

        // A shared height field bridges the inside of every hairpin. No independent
        // cliff ribbons meeting across the channel, and no vertical pairs of walls.
        private void BuildLandscape(Action<string> flush, int seed)
        {
            const int strips = 12, rows = 32, columns = 144;
            const float sampleStride = 1.5f;
            var stations = new IslandRoute.Frame[(int)(RiverLength / sampleStride) + 1];
            for (int i = 0; i < stations.Length; i++)
                stations[i] = route.Evaluate(i * sampleStride);

            var west = new List<Vector3>();
            var east = new List<Vector3>();
            var north = new List<Vector3>();
            var south = new List<Vector3>();
            var banks = new float[(rows + 1) * (columns + 1)];
            var cover = new System.Random(seed ^ 0x7BDE);
            for (int strip = 0; strip < strips; strip++)
            {
                for (int row = 0; row <= rows; row++)
                {
                    int j = strip * rows + row;
                    float t = j / (float)(strips * rows);
                    float z = Lerp(-293, 327, t);
                    float cap = Clamp01((Abs(t-.5f) - .385f) / .115f);
                    float halfWidth = 109 * Sqrt(Max(.03f, 1 - cap*cap));
                    float axis = 13 * Sin(.023f*z + .65f) + Lerp(-15, 15, t);
                    float left = axis - halfWidth * (.92f + .29f * PerlinNoise(77, 12 + z * .024f));
                    float right = axis + halfWidth * (.96f + .26f * PerlinNoise(23, 16 + z * .028f));
                    for (int i = 0; i <= columns; i++)
                    {
                        float x = Lerp(left, right, i / (float)columns);
                        float rim = Min(Min(x-left,right-x), Min(z+293,327-z));
                        var p = new Vector3(x,0,z);
                        p.y = Valley(stations, sampleStride, p, rim, out float bank, out Color colour);
                        int n = terrain.Vertex(p, colour);
                        banks[n] = rim > 4 ? bank : 0;
                        if (row > 0 && i > 0) terrain.Quad(n-columns-2, n-1, n, n-columns-1);

                        if (strip > 0 && row == 0) continue;
                        if (i == 0) west.Add(p);
                        else if (i == columns) east.Add(p);
                        else if (j == 0) south.Add(p);
                        else if (j == strips * rows) north.Add(p);

                    }
                }
                // Use the actual triangles, rather than evaluating a new noise
                // sample underneath an offset stem on a steep slope.
                const int stride = columns + 1;
                for (int n = strip == 0 ? 0 : stride; n < banks.Length; n++)
                    if (banks[n] > 13) Highlands(n, stride, banks);
                // Detail has its own sequence so a change in grass density cannot
                // move a previously reviewed riverbank tree or spray emitter.
                var previous = random;
                random = cover;
                for (int n = stride; n < banks.Length - stride; n++)
                    if (banks[n] > 6 && banks[n] < 53) GroundCover(n, stride, banks);
                random = previous;
                flush("Hillside " + strip);
            }
            east.Reverse();
            south.Reverse();
            west.AddRange(north);
            west.AddRange(east);
            west.AddRange(south);
            Underside(west);
            flush("Basalt shelf");
        }

        private float Valley(IslandRoute.Frame[] samples, float stride, Vector3 p, float rim,
                                    out float bank, out Color color)
        {
            int nearest = 0;
            float closest = float.MaxValue;
            for (int k = 0; k < samples.Length; k++)
            {
                var a = samples[k].Position;
                float dx = p.x - a.x, dz = p.z - a.z;
                float sq = dx * dx + dz * dz;
                if (sq < closest) { nearest = k; closest = sq; }
            }
            var frame = samples[nearest];
            var delta = p - frame.Position;
            float s = Clamp(nearest * stride + Vector3.Dot(delta,frame.Tangent), 0, RiverLength);
            int side = Vector3.Dot(delta,frame.Right) >= 0 ? 1 : -1;
            bank = Sqrt(closest) - Width(s,side);
            float channel = frame.Position.y + frame.Grade * (s - nearest * stride);
            if(singing) return CliffHeight(samples,p,s,channel,bank,rim,out color);
            // Feather height differences along the divide between adjoining bends.
            if (bank > 12)
            {
                float sum = 0, weights = 0;
                for (int k = 0; k < samples.Length; k += 6)
                {
                    Vector3 a = samples[k].Position;
                    float dx = p.x - a.x, dz = p.z - a.z;
                    float w = 1f / (30 + dx*dx + dz*dz);
                    sum += a.y * w*w;
                    weights += w*w;
                }
                channel = Lerp(channel, sum/weights, SmoothStep(0,1,InverseLerp(12,21,bank)));
            }
            float wide = PerlinNoise(38.1f + p.x*.032f, 12.5f + p.z*.025f);
            float detail = PerlinNoise(16.7f + p.x*.106f, 39.6f + p.z*.083f);
            float relief = 0;
            foreach (var peak in Peaks)
            {
                float x = (p.x-peak.x + 10*(wide-.5f))/peak.rx;
                float z = (p.z-peak.z + 7*(detail-.5f))/peak.rz;
                float weight = Max(0,1-x*x-z*z);
                relief += weight*weight * peak.height;
            }
            float slopes = SmoothStep(0,1,InverseLerp(5,32,bank));
            float land = SmoothStep(0,1,InverseLerp(2,7,bank));
            float edge = 1 - SmoothStep(0,1,InverseLerp(0,17,rim));
            float height = Lerp(-1.75f,.91f,land) + (.75f*wide-.25f)*land;
            height += slopes * (relief * (.65f + .65f*wide) + 13*wide + 3*detail - 2);
            height = Lerp(height, -5 - 4*detail, edge);
            // Keep the banks at the terminal spring and below the final landing open.
            float end = Min(s, RiverLength-s);
            if (end < 2 && closest < 150 && (nearest == 0 || nearest == samples.Length-1))
            {
                float past = Abs(Vector3.Dot(delta, frame.Tangent));
                height = Max(height, Lerp(.12f,1.3f,Clamp01(past / 5)));
            }
            float moss = SmoothStep(0,1,InverseLerp(.36f,.69f,detail*.4f + wide*.6f));
            color = Color.Lerp(C(0x365735), C(0xacab46), moss);
            color = Color.Lerp(color, C(0x6a6774), Clamp01((height - 13)/18f + edge*.68f));
            return channel + height;
        }

        private Vector3 SlopeNormal(int n, int stride)
        {
            var p = terrain.vertices;
            Vector3 along = p[n+stride<p.Count ? n+stride : n] - p[n>=stride ? n-stride : n];
            return Vector3.Cross(along,p[n+1]-p[n-1]).normalized;
        }

        private void RootShade(int n, int stride, float intensity)
        {
            for (int y = -2; y <= 2; y++)
            for (int x = -2; x <= 2; x++)
            {
                int v = n + y*stride + x;
                if (v < stride || v >= terrain.vertices.Count - stride) continue;
                float weight = Clamp01(1 - (terrain.vertices[v]-terrain.vertices[n]).sqrMagnitude/12);
                terrain.colors[v] = Color.Lerp(terrain.colors[v],C(0x283c27),intensity*weight);
            }
        }

        private void HillsideTree(int n,int stride,float size)
        {
            Vector3 root=terrain.vertices[n];
            RootShade(n,stride,.88f);
            var noise=DetailStream(HillSamples);
            Maple(root,size,Radial(root.x+root.z),true,ref noise);
        }

        private void Highlands(int n, int stride, float[] banks)
        {
            var root = terrain.vertices[n];
            var bank = banks[n];
            float thicket = PerlinNoise(root.x*.043f + 44, root.z*.041f + 26);
            float roll = R(0,1);
            if (thicket > .47f && roll < .017f)
            {
                // Find a local ledge. Steep open faces carry shrubs, not full trees.
                int at = n;
                float best = SlopeNormal(at,stride).y;
                for (int y = -3; y <= 3 && best < .84f; y++)
                for (int x = -3; x <= 3; x++)
                {
                    int v = n+y*stride+x;
                    if (v<0 || v>=banks.Length || banks[v]<11 || Abs(v%stride-n%stride)>3) continue;
                    float grade = SlopeNormal(v,stride).y;
                    if (grade > best) { best=grade; at=v; }
                }
                HillsideTree(at,stride, R(3.1f,6.6f)*(best>.7f ? 1 : .35f));
            }
            else if (thicket < .55f && roll > .989f)
            {
                var normal = SlopeNormal(n,stride);
                var drift = Radial(R(0,2*PI));
                var dir = (Vector3.Cross(Up,normal) + drift*.23f).normalized;
                float h = R(.54f,1.37f)*Min(9,bank*.25f);
                float r = Min(bank*.32f,R(.62f,1.2f)*h);
                Crag(root,dir,r,r*.72f,h,C(0x534450),normal);
                Crag(root+dir*r*.88f,dir,r*.85f,r*.63f,h*.54f,C(0x705459),normal);
                RootShade(n,stride,.82f);
            }
        }

        private void GroundCover(int n, int stride, float[] banks)
        {
            var root = terrain.vertices[n];
            var normal = SlopeNormal(n,stride);
            float grove = PerlinNoise(root.x*.076f+51,root.z*.067f+21);
            float roll = R(0,1);
            if (banks[n] > 11 && normal.y < .8f && roll < .042f)
            {
                // Break the ochre slope along its contour with low ledges and scree.
                Vector3 axis = Vector3.Cross(Up,normal).normalized;
                float radius = R(1.7f,3.8f);
                Crag(root,axis,radius,.58f*radius,radius*R(.31f,.7f),C(0x887876),normal);
                Crag(root-axis*radius*.78f,axis,radius*.65f,radius*.39f,radius*.28f,C(0x695a62),normal);
                RootShade(n,stride,.69f);
            }
            else if (banks[n] > 10 && normal.y > .78f && grove > .54f && roll < .017f)
            {
                HillsideTree(n,stride,R(3,5.1f));
                int v = n + (R(0,1)<.5f ? -2:2);
                if (banks[v]>9 && SlopeNormal(v,stride).y>.7f)
                    HillsideTree(v,stride,R(1.6f,3.1f));
            }
            if (banks[n]>36 || roll > .36f || grove < .39f) return;
            RootShade(n,stride,.44f);
            var tint = Color.Lerp(C(0x528137),C(0xb7bd3f),R(0,1));
            // Sample the fan of six exact triangles around this vertex. Even on
            // the steep banks each tuft starts directly on its supporting face.
            Span<int> fan = stackalloc int[] {1,stride+1,stride,-1,-stride-1,-stride,1};
            for(int i=0;i<6;i++)
            {
                var a = terrain.vertices[n+fan[i]]-root;
                var b = terrain.vertices[n+fan[i+1]]-root;
                var p = root + Vector3.Lerp(a,b,R(.05f,.95f))*R(.24f,.88f) - Up*.048f;
                float size = R(.28f,.83f);
                for(int j=0;j<4;j++)
                {
                    var d=Radial(j*2.4f+p.x);
                    var side=Vector3.Cross(d,Up)*(.145f*size);
                    int v=grass.Vertex(p-side,tint*.42f);
                    grass.Vertex(p+side,tint*.42f);
                    grass.Vertex(p+(d*.51f + Up*R(.58f,1.23f))*size,tint*1.49f);
                    grass.Tri(v,v+1,v+2);
                }
            }
        }

        private void Underside(List<Vector3> loop)
        {
            int center = cliffs.Vertex(new Vector3(0,-71,16),C(0x312c43));
            for (int i = 0; i <= loop.Count; i++)
            {
                Vector3 p = loop[i%loop.Count];
                float band = PerlinNoise(p.x*.056f + 48,p.z*.047f + 19);
                float chips = PerlinNoise(p.x*.16f + 68,p.z*.13f + 34);
                Color stone = Color.Lerp(C(0x403548),C(0x816168),band);
                for (int k=0;k<6;k++)
                {
                    float scale = k switch {0=>1,1=>1.018f,2=>1.028f,3=>.98f-.11f*chips,4=>.86f-.23f*band,_=>.55f};
                    float y = k switch {0=>p.y,1=>p.y-2,2=>p.y-8-chips*5,3=>-18-band*12,4=>-27-chips*24,_=>-54-band*27};
                    int n = cliffs.Vertex(new Vector3(p.x*scale,y,p.z*scale), stone*(1.17f-k*.14f));
                    if (i>0 && k>0) cliffs.Quad(n-7,n-6,n,n-1);
                    if (i>0 && k==5) cliffs.Tri(center,n,n-6);
                }
            }
            // Keep the six-vertex rings contiguous until all faces are connected.
            for (int i=0;i<loop.Count;i+=7)
            {
                var stone = Color.Lerp(C(0x41394f),C(0x806668),R(0,1));
                Crag(loop[i]-Up*R(17,31),Radial(R(0,6)),R(5,12),R(6,9),R(10,21),stone,underside:true);
            }
        }
        private void BankSpur(float s, int side)
        {
            var frame = route.Evaluate(s);
            var away = frame.Right * side;
            var at = frame.Position + away * Width(s, side);
            // Stepped outcrops only interrupt the bank in pockets. Low drifts
            // of broken stone finish their feet and slant towards the channel.
            float height = R(2.4f,11.3f);
            var rock = Color.Lerp(C(0x4a404f), C(0x8c6b67), R(.03f,.89f));
            var parallel = frame.Tangent;
            Crag(at + away*7.1f, parallel, 4.65f,3.8f,height,rock);
            Crag(at + away*5.7f + parallel*4.4f,parallel,2.77f,2.8f,height*.61f,rock*.85f);
            Crag(at + away*4.1f - parallel*3.1f,parallel,2.7f,2.1f,height*.43f,rock*1.17f);
            for (int k = 0; k < 5; k++)
            {
                float h = R(.7f,1.9f);
                Crag(at+away*R(1.7f,3.3f)+parallel*R(-4,4),parallel,h,h*.73f,h,rock*1.06f);
            }
        }

        private void Crag(Vector3 root,Vector3 axis,float a,float b,float height,Color rock,
            Vector3 normal=default,bool underside=false)
        {
            int originalSides=random.Next(6,10);
            var noise=DetailStream(2+4*originalSides);
            bool slope=normal.sqrMagnitude>.0001f;
            float depth=slope ? Max(1.5f*height,3*Max(a,b)) : .62f*height+.5f;
            WeatheredStone(root,axis,a,b,height,depth,rock,slope,false,false,ref noise,normal,underside);
        }
    }
}
