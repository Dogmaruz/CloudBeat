using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    // Asset preparation only. UI loads already cut, mipmapped sprites.
    public static class CloudMenuArt
    {
        const string Input="../Docs/Design/RadioArchipelago/CloudBeatArt20261216/";
        const string Output="Assets/Resources/CloudBeat/";

        [MenuItem("Radio Archipelago/Cloud Beat/Import menu artwork")]
        public static void Build()
        {
            Directory.CreateDirectory(Output);
            void Cut(string file,string id,int size,int x=0,int y=0,int w=0,int h=0)
            {
                var src=new Texture2D(2,2);
                try
                {
                    if(!src.LoadImage(File.ReadAllBytes(Input+file+".png"))) throw new IOException(file);
                    if(w==0){w=src.width;h=src.height;}
                    if(x<0||y<0||x+w>src.width||y+h>src.height) throw new InvalidDataException(id);
                    var data=src.GetPixels(x,src.height-y-h,w,h);
                    for(int i=0;i<data.Length;i++)
                    {
                        if(data[i].a<.031f) data[i].a=0;
                        if(data[i].a>.985f) data[i].a=1;
                    }
                    Export(id,size,w,h,data);
                }
                finally{Object.DestroyImmediate(src);}
            }
            Cut("Sky","Sky",1024);
            Cut("Clouds","Clouds",1024);
            Cut("LogoRU","LogoRU",1024);
            Cut("LogoEN","LogoEN",1024);
            Cut("StageAlt","Stage",768,102,94,1773,604);
            Cut("CTA","Play",1024,30,137,2111,522);
            Cut("Controls","Left",192,100,63,448,527);
            Cut("Controls","Right",192,704,64,444,526);
            Cut("Controls","Record",192,65,671,530,533);
            Cut("Controls","Triangle",192,690,707,403,469);
            Cut("Icons2x2","Home",256,36,57,557,498);
            Cut("Icons2x2","Map",256,645,74,584,464);
            Cut("Icons2x2","Wardrobe",256,28,656,573,550);
            Cut("Icons2x2","Gear",192,662,669,549,536);
            Cut("Badges","Cup",512,23,85,581,502);
            Cut("Badges","Pause",192,744,95,391,464);
            Cut("Badges","Close",192,72,702,480,491);
            Cut("Badges","Note",256,680,691,514,514);
            foreach(string shape in new[]{"Mask","Gold","Ivory"})
            {
                const int n=256;
                var rgba=new Color[n*n];
                for(int y=0;y<n;y++)
                for(int x=0;x<n;x++)
                {
                    float v=(y+.5f)/n;
                    var point=new Vector2((x+.5f)/n-.5f,v-.5f);
                    float r=point.magnitude*2;
                    Color c=Color.white;
                    if(shape!="Mask")
                    {
                        bool gold=shape=="Gold";
                        c=Color.Lerp(gold?new Color32(239,120,14,255):new Color32(248,191,148,255),
                            gold?new Color32(255,230,82,255):new Color32(255,251,232,255),v);
                        if(r<.91f) c=gold?new Color32(255,221,92,255):new Color32(255,251,237,255);
                        if(r>.945f && r<.98f) c=Color.Lerp(c,Color.white,.93f);
                        if(r<.85f) c=new Color32(255,235,199,255);
                    }
                    c.a=Mathf.Clamp01((1-r)*85f);
                    rgba[y*n+x]=c;
                }
                Export(shape,n,n,n,rgba);
            }
        }

        static void Export(string id,int size,int w,int h,Color[] pixels)
        {
            string path=Output+id+".png";
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false);
            try {tex.SetPixels(pixels);tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());}
            finally {Object.DestroyImmediate(tex);}
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=TextureImporterType.Sprite;
            importer.spriteImportMode=SpriteImportMode.Single;
            importer.npotScale=TextureImporterNPOTScale.None;
            importer.maxTextureSize=Mathf.NextPowerOfTwo(size);
            importer.alphaIsTransparency=true;
            importer.filterMode=FilterMode.Trilinear;
            importer.wrapMode=TextureWrapMode.Clamp;
            importer.mipmapEnabled=true;
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.isReadable=false;
            importer.SaveAndReimport();
            if(!AssetDatabase.LoadAssetAtPath<Sprite>(path)) throw new InvalidDataException(path);
        }
    }
}
