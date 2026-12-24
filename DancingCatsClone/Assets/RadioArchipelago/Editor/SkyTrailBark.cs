using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    // Baked during import, once per island rather than once per tree.
    // The calling importer owns and registers the returned material.
    internal static class SkyTrailBark
    {
        public static Material Create(AssetImportContext ctx,string materialName)
        {
            const string shader="Assets/RadioArchipelago/Art/SkyTrailSurface.shader";
            ctx.DependsOnSourceAsset("Assets/RadioArchipelago/Editor/SkyTrailBark.cs");
            const int w=256,h=512;
            var pixels=new Color32[w*h];
            var rng=new System.Random(35117);
            for (int j=0;j<h;j++)
            for (int i=0;i<w;i++)
            {
                float u=i/(float)w, v=j/(float)h;
                float coarse=Noise(u,v,6,6), fine=Noise(u,v,34,19);
                float bend=u+.073f*(coarse-.5f)+.018f*(fine-.5f);
                float curl=0;
                // Grain flows around the eyes of old branch scars. Wrapped
                // distances and integer cell counts preserve both repeat seams.
                for (int k=0;k<4;k++)
                {
                    float x=Repeat(u+.073f+k*.289f,1)-.5f;
                    float y=Repeat(v+.21f+k*.353f,1)-.5f;
                    float r=Sqrt(x*x*1.95f+y*y);
                    if (r>.108f) continue;
                    float mask=SmoothStep(1,0,r/.108f);
                    curl+=mask*(.34f*Cos(r*214)-.63f*SmoothStep(1,0,r/.027f));
                    bend-=x*mask*2.35f;
                }
                float ribbon=Noise(bend,v,24,7);
                float split=1-Abs(Noise(bend,v,31,9)*2-1);
                float fissure=Pow(split,8)*SmoothStep(0,1,InverseLerp(.16f,.67f,Noise(u,v,11,15)));
                float scales=Noise(bend,v,68,31);
                float lichen=SmoothStep(0,1,InverseLerp(.55f,.81f,.6f*Noise(u,v,7,12)+.4f*fine));
                float grain=(float)rng.NextDouble()-.5f;
                float height=.46f*ribbon+.22f*scales+.22f*coarse+.10f*fine-.32f*fissure+.37f*curl;
                pixels[j*w+i]=new Color(height+grain*.14f,height,lichen,.72f*scales+.26f*fine+grain*.11f);
            }
            var detail=new Texture2D(w,h,TextureFormat.RGBA32,true,true) {
                name=materialName+" grain", wrapMode=TextureWrapMode.Repeat, filterMode=FilterMode.Trilinear };
            detail.SetPixels32(pixels);
            // The import worker must serialize the pixel data into the asset.
            // Discarding it here leaves the material with an empty texture slot.
            detail.Apply(true,false);
            ctx.AddObjectToAsset(materialName+"Grain",detail);
            var result=new Material(IslandMaterialBindings.RequireShader(ctx,shader)) { name=materialName };
            result.BindMap("_DetailMap",detail);
            result.BindValue("_SurfaceKind",0);
            result.BindValue("_Smoothness",.12f);
            return result;
        }

        static float Noise(float x,float y,int sx,int sy)
        {
            x=Repeat(x,1)*sx;
            y=Repeat(y,1)*sy;
            int ix=FloorToInt(x), iy=FloorToInt(y);
            float a=SmoothStep(0,1,x-ix),b=SmoothStep(0,1,y-iy);
            float At(int i,int j)
            {
                uint h=unchecked((uint)(i%sx)*0x7f4a7c15u+(uint)(j%sy)*0x9e3779b9u+0x25173bu);
                h=unchecked((h^(h>>16))*0x85ebca6bu);
                h=unchecked((h^(h>>13))*0xc2b2ae35u);
                return ((h^(h>>16))>>8)*(1f/16777216);
            }
            return Lerp(Lerp(At(ix,iy),At(ix+1,iy),a),Lerp(At(ix,iy+1),At(ix+1,iy+1),a),b);
        }
    }
}
