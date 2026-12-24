using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    // Four periodic height fields share a single mip chain on each island.
    // Only the importer generates the grain. The player samples one atlas.
    static class IslandJoinery
    {
        const int Size=512;
        const string ShaderPath="Assets/RadioArchipelago/Art/IslandJoinery.shader";

        internal static void Apply(AssetImportContext context,Material work,Material timber,Material rock,
            bool drum)
        {
            context.DependsOnSourceAsset("Assets/RadioArchipelago/Editor/IslandJoinery.cs");
            var shader=IslandMaterialBindings.RequireShader(context,ShaderPath);
            var texture=Bake();
            context.AddObjectToAsset("Painted island materials",texture);
            void Finish(Material surface,float finish)
            {
                surface.shader=shader;
                surface.BindMap("_Grain",texture);
                surface.BindValue("_Craft",finish);
                surface.BindValue("_Cull",0);
            }
            Finish(work,drum ? 1 : 0);
            Finish(timber,2);
            // The valley already has a moss and weathering shader on its stone.
            if(!drum) Finish(rock,3);
        }

        static float Smooth(float x)=>x*x*(3-2*x);
        static float Grain(int x,int y)
        {
            uint h=unchecked((uint)x*15485863u+(uint)y*32452843u+13827u);
            h=unchecked((h^(h>>16))*2246822519u);
            return ((h^(h>>13))&65535u)*(1f/65535);
        }
        static float Field(float u,float v,int w,int h)
        {
            float x=u*w, y=v*h;
            int i=FloorToInt(x), j=FloorToInt(y);
            float a=Smooth(x-i),b=Smooth(y-j);
            int i0=(i%w+w)%w, i1=(i0+1)%w, j0=(j%h+h)%h, j1=(j0+1)%h;
            return Lerp(Lerp(Grain(i0,j0),Grain(i1,j0),a),Lerp(Grain(i0,j1),Grain(i1,j1),a),b);
        }

        static Texture2D Bake()
        {
            var texture=new Texture2D(Size,Size,TextureFormat.RGBA32,true,true)
                {name="Waxed timber, plaster, limestone and clay",wrapMode=TextureWrapMode.Repeat,anisoLevel=3};
            var pixels=new Color32[Size*Size];
            for(int j=0;j<Size;j++)
            for(int i=0;i<Size;i++)
            {
                float x=i/(float)Size,y=j/(float)Size;
                float haze=Field(x,y,5,6)-.5f, grains=Field(x,y,73,57)-.5f;
                float grit=Grain(i,j)-.5f;
                float cloud=Field(x,y,17,19)-.5f;
                // Deflect growth rings round the long side of each elliptical knot.
                float knotX=Repeat(3*x,1)-.5f;
                float knotY=Repeat(2*y+Grain((int)(3*x),91),1)-.5f;
                float knot=Exp(-87*knotX*knotX-209*knotY*knotY);
                float grain=x+.038f*haze+.008f*cloud-.027f*knot*Sign(knotX);
                float ring=Cos(2*PI*(grain*29+.63f*Field(x,y,12,3)));
                float fibers=Field(grain,y,134,7)-.5f;
                float timber=.52f+.28f*fibers+.10f*ring-.26f*knot+.12f*grit
                    -.17f*Pow(Max(0,ring),9)+.14f*haze;
                float plaster=.51f+.22f*haze+.11f*cloud+.10f*grains+.085f*grit;
                float sediment=2*PI*(y*9+.58f*haze+.36f*cloud+.088f*grains);
                float stone=plaster+.115f*Sin(sediment)-.21f*Pow(Max(0,Cos(sediment)),12)
                    +.047f*Sin(3*sediment+.58f);
                // A pantile has a glazed raised roll, a hollow pan and a dark overlap.
                float tileX=Repeat(8*x,1), tileY=Repeat(5*y+.052f*Cos(16*PI*x),1);
                float roll=Pow(Max(0,Cos(tileX*2*PI)),.53f);
                float tile=.42f+.28f*roll+.12f*Sin(tileX*2*PI)-.14f*Cos(tileY*PI)
                    +.075f*grains+.087f*cloud+.065f*grit-.23f*(1-Smooth(Clamp01(tileY*13)));
                pixels[j*Size+i]=new Color(timber,plaster,stone,tile);
            }
            texture.SetPixels32(pixels);
            texture.Apply(true,false);
            return texture;
        }
    }
}
