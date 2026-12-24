using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    public sealed partial class SkyTrailImporter
    {
        // One seamless eight-metre swatch, baked with the island. Packed channels
        // carry the stone value, height, mineral tint and rough meadow flecks.
        void BakeRegattaPaving()
        {
            context.DependsOnSourceAsset("Assets/RadioArchipelago/Editor/SkyTrailRegattaPaving.cs");
            const int size=1024, courses=10;
            var pixels=new Color32[size*size];
            var rng=new System.Random(89384);
            float Unit()=>(float)rng.NextDouble();
            byte Encode(float x)=>(byte)(255*Clamp01(x)+.5f);
            var count=new int[courses];
            var offset=new float[courses];
            var tone=new Vector2[courses,12];
            for(int i=0;i<courses;i++)
            {
                count[i]=rng.Next(7,11);
                offset[i]=Unit();
                for(int j=0;j<count[i];j++) tone[i,j]=new Vector2(Unit(),Unit());
            }

            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                float u=(x+.5f)/size, v=(y+.5f)/size;
                float a=u*Tau,b=v*Tau;
                float tide=Cos(a*2+1.14f*Sin(b)+.32f*Cos(3*a+2*b));
                float curl=Sin(4*a-3*b+1.16f*tide);
                float ripple=Cos(11*a+7*b+3.1f*curl);
                float tooth=Unit()-.5f;
                // Stagger the short cross joints between the sweeping courses.
                // All waves have an integral number of periods on both axes.
                float row=v*courses+.395f*tide+.084f*curl+.016f*ripple+.016f*tooth;
                int r=(FloorToInt(row)+courses)%courses;
                float cross=u*count[r]+offset[r]+.14f*Sin(3*b+tide)+.019f*ripple+.125f*curl-.017f*tooth;
                int j=(FloorToInt(cross)+count[r])%count[r];
                var dye=tone[r,j];
                float dx=Abs(cross-Round(cross)),dy=Abs(row-Round(row));
                float corner=Max(.065f-Abs(dx-dy),0);
                float gap=Min(dx,dy)-corner*corner*3.2f;
                float seam=1-Ease(.004f,.041f,gap);
                float lip=Ease(.01f,.048f,gap)*(1-Ease(.048f,.088f,gap));
                float wash=.49f+.25f*Sin(a-b*3+curl)+.18f*ripple;
                float strata=Sin(a*14+b*19+5*curl+4.8f*tide+.51f*ripple);
                float grain=Unit()-.5f;
                float ivory=Ease(.89f,.99f,strata)*wash;
                float pits=grain<-.485f?.084f:grain>.48f?-.073f:0;
                float dusk=(.157f+.116f*wash)*seam;
                float brightness=.484f+.12f*(dye.x-.5f)+.073f*(wash-.5f)+.087f*ivory+
                    .068f*grain+.018f*strata+.084f*lip-dusk-pits;
                float height=.58f+.072f*(dye.x-.5f)+.028f*grain+.018f*ivory+.039f*lip-
                    .39f*(1-Ease(.005f,.065f,gap));
                float colour=.5f+.41f*(dye.y-.5f)+.12f*curl+.14f*ivory-.26f*seam;
                float grassTone=.5f+.24f*grain+.14f*curl+.118f*ripple+.07f*strata;
                pixels[y*size+x]=new Color32(Encode(brightness),Encode(height),Encode(colour),Encode(grassTone));
            }
            // Soft brush dabs round the edge of the road, packed only in A.
            for(int i=0;i<5200;i++)
            {
                int x=rng.Next(size),y=rng.Next(size);
                float span=3+16*Unit(), width=1.6f+.13f*span;
                float heading=.78f*Sin(x*Tau*3/size)+.97f*Cos(y*Tau*4/size)+1.4f*(Unit()-.5f);
                float dx=Cos(heading),dy=Sin(heading);
                float value=i%3==0?.14f:.85f;
                int n=CeilToInt(span);
                for(int a=-n;a<=n;a++)
                for(int b=-n;b<=n;b++)
                {
                    float u=(dx*a-dy*b)/span,w=(dy*a+dx*b)/width;
                    float d=u*u+w*w;
                    if(d>=1)continue;
                    int at=((y+a+size)%size)*size+(x+b+size)%size;
                    pixels[at].a=Encode(Lerp(pixels[at].a/255f,value,1-Ease(.2f,1,d)));
                }
            }
            var detail=new Texture2D(size,size,TextureFormat.RGBA32,true,true) {
                name="Regatta wave-cut limestone",wrapMode=TextureWrapMode.Repeat,
                filterMode=FilterMode.Trilinear,anisoLevel=4
            };
            detail.SetPixels32(pixels);
            // Keep the pixels until the import worker serialises the subasset.
            detail.Apply(true,false);
            context.AddObjectToAsset("RegattaPaving",detail);
            terrain.material.BindMap("_DetailMap",detail);
            terrain.material.BindValue("_DetailScale",.125f);
            terrain.material.BindValue("_DetailStrength",.95f);
            terrain.material.BindValue("_Smoothness",.13f);
        }

        // Petals from the pink flowering trees gather in drifts in the verge.
        // Share the existing grass batch and leave every cloud crossing open.
        void RegattaPetals(float start,float end)
        {
            var rng=new System.Random(5530+(int)start);
            float Pick(float a,float b)=>Lerp(a,b,(float)rng.NextDouble());
            for(int side=-1;side<=1;side+=2)
            for(float s=start+Pick(.3f,1.31f);s<end;s+=Pick(.87f,2.1f))
            {
                float centre=Pick(2.42f,3.54f)+.22f*Sin(.64f*s+side);
                int number=rng.Next(3,10);
                for(int j=0;j<number;j++)
                {
                    float z=s+Pick(-.51f,.51f);
                    if(z<0 || z>=length || IslandRim(z)<.43f) continue;
                    float width=Ease(662,680,z)*2.87f;
                    float x=centre+width+Pick(-.34f,.45f);
                    if(x>RegattaWidth(z,side)-.48f) continue;
                    var f=route.Evaluate(z);
                    float a=Pick(-1.14f,1.26f);
                    var root=RegattaGround(f,z,x*side)+Up*.038f;
                    var stem=(f.SurfaceTangent*Cos(a)+f.Right*Sin(a))*Pick(.085f,.193f);
                    var wing=Vector3.Cross(Up,stem)*Pick(.21f,.36f);
                    Color hue=j%4==0 ? C(0xf98493) : j%4==1 ? C(0xf9dfaa) : C(0xffbbd9);
                    int n=grass.Vertex(root,hue*.72f);
                    grass.Vertex(root+stem*.59f-wing,hue*.96f);
                    grass.Vertex(root+stem*.51f+Up*.018f,hue*1.21f);
                    grass.Vertex(root+stem*.67f+wing,hue*.93f);
                    grass.Vertex(root+stem+Up*Pick(.02f,.06f),hue);
                    grass.Tri(n,n+1,n+2);
                    grass.Tri(n+2,n+3,n);
                    grass.Tri(n+1,n+4,n+2);
                    grass.Tri(n+2,n+4,n+3);
                }
            }
        }
    }
}
