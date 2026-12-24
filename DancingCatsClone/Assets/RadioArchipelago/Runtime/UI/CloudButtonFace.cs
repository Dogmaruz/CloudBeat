using UnityEngine;
using UnityEngine.UI;

namespace RadioArchipelago.UI
{
    // Geometry is in Canvas units. The end caps stay circular at any aspect
    // ratio and retain the same bevel in long labels and short paired buttons.
    [AddComponentMenu("")]
    public sealed class CloudButtonFace : Image
    {
        public enum Shape { Action, Tab, Row, Tag }
        private Shape shape;

        public static CloudButtonFace Add(RectTransform rect, Color tint, Shape kind = Shape.Action)
        {
            var face=rect.gameObject.AddComponent<CloudButtonFace>();
            face.shape=kind;
            face.color=tint;
            face.raycastTarget=false;
            return face;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect box=GetPixelAdjustedRect();
            if (box.width<1 || box.height<1) return;
            bool action=shape==Shape.Action, tile=shape==Shape.Tab;
            float h=box.height;
            float radius=Mathf.Min(box.width*.496f,h*(action ? .47f : tile ? .255f : shape==Shape.Row ? .245f : .335f));
            float bevel=Mathf.Min(h*(action ? .082f : tile ? .075f : .038f),radius*.4f);
            float pixel=1f/Mathf.Max(.1f,canvas ? canvas.scaleFactor : 1);
            float baseY=box.yMin+bevel*.72f;
            float height=box.yMax-baseY;
            float round=Mathf.Min(radius,height*.5f);
            float aa=Mathf.Min(pixel*.85f,round*.35f);
            Color tint=color;
            Color dark=Color.Lerp(tint,new Color(tint.r*.48f,tint.g*.39f,tint.b*.38f,tint.a), action?.58f:tile?.39f:.23f);
            Color light=Color.Lerp(tint,new Color(1,1,1,tint.a),action?.61f:tile?.48f:.28f);
            Color transparent=new Color(dark.r,dark.g,dark.b,0);
            float offset=bevel*.68f;

            // Use one contour per tone. Matching corners make the button a
            // single batch without extra images, nine-slice assets or shadows.
            const int steps=12, count=(steps+1)*4;
            int previous=-1;
            void Edge(float inset,float bottom,Color lower,Color upper)
            {
                int first=mesh.currentVertCount;
                float r=Mathf.Max(.1f,round-inset);
                for (int corner=0;corner<4;corner++)
                {
                    bool left=corner==0 || corner==1;
                    bool top=corner==1 || corner==2;
                    float cx=left ? box.xMin+round : box.xMax-round;
                    float cy=top ? box.yMax-round : baseY+round-bottom;
                    for (int i=0;i<=steps;i++)
                    {
                        float a=(-1-corner-i/(float)steps)*Mathf.PI*.5f;
                        float x=cx+Mathf.Cos(a)*r,y=cy+Mathf.Sin(a)*r;
                        float w=Mathf.Clamp01((y-baseY)/height);
                        mesh.AddVert(new Vector3(x,y),Color.Lerp(lower,upper,w),Vector2.zero);
                    }
                }
                if(previous>=0)
                    for(int i=0;i<count;i++)
                    {
                        int n=(i+1)%count;
                        mesh.AddTriangle(previous+i,previous+n,first+n);
                        mesh.AddTriangle(previous+i,first+n,first+i);
                    }
                previous=first;
            }
            Edge(0,offset,transparent,transparent);
            Edge(aa,offset,dark,tint);
            Edge(aa+.1f,0,dark,tint);
            Edge(aa+bevel*.33f,0,Color.Lerp(dark,tint,.50f),light);
            Edge(aa+bevel*.63f,0,tint,Color.Lerp(light,tint,.32f));
            Edge(aa+bevel,0,Color.Lerp(tint,dark,.15f),Color.Lerp(tint,light,.21f));
            int center=mesh.currentVertCount;
            mesh.AddVert(box.center,tint,Vector2.zero);
            for (int i=0;i<count;i++) mesh.AddTriangle(previous+i,previous+(i+1)%count,center);
        }
    }
}
