using UnityEngine;
using UnityEngine.UI;

namespace RadioArchipelago.UI
{
    // The vines share one UI mesh. Their ends follow the moving shelves.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MenuIslandVines : MaskableGraphic
    {
        private Vector2 left, leftHigh, right, rightHigh;
        private float tension;
        internal void Drape(Vector2 l,Vector2 lh,Vector2 r,Vector2 rh,float phase,float alpha)
        {
            left=l; leftHigh=lh; right=r; rightHigh=rh;
            tension=Mathf.Sin(phase);
            canvasRenderer.SetAlpha(alpha);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Vector2 size=rectTransform.rect.size;
            Vector2 Point(Vector2 p)=>Vector2.Scale(size,p-new Vector2(.5f,.5f));
            var bark=new Color32(56,85,58,208);
            var olive=new Color32(117,138,69,219);
            var leaf=new Color32(101,148,69,231);
            void Span(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color32 tint)
            {
                int n=mesh.currentVertCount;
                mesh.AddVert(a,tint,Vector2.zero); mesh.AddVert(b,tint,Vector2.zero);
                mesh.AddVert(c,tint,Vector2.zero); mesh.AddVert(d,tint,Vector2.zero);
                mesh.AddTriangle(n,n+1,n+2); mesh.AddTriangle(n,n+2,n+3);
            }
            void Line(Vector2 start,Vector2 end,float sag,float thickness,bool leaves)
            {
                Vector2 a=Point(start),b=Point(end);
                Vector2 p=a, side=new Vector2(0,thickness);
                for (int j=1;j<=20;j++)
                {
                    float t=j*.05f;
                    Vector2 q=Vector2.Lerp(a,b,t)-Vector2.up*(4*t*(1-t)*sag);
                    var vector=(q-p).normalized;
                    var normal=new Vector2(-vector.y,vector.x)*thickness;
                    if(j==1) side=normal;
                    Span(p-side,p+side,q+normal,q-normal,leaves?bark:olive);
                    if(leaves && j%2==0 && j<18 && j>3)
                    {
                        Vector2 stem=(normal*((j%4==0)?-4:5)-Vector2.up*(thickness*4));
                        Vector2 mid=q+stem*.48f;
                        Span(q,mid+vector*2.15f*thickness,q+stem,mid-vector*1.35f*thickness,
                            j%4==0?leaf:olive);
                    }
                    side=normal; p=q;
                }
            }
            float unit=size.x/540f;
            Line(left,leftHigh,unit*(25+3*tension),.85f*unit,true);
            Line(left,leftHigh,unit*(34+2*tension),.46f*unit,false);
            Line(rightHigh,right,unit*(53-4*tension),1.03f*unit,true);
            Line(rightHigh,right,unit*(43-5*tension),.58f*unit,false);
        }
    }
}
