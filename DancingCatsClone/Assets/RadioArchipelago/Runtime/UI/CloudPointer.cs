using UnityEngine;
using UnityEngine.UI;

namespace RadioArchipelago.UI
{
    // One small scalable illustration, rendered by the tutorial canvas.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CloudPointer : MaskableGraphic
    {
        public CloudPointer() { useLegacyMeshGeneration=false; }
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();
            var box=GetPixelAdjustedRect();
            float k=Mathf.Min(box.width/94,box.height/109);
            var root=box.center-new Vector2(47,54.5f)*k;
            void Capsule(Vector2 a,Vector2 b,float radius, Color32 shade)
            {
                int center=v.currentVertCount;
                v.AddVert(root+(a+b)*(.5f*k),shade,Vector2.zero);
                float start=Mathf.Atan2(b.y-a.y,b.x-a.x)+Mathf.PI*.5f;
                const int seg=12;
                for(int j=0;j<2;j++)for(int i=0;i<=seg;i++)
                {
                    float t=start+Mathf.PI*(j+i/(float)seg);
                    Vector2 dir=new Vector2(Mathf.Cos(t),Mathf.Sin(t));
                    v.AddVert(root+((j==0?a:b)+dir*radius)*k,shade,Vector2.zero);
                }
                for(int i=0;i<2*(seg+1);i++)v.AddTriangle(center,center+1+(i+1)%(2*(seg+1)),center+1+i);
            }
            for(int j=0;j<2;j++)
            {
                float extra=j==0?3.5f:0;
                Color32 shade=j==0 ? new Color32(30,57,96,255):new Color32(255,253,241,255);
                Capsule(new Vector2(53,31),new Vector2(53,43),25+extra,shade);
                Capsule(new Vector2(36,48),new Vector2(36,96),8+extra,shade);
                Capsule(new Vector2(51,42),new Vector2(51,66),8+extra,shade);
                Capsule(new Vector2(66,37),new Vector2(66,59),8+extra,shade);
                Capsule(new Vector2(78,31),new Vector2(78,49),7+extra,shade);
                Capsule(new Vector2(39,20),new Vector2(13,44),9+extra,shade);
            }
            Capsule(new Vector2(36,11),new Vector2(69,11),7,new Color32(40,181,173,255));
        }
    }
}
