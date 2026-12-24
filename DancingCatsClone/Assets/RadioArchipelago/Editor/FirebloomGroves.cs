using UnityEditor.AssetImporters;
using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    // Baked into the existing per-sector meshes. Keep the layout random stream
    // separate from the detail stream: the same planted positions, flowers and
    // waterfall droplets must survive a change in canopy or rock tessellation.
    public sealed partial class FirebloomImporter
    {
        private struct GroveNoise
        {
            private uint state;
            public GroveNoise(int seed) { state = (uint)seed | 1u; }
            public float Range(float lo, float hi)
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return Lerp(lo, hi, (state >> 8) * (1f / 16777216));
            }
        }

        // Preserve the number of draws used by the original baked layout. The
        // old crowns had three rings of vertices with three samples per vertex.
        private GroveNoise DetailStream(int draws)
        {
            int seed = (int)(random.NextDouble() * int.MaxValue);
            for (int i=1; i<draws; ++i) random.NextDouble();
            return new GroveNoise(seed);
        }

        private const int HillSamples = 1 + 4*(1+9*6);
        private const int RiverSamples = 1 + 8*(3 + (1+9*8) + 6*(2+1+9*5) + 1);

        private static void ConfigureCanopy(Material leaves, AssetImportContext context)
        {
            context.DependsOnSourceAsset("Assets/RadioArchipelago/Editor/IslandMaterialBindings.cs");
            // Small overlapping brush strokes printed on the rounded leaf masses.
            // Periodic wrapping and mipmaps retain broad patches of light in the
            // distance without individual alpha cards, cutout overdraw or shimmer.
            const int size=256;
            var noise=new GroveNoise(0x3B1681);
            var pixels=new Color32[size*size];
            for(int i=0;i<pixels.Length;i++) pixels[i]=new Color32(98,98,98,255);
            for(int i=0;i<1420;i++)
            {
                int x0=(int)noise.Range(0,size);
                int y0=(int)noise.Range(0,size);
                float turn=noise.Range(0,PI*2);
                float sine=Sin(turn), cosine=Cos(turn);
                float radius=i<160 ? noise.Range(12,24) : noise.Range(4,10);
                float width=radius*noise.Range(.41f,.84f);
                float tone=noise.Range(67,188);
                int extent=CeilToInt(radius*1.14f);
                for(int y=-extent; y<=extent; y++)
                for(int x=-extent; x<=extent; x++)
                {
                    float u=(x*cosine+y*sine)/radius;
                    float v=(y*cosine-x*sine)/width+.18f*u*u;
                    float dist=u*u+v*v+.28f*Abs(u*v);
                    if(dist>=1) continue;
                    int at=((y+y0+size)%size)*size+(x+x0+size)%size;
                    float wash=SmoothStep(0,.82f,Clamp01((1-dist)*3f));
                    byte t=(byte)Clamp(Lerp(pixels[at].r,tone-15*u+(v>0?7:-6),wash),0,255);
                    pixels[at]=new Color32(t,t,t,255);
                }
            }
            var detail=new Texture2D(size,size,TextureFormat.RGBA32,true,true)
            {
                name="Maple sunlight", filterMode=FilterMode.Trilinear, wrapMode=TextureWrapMode.Repeat
            };
            detail.SetPixels32(pixels);
            detail.Apply(true,false);
            context.AddObjectToAsset("FirebloomCanopyDetail",detail);
            leaves.BindMap("_DetailMap",detail);
            leaves.BindValue("_DetailScale",.244f);
            leaves.BindValue("_DetailStrength",.91f);
            leaves.BindValue("_Smoothness",.12f);
        }

        private static Vector3 Bend(Vector3 a,Vector3 handle,Vector3 b,float t)
            => Vector3.Lerp(Vector3.Lerp(a,handle,t),Vector3.Lerp(handle,b,t),t);

        private void Bough(Vector3 foot,Vector3 handle,Vector3 tip,float start,float end,int steps,int sides)
        {
            var dark=C(0x522735);
            var light=C(0xA65A39);
            var tangent=(tip-foot).normalized;
            var reference=Abs(tangent.z)<.85f ? Vector3.forward : Vector3.right;
            Vector3 x=Vector3.Cross(tangent,reference).normalized;
            for(int i=0;i<=steps;i++)
            {
                float t=i/(float)steps;
                var centre=Bend(foot,handle,tip,t);
                var axis=Vector3.Lerp(handle-foot,tip-handle,t).normalized;
                var z=Vector3.Cross(x,axis).normalized;
                x=Vector3.Cross(axis,z).normalized;
                float r=Lerp(start,end,Pow(t,.76f));
                int ring=foliage.vertices.Count;
                for(int k=0;k<sides;k++)
                {
                    float a=2*PI*k/sides;
                    float groove=Sin(3*a+t*.74f);
                    var radial=x*Cos(a)+z*Sin(a);
                    var tint=Color.Lerp(dark,light,.33f+.28f*t+.21f*groove+.12f*radial.y);
                    foliage.Vertex(centre+radial*r*(1+.075f*groove),tint);
                    if(i==0) continue;
                    int next=ring+(k+1)%sides;
                    foliage.Quad(ring+k-sides,ring+k,next,next-sides);
                }
            }
        }

        // A lobed, asymmetric volume. Shared ring vertices give continuous normals
        // and the upper surfaces catch warm light while the inner folds stay red.
        private void Crown(Vector3 centre,Vector3 size,Color shade,Color light,float phase,int sides,int rings)
        {
            int first=foliage.vertices.Count;
            for(int i=0;i<rings;i++)
            {
                float lat=PI*((i+1f)/(rings+1f)-.5f);
                float y=Sin(lat), width=Cos(lat);
                int ring=foliage.vertices.Count;
                for(int j=0;j<sides;j++)
                {
                    float a=phase+2*PI*j/sides+.106f*Sin(lat*2+phase);
                    float swell=Sin(3*a+phase+y*.77f);
                    float pleat=Cos(5*a+2*phase-y*1.14f);
                    float w=width*(1+.08f*swell+.042f*pleat);
                    float dy=y+width*(.097f*pleat+.115f*Cos(a+phase));
                    Vector3 p=Radial(a)*w+Up*dy;
                    float sun=.45f+.42f*y+.075f*pleat+.10f*swell-.08f*p.x;
                    var col=Color.Lerp(shade,light,sun);
                    foliage.Vertex(centre+Vector3.Scale(size,p),col);
                    if(i==0) continue;
                    int next=ring+(j+1)%sides;
                    foliage.Quad(ring+j-sides,ring+j,next,next-sides);
                }
            }
            int top=foliage.Vertex(centre+Up*size.y,light);
            int bottom=foliage.Vertex(centre-Up*size.y,shade);
            int last=first+(rings-1)*sides;
            for(int i=0;i<sides;i++)
            {
                int k=(i+1)%sides;
                foliage.Tri(top,last+k,last+i);
                foliage.Tri(bottom,first+i,first+k);
            }
        }

        private static void Blade(Batch mesh,Vector3 p,Vector3 vector,Vector3 halfWidth,Color baseColour,Color tipColour)
        {
            // Two folded halves and a lifted vein, viewed from either bank.
            var mid=p+vector*.49f;
            int k=mesh.Vertex(p,baseColour*.7f);
            mesh.Vertex(mid-halfWidth,baseColour);
            mesh.Vertex(mid+Up*(.16f*vector.magnitude),tipColour*.94f);
            mesh.Vertex(mid+halfWidth,baseColour*1.12f);
            mesh.Vertex(p+vector,tipColour);
            mesh.Tri(k,k+1,k+2); mesh.Tri(k,k+2,k+3);
            mesh.Tri(k+1,k+4,k+2); mesh.Tri(k+2,k+4,k+3);
        }

        private static readonly (int heart,int mid,int rim)[] MapleColours =
        {
            (0x852337,0xe43c32,0xff8840), (0xa73a26,0xfa7227,0xffc148),
            (0x953126,0xee4d23,0xff9928), (0xaf5323,0xf39b1e,0xffda58),
            (0x772439,0xd03140,0xff7450), (0x9c3829,0xf37027,0xffb03d),
            (0x963029,0xe9472a,0xff7d39), (0xa95121,0xfb9020,0xffcd46)
        };

        private void Maple(Vector3 root, float size, Vector3 inward, bool hill, ref GroveNoise noise)
        {
            if (singing)
            {
                Laurel(root, size, inward, hill, ref noise);
                return;
            }

            // Keep each tree's original seed and palette. Growth ranges from a
            // wide, windswept umbrella to an upright, narrow flame on a ridge.
            float phase = noise.Range(0, 2 * PI);
            var wind = Radial(phase);
            float habit = noise.Range(0, 1);
            float drift = noise.Range(.03f, .17f);
            float bark = size * noise.Range(.059f, .081f);
            var palette = MapleColours[(int)noise.Range(0, MapleColours.Length - .001f)];
            Color shadow = C(palette.heart), red = C(palette.mid), gold = C(palette.rim);

            float height = size * (.92f + .33f * habit);
            float span = size * (1.09f - .32f * habit);
            var foot = root - Up * (hill ? .68f : .31f);
            var bend = root + size * (Up * .47f - wind * .16f + inward * .04f);
            var top = root + Up * height + size * (wind * drift + inward * .045f);
            Bough(foot, bend, top, bark * 1.48f, bark * .16f, hill ? 4 : 9, hill ? 6 : 11);
            if (!hill)
            {
                var joint = Bend(foot, bend, top, .19f);
                for (int i = 0; i < 5; i++)
                {
                    var ray = Radial(phase + 2 * PI * i / 5 + noise.Range(-.22f, .22f));
                    var toe = root + ray * bark * noise.Range(2, 3.3f) - Up * size * .14f;
                    Bough(joint, root + ray * bark * .78f, toe, bark * .74f, .018f, 3, 6);
                }
            }

            int limbs = hill ? 5 : 7;
            for (int i = 0; i < limbs; i++)
            {
                float t = i / (limbs - 1f);
                float angle = phase + 2.39996f * i + noise.Range(-.22f, .22f);
                var ray = Radial(angle);
                var side = Vector3.Cross(Up, ray);
                var fork = Bend(foot, bend, top, .31f + .45f * t);
                float reach = span * (.41f - .18f * t) * noise.Range(.7f, hill ? .98f : 1.1f);
                var tip = top + ray * reach - Up * height * ((hill ? .38f : .46f) * (1 - t) + noise.Range(-.03f, .03f));
                var elbow = Vector3.Lerp(fork, tip, .61f) + size * (side * noise.Range(-.095f, .095f) - Up * .108f);
                Bough(fork, elbow, tip, bark * (.6f - .29f * t), bark * .058f, hill ? 2 : 5, hill ? 4 : 7);

                float radius = span * (hill ? noise.Range(.283f, .347f) : noise.Range(.216f, .28f));
                var shade = Color.Lerp(shadow, red, .26f * t);
                var sun = Color.Lerp(red, gold, .15f + .65f * t);
                MapleSpray(tip, radius, angle, shade, sun, gold, hill, ref noise);
                if (hill) continue;

                // Offset a smaller, drooping fork beneath the main sunlit spray.
                var branch = Bend(fork, elbow, tip, .6f);
                var bud = tip + radius * (side * noise.Range(.54f, .9f) + ray * .35f - Up * noise.Range(.20f, .56f));
                Bough(branch, bud - Up * .56f * radius, bud, bark * .28f, bark * .05f, 3, 5);
                MapleSpray(bud, radius * .63f, angle + 1.1f, shadow, Color.Lerp(red, sun, .48f), sun, true, ref noise);
                Billboard(tip + Up * .31f * radius, sun);
            }
            MapleSpray(top + Up * .05f * height, span * (hill ? .325f : .251f), phase,
                Color.Lerp(shadow, red, .48f), gold, gold, hill, ref noise);
            if (!hill) Billboard(top + Up * size * .15f, gold);
        }

        // Overlapping sprays bend down at their tips. The edge folds in and
        // out of the light, with an irregular fringe of individual maple leaves.
        private void MapleSpray(Vector3 centre, float radius, float phase, Color shade,
            Color sun, Color rim, bool small, ref GroveNoise noise)
        {
            int sides = small ? 9 : 13;
            int crown = foliage.Vertex(centre + Up * radius * .56f, sun);
            int basePoint = foliage.Vertex(centre - Up * radius * .30f, shade);
            for (int i = 0; i < sides; i++)
            {
                float a = phase + 2 * PI * i / sides;
                var ray = Radial(a);
                float lobe = Sin(a * 3 + phase) + .58f * Sin(a * 5 - phase);
                float length = radius * (.94f + .13f * lobe + noise.Range(-.10f, .11f));
                float lift = radius * (.108f * lobe + .157f * Cos(a + phase));
                var hue = Color.Lerp(shade, sun, .57f + .21f * lobe);
                var shoulder = centre + ray * (.64f * length) + Up * (radius * .34f + lift * .85f);
                var edge = centre + ray * length + Up * lift;
                int joint = foliage.Vertex(shoulder, Color.Lerp(hue, sun, .49f));
                foliage.Vertex(edge, hue);
                foliage.Vertex(centre + ray * (.71f * length) + Up * (lift * .87f - radius * .175f), shade);
                int next = crown + 2 + 3 * ((i + 1) % sides);
                foliage.Tri(crown, next, joint);
                foliage.Quad(joint, next, next + 1, joint + 1);
                foliage.Quad(joint + 1, next + 1, next + 2, joint + 2);
                foliage.Tri(basePoint, joint + 2, next + 2);
            }
            for (int i = 0; i < sides; i++)
            {
                var ray = Radial(phase + 2 * PI * i / sides);
                var across = Vector3.Cross(Up, ray);
                int at = crown + 2 + 3 * i;
                var shoulder = foliage.vertices[at];
                var edge = foliage.vertices[at + 1];
                Color hue = foliage.colors[at + 1];
                float length = radius * noise.Range(.39f, .68f);
                var tint = Color.Lerp(hue, rim, noise.Range(.18f, .65f));
                var fall = ray + Up * noise.Range(-1.04f, .18f);
                if (small)
                {
                    // Share the shoulder of each smaller spray with its leaf.
                    // A light fringe preserves its silhouette on distant ridges.
                    var mid = Vector3.Lerp(shoulder, edge, .65f) + Up * length * .34f;
                    int lead = foliage.Vertex(mid - across * length * .62f, hue);
                    foliage.Vertex(edge + (fall * .52f + Up * .56f + across * .24f) * length, tint);
                    foliage.Vertex(mid + across * length * .62f, hue);
                    foliage.Tri(at, lead, lead + 1);
                    foliage.Tri(at, lead + 1, lead + 2);
                    continue;
                }
                MapleLeaf(edge, fall * length, across, hue, tint);
                var shoot = (ray + across * .49f + Up * noise.Range(-.56f, .39f)) * (radius * .72f);
                MapleLeaf(shoulder, shoot, Vector3.Cross(Up, shoot).normalized, hue, Color.Lerp(sun, rim, .35f));
            }
        }

        // Silhouette in the leaf plane, ordered around the raised midrib.
        private static readonly Vector2[] MapleOutline =
        {
            new(0,0), new(.21f,-.5f), new(.39f,-.26f), new(.72f,-.44f), new(.64f,-.135f),
            new(1,0), new(.64f,.135f), new(.72f,.44f), new(.39f,.26f), new(.21f,.5f)
        };

        private void MapleLeaf(Vector3 stem, Vector3 direction, Vector3 across, Color baseTint, Color tipTint)
        {
            var normal = Vector3.Cross(direction, across);
            var half = across * direction.magnitude;
            int hub = foliage.Vertex(stem + direction * .43f + normal * .21f, tipTint);
            for (int i = 0; i < MapleOutline.Length; i++)
            {
                var p = MapleOutline[i];
                float arch = .48f * p.x * (1 - p.x) + .08f * p.y;
                var tint = Color.Lerp(baseTint, tipTint, p.x + .33f * Abs(p.y));
                foliage.Vertex(stem + direction * p.x + half * p.y + normal * arch, tint);
                foliage.Tri(hub, hub + 1 + i, hub + 1 + (i + 1) % MapleOutline.Length);
            }
        }

        // Uneven bedding planes. Close outcrops have two shallow ledges with a
        // recessed seam underneath. Distant hills and pebbles use fewer rings.
        private static readonly Vector2[] Outcrop =
        {
            new(0,.90f),new(.04f,1),new(.24f,.98f),new(.31f,.90f),new(.35f,.938f),
            new(.54f,.91f),new(.64f,.81f),new(.68f,.84f),new(.81f,.772f),
            new(.91f,.64f),new(.96f,.45f),new(.99f,.24f)
        };
        private static readonly Vector2[] Boulder =
        {
            new(0,.84f),new(.08f,.992f),new(.36f,.966f),new(.65f,.85f),
            new(.84f,.645f),new(.953f,.368f)
        };

        // The faces on either side of the spillway descend in overlapping shelves
        // towards the stream. Their inner edges remain behind the sheet of water.
        private void FallShoulder(Vector3 top,float radius,float height,Vector3 flank,Vector3 stream,int index)
        {
            int originalSides=random.Next(5,9);
            var noise=DetailStream(1+originalSides);
            flank.y=0; flank.Normalize();
            stream.y=0; stream.Normalize();
            float drop=height-6;
            float extra=index==0 ? .43f : index==1 ? .99f : 1.38f;
            float h=height-(index==0 ? 1.78f : index==1 ? .26f : drop*.21f);
            var heel=top-Up*height;
            var root=heel+flank*extra;
            WeatheredStone(root,flank,radius+.87f*extra,radius*1.12f,h,1.3f,
                C(index==1 ? 0x705568 : 0x655060),false,true,false,ref noise);
            if(index==0) return;
            var lower=heel+flank*(index==1 ? 1.55f : 2.82f)+stream*(index==1 ? 1.48f : 2.9f);
            float ledgeHeight=height-drop*(index==1 ? .49f : .74f);
            WeatheredStone(lower,flank,radius*.81f+1.3f,radius+.41f,ledgeHeight,1.2f,
                C(index==1 ? 0x77606a : 0x876d70),false,true,false,ref noise);
        }

        // A single continuous mesh from the buried foot to the top. On a
        // hillside sweep the heel back into the slope below the visible ledge.
        private void WeatheredStone(Vector3 foot,Vector3 axis,float a,float b,float height,float depth,
            Color stone,bool slope,bool column,bool flat,ref GroveNoise noise,
            Vector3 normal=default,bool underside=false)
        {
            axis.y=0;
            axis=axis.sqrMagnitude>.0001f ? axis.normalized : Vector3.right;
            var across=Vector3.Cross(axis,Up);
            bool large=column || height>2.65f || a>3.1f;
            bool ledges=column || large && !slope && !underside;
            bool highland=slope && height>3.9f;
            var profile=ledges || highland ? Outcrop : Boulder;
            int sides=underside ? 8 : column ? 17 : large ? (slope ? 10 : 15) : (slope ? 8 : 10);
            float phase=noise.Range(0,2*PI);
            float aspect=noise.Range(.76f,1.08f);
            float shift=flat ? .01f : noise.Range(-.24f,.24f);
            float dip=flat ? 0 : noise.Range(-.135f,.135f);
            float groove=noise.Range(.12f,.33f);
            float radius=Min(a,b);
            var tilt=axis*(a*shift)+across*(b*shift*.55f);
            var warmth=noise.Range(.055f,.23f);
            if(singing && !underside) stone=Color.Lerp(stone,C(column?0xd4c19b:0xbfc6bf),.67f);
            var side=Color.Lerp(stone,C(0xAD7A62),warmth);
            var cool=Color.Lerp(side,C(0x393450),.52f);
            var sun=Color.Lerp(side*1.39f,C(0xDAAB82),.24f);
            var moss=Color.Lerp(C(0x72743B),C(0xA6AC46),noise.Range(.16f,.92f));
            if(singing)moss=Color.Lerp(moss,C(0x289e70),.62f);
            float green=flat || underside ? 0 : column ? noise.Range(.77f,.97f) : noise.Range(.28f,.86f);
            int first=cliffs.vertices.Count;
            int buried=slope ? 2 : 0;
            int rings=profile.Length+buried;
            var hillside=new Vector3(-normal.x,0,-normal.z).normalized;
            for(int j=0;j<sides;j++)
            {
                float angle=2*PI*j/sides+phase;
                float c=Cos(angle),s=Sin(angle);
                float wx=Sign(c)*Pow(Abs(c),aspect);
                float wz=Sign(s)*Pow(Abs(s),aspect);
                float flute=Sin(3*angle+phase),bar=Cos(4*angle+1.4f*phase);
                float channel=Pow(Max(0,Cos(5*angle-phase)),5);
                float skew=.085f*flute+.063f*bar-channel*.07f;
                float prominence=flat ? .016f*skew : dip*c+.046f*bar;
                float facing=.51f+.25f*flute+.11f*bar;
                float terrace=Sin(angle*2+phase);
                var along=axis*(wx*a)+across*(wz*b);
                for(int k=-buried;k<profile.Length;k++)
                {
                    var section=profile[Max(0,k)];
                    float t=section.x;
                    float arc=Sin(PI*t);
                    float radiusFactor=section.y;
                    if(flat) radiusFactor=Lerp(radiusFactor,.78f,SmoothStep(0,1,InverseLerp(.80f,1,t)));
                    else if(column) radiusFactor=Lerp(radiusFactor,.48f,SmoothStep(0,1,InverseLerp(.80f,1,t)));
                    float eroded=radiusFactor*(1+skew*(column?.67f:1)+.048f*arc*Sin(6*t+angle));
                    float level=t+prominence*arc+.028f*terrace*arc;
                    float y=level*height;
                    if(k==0) y=slope ? -.125f*radius : -depth;
                    // Overhanging lips and the seams just beneath them.
                    bool seam=profile==Outcrop && (k==3 || k==6);
                    if(seam) eroded*=1-.14f*groove*(.6f+.4f*flute);
                    var p=foot+Up*y+along*eroded+tilt*(t*t);
                    if(k==-1) p=foot+along*eroded*.89f+hillside*(.54f*radius)-Up*(1.12f*radius);
                    if(k==-2) p=foot+along*eroded*.35f+hillside*(1.45f*radius)-Up*depth;
                    var albedo=Color.Lerp(cool,side,Clamp01(.34f+1.24f*t));
                    albedo=Color.Lerp(albedo,sun,SmoothStep(0,1,InverseLerp(.46f,1,t))*.78f);
                    albedo*=1+.11f*flute-.16f*channel+.064f*bar;
                    if(seam) albedo*=.77f;
                    if(profile==Outcrop && (k==4 || k==7)) albedo*=1.11f;
                    if(k<=0) albedo*=slope ? (k==0 ? .87f : .57f) : .59f;
                    float growth=SmoothStep(0,1,InverseLerp(.81f+.074f*bar,.99f,t));
                    if(k>0) albedo=Color.Lerp(albedo,moss,growth*green*Clamp01(facing+.26f));
                    cliffs.Vertex(p,albedo);
                    if(k==-buried) continue;
                    int at=first+j*rings+k+buried;
                    int next=first+((j+1)%sides)*rings+k+buried;
                    cliffs.Quad(at-1,at,next,next-1);
                }
            }

            var cap=foot+Up*height+tilt;
            int peak=cliffs.Vertex(cap,Color.Lerp(sun,moss,green*.79f));
            int bottom=slope ? cliffs.Vertex(foot+hillside*(1.45f*radius)-Up*(depth+.15f),cool*.48f) : -1;
            for(int j=0;j<sides;j++)
            {
                int k=first+j*rings+rings-1;
                int next=first+((j+1)%sides)*rings+rings-1;
                cliffs.Tri(peak,next,k);
                if(slope) cliffs.Tri(bottom,k-rings+1,next-rings+1);
            }

            // Root small mats of stonecrop on the actual shoulder vertices.
            // Vines track the changing section down a wall; no floating ends.
            if(flat || slope || underside || height<.86f) return;
            int patches=large ? (column ? 4 : 3) : 1;
            for(int i=0;i<patches;i++)
            {
                int j=((int)noise.Range(0,sides)+i*3)%sides;
                int ring=first+j*rings;
                int shoulder=large ? rings-3 : rings-2;
                var origin=cliffs.vertices[ring+shoulder];
                float length=column ? Clamp(radius*.29f,.30f,.73f) : Clamp(radius*.18f,.12f,.49f);
                var tint=Color.Lerp(C(0x50703E),C(0xABBA48),noise.Range(.17f,.82f));
                for(int k=0;k<5;k++)
                {
                    var ray=Radial(phase+2.4f*k);
                    var blade=(ray+Up*noise.Range(.54f,1.36f))*length;
                    Blade(cliffs,origin-Up*.026f,blade,Vector3.Cross(Up,ray)*length*.29f,
                        tint*.61f,tint*1.36f);
                }
                if(!large || i>1 || height<3) continue;
                Vector3 direction=origin-cap;
                direction.y=0;
                direction.Normalize();
                var tangent=Vector3.Cross(Up,direction);
                int tail=column ? 5 : 4;
                int previous=-1;
                for(int step=0;step<=tail*2;step++)
                {
                    int span=step/2;
                    float f=step*.5f-span;
                    var p=Vector3.Lerp(cliffs.vertices[ring+shoulder-span],
                        cliffs.vertices[ring+shoulder-span-1],f);
                    p+=direction*Min(.085f,length*.18f)+tangent*(length*.088f*Sin(step*1.67f));
                    float thickness=column ? .053f : .025f;
                    int n=cliffs.Vertex(p-tangent*thickness,tint*.55f);
                    cliffs.Vertex(p+tangent*thickness,tint*.68f);
                    if(previous>=0) cliffs.Quad(previous,previous+1,n+1,n);
                    previous=n;
                    float offset=step%2==0 ? 1 : -1;
                    Blade(cliffs,p,(tangent*offset*.69f-Up*.73f+direction*.28f)*length,
                        (tangent*offset+Up)*length*.22f,tint*.72f,tint*1.19f);
                }
            }
        }
    }
}
