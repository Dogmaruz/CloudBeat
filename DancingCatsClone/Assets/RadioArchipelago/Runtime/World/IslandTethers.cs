using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using Object = UnityEngine.Object;

namespace RadioArchipelago.World
{
    /// <summary>Small gardens moored beside the course. Neither the route nor its landing surfaces move.</summary>
    internal sealed class IslandTethers : IDisposable
    {
        private readonly GameObject root;
        private readonly Material stone, leaves;
        private readonly List<Garden> gardens = new(6);
        private float time;

        // The small free-floating gardens use the same lunar plants and crystal
        // formations without the mooring. Their shared mesh belongs to the caller.
        internal static Mesh AttachMoonlet(Transform parent, Material material, int seed) =>
            new Geometry(seed, IslandFinishTheme.MoonCrystalGarden).AttachMoonlet(parent, material);

        public IslandTethers(Transform viewRoot, Transform islandModel, IslandStageDefinition definition, IslandRoute route)
        {
            if (!islandModel || !viewRoot) return;
            root = new GameObject("Moored gardens");
            root.transform.SetParent(viewRoot, false);
            stone = new Material(Shader.Find("RadioArchipelago/Island Surface"))
            {
                name = "Garden stone and climbing vines", hideFlags = HideFlags.DontSave
            };
            stone.SetFloat("_Cull", (int)CullMode.Off);
            stone.SetFloat("_Smoothness", .115f);
            stone.SetFloat("_SurfaceKind", 2);
            leaves = new Material(Shader.Find("RadioArchipelago/Island Grass"))
            {
                name = "Floating garden fronds", hideFlags = HideFlags.DontSave
            };
            leaves.SetFloat("_WindStrength", .102f);
            leaves.SetFloat("_Smoothness", .085f);
            var theme = definition.FinishTheme;

            // Signed distances indicate right/left shore. Roots at narrow crossings are
            // attached to the existing little gardens, never to the passable lane.
            void Moor(int station, float bank = 4.7f, float radius = 3.18f, bool narrow = false)
            {
                var f = route.Evaluate(Abs(station));
                var side = f.Right * Sign(station);
                var offset = Max(bank + 1.85f, 7.95f);
                var position = f.Position + side * offset + Vector3.up * (11.24f + .62f * Sin(station));
                var anchor = f.Position + side * bank - Vector3.up * 4.6f;
                var outer = anchor + side * (narrow ? .13f : theme == IslandFinishTheme.Firebloom ? 4.2f : 1.65f);
                var node = new GameObject("Hanging garden " + station).transform;
                node.SetParent(root.transform, false);
                node.localPosition = position;
                node.localRotation = f.Rotation;
                var garden = new Garden(node, stone, leaves, theme, station, radius,
                    node.InverseTransformPoint(anchor), node.InverseTransformPoint(outer));
                gardens.Add(garden);
            }
            switch (theme)
            {
                case IslandFinishTheme.EmeraldMeadow:
                    Moor(-95); Moor(146,4.14f,narrow:true); Moor(-234); Moor(322,4.12f,2.68f,true); Moor(-445,4.12f,narrow:true);
                    break;
                case IslandFinishTheme.CoralShore:
                    Moor(-38); Moor(-125,5.1f,2.66f); Moor(-314,narrow:true); Moor(-381,4.5f,2.57f); Moor(483,narrow:true); Moor(-618);
                    break;
                case IslandFinishTheme.MoonCrystalGarden:
                    Moor(38); Moor(-180); Moor(-330); Moor(465,4.21f,narrow:true); Moor(-516,4.18f,2.54f,true);
                    break;
                case IslandFinishTheme.AmberAutumn:
                    Moor(-41); Moor(-280); Moor(-342,4.3f,2.75f); Moor(485,4.08f,narrow:true); Moor(-561,4.08f,narrow:true);
                    break;
                case IslandFinishTheme.Firebloom:
                    Moor(-35,7.96f); Moor(-164,5.8f); Moor(-225,5.4f,2.94f);
                    Moor(443,6.1f); Moor(-552,10.2f); Moor(650,6.7f,2.64f);
                    break;
                case IslandFinishTheme.SingingCliffs:
                    Moor(26,7.6f,2.76f); Moor(158,7.1f); Moor(-226,7.5f,3.8f);
                    Moor(381,7.3f,2.7f); Moor(477,8.2f); Moor(-646,6.2f);
                    break;
            }
        }

