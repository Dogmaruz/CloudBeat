using UnityEngine;
using UnityEngine.UI;

namespace RadioArchipelago.UI
{
    // Glazed landing disc, drawn at the same anchor used for the courier's contact shadow.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MenuLandingDisc : MaskableGraphic
    {
        internal bool coral;
        internal bool trail;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            float radius = rectTransform.rect.width * .5f;
            int sections=trail ? 16 : 64;
            void Oval(float width, float y, Color32 center, Color32 edge)
            {
                int first = vh.currentVertCount;
                vh.AddVert(new Vector3(0, y * radius), center, Vector2.one * .5f);
                for (int i = 0; i <= sections; i++)
                {
                    float a = i * (2*Mathf.PI/sections);
                    vh.AddVert(new Vector3(Mathf.Cos(a)*width, y + Mathf.Sin(a)*width*.326f)*radius, edge, Vector2.one * .5f);
                    if (i > 0) vh.AddTriangle(first,first+i+1,first+i);
                }
            }
            if (trail)
            {
                // A contrasting underside and light rim read at just a few pixels.
                Oval(1,-.20f,new Color32(42,95,96,230),new Color32(48,103,103,215));
                Oval(1,-.11f,new Color32(255,215,120,255),new Color32(238,178,88,255));
                Oval(1,0,new Color32(255,255,255,255),new Color32(255,255,231,255));
                if (coral) Oval(.78f,0,new Color32(247,102,81,255),new Color32(255,163,124,255));
                else Oval(.78f,0,new Color32(35,198,182,255),new Color32(132,244,221,255));
                return;
            }
            Oval(1.13f,-.21f,new Color32(39,44,55,171),new Color32(39,44,55,0));
            Oval(.955f,-.163f,new Color32(140,106,65,255),new Color32(163,116,72,255));
            Oval(1,-.116f,new Color32(247,214,124,255),new Color32(252,193,111,255));
            Oval(1,-.070f,new Color32(231,255,255,255),new Color32(148,198,193,255));
            Oval(1,0,new Color32(209,255,248,255),new Color32(255,255,231,255));
            Oval(.894f,0,new Color32(75,212,190,255),new Color32(103,201,187,255));
            Oval(.793f,.009f,new Color32(78,211,197,255),new Color32(186,250,222,255));
        }
    }
}

