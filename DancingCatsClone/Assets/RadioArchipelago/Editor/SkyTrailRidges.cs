using UnityEditor.AssetImporters;
using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    public sealed partial class SkyTrailImporter
    {
        // A periodic, mipmapped wash gives the snow and moss fine variation
        // without relying on the autumn tint used by the earlier islands.
        partial void TerrainBrush(AssetImportContext ctx)
        {
            const int size=256;
            bool snow=island=="SnowChimes";
            var pixels=new Color32[size*size];
            var rng=new System.Random(snow?11841:8743);
            float Grain(float x,float y,float repeat)
            {
                float a=PerlinNoise(x*repeat+24,y*repeat+11);
                float b=PerlinNoise((x-1)*repeat+24,y*repeat+11);
                float c=PerlinNoise(x*repeat+24,(y-1)*repeat+11);
                float d=PerlinNoise((x-1)*repeat+24,(y-1)*repeat+11);
                return Lerp(Lerp(a,b,x),Lerp(c,d,x),y);
            }
            for (int i=0;i<pixels.Length;i++)
            {
                float x=(i%size)/(float)size,y=(i/size)/(float)size;
                float n=.46f*Grain(x,y,7)+.33f*Grain(x,y,28)+.21f*Grain(x,y,81);
                float spark=(float)rng.NextDouble();
                if (snow)
                {
                    float ripple=Grain(x+.045f*n,y+.042f*n,17);
                    pixels[i]=new Color(.25f+.42f*ripple+.33f*spark,
                        .65f*n+.35f*ripple,Grain(x,y,4),Pow(spark,10));
                }
                else
                {
                    byte t=(byte)Clamp(115+(n-.5f)*166+(spark>.993f?61:spark*14-7),0,255);
                    pixels[i]=new Color32(t,t,t,255);
                }
            }
            var brush=new Texture2D(size,size,TextureFormat.RGBA32,true,true) {
                name=island+" brush", wrapMode=TextureWrapMode.Repeat, filterMode=FilterMode.Trilinear };
            brush.SetPixels32(pixels);
            brush.Apply(true,false);
            ctx.AddObjectToAsset("GroundDetail",brush);
            terrain.material.BindMap("_DetailMap",brush);
            terrain.material.BindValue("_DetailScale",.129f);
            terrain.material.BindValue("_DetailStrength",.83f);
            terrain.material.BindValue("_Smoothness",snow?.28f:.07f);
            if (snow) grass.material.BindMap("_DetailMap",brush);
            foliage.material.BindMap("_DetailMap",brush);
            foliage.material.BindValue("_DetailScale",.234f);
            foliage.material.BindValue("_DetailStrength",.54f);
        }

        static float SkyWidth(float s,int side,bool snow)
        {
            float broad=PerlinNoise(1.5f*side+5,s*.026f+8);
            float edge=Sin(.125f*s+side*.86f)+.36f*Sin(.41f*s+side*.31f);
            return (snow?14.1f:13.6f)+5.4f*broad+edge*1.25f;
        }

        static float SkyRise(float s,float x,bool snow)
        {
            float edge=Abs(x), final=Ease(668,680,s);
            float moss=PerlinNoise(s*.173f+37,x*.244f+71);
            float bank=Ease(3.55f+final*2.15f,8.35f,edge);
            float dune=PerlinNoise(s*.066f+8,x*.157f+41);
            float drift=snow ? .49f*Ease(3.55f+final*2.15f,6.6f,edge)*dune : 0;
            return (moss-.5f)*(snow?.038f:.055f)*(1-final)+drift+bank*(.23f+moss*.75f)+
                Ease(8,18,edge)*(.55f+3.3f*dune)*(snow?1.27f:.83f);
        }

        Vector3 SkyGround(float s,float x)
        {
            var f=route.Evaluate(Clamp(s,0,length));
            return f.Position+f.Right*x+Up*SkyRise(s,x,island=="SnowChimes");
        }

        partial void Ridge(float start,float end,bool winter)
        {
            const int half=22, columns=2*half+1, ledges=12;
            for (float s=start;s<=end;s+=.5f)
            {
                var f=route.Evaluate(s);
                float left=SkyWidth(s,-1,winter),right=SkyWidth(s,1,winter);
                int first=terrain.vertices.Count;
                for (int i=-half;i<=half;i++)
                {
                    float x=Abs(i)<=14 ? .5f*i : Sign(i)*Lerp(7,i<0?left:right,(Abs(i)-14)/8f);
                    float high=SkyRise(s,x,winter);
                    var p=f.Position+f.Right*x+Up*high;
                    float lane=1-Ease(1.5f,6.7f,Abs(x+.53f*Sin(s*.37f)));
                    float wash=PerlinNoise(.21f*x+5,.11f*s+31);
                    float fleck=PerlinNoise(39+.65f*x,.78f*s);
                    float sun=.42f*lane+.59f*wash+.24f*fleck;
                    Color c = winter ? Color.Lerp(C(0x759ad3),C(0xe1f2fe),sun)
                        : Color.Lerp(C(0x073953),C(0x44b990),sun*.92f);
                    float lip=Ease(5,13,Abs(x));
                    c=Color.Lerp(c,winter ? C(0x9ab3e1): C(0x222954),lip*(.5f+.31f*Sin(s*.23f)));
                    int k=terrain.Vertex(p,c);
                    if (s>start && i>-half) terrain.Quad(k-columns-1,k-1,k,k-columns);
                }

                // Both walls share a keel. Alternating thin seams, caves and
                // hanging strata follow the direction of the ridge.
                int walls=cliffs.vertices.Count;
                for (int side=-1;side<=1;side+=2)
                {
                    var lip=terrain.vertices[first+(side>0?columns-1:0)];
                    for (int k=0;k<=ledges;k++)
                    {
                        float t=k/(float)ledges;
                        float strata=Sin(s*.49f+side+2.6f*t)+.64f*Sin(s*.82f+side*2);
                        float face=(1-.93f*t*t)*(.95f+.042f*Cos(13*t)+.048f*strata);
                        if (k==3 || k==7) face*=.91f;
                        if (k==0) face=1;
                        if (k==ledges) face=0;
                        var p=f.Position+f.Right*((side<0?-left:right)*face);
                        p.y=Lerp(lip.y,f.Position.y-34+4.4f*Sin(s*.12f),t)+1.2f*Sin(PI*t)*strata;
                        var c=Color.Lerp(C(0x17203d),C(winter?0x9abad8:0x536889),(1-t)*(.7f+.18f*strata));
                        if (k<2) c=Color.Lerp(c,winter?C(0xe1f6ff):C(0x19836c),1-.67f*k);
                        int n=cliffs.Vertex(p,c);
                        if (s==start || k==0) continue;
                        const int stride=2*(ledges+1);
                        if (side>0) cliffs.Quad(n-stride-1,n-1,n,n-stride);
                        else cliffs.Quad(n-stride-1,n-stride,n,n-1);
                    }
                }
                if (s==0 || s==length)
                {
                    int cap=cliffs.Vertex(f.Position-Up*16+f.Tangent*(s==0?-9:9),C(0x2a3050));
                    for (int i=0;i<columns;i++)
                    {
                        int n=cliffs.Vertex(terrain.vertices[first+i],C(winter?0xc2dbfd:0x248278));
                        if (i>0) cliffs.Tri(cap,n-1,n);
                    }
                    for (int j=0;j<2;j++)
                    {
                        int k=walls+(ledges+1)*j;
                        for (int i=1;i<=ledges;i++) cliffs.Tri(cap,k+i-1,k+i);
                    }
                }
            }

            for (int side=-1;side<=1;side+=2)
                for (float s=start+R(2,7);s<end;s+=R(7,14))
                {
                    float presence=.5f+.5f*Sin(s*.044f+side*1.85f);
                    if (presence<.27f || s>676) continue;
                    float scale=winter ? R(11,21) : R(5,11);
                    SkyCrag(s,side,scale*presence,R(4.5f,7.2f),winter);
                    SkyCrag(s+4,side,scale*.46f*presence,R(3,5),winter);
                }
        }

        // Oblique ridgelines anchored into a broad base. Each blade has its
        // own slant and snowline. There is no flat cap or straight cylinder.
        void SkyCrag(float s,int side,float rise,float radius,bool winter)
        {
            int sides=winter ? 16 : 12;
            float phase=R(0,Tau), lean=R(-.97f,.97f);
            float lip=SkyWidth(s,side,winter);
            float across=Lerp(7.26f,lip,.60f);
            const int rows=9;
            for (int i=0;i<rows;i++)
            {
                float t=i/(float)rows;
                int ring=cliffs.vertices.Count;
                for (int j=0;j<sides;j++)
                {
                    float a=Tau*j/sides+phase;
                    float crease=.63f*Sin(3*a+.76f*t)+.31f*Sin(7*a+phase);
                    float span=(1-t*t)*(1-.38f*t);
                    float amplitude=radius*(1+.22f*crease)*span*(i==4?.77f:1);
                    float z=s+radius*lean*t+1.75f*amplitude*Sin(a);
                    float x=side*Lerp(7.26f,lip,Clamp01(.60f+.38f*Cos(a)*(amplitude/radius)));
                    float ridge=t+.13f*crease*Sin(PI*t)+.18f*Cos(a+phase)*Sin(PI*t);
                    var point=SkyGround(z,x)+Up*(-2.6f+(rise+2.6f)*ridge);
                    float value=t*.64f+.31f*crease+.2f;
                    var c=Color.Lerp(C(winter?0x303464:0x1e204d),C(winter?0x90bce0:0x527399),value);
                    float snowLine=.54f+crease*.17f+.07f*Sin(a*3+phase);
                    var peak=winter?C(0xe6faff):C(0x26a791);
                    c=Color.Lerp(c,peak,Ease(snowLine-.05f,snowLine+.09f,t));
                    if (i==4) c*=.77f;
                    int n=cliffs.Vertex(point,c);
                    if (i==0) continue;
                    int next=ring+(j+1)%sides;
                    if (side>0) cliffs.Quad(n-sides,n,next,next-sides);
                    else cliffs.Quad(n-sides,next-sides,next,n);
                }
            }
            var apex=SkyGround(s+radius*lean,side*across)+Up*rise;
            int cap=cliffs.Vertex(apex,C(winter?0xf3ffff:0x6ab7a4));
            for (int j=0;j<sides;j++)
            {
                int next=(j+1)%sides;
                if (side>0) cliffs.Tri(cap,cap-sides+next,cap-sides+j);
                else cliffs.Tri(cap,cap-sides+j,cap-sides+next);
            }
        }

        // Shared detail primitives in world space. Keep the hard edge between
        // the side wall and a roof, bell lip or drum of a tower.
        static void SkyTier(Batch b, Vector3 bottom, Vector3 top, float r0, float r1, Color low, Color high,
            int count=24)
        {
            var axis=(top-bottom).normalized;
            var x=Vector3.Cross(axis,Abs(axis.z)>.92f?Vector3.right:Vector3.forward).normalized;
            var z=Vector3.Cross(x,axis);
            int first=b.vertices.Count;
            for(int j=0;j<count;j++)
            {
                float a=Tau*j/count;
                var dir=x*Cos(a)+z*Sin(a);
                int k=b.Vertex(bottom+dir*r0,low);
                b.Vertex(top+dir*r1,high);
                int next=first+2*((j+1)%count);
                b.Quad(k,k+1,next+1,next);
            }
        }

        static void SkyBox(Batch b,Vector3 centre,Vector3 u,Vector3 v,Vector3 w,Color tint)
        {
            // Basis vectors are half extents. Independent face normals preserve
            // the carved edges of the woodwork and stone surrounds.
            void Face(Vector3 d,Vector3 a,Vector3 h,float tone)
            {
                var p=centre+d;
                int k=b.Vertex(p-a-h,tint*tone);
                b.Vertex(p+a-h,tint*tone);
                b.Vertex(p+a+h,tint*(tone*1.09f));
                b.Vertex(p-a+h,tint*(tone*1.09f));
                b.Quad(k,k+1,k+2,k+3);
            }
            Face(w,u,v,1); Face(-w,-u,v,.88f);
            Face(u,v,w,.94f); Face(-u,-v,w,.84f);
            Face(v,w,u,1.14f); Face(-v,-w,u,.65f);
        }

        // Type, radius and phase travel with each quad. Animation uses the
        // shared island clock, with no per-sprite transforms or updates.
        void SkySpark(Vector3 p,float type,float radius,float phase)
        {
            var payload=new Color(type,Clamp01(radius/4),Repeat(phase,1),1);
            int n=fx.Vertex(p+new Vector3(-.02f,-.02f,0),payload,-1,-1);
            fx.Vertex(p+new Vector3(-.02f,.02f,0),payload,-1,1);
            fx.Vertex(p+new Vector3(.02f,.02f,0),payload,1,1);
            fx.Vertex(p+new Vector3(.02f,-.02f,0),payload,1,-1);
            fx.Quad(n,n+1,n+2,n+3);
        }
    }
}