        public void Tick(Vector3 hero, float dt)
        {
            if (!root) return;
            time += Clamp(dt,0,.1f);
            foreach (var garden in gardens) garden.Tick(hero, time);
        }

        public void Dispose()
        {
            if (!root) return;
            root.SetActive(false);
            foreach (var garden in gardens) garden.ReleaseMeshes();
            gardens.Clear();
            Release(root);
            Release(stone); Release(leaves);
        }

        private static void Release(Object item)
        {
            if (!item) return;
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }

        private sealed class Garden
        {
            private readonly Transform garden, parent;
            private readonly Mesh island, vines;
            private readonly Vector3[] source, deformed;
            private readonly float[] influence;
            private readonly float phase;
            private readonly Vector3 anchorage, site;
            private float previousTime = -1;

            public Garden(Transform parent, Material material, Material leaves, IslandFinishTheme theme, int station, float size, Vector3 anchor, Vector3 outer)
            {
                this.parent = parent;
                phase = station * .173f;
                site=parent.position;
                anchorage=parent.TransformPoint(anchor);
                var mass = new Geometry(station * 9283, theme);
                mass.Grow(size);
                island = mass.Attach("Drifting grove", parent, material, false, out garden, leaves);
                var line = new Geometry(station * 6511, theme);
                line.Moor(anchor, outer, size);
                source = line.points.ToArray();
                deformed = new Vector3[source.Length];
                influence = line.weights.ToArray();
                vines = line.Attach("Flexible tendrils", parent, material, true, out _);
            }

            public void Tick(Vector3 hero, float t)
            {
                float range=(site-hero).sqrMagnitude;
                bool near = range < 98*98;
                if (parent.gameObject.activeSelf != near) parent.gameObject.SetActive(near);
                if (!near || previousTime == t) return;
                previousTime = t;
                // Grow out of the distant haze around the fixed anchor.
                float scale=SmoothStep(0,1,InverseLerp(98*98,71*71,range));
                if(parent.localScale.x!=scale)
                {
                    parent.localScale=Vector3.one*scale;
                    parent.position=Vector3.Lerp(anchorage,site,scale);
                }
                // Every leaf shares the displacement of its knot. A rising island
                // pulls the lowest arc taut while the root grip remains fixed.
                float lift = .63f*Sin(t*1.63f+phase) + .11f*Sin(t*2.7f+phase*.6f);
                var drift = new Vector3(.20f*Cos(t*1.29f+phase), lift, .14f*Sin(t*1.18f+phase));
                garden.localPosition = drift;
                for(int i=0;i<source.Length;i++)
                {
                    float k = influence[i];
                    var p = source[i]+drift*k;
                    p.y += 1.35f*lift*k*(1-k);
                    deformed[i] = p;
                }
                vines.SetVertices(deformed,0,deformed.Length,MeshUpdateFlags.DontRecalculateBounds);
            }

            public void ReleaseMeshes()
            {
                Release(island);
                Release(vines);
            }
        }

        private sealed class Geometry
        {
            internal readonly List<Vector3> points = new();
            internal readonly List<float> weights = new();
            private readonly List<Color32> colors = new();
            private readonly List<int> faces = new();
            private readonly List<int> vegetation = new();
            private readonly System.Random random;
            private readonly Color rock, grass, leaf, flower, tip, fern;
            private readonly IslandFinishTheme habitat;
            private readonly float phase;
            private static readonly Vector3 Up = Vector3.up;
            private static readonly Color Bark = Tint(0x714734);
            private static readonly Color Vine = Tint(0x708639);
            private static Color Tint(int rgb) => ((Color)new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255)).linear;
            private static Vector3 Radial(float a) => new Vector3(Cos(a),0,Sin(a));
            private float R(float min,float max) => Lerp(min,max,(float)random.NextDouble());

