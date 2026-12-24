using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Mathf;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    // Bake the stage as a single draw: surveyed top, reduced landmark geometry and a
    // continuous, newly fractured underside. The real level is never loaded for rotation.
    internal sealed class MenuIslandModel
    {
        public byte[] map;
        public Mesh mesh;
        const int Resolution=1024, Sectors=96;
        const float Step=2*PI/Sectors;
        private readonly string name;
        private bool SkyTrail => name is "StarGrove" or "SnowChimes" or "SunHarbor" or "CloudRegatta";
        private readonly Bounds source;
        private readonly Vector3 scale;
        private readonly List<Vector3> points=new();
        private readonly List<Color32> colors=new();
        private readonly List<Vector2> uv=new();
        private readonly List<int> triangles=new();
        private readonly float[] radius=new float[Sectors], rim=new float[Sectors];
        private readonly float seed;
        private Color32[] pixels;
        private Color[] depth;
        private readonly float low;
        private static readonly Vector2 Untextured=new Vector2(-1,-1);

        private MenuIslandModel(string island, Bounds bounds)
        {
            name=island;
            source=bounds;
            (float x,float z,float y,float baseY,float offset)=name switch
            {
                "CoralOasis" => (.909f,.74f,.0086f,6f,17f),
                "MoonResonance" => (.874f,.83f,.0082f,6f,39f),
                "AmberWinds" => (.893f,.78f,.0083f,7f,53f),
                "Firebloom" => (.71f,.917f,.0052f,14f,71f),
                "SingingCliffs" => (.748f,.927f,.0033f,21f,88f),
                "DrumValley" => (.782f,.93f,.0073f,7f,107f),
                "StarGrove" => (.805f,.912f,.0069f,8f,123f),
                "SnowChimes" => (.81f,.906f,.0073f,8f,148f),
                "SunHarbor" => (.837f,.914f,.0074f,7f,172f),
                "CloudRegatta" => (.824f,.920f,.0063f,7f,192f),
                _ => (.90f,.793f,.0128f,4f,11f)
            };
            scale=new Vector3(x,y,z);
            seed=offset;
            low=baseY;
        }

        public static MenuIslandModel Build(string name, GameObject root, Camera camera, Bounds source)
        {
            var m=new MenuIslandModel(name,source);
            var solids=new List<MeshRenderer>();
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled || renderer.sharedMaterial==null) continue;
                string material=renderer.sharedMaterial.name;
                if (material.Contains("Mist") || material.Contains("Spindrift") || material.Contains("spray") ||
                    material.Contains("Spray") || material.Contains("Waterfall") || material=="Drum_Fireflies" ||
                    m.SkyTrail && material.EndsWith("_Fireflies"))
                {
                    renderer.enabled=false;
                    continue;
                }
                if (material.Contains("Architecture") || material.EndsWith("_Wood") || material.EndsWith("_Crystal") ||
                    material.Contains("TreeLeaves") || material.Contains("TreeBark") || material.StartsWith("Palm fronds") ||
                    material is "Bloom_Light" or "Bloom_Radio" or "Bloom_Foliage" or "Drum_Foliage" ||
                    m.SkyTrail && (material.EndsWith("_Foliage") || material.EndsWith("_Metal") || material.EndsWith("_Light")))
                {
                    m.AddLandmark(renderer,material);
                    renderer.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
                }
                else solids.Add(renderer);
            }
            int details=m.triangles.Count/3;
            m.Measure(camera,solids);
            m.Surface();
            int rockStart=m.points.Count;
            MenuIslandRock.Build(name,angle=>m.radius[RoundToInt(angle/Step)%Sectors],
                angle=>m.rim[RoundToInt(angle/Step)%Sectors],m.points,m.colors,m.triangles);
            for (int i=rockStart;i<m.points.Count;i++) m.uv.Add(Untextured);
            m.Waterfalls(rockStart);
            m.mesh=new Mesh { name=name+"_Model", indexFormat=m.points.Count>65534 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.mesh.SetVertices(m.points);
            m.mesh.SetColors(m.colors);
            m.mesh.SetUVs(0,m.uv);
            m.mesh.SetTriangles(m.triangles,0);
            m.mesh.RecalculateNormals();
            m.mesh.RecalculateBounds();
            m.pixels=null; m.depth=null;
            Debug.Log($"MENU_VOLUME {name} {m.points.Count} vertices {m.triangles.Count/3} triangles, landmarks {details}, {m.mesh.bounds}");
            return m;
        }

        private void Measure(Camera camera,List<MeshRenderer> objects)
        {
            var active=RenderTexture.active;
            var height=new Material(Shader.Find("Hidden/RadioArchipelago/Menu elevation"));
            try
            {
                Capture(false);
                foreach(var renderer in objects)
                {
                    var materials=renderer.sharedMaterials;
                    for(int i=0;i<materials.Length;i++) materials[i]=height;
                    renderer.sharedMaterials=materials;
                }
                Capture(true);
            }
            finally
            {
                RenderTexture.active=active;
                Object.DestroyImmediate(height);
            }

            void Capture(bool measure)
            {
                var rt=RenderTexture.GetTemporary(Resolution,Resolution,24,
                    measure ? RenderTextureFormat.ARGBFloat : RenderTextureFormat.ARGB32,
                    measure ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
                var texture=new Texture2D(Resolution,Resolution,
                    measure ? TextureFormat.RGBAFloat : TextureFormat.RGBA32,false,measure);
                try
                {
                    var request=new UniversalRenderPipeline.SingleCameraRequest {destination=rt};
                    RenderPipeline.SubmitRenderRequest(camera,request);
                    RenderPipeline.SubmitRenderRequest(camera,request);
                    RenderTexture.active=rt;
                    texture.ReadPixels(new Rect(0,0,Resolution,Resolution),0,0,false);
                    if (measure) depth=texture.GetPixels();
                    else pixels=texture.GetPixels32();
                }
                finally
                {
                    RenderTexture.active=active;
                    RenderTexture.ReleaseTemporary(rt);
                    Object.DestroyImmediate(texture);
                }
            }
        }

        private Vector2 UV(float x,float z) => new Vector2(.5f+x/(2.08f*scale.x),.5f+z/(2.08f*scale.z));
        private int Pixel(float x,float z)
        {
            var p=UV(x,z);
            int i=FloorToInt(p.x*Resolution),j=FloorToInt(p.y*Resolution);
            return i<0 || j<0 || i>=Resolution || j>=Resolution ? -1 : i+Resolution*j;
        }
        private bool OnLand(int pixel) => pixel>=0 && depth[pixel].a>.75f && depth[pixel].r>.332f && pixels[pixel].a>80;
        private float Elevation(int pixel) => Clamp((160f*depth[pixel].r-64-low)*scale.y,-.072f,.32f);

        private void Surface()
        {
            // Fit a single shoreline to the major outcrops. Compress extreme radial
            // distances so a long valley stays legible when it turns end-on.
            var survey=new float[Sectors];
            for(int i=0;i<Sectors;i++)
            {
                float a=i*Step, x=Cos(a),z=Sin(a);
                float r=1/Sqrt(Pow(x/scale.x,2)+Pow(z/scale.z,2));
                float reach=.68f*r;
                for(float s=1.16f;s>.35f;s-=.008f)
                    if(OnLand(Pixel(s*x,s*z))) {reach=s;break;}
                survey[i]=Clamp(Max(r*.87f,reach),.635f,.961f);
            }
            for(int i=0;i<Sectors;i++)
            {
                radius[i]=Clamp(.44f*survey[i]+.28f*(survey[(i+95)%Sectors]+survey[(i+1)%Sectors])
                    +.021f*Sin(i*1.77f+seed)+.015f*Cos(i*2.7f),.65f,.967f);
            }
            // Small inner inlets and the spaces between satellite crags get their own
            // raised banks above the solid shell, instead of projecting empty sky.
            (int green,int rock)=name switch
            {
                "CoralOasis"=>(0xf1ad70,0xb65f42),
                "MoonResonance"=>(0xb896dc,0x806998),
                "AmberWinds"=>(0xf4bf5a,0x897053),
                "Firebloom"=>(0xa99547,0x744e49),
                "SingingCliffs"=>(0x55ad77,0x98a499),
                "DrumValley"=>(0x66bd4b,0x947258),
                "StarGrove"=>(0x268b6b,0x3f5069),
                "SnowChimes"=>(0xe4f6ff,0x9daed2),
                "SunHarbor"=>(0x82ba65,0xd4a569),
                "CloudRegatta"=>(0xc59dd1,0xc08696),
                _=>(0x85ae47,0x59636a)
            };
            Color Tint(int c)=>new Color((c>>16)/255f,((c>>8)&255)/255f,(c&255)/255f);
            var outline=new float[Resolution*Resolution];
            for(int j=0;j<Resolution;j++)
            for(int i=0;i<Resolution;i++)
            {
                int p=j*Resolution+i;
                var x=((i+.5f)/Resolution-.5f)*2.08f*scale.x;
                var z=((j+.5f)/Resolution-.5f)*2.08f*scale.z;
                float field=PerlinNoise(x*6+seed,z*6+seed);
                float grain=PerlinNoise(x*28+seed,z*28+5);
                float noise=PerlinNoise(x*118+7,z*118+seed);
                if (OnLand(p))
                {
                    outline[p]=Elevation(p);
                    var c=(Color)pixels[p];
                    c.a=1;
                    pixels[p]=c;
                }
                else
                {
                    float d=Sqrt(x*x+z*z);
                    float value=SmoothStep(0,1,field*.8f+grain*.32f);
                    var c=Color.Lerp(Tint(rock),Tint(green),value);
                    c*=.81f+grain*.21f+noise*.17f;
                    c.a=1;
                    pixels[p]=c;
                    outline[p]=-.074f+value*.06f+grain*.021f-.045f*d;
                }
            }
            var tex=new Texture2D(Resolution,Resolution,TextureFormat.RGBA32,false);
            tex.SetPixels32(pixels);
            map=tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            // Polar tessellation shares exactly the same 96 boundary positions as the rock.
            const int rings=56, sides=Sectors*2;
            int first=points.Count;
            for(int j=0;j<=rings;j++)
            for(int i=0;i<sides;i++)
            {
                float a=Step*(i*.5f);
                int k=i/2;
                float r=(i%2==0?radius[k]:(radius[k]+radius[(k+1)%Sectors])*.5f)*j/rings;
                float x=r*Cos(a),z=r*Sin(a);
                int p=Pixel(x,z);
                float y=p<0?-.048f:outline[p];
                if(p>6*Resolution && p<outline.Length-6*Resolution && p%Resolution>5 && p%Resolution<Resolution-5)
                {
                    float sum=0;
                    for(int z1=-5;z1<=5;z1+=5)
                    for(int x1=-5;x1<=5;x1+=5) sum+=outline[p+x1+z1*Resolution];
                    y=Lerp(y,sum/9,.72f);
                }
                if(j>=rings-2) y=Lerp(y,Clamp(y,-.065f,.052f),.5f*(j-rings+2));
                if (j==rings && i%2==0) rim[k]=y;
                int index=points.Count;
                points.Add(new Vector3(x,y,z));
                uv.Add(UV(x,z));
                colors.Add(new Color32(255,255,255,255));
                if(j==0) continue;
                int next=first+j*sides+(i+1)%sides;
                triangles.Add(index);triangles.Add(index-sides);triangles.Add(next);
                if (j==1) continue;
                triangles.Add(next);triangles.Add(index-sides);triangles.Add(next-sides);
            }
            // The one intermediate vertex must fall on the same straight edge as its two
            // neighbours; otherwise fissures appear while rotating against the sky.
            for(int i=1;i<sides;i+=2)
            {
                int j=first+rings*sides;
                points[j+i]=(points[j+i-1]+points[j+(i+1)%sides])*.5f;
            }
        }
        // Find an exposed shoulder without a buttress directly below the outlet.
        // The neighbourhood is evaluated on the baked model, including its outcrops.
        private int FindSpring(int preferred,int rockStart,int rockEnd)
        {
            int best=preferred;
            float cost=float.PositiveInfinity;
            for(int d=-8;d<=8;d++)
            {
                int k=(preferred+d+Sectors)%Sectors, prev=(k+Sectors-1)%Sectors, next=(k+1)%Sectors;
                float a=k*Step, x=Cos(a),z=Sin(a),r=radius[k];
                float crown=0, overhang=0;
                for(int i=0;i<rockEnd;i++)
                {
                    var p=points[i];
                    float offset=p.x*x+p.z*z-r;
                    if(offset<-.14f || Abs(p.z*x-p.x*z)>.071f) continue;
                    if(i<rockStart) crown=Max(crown,p.y-rim[k]);
                    else if(p.y>rim[k]-.48f) overhang=Max(overhang,offset);
                }
                float roughness=Abs(r-(radius[next]+radius[prev])*.5f)+Abs(rim[k]-rim[next])+Abs(rim[k]-rim[prev]);
                float score=3*overhang+crown+roughness*.65f+.006f*Abs(d)+.5f*Max(0,r-.896f);
                if(score<cost) {cost=score;best=k;}
            }
            return best;
        }

        private void Waterfalls(int rockStart)
        {
            int start = name switch { "CoralOasis"=>17,"MoonResonance"=>85,"AmberWinds"=>1,"Firebloom"=>40,
                "SingingCliffs"=>69,"DrumValley"=>54,"StarGrove"=>81,"SnowChimes"=>22,"SunHarbor"=>68,"CloudRegatta"=>36,_=>47 };
            Color stone = name switch
            {
                "CoralOasis"=>new Color32(204,124,80,255), "MoonResonance"=>new Color32(133,112,171,255),
                "AmberWinds"=>new Color32(163,132,88,255), "Firebloom"=>new Color32(138,97,102,255),
                "SingingCliffs"=>new Color32(147,154,149,255),
                "DrumValley"=>new Color32(156,126,99,255),
                "StarGrove"=>new Color32(74,101,129,255), "SnowChimes"=>new Color32(191,211,242,255),
                "SunHarbor"=>new Color32(222,181,125,255), "CloudRegatta"=>new Color32(203,149,163,255),
                _=>new Color32(126,139,145,255)
            };
            int rockEnd=points.Count;
            for(int fall=0;fall<3;fall++)
            {
                int sector=FindSpring((start+fall*32)%Sectors,rockStart,rockEnd);
                float a=sector*Step;
                var axis=new Vector3(Cos(a),0,Sin(a));
                var side=new Vector3(-Sin(a),0,Cos(a));
                float reach=radius[sector], h=rim[sector]+.013f;
                var lip=axis*reach+Vector3.up*h;
                float width=fall switch {0=>.045f,1=>.029f,_=>.036f};
                float drop=fall switch {0=>.46f,1=>.325f,_=>.39f};

                // Cut back stray facets at the lip. The same point may belong to several
                // flat-shaded faces; displace it identically to keep the stone closed.
                for(int i=rockStart;i<rockEnd;i++)
                {
                    Vector3 q=points[i]-lip;
                    float across=Abs(Vector3.Dot(q,side));
                    float excess=Vector3.Dot(q,axis)+.004f;
                    if(excess>0 && across<.19f)
                        points[i]-=axis*(excess*SmoothStep(1,0,InverseLerp(.08f,.19f,across)));
                }
                void Quad(int k,int pitch)
                {
                    triangles.Add(k-pitch-1);triangles.Add(k-1);triangles.Add(k);
                    triangles.Add(k-pitch-1);triangles.Add(k);triangles.Add(k-pitch);
                }

                // A flattened stone bed extends into the rim, flanked by two natural
                // cheeks that frame the pool. The back stone is the head of the spring.
                void Boulder(float lateral,float back,float halfWidth,float radiusZ,float rise,float scaleY)
                {
                    const int sides=9;
                    for(int ring=0;ring<=3;ring++)
                    for(int i=0;i<=sides;i++)
                    {
                        float angle=(i%sides)*2*PI/sides;
                        float noise=.92f+.08f*Sin(3*angle+a+lateral*65);
                        float r=ring switch {0=>.45f,1=>1,2=>.86f,_=>0};
                        float y=ring switch {0=>-scaleY,1=>-.042f,2=>rise-.01f*noise,_=>rise};
                        var p=lip+side*(lateral+Cos(angle)*halfWidth*r*noise)
                            +axis*(Sin(angle)*radiusZ*r*noise-back)+Vector3.up*y;
                        int k=points.Count;
                        points.Add(p);
                        Color tint=stone*(noise*(.67f+.21f*ring)); tint.a=1;
                        colors.Add(tint);
                        uv.Add(Untextured);
                        if(i==0 || ring==0) continue;
                        if(ring<3) Quad(k,sides+1);
                        else {triangles.Add(k-sides-2);triangles.Add(k);triangles.Add(k-sides-1);}
                    }
                }
                Boulder(0,.086f,width+.056f,.083f,-.008f,.19f);
                Boulder(-width-.037f,.054f,.041f,.058f,.035f,.12f);
                Boulder(width+.032f,.066f,.046f,.068f,.047f,.155f);
                Boulder(-.012f,.149f,.083f,.043f,.044f,.15f);

                // The pool and falling curtain are a continuous strip sharing a row
                // on the rim. Only the pool has horizontal travel; all falling threads
                // stay directly beneath the point where they leave the stone bed.
                const int columns=12;
                for(int row=-8;row<=18;row++)
                for(int j=0;j<=columns;j++)
                {
                    float t=row<0 ? row/8f : row/18f, u=j*2f/columns-1;
                    float spread=t<0 ? 1-.40f*Sin(t*PI) : 1-.20f*t;
                    float depth=.005f+.003f*Cos(u*7+a)+Min(0,t)*.152f;
                    float y= t<0 ? -.006f*t : -t*drop*(1+.066f*Sin(u*13+a)-.082f*u*u);
                    int k=points.Count;
                    points.Add(lip+axis*depth+side*(u*width*spread)+Vector3.up*y);
                    colors.Add(new Color32(255,255,255,255));
                    uv.Add(new Vector2(-3+u,t));
                    if(j>0 && row>-8) Quad(k,columns+1);
                }
            }
        }

        // Keep the 3D silhouettes of the actual houses, mill blades, crystals, trees
        // and radios. Merge vertices indistinguishable at menu resolution.
        private void AddLandmark(MeshRenderer r,string material)
        {
            if (!r.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null) return;
            using var data = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh);
            var src=data[0];
            using var vertices=new NativeArray<Vector3>(src.vertexCount,Allocator.TempJob);
            using var tint=new NativeArray<Color>(src.vertexCount,Allocator.TempJob);
            src.GetVertices(vertices);
            bool painted=src.HasVertexAttribute(VertexAttribute.Color);
            if(painted) src.GetColors(tint);
            var toWorld=filter.transform.localToWorldMatrix;
            bool canopy=material.Contains("Leaves") || material.Contains("fronds") || material is "Bloom_Foliage" or "Drum_Foliage" ||
                SkyTrail && material.EndsWith("_Foliage");
            bool wood=material.Contains("TreeBark") || material=="Drum_Wood" || SkyTrail && material.EndsWith("_Wood");
            float units=canopy ? 46 : wood ? 88 : name=="EmeraldAbyss" ? 120 : 216;
            var merged=new Dictionary<Vector3Int,int>();
            var remap=new int[src.vertexCount];
            for(int i=0;i<vertices.Length;i++)
            {
                var world=toWorld.MultiplyPoint3x4(vertices[i]);
                var q=new Vector3((world.x-source.center.x)/source.extents.x*scale.x,
                    (world.y-low)*scale.y,(world.z-source.center.z)/source.extents.z*scale.z);
                if (q.y<-.10f || q.x*q.x+q.z*q.z>.939f)
                {
                    remap[i]=-1; continue;
                }
                var key=Vector3Int.RoundToInt(q*units);
                if (!merged.TryGetValue(key,out var index))
                {
                    index=points.Count;
                    merged.Add(key,index);
                    points.Add(q);
                    var c=painted ? tint[i].gamma : new Color(.86f,.69f,.5f);
                    c.a=1;
                    colors.Add(c);
                    uv.Add(Untextured);
                }
                remap[i]=index;
            }
            for(int sub=0;sub<src.subMeshCount;sub++)
            {
                var sm=src.GetSubMesh(sub);
                if(sm.topology!=MeshTopology.Triangles) continue;
                using var idx=new NativeArray<int>(sm.indexCount,Allocator.TempJob);
                src.GetIndices(idx,sub);
                for(int i=0;i<idx.Length;i+=3)
                {
                    int a=remap[idx[i]], b=remap[idx[i+1]], c=remap[idx[i+2]];
                    if (a<0 || b<0 || c<0 || a==b || b==c || c==a) continue;
                    triangles.Add(a); triangles.Add(b); triangles.Add(c);
                }
            }
        }
    }
}
