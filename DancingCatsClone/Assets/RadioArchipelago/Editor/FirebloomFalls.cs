using System;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using static UnityEngine.Mathf;
using Object = UnityEngine.Object;

namespace RadioArchipelago.Editor
{
    public sealed partial class FirebloomImporter
    {
        // Stations are on the outside of the turns so the plunge pool faces the approaching camera.
        private static readonly (float station, int side, float drop, float width, float branch)[] Falls =
        {
            ( 43,-1,10.7f,5.5f,0),
            (119, 1,14.2f,6.8f,1.6f),
            (194,-1, 7.7f,4.8f,2.1f),
            (263, 1,12.3f,5.8f,0),
            (337, 1, 9.6f,6.5f,1.1f),
            (407,-1,15.1f,5.9f,1.9f),
            (476, 1, 8.4f,4.1f,0),
            (562,-1,13.5f,7.2f,1.7f),
            (603,-1, 7.2f,4.7f,0),
            (670, 1,11.9f,6.4f,1.9f)
        };

        private bool NearFalls(float s,int side,float radius)
        {
            foreach (var site in singing ? CliffFalls : Falls)
                if (site.side == side && Abs(s-site.station)<radius) return true;
            return false;
        }

        // All three representations use the same moving shoreline: the curtain's bottom edge,
        // the emitter origins and the zone of aerated water baked into the actual river vertices.
        private static float Inset(float width, float u) =>
            Clamp(1.55f+.37f*Clamp(u,-1,1),.42f,Max(.48f,width-3.34f));

        private Color PoolContact(float s,float u)
        {
            foreach (var site in singing ? CliffFalls : Falls)
            {
                float across=(s-site.station)*2/site.width;
                if (Abs(across)>3.5f) continue;
                float width=Width(s,site.side);
                float bank=(1-site.side*u)*width-Inset(width,across);
                return new Color(0,Clamp01((bank+4)/12),Clamp01((across+4)/8),
                    1-SmoothStep(0,1,InverseLerp(2.4f,3.3f,Abs(across))));
            }
            return Color.clear;
        }

        private void BuildFalls(AssetImportContext ctx,Transform parent, Material river,Material spray,
            Action<Object> store,Action<string> flush)
        {
            const string path="Assets/RadioArchipelago/Art/WaterRippleNormal.png";
            ctx.DependsOnArtifact(path);
            var ripple=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (ripple==null) throw new InvalidOperationException("Firebloom requires the island water ripple texture.");
            river.BindMap("_RippleNormal",ripple);
            spray.BindMap("_RippleNormal",ripple);

            var sprayBatch=new Batch();
            foreach (var site in singing ? CliffFalls : Falls)
            {
                float s=site.station;
                Plunge(s,site.side,site.drop,site.width,sprayBatch);
                if (site.branch>0)
                {
                    // Occasionally a lower ledge divides the waterfall into two separate reaches.
                    float station=s+(site.width+site.branch)*.5f+.94f;
                    Plunge(station,site.side,site.drop*.66f,site.branch,sprayBatch);
                }
                flush("Spring "+s);
                sprayBatch.Flush("Spray "+s,spray,parent,store);
            }
        }