            public Geometry(int seed,IslandFinishTheme theme)
            {
                random = new System.Random(seed);
                habitat = theme;
                phase = R(0,2*PI);
                var (stone, cap, foliage, petal, sun, ground) = theme switch
                {
                    IslandFinishTheme.CoralShore => (0xB35B3C,0xE7A059,0x168969,0xFF5449,0xC9E75A,0x44822C),
                    IslandFinishTheme.MoonCrystalGarden => (0x796693,0xA979C4,0x6748BB,0xFF72CF,0x76EEFA,0x376B89),
                    IslandFinishTheme.AmberAutumn => (0x775448,0xC89032,0xD65611,0xFFF39C,0xFFDB37,0x60832C),
                    IslandFinishTheme.Firebloom => (0x64445D,0x8C984A,0xBA112B,0xFFB820,0xFF7B22,0x297346),
                    IslandFinishTheme.SingingCliffs => (0x8D9998,0xA9CB68,0x0C8776,0xCC87FC,0xFFBD54,0x358D60),
                    _ => (0x606C78,0x7FA737,0x137753,0xFF759D,0xB5E651,0x277140)
                };
                rock=Tint(stone); grass=Tint(cap); leaf=Tint(foliage); flower=Tint(petal);
                tip=Tint(sun); fern=Tint(ground);
            }

            private int Add(Vector3 position, Color color, float weight=1)
            {
                color.a=1;
                points.Add(position); colors.Add(color); weights.Add(weight);
                return points.Count-1;
            }
            private void Tri(int a,int b,int c) { faces.Add(a); faces.Add(b); faces.Add(c); }
            private void Quad(int a,int b,int c,int d) { Tri(a,b,c); Tri(a,c,d); }

