using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.World
{
    public sealed partial class WinterGuests
    {
        private const int White=0xfffcf8, Ice=0xa7e4ff, Navy=0x20345a, Ink=0x311e3a,
            Gold=0xffb629, LightGold=0xffef8c, Red=0xe42944, Wine=0x9e1740,
            Skin=0xffc19b, Blush=0xff826e, Green=0x00b880, Pine=0x007765;

        private static Vector3 P(float x, float y, float z) => new Vector3(x,y,z);

        // A rig part owns one continuous indexed batch, including all its
        // stitching, trim and face details. No primitive GameObjects or bones
        // are needed for parts that do not move independently.
        private sealed partial class Shape
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Color> colours = new List<Color>();
            private readonly List<int> indices = new List<int>();

            private static Color Dye(int rgb) =>
                ((Color)new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255)).linear;

            private void Ring(Vector3 center, Vector3 x, Vector3 z, int sides, Color tint, bool first)
            {
                int start = vertices.Count;
                for (int j = 0; j < sides; ++j)
                {
                    float a = Tau * j / sides;
                    vertices.Add(center + Cos(a) * x + Sin(a) * z);
                    colours.Add(tint);
                    if (first) continue;
                    int i = start + j, next = start + (j + 1) % sides;
                    indices.Add(i-sides); indices.Add(i); indices.Add(next);
                    indices.Add(i-sides); indices.Add(next); indices.Add(next-sides);
                }
            }

            // Turn a set of cross-sections around a vertical axis. The drifting
            // centres allow the hats and cuffs to curl as they taper.
            public void Sew(params (Vector3 center, float rx, float rz, int dye)[] seams)
            {
                for (int i=0; i<seams.Length; ++i)
                {
                    var (p, x, z, tint) = seams[i];
                    Ring(p, Vector3.right*x, Vector3.forward*z, 20, Dye(tint), i==0);
                }
            }

            public void Oval(Vector3 p, float x, float y, float z, int tint, float tilt=0, int n=12)
            {
                var q = Quaternion.Euler(0,0,tilt);
                var u = q * Vector3.right * x;
                var v = q * Vector3.up * y;
                var w = Vector3.forward*z;
                Color c = Dye(tint);
                int rows = Max(n/2,5);
                for (int i=0; i<=rows; ++i)
                {
                    float a = PI * (i/(float)rows-.5f);
                    float r = Max(.001f,Cos(a));
                    Ring(p + v*Sin(a), u*r, w*r, n, c * Lerp(.76f,1, (Sin(a)+1)*.5f), i==0);
                }
            }

            public void Bead(Vector3 p, float r, int colour, int segments=8) =>
                Oval(p,r,r,r,colour,0,segments);

            // Parallel transport keeps a curled strand from twisting when
            // its tangent passes through the vertical or horizontal axis.
            public void Curve(Vector3 start, Vector3 handle, Vector3 end, float radius, float tip,
                int tint, int steps=8, int sides=7)
            {
                var axis = (handle-start).normalized;
                if (axis.sqrMagnitude<.1f) axis=(end-start).normalized;
                var right = Vector3.Cross(axis, Abs(axis.z)<.9f ? Vector3.forward : Vector3.right).normalized;
                Color c=Dye(tint);
                for(int i=0;i<=steps;i++)
                {
                    float t=(float)i/steps;
                    var a=Vector3.Lerp(start,handle,t);
                    var b=Vector3.Lerp(handle,end,t);
                    if ((b-a).sqrMagnitude>.00000001f)
                    {
                        var next=(b-a).normalized;
                        right=Quaternion.FromToRotation(axis,next)*right;
                        axis=next;
                    }
                    var p=Vector3.Lerp(a,b,t);
                    float r=Max(.0001f,Lerp(radius,tip,t));
                    if(i==0) Ring(p-axis*r*.45f,right*.0001f,Vector3.Cross(right,axis)*.0001f,sides,c,true);
                    Ring(p,right*r,Vector3.Cross(right,axis)*r,sides,c*Lerp(.82f,1,t),false);
                    if(i==steps) Ring(p+axis*r*.47f,right*.0001f,Vector3.Cross(right,axis)*.0001f,sides,c,false);
                }
            }

            public void Stem(Vector3 a, Vector3 b, float r, int col, float tip=-1)
            {
                Vector3 stem = b - a;
                Vector3 axis = stem.normalized;
                Vector3 right = Vector3.Cross(axis, Abs(axis.z)<.91f ? Vector3.forward : Vector3.right).normalized;
                Vector3 front = Vector3.Cross(right,axis);
                Color c = Dye(col);
                if (tip<0) tip=r;
                Ring(a - axis*(.18f*r), .001f*right, .001f*front, 10, c, true);
                Ring(a, r*right, r*front, 10, c, false);
                Ring(b, tip*right, tip*front, 10, c, false);
                Ring(b + axis*(.18f*tip), .001f*right, .001f*front, 10, c, false);
            }

            public void Braid(Vector3 center, float x, float z, float thickness, int col, int count=17)
            {
                for (int i=0; i<count; ++i)
                {
                    float a = i * Tau / count;
                    Bead(center + P(Cos(a)*x, .012f * Sin(3*a), Sin(a)*z), thickness, col);
                }
            }

            public void Eye(float x, float y, float z, float size)
            {
                Oval(P(x,y,z), size*.8f,size, size*.51f, Ink, 0, 14);
                Bead(P(x-size*.17f,y+size*.35f,z+size*.445f), size*.245f,White);
                Bead(P(x+size*.28f,y-size*.34f,z+size*.42f), size*.113f,Ice);
            }

            public void Smile(Vector3 center, float width)
            {
                Vector3 At(float t) => center + width*P(t, .44f*t*t, -.12f*t*t);
                for (int i=0; i<6; ++i) Stem(At(i/3f-1),At((i+1)/3f-1),width*.141f,Ink);
            }

            public void Flake(Vector3 center, float radius, int colour)
            {
                for (int i=0;i<6;++i)
                {
                    float a=Tau*i/6;
                    var ray=P(Sin(a),Cos(a),0)*radius;
                    var cross=P(ray.y,-ray.x,0);
                    var end=center+ray;
                    Stem(center,end,radius*.076f,colour);
                    for (int sign=-1;sign<=1;sign+=2)
                        Stem(center+ray*.54f,center+ray*.79f+sign*.2f*cross,radius*.062f,colour);
                }
            }

            public Mesh Bake(string name)
            {
                var mesh = new Mesh { name=name, hideFlags=HideFlags.DontSave };
                if (vertices.Count>65534) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetColors(colours);
                mesh.SetTriangles(indices,0);
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