        private void Plunge(float s,int side,float drop,float width,Batch spray)
        {
            var center=route.Evaluate(s);
            float crest=(singing?PoolLevel(s,center.Position.y):center.Position.y)+drop;
            int cols=CeilToInt(width*6);
            const int approach=5, rows=30;
            float run=1.34f+.056f*drop;
            float thickness=Min(.54f,width*.23f);
            float topography=R(0,6);
            // Follow all bends and grades at the waterline. At the lip the spring has a level surface.
            Vector3 Foot(float u,out Vector3 outward,out Vector3 tangent)
            {
                float distance=s+u*width*.5f;
                var frame=route.Evaluate(distance);
                outward=frame.Right*side;
                tangent=frame.Tangent;
                float bank=Width(distance,side);
                var basePoint=frame.Position;
                if(singing)basePoint.y=PoolLevel(distance,basePoint.y);
                return basePoint+outward*(bank-Inset(bank,u))-Up*.19f;
            }
            // A continuous basalt wall behind the water. The rock slopes back away from
            // the flow, even underneath the shallowest part of the overhang.
            for (int j=0;j<=cols+2;j++)
            {
                float u=2f*(j-1)/cols-1;
                Vector3 foot=Foot(u,out var outward,out var tangent);
                float rough=.28f*Sin(j*1.64f)+.15f*Cos(j*.68f);
                Vector3 rim=foot+outward*(run+.17f)+tangent*.52f;
                rim.y=crest-.15f;
                var rock=C(singing?0x9a9384:0x594857)*(1+.36f*rough);
                int id=cliffs.Vertex(rim+outward*5, rock*1.22f);
                cliffs.Vertex(rim,rock);
                cliffs.Vertex(rim+outward*(1.03f+rough)-Up*drop*.36f,rock*.58f);
                cliffs.Vertex(foot+outward*(2.44f+rough)-Up*1.2f,rock*.42f);
                if(j>0) for(int k=0;k<3;k++) cliffs.Quad(id-4+k,id+k,id+k+1,id-3+k);
            }
            for(int k=0;k<6;k++)
            {
                float u=(k-2.5f)*.39f;
                Vector3 foot=Foot(u,out var outward,out var tangent);
                Vector3 top=foot+outward*(run+3.55f)+tangent*.48f;
                top.y=crest-.18f;
                Pillar(top,2.14f,drop+2.7f,C(0x4f4350));
            }
            foreach (int sign in new[]{-1,1})
            {
                Vector3 edge=Foot(sign,out var outward,out var tangent);
                for(int i=0;i<3;i++)
                {
                    Vector3 p=edge+outward*(run+1.35f+i*1.36f)+tangent*(.45f+sign*(1.23f+.41f*i));
                    p.y=crest+R(.56f,1.74f)+.7f*i;
                    FallShoulder(p,1.25f+.55f*i,drop+6,tangent*sign,-outward,i);
                }
            }

            // Two skins, tapering into a folded sidewall. Rows are spaced in flight
            // time so a packet travels faster and stretches as it descends.
            int stride=(cols+1)*2;
            for(int i=-approach;i<=rows+1;i++)
            for(int j=0;j<=cols;j++)
            {
                float q=j/(float)cols, u=q*2-1;
                Vector3 foot=Foot(u,out var outward,out var tangent);
                float height=crest-foot.y;
                float t=i/(float)rows;
                float fall=Max(t,0);
                float upstream=Max(0,-i)*.8f;
                float rib=.09f*Cos(u*16+topography)+.06f*Sin(u*31+topography);
                Vector3 v=foot + outward*((1-fall)*run+upstream+rib)
                              + tangent*(.52f*(1-fall)+.075f*Sin(8*fall+16*u)*fall);
                v.y=crest+.026f*upstream-height*fall*fall;
                var edge=SmoothStep(0,1,InverseLerp(.84f,1,Abs(u)));
                var offset=Vector3.Lerp(-Up,outward,SmoothStep(0,1,fall*6));
                float elapsed=fall*Sqrt(2*height/9.81f)-upstream/1.82f;
                var profile=new Color(1,fall,edge,1);
                int idx=water.Vertex(v,profile,q,elapsed);
                water.Vertex(v+offset*(thickness*(1-.67f*edge)*(1-.36f*fall)),profile,q,elapsed);
                if(i==-approach || j==0) continue;
                water.Quad(idx-stride-2,idx-stride,idx,idx-2);
                water.Quad(idx-stride-1,idx-1,idx+1,idx-stride+1);
                if(j==1) water.Quad(idx-stride-2,idx-2,idx-1,idx-stride-1);
                if(j==cols) water.Quad(idx-stride,idx-stride+1,idx+1,idx);
            }

            // Static emitter quads carry a launch vector. The vertex shader integrates
            // each arc using the same pausable clock as the moving river and the foam.
            for(int k=0;k<CeilToInt(width*42);k++)
            {
                float u=R(-1.02f,1.02f);
                Vector3 foot=Foot(u,out var outward,out var tangent);
                float lift=R(3.3f,Min(8.1f,5.8f+drop*.15f));
                Vector3 direction=tangent*R(-1.86f,1.86f)-outward*R(.43f,1.65f);
                Vector3 p=foot+Up*.06f-outward*R(.09f,.38f);
                Emit(spray,Kind.Drop,p,direction,lift,R(.021f,.068f));
                if(k%4==0)
                    Emit(spray,Kind.Jet,p,direction*.88f,lift*.83f,R(.055f,.14f));
                if(k%3==0)
                    Emit(spray,Kind.Foam,p,direction*.73f,lift*.49f,R(.27f,.62f));
                if(k%12==0)
                    Emit(spray,Kind.Mist,p,direction*.32f,R(.87f,1.9f),R(.83f,1.46f));
                if(k%5==0)
                {
                    float flight=Sqrt(2*(crest-foot.y)/9.81f);
                    Vector3 lip=foot+outward*(run-.06f)+tangent*.52f;
                    lip.y=crest;
                    Emit(spray,Kind.Filament,lip,-outward*(run/flight+R(.10f,.72f))+tangent*R(-.84f,.18f),
                        flight,R(.023f,.082f));
                }
            }
        }

        private enum Kind { Drop, Jet, Foam, Mist, Filament }

        private static void Emit(Batch batch,Kind kind,Vector3 p,Vector3 direction,float speed,float radius)
        {
            // RGB encodes particle type and signed horizontal launch speed. Alpha
            // encodes vertical speed or, for a falling filament, its flight time.
            var data=new Color((int)kind*.2f,.5f+direction.x/6,.5f+direction.z/6,speed*.1f);
            bool ribbon=kind==Kind.Jet || kind==Kind.Filament;
            int steps=ribbon?6:1;
            for(int i=0;i<=steps;i++)
            {
                float v=ribbon ? i/(float)steps : (i==0?-radius:radius);
                int j=batch.Vertex(p,data,-radius,v);
                batch.Vertex(p,data,radius,v);
                if(i!=0) batch.Quad(j-2,j-1,j+1,j);
            }
        }
    }
}
