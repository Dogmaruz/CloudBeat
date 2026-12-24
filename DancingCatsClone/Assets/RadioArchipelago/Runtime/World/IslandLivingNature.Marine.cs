using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.World
{
    public sealed partial class IslandLivingNature
    {
        private void CreateHarborClouds()
        {
            cloudMaterial.SetFloat("_Island", 0);
            var groups=new List<SkyDrift>(24);
            // The bay ends below the low breakwater. Pearl-coloured clouds
            // behind it blend the outer ledge into the distant island chain.
            for(int i=0;i<24;i++)
            {
                var s=37+i*29;
                var f=route.Evaluate(s);
                var p=f.Position+f.Right*(i%2==0?32:-32)-Vector3.up*3.1f;
                MarineCloud(groups,s,p,f.Rotation,new Vector3(35,21,34),.83f);
            }
            scenery=groups.ToArray();
        }

        private void CreateRegattaClouds()
        {
            var groups=new List<SkyDrift>(80);
            foreach(var gap in RegattaLayout.Crossings)
            {
                float span=gap.y-gap.x;
                int count=CeilToInt(span/5.65f);
                for(int i=0;i<count;i++)
                {
                    float s=Lerp(gap.x,gap.y,(i+.5f)/count);
                    var f=route.Evaluate(s);
                    var scale=new Vector3(14.9f+1.66f*Cos(.87f*s),6.3f+1.28f*Cos(s),10.7f);
                    // Tilt each envelope's crown with the local grade. Fit the
                    // entire top plane below the route even on a convex shoulder.
                    float grade=f.Grade;
                    float y=f.Position.y;
                    for(float ds=-10;ds<=10;ds+=.5f)
                    {
                        var q=route.Evaluate(s+ds);
                        var delta=q.Position-f.Position;
                        y=Min(y,q.Position.y-grade*Vector3.Dot(delta,f.Tangent)
                            -Abs(grade*Vector3.Dot(q.Right,f.Tangent))*3.6f);
                    }
                    var p=f.Position+f.Right*(1.13f*Sin(.64f*s));
                    p.y=y+definition.TileElevation-.88f;
                    var turn=f.Rotation*Quaternion.AngleAxis(-Atan(grade)*Rad2Deg,Vector3.right);
                    MarineCloud(groups,s,p,turn,scale,.17f);
                }
                for(int i=0;i<4;i++)
                {
                    float s=Lerp(gap.x,gap.y,(i+.5f)*.25f);
                    var f=route.Evaluate(s);
                    var p=f.Position+f.Right*((i%2==0?-1:1)*(12+2*Sin(s)))-Vector3.up*4.92f;
                    MarineCloud(groups,s,p,f.Rotation,new Vector3(22,12,23),.7f);
                }
            }
            scenery=groups.ToArray();
        }

        private void MarineCloud(List<SkyDrift> groups,float s,Vector3 crown,Quaternion turn,Vector3 size,float drift)
        {
            int i=groups.Count;
            var bounds=volumeBounds[(i*3+2)%volumeBounds.Length];
            var box=bounds.bounds;
            var scale=new Vector3(size.x/box.size.x,size.y/box.size.y,size.z/box.size.z);
            var cap=new Vector3(box.center.x,box.max.y,box.center.z);
            var root=NewRoot("Trade wind bank "+i);
            root.SetPositionAndRotation(crown-turn*Vector3.Scale(cap,scale),turn);
            root.localScale=scale;
            AddCloud(root,"Windblown vapour",bounds,cloudMaterial,391+i,false);
            groups.Add(new SkyDrift(root,s,turn*Vector3.right*drift,.32f*drift));
        }
    }
}