            public Mesh Attach(string name,Transform parent,Material surface,bool dynamic,out Transform child,Material fronds=null)
            {
                var mesh=new Mesh { name=name, hideFlags=HideFlags.DontSave };
                if (dynamic) mesh.MarkDynamic();
                mesh.SetVertices(points); mesh.SetColors(colors);
                mesh.subMeshCount=fronds ? 2:1;
                mesh.SetTriangles(faces,0);
                if (fronds) mesh.SetTriangles(vegetation,1);
                mesh.RecalculateNormals();
                if (dynamic)
                {
                    var bounds=mesh.bounds;
                    bounds.Expand(2.4f);
                    mesh.bounds=bounds;
                }
                else mesh.UploadMeshData(!Application.isEditor);
                child = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer)).transform;
                child.SetParent(parent,false);
                child.GetComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=child.GetComponent<MeshRenderer>();
                if (fronds) renderer.sharedMaterials=new[] {surface,fronds};
                else renderer.sharedMaterial=surface;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.lightProbeUsage=LightProbeUsage.Off;
                renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                return mesh;
            }

            private void Tube(Vector3 a,Vector3 b,float w,float v,Color tint,float start=1,float end=1)
            {
                Vector3 axis=(b-a).normalized;
                Vector3 x=Vector3.Cross(axis,Abs(axis.y)>.94f?Vector3.right:Up).normalized;
                Vector3 y=Vector3.Cross(x,axis);
                for(int j=0;j<=5;j++)
                {
                    Vector3 n=x*Cos(2*PI*j/5)+y*Sin(2*PI*j/5);
                    int k=Add(a+n*w,tint*.82f,start);
                    Add(b+n*v,tint*1.12f,end);
                    if (j>0) Quad(k-2,k-1,k+1,k);
                }
            }

            private void Blade(Vector3 a,Vector3 b,Vector3 edge,Color tint,float weight=1)
            {
                Vector3 middle=(a+b)*.5f;
                int k=Add(a,tint*.55f,weight);
                Add(middle+edge,tint,weight); Add(b,tint*1.38f,weight);
                Add(middle-edge,tint*.85f,weight);
                Add(middle+Vector3.Cross(b-a,edge).normalized*(edge.magnitude*.41f),tint*1.1f,weight);
                for(int i=0;i<4;i++) Tri(k+i,k+(i+1)%4,k+4);
            }

            public void Moor(Vector3 anchor,Vector3 outer,float size)
            {
                float side=Sign(anchor.x);
                Color green=Tint(0x92CE38);
                bool narrow=Abs(anchor.x-outer.x)<1;
                for(int line=0;line<2;line++)
                {
                    var a=line==0 ? anchor-Vector3.forward*1.53f : outer+Vector3.forward*(narrow ? 1.26f : 2.92f);
                    var b=size*new Vector3(side*(line==0 ? .63f : -.56f),-.135f,line==0 ? -.51f : -.42f);
                    float width=line==0 ? .224f : .188f;
                    var prev=a;
                    var tendril=a;
                    float priorWidth=width*1.55f;
                    const int steps=30;
                    for(int i=1;i<=steps;i++)
                    {
                        float t=i/(float)steps;
                        var bow=new Vector3(-side*(line==0 ? .31f : narrow ? 2.35f : .8f),
                            line==0 ? -1.44f : -2.37f,line==0 ? -1.67f : 1.21f);
                        var curl=new Vector3(.19f*Sin(11*t),.13f*Cos(12*t),.22f*Cos(14*t));
                        Vector3 current=Vector3.Lerp(a,b,t)+Sin(t*PI)*(bow+curl);
                        float w=width*(.85f+Abs(.55f-t)*1.25f);
                        float start=(i-1)/(float)steps;
                        Tube(prev,current,priorWidth,w,Vine,start,t);
                        // The companion stem winds around the main line, sharing both ends.
                        Vector3 coil=current+Radial(26*t+line)*w*1.24f*Clamp01(8*Sin(PI*t));
                        Tube(tendril,coil,priorWidth*.47f,w*.47f,Tint(0x93AA37),start,t);
                        if(i>4 && i<steps)
                        {
                            var ray=Radial(i*2.4f+line);
                            float len=R(.53f,.84f);
                            var tip=current+(ray-.91f*Up)*len;
                            Blade(current,tip,Vector3.Cross(ray,Up)*(.45f*len),green*R(.72f,1.39f),t);
                            if(i%3!=1)
                                Blade(current,current-.55f*ray-.7f*Up,Vector3.Cross(ray,Up)*.29f,green*.81f,t);
                            if(i%4==0)
                                Blade(coil,coil+ray*.39f-Up*.51f,Vector3.Cross(ray,Up)*.17f,flower,t);
                        }
                        priorWidth=w; tendril=coil; prev=current;
                    }
                }
            }

            // The grassy cap, its perimeter plants and the first fracture ring use
            // the same height function, including near the raised rear buttress.
            private Vector3 Surface(float r,float angle,float t)
            {
                float scallop=.917f+.043f*Sin(angle*3+phase)+.034f*Cos(angle*5-phase)+.025f*Sin(13*angle);
                float y=.105f-.14f*t*t+.06f*Sin(2*angle+phase)*t+.041f*Cos(5*angle-phase)*t;
                return (Radial(angle)*scallop*t+Up*y)*r;
            }

            private void Facet(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color top,Color bottom)
            {
                int i=Add(a,top);
                Add(b,top); Add(c,bottom); Add(d,bottom);
                Quad(i,i+1,i+2,i+3);
            }

            // A stepped spine, asymmetric shelves at its ledges and tiny exposed
            // seams make the silhouette read even against the backlit sky.
            private void Bedrock(float r)
            {
                const int sides=29;
                var rings=new Vector3[sides,10];
                Vector3 lean=Radial(phase)*.185f;
                Vector3 toe=r*(lean-1.42f*Up);
                Color shade=Color.Lerp(rock,Tint(0x302339),.48f);
                for(int k=0;k<sides;k++)
                {
                    float a=2*PI*k/sides;
                    Vector3 rim=Surface(r,a,1);
                    float shelf=R(.88f,1.055f)+.048f*Cos(a*4+phase);
                    float shear=.077f*Sin(a*3+phase)+R(-.024f,.024f);
                    rings[k,0]=rim;
                    for(int j=1;j<10;j++)
                    {
                        var (h,w)=j switch
                        {
                            1=>(.07f,.997f), 2=>(.128f,.943f), 3=>(.25f,.962f),
                            4=>(.32f,.824f), 5=>(.36f,.896f), 6=>(.63f,.702f),
                            7=>(.74f,.474f), 8=>(.98f,.385f), _=>(1.23f,.135f)
                        };
                        float taper=Clamp01(h/.27f);
                        Vector3 ray=Radial(a+.071f*Sin(h*6+phase)*taper);
                        float spread=Lerp(rim.magnitude/r,shelf,taper)*w;
                        float level=Lerp(rim.y/r,shear,taper)-h;
                        rings[k,j]=r*(ray*spread + Up*level + lean*h*.76f);
                    }
                }
                int center=Add(Surface(r,0,0),grass);
                for(int i=0;i<sides;i++)
                {
                    int n=(i+1)%sides;
                    float a=i*2*PI/sides;
                    Color cap=grass*R(.7f,1.25f);
                    var inner=Surface(r,a,.62f);
                    var adjacent=Surface(r,(i+1)*2*PI/sides,.62f);
                    Tri(center,Add(adjacent,cap),Add(inner,cap));
                    Facet(inner,adjacent,rings[n,0],rings[i,0],cap,Color.Lerp(grass,fern,.42f));
                    Color baseRock=rock*(.88f+.22f*Cos(a*5+phase)+R(-.17f,.17f));
                    for(int j=0;j<9;j++)
                    {
                        Color c=Color.Lerp(baseRock,shade,j*.084f);
                        c=j switch
                        {
                            0=>Color.Lerp(fern,grass,R(.05f,.6f)),
                            1=>c*.57f, 3=>c*.65f, 4=>c*1.35f, 6=>c*.58f, _=>c
                        };
                        Facet(rings[i,j],rings[n,j],rings[n,j+1],rings[i,j+1],c,c*.78f);
                    }
                    Tri(Add(rings[i,9],shade),Add(rings[n,9],shade),Add(toe,shade*.6f));
                    if(i%2!=0) continue;
                    float width=R(.122f,.226f)*r;
                    int level=i%4==0 ? 2:5;
                    var shoulder=rings[i,level]-Radial(a)*width*.36f;
                    Crag(shoulder,shoulder-(Up*R(.31f,.68f)+Radial(a)*.147f)*r,width,baseRock);
                    var foot=rings[n,7];
                    Crag(foot,foot-Up*r*R(.23f,.44f)-Radial(a)*.11f*r,width*.57f,shade);
                }
            }

            // Clustered slabs with broken upper faces. Taller crystals use the
            // same six-sided profile but a sharply chamfered translucent colour ramp.
            private void Crag(Vector3 start,Vector3 end,float w,Color tint,bool crystal=false)
            {
                float a=R(0,6);
                for(int i=0;i<6;i++)
                {
                    var x=Radial(a+i*PI/3);
                    var y=Radial(a+(i+1)*PI/3);
                    float t=crystal?.77f:.67f;
                    var b=Vector3.Lerp(start,end,crystal?.08f:.16f);
                    var c=Vector3.Lerp(start,end,t);
                    var d=new Vector3(.74f,0,1.05f);
                    var l=Vector3.Scale(x,d)*w;
                    var m=Vector3.Scale(y,d)*w;
                    var tone=tint*R(.77f,1.18f);
                    var edge=crystal?Tint(0x96EFFF):tone*.68f;
                    var cap=crystal?Tint(0xF5FFF3):tone*.47f;
                    float width=crystal?.94f:.71f;
                    Tri(Add(start,tone),Add(start+l*.76f,tone),Add(start+m*.76f,tone));
                    Facet(start+l*.76f,start+m*.76f,b+m,b+l,tone*1.36f,tone);
                    Facet(b+l,b+m,c+m*width,c+l*width,tone,edge);
                    Tri(Add(c+l*width,edge),Add(c+m*width,edge),Add(end,cap));
                }
            }

            // Vertex alpha controls wind flex in the shared grass shader. Every
            // blade keeps its own folded midrib with a dark base and a bright tip.
            private int LeafVertex(Vector3 p,Color tone,float sway)
            {
                int k=points.Count;
                points.Add(p); tone.a=sway; colors.Add(tone);
                return k;
            }
            private void Frond(Vector3 root,Vector3 end,Vector3 halfWidth,Color baseTone,Color highlight,float sway=.93f)
            {
                Vector3 mid=Vector3.Lerp(root,end,.47f);
                Vector3 fold=Vector3.Cross(end-root,halfWidth).normalized;
                if(fold.y<0) fold=-fold;
                var inner=Color.Lerp(baseTone,highlight,.34f);
                int v=LeafVertex(root,baseTone,0);
                LeafVertex(mid-halfWidth,inner,.52f*sway);
                LeafVertex(end,highlight,sway);
                LeafVertex(mid+halfWidth,inner*1.14f,.52f*sway);
                LeafVertex(mid+fold*(halfWidth.magnitude*.54f),highlight*.8f,.52f*sway);
                for(int i=0;i<4;i++)
                {
                    vegetation.Add(v+i);
                    vegetation.Add(v+(i+1)%4);
                    vegetation.Add(v+4);
                }
            }

            private void Bloom(Vector3 head,float size,Color petals)
            {
                float angle=R(0,6);
                for(int i=0;i<5;i++)
                {
                    var dir=Radial(angle+i*1.257f);
                    var point=head+size*(dir+Up*(.48f+.28f*dir.x));
                    Frond(head,point,Vector3.Cross(dir,Up)*size*.46f,petals,Color.Lerp(petals,Tint(0xFFF9A2),.57f),.5f);
                }
                Frond(head,head+Up*size*1.33f,Vector3.right*(.31f*size),Tint(0xFFAA22),Color.white,.44f);
            }

            private void Fern(Vector3 root,float size,Color hue)
            {
                float angle=R(0,6);
                for(int k=0;k<8;k++)
                {
                    var d=Radial(angle+k*2.4f);
                    float h=R(.20f,1.15f);
                    var end=root+size*(d*(1.22f-h*.64f)+Up*h);
                    Frond(root,end,Vector3.Cross(d,Up)*size*.21f,hue*.41f,Color.Lerp(hue,tip,.45f)*1.44f);
                }
            }

            private void Trail(Vector3 start,float length,float angle,Color green,bool flowers)
            {
                // A suspended braid, distinct from the two load-bearing tethers.
                Vector3 d=Radial(angle), edge=Vector3.Cross(d,Up);
                int pieces=Clamp(CeilToInt(length/.25f),4,17);
                var p=start;
                for(int j=1;j<=pieces;j++)
                {
                    float t=j/(float)pieces;
                    var q=start+d*(.42f*(1-Exp(-7*t)))+edge*(.125f*Sin(t*7))-Up*length*t;
                    Tube(p,q,.045f*(1.12f-.8f*t),.04f*(1.12f-.92f*t),green*.72f);
                    float width=.38f*(1.1f-.62f*t);
                    var reach=edge*(j%2==0?1:-1);
                    Frond(p,p+(reach+d*.39f-Up*1.36f)*width,(d*.53f+reach*.44f)*width,green*.59f,green*1.61f,.66f);
                    if (flowers && j%4==0)
                        Frond(q,q+(.26f*reach-.31f*Up),Vector3.Cross(Up,reach)*.128f,flower,Tint(0xFFF4A1));
                    p=q;
                }
            }

            private void Branch(Vector3 p,Vector3 elbow,Vector3 end,float w,float last)
            {
                var prev=p;
                for (int j=1;j<=5;j++)
                {
                    float t=j*.2f;
                    Vector3 q=Vector3.Lerp(Vector3.Lerp(p,elbow,t),Vector3.Lerp(elbow,end,t),t);
                    Tube(prev,q,Lerp(w,last,t-.2f)*1.12f,Lerp(w,last,t),Bark*Lerp(.62f,1.14f,t));
                    prev=q;
                }
            }

            // Offset sprays of individual leaves preserve the sky between branches.
            private void Spray(Vector3 p,float width,Color hue)
            {
                float a=R(0,6);
                for(int j=0;j<10;j++)
                {
                    var d=Radial(a+j*2.4f);
                    var edge=Vector3.Cross(d,Up);
                    float reach=R(.45f,.97f)*width;
                    var basePoint=p+Up*R(-.12f,.16f)*width;
                    var tipPoint=basePoint+d*reach+Up*(width-reach);
                    var c=Color.Lerp(hue,tip,R(.04f,.6f));
                    Frond(p,tipPoint,edge*(.34f*width),hue*.56f,c*1.14f,.37f);
                    for(int i=-1;i<=1;i++)
                    {
                        var bud=Vector3.Lerp(p,tipPoint,.63f);
                        var end=tipPoint+width*(edge*.19f*i+d*.28f+Up*R(-.14f,.31f));
                        Frond(bud,end,(edge-Up*.35f*i)*R(.13f,.24f)*width,c*.78f,c*R(1.09f,1.52f),.92f);
                    }
                }
            }

            private void Broadleaf(Vector3 p,float size)
            {
                // Three groups of tiered branches sweep away from the split trunk.
                Vector3 wind=Radial(phase);
                var fork=p+(Up*.37f+wind*.064f)*size;
                Branch(p-Up*.17f,p+(Up*.15f-wind*.14f)*size,fork,.091f*size,.047f*size);
                for(int i=0;i<3;i++)
                {
                    var d=Radial(phase+i*2.4f);
                    var joint=fork+(d*.165f+Up*(.32f-.108f*i)+wind*.083f)*size;
                    Branch(fork-Up*.09f*size,fork+(d*.084f+Up*.04f)*size,joint,.049f*size,.019f*size);
                    for(int j=0;j<4;j++)
                    {
                        var ray=Radial(phase+2.4f*i+1.57f*j);
                        var end=joint+(ray*.173f+Up*R(.039f,.257f)+wind*.088f)*size;
                        Branch(joint-Vector3.up*.034f*size,joint+ray*.15f*size,end,.021f*size,.007f*size);
                        var hue=Color.Lerp(leaf,tip,R(0,.35f));
                        Spray(end,R(.16f,.255f)*size,hue);
                        var next=Vector3.Lerp(joint,end,.85f)+Up*.07f*size+ray*.055f*size;
                        Spray(next,.148f*size,hue*1.07f);
                        if((j+i)%3==0)
                        {
                            Trail(end,R(.85f,1.82f),phase+i*.69f,hue,true);
                            Bloom(end+ray*size*.14f,.185f,flower);
                        }
                    }
                }
            }

            private void Palm(Vector3 p,float height,float a)
            {
                var d=Radial(a);
                var crown=p+(Up+d*.185f)*height;
                Branch(p-Up*.09f,p+height*(Up*.45f-d*.18f),crown,height*.058f,height*.031f);
                for(int i=0;i<12;i++)
                {
                    Vector3 dir=Radial(a+2.4f*i),left=Vector3.Cross(dir,Up);
                    float length=height*R(.34f,.62f);
                    float droop=i<5?.31f:.035f;
                    var prev=crown;
                    for(int j=1;j<=8;j++)
                    {
                        float t=j/8f;
                        var q=crown+(dir*t+Up*(.84f*t-(.74f+droop)*t*t))*length;
                        Tube(prev,q,.043f,.029f,fern);
                        for(int sign=-1;sign<=1;sign+=2)
                        {
                            var spread=left*sign*(.09f+.12f*Sin(t*PI))+dir*.175f-Up*(.06f+t*.14f);
                            Frond(prev,q+spread*length,dir*length*.077f,leaf*.68f,Color.Lerp(leaf,tip,R(.25f,.76f)));
                        }
                        prev=q;
                    }
                }
            }

            private void CrystalGrove(Vector3 p,float size)
            {
                for(int i=0;i<10;i++)
                {
                    var d=Radial(phase+i*2.4f);
                    var basePoint=p+d*size*(.036f*i)-Up*.18f;
                    var end=basePoint+Up*(1.16f-.075f*i)*size+d*R(.21f,.31f)*size;
                    Crag(basePoint,end,R(.081f,.157f)*size,Color.Lerp(leaf,tip,R(0,.53f)),true);
                    if (i%2==0) Spray(Vector3.Lerp(basePoint,end,.26f),.28f*size,leaf);
                }
            }

            public Mesh AttachMoonlet(Transform parent, Material material)
            {
                Grow(3.1f);
                faces.AddRange(vegetation);
                return Attach("Moon crystal garden", parent, material, false, out _);
            }

            public void Grow(float r)
            {
                Bedrock(r);
                for(int j=0;j<8;j++)
                {
                    float angle=phase+j*.785f;
                    var shoulder=Surface(r,angle,R(.61f,.84f));
                    var h=R(.061f,.26f)*r;
                    Crag(shoulder+Up*h,shoulder-Up*.39f,R(.115f,.183f)*r,rock*R(.76f,1.44f));
                    Fern(shoulder-Radial(angle)*.42f,r*.22f,fern);
                    Branch(Surface(r,angle,0),Surface(r,angle,.51f)+Up*.25f,shoulder-Up*.18f,.155f,.032f);
                }
                // Vary the length and density of the hanging skirt around the full rim.
                for (int i=0;i<23;i++)
                {
                    var angle=phase+i*2*PI/23;
                    var start=Surface(r,angle,.995f);
                    var c=Color.Lerp(fern,grass,R(.05f,.67f));
                    Fern(start,R(.124f,.197f)*r,c);
                    Trail(start,r*(.24f+.67f*Pow(R(0,1),2)),angle,c,i%2==0);
                }
                for(int j=0;j<66;j++)
                {
                    float angle=phase+2.4f*j;
                    var foot=Surface(r,angle,R(.31f,.955f));
                    Fern(foot,R(.235f,.51f),Color.Lerp(fern,grass,R(.09f,.64f)));
                    if(j%3!=0) continue;
                    var head=foot+Radial(angle)*.18f+Up*R(.53f,.78f);
                    Tube(foot,head,.036f,.021f,fern);
                    Bloom(head,R(.14f,.27f),j%2==0?flower:tip);
                }
                if(habitat==IslandFinishTheme.CoralShore)
                {
                    Palm(Surface(r,phase,.16f),r*1.31f,phase);
                    Palm(Surface(r,phase+PI,.38f),r*.78f,phase+1.9f);
                }
                else if(habitat==IslandFinishTheme.MoonCrystalGarden)
                {
                    CrystalGrove(Surface(r,phase,.12f),r*1.34f);
                    Broadleaf(Surface(r,phase+PI,.48f),r*.92f);
                }
                else
                {
                    Broadleaf(Surface(r,phase,.036f),r*1.54f);
                    Broadleaf(Surface(r,phase+PI,.52f),r*.73f);
                }
            }
        }
    }
}
