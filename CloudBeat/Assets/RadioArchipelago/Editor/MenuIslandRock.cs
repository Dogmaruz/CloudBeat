using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    /// <summary>Fracture surfaces below the surveyed edge of each miniature. Editor bake only.</summary>
    public static class MenuIslandRock
    {
        private const int Sectors = 96;
        private const float Step = 2 * PI / Sectors;

        public static void Build(string name, Func<float, float> radius, Func<float, float> rimHeight,
            List<Vector3> vertices, List<Color32> colors, List<int> indices)
        {
            // The dark material at the base is tinted by light from the sea.
            var (seed, crust, rock, shadow, vein, plant, depth) = name switch
            {
                "CoralOasis"   => (318, 0xE9A066, 0xBD704C, 0x744460, 0xFFCB85, 0x889347, .718f),
                "MoonResonance"=> (573, 0xB6A1D7, 0x816EAA, 0x4D547F, 0xA4E8FF, 0xC393ED, .791f),
                "AmberWinds"   => (215, 0xD6A461, 0xA88160, 0x595171, 0xFFCF67, 0xDE883A, .744f),
                "Firebloom"    => (746, 0xBA7860, 0x846074, 0x534364, 0xF99B55, 0xE45830, .777f),
                "DrumValley"   => (807, 0xC2A876, 0x927965, 0x504C63, 0xE7C588, 0x57B05A, .748f),
                "StarGrove"    => (914, 0x649A81, 0x475786, 0x2F2952, 0xE7BC58, 0x38B87B, .79f),
                "SnowChimes"   => (518, 0xEEF4FF, 0xACBCE2, 0x526692, 0xAAFBF0, 0xD5F3FB, .727f),
                "SunHarbor"    => (931, 0xEEC897, 0xBF876E, 0x795E67, 0xFFE0A6, 0x799F59, .748f),
                "CloudRegatta" => (443, 0xFFD8B8, 0xCF91A3, 0x774F83, 0xFFE9BA, 0xD0B06A, .693f),
                _              => (127, 0xA9A990, 0x859097, 0x52667C, 0xC5C6AD, 0x71A949, .759f)
            };
            Color rim = Tint(crust), middle = Tint(rock), dark = Tint(shadow), mineral = Tint(vein);
            var rng = new System.Random(seed);
            float Random(float lo, float hi) => Lerp(lo, hi, (float)rng.NextDouble());
            float phase = Random(0, 2 * PI);
            Vector3 offset = Ray(phase + .3f) * .112f;
            // Keep the deep keel distinct from the clusters of shorter, broken ledges.
            float keel = depth + .165f;
            Vector3 point = offset - Vector3.up * keel;

            void Vertex(Vector3 p, Color c)
            {
                c.a = 1;
                vertices.Add(p);
                colors.Add(c);
            }

            // Each fracture has its own normals. Share the diagonal only within a facet.
            void Face(Vector3 a, Vector3 b, Vector3 c, Color top, Color bottom, Vector3? d = null)
            {
                int n = vertices.Count;
                Vertex(a,top); Vertex(b,top); Vertex(c,bottom);
                indices.Add(n); indices.Add(n+1); indices.Add(n+2);
                if (d.HasValue)
                {
                    Vertex(d.Value,bottom);
                    indices.Add(n); indices.Add(n+2); indices.Add(n+3);
                }
            }

            // The breaks change height and slope across the circumference. Each pair is
            // (relative drop from the local shoulder, radius remaining at that height).
            var section = new Vector2[]
            {
                new(0,1), new(.037f,.995f), new(.065f,.97f), new(.135f,.951f),
                new(.18f,.89f), new(.22f,.895f), new(.32f,.756f), new(.44f,.60f),
                new(.51f,.515f), new(.59f,.367f), new(.76f,.196f), new(.87f,.138f),
                new(.948f,.064f)
            };
            int levels = section.Length;
            var shell = new Vector3[Sectors, levels];
            var tones = new Color[Sectors, levels];
            for (int i=0; i<Sectors; i++)
            {
                float a=i*Step, r=radius(a), y=rimHeight(a);
                float fracture=.12f*Sin(3*a+phase) + .082f*Sin(7*a-phase) + .035f*Cos(13*a);
                float groove=Random(-.065f,.057f);
                for (int j=0; j<levels; j++)
                {
                    float t=section[j].x;
                    float amount=Sin(t*PI);
                    float bend=fracture+.083f*Sin(5*a+phase+t*4)+groove;
                    float lip=section[j].y*(1+amount*(bend+Random(-.048f,.029f)));
                    float h=Lerp(y,-depth,t)-(keel-depth)*t*t*t+amount*(.044f*Sin(4*a+phase)+.029f*Cos(7*a+t*3));
                    var shift=offset*t+amount*.045f*Ray(phase*2+t*7);
                    var p=Ray(a+amount*.012f*Sin(3*a+t*6))*r*lip+Vector3.up*h+shift;
                    shell[i,j]=p;
                    var tint=Color.Lerp(Color.Lerp(rim,middle,Clamp01(t*3)),dark,t*.95f);
                    float shade=j switch { 0=>.85f, 1=>1.15f, 2=>1.04f, 4=>.69f, 5=>1.13f, 7=>.76f, _=>1f };
                    float edge=Sin(a*3+phase)+Cos(a*7+1.3f);
                    if (j==1 || (j==5 && name=="CoralOasis") || (j==8 && edge>.87f))
                        tint=Color.Lerp(tint,mineral,.39f);
                    tones[i,j]=tint*(shade*(1+groove*1.35f));
                }
            }

            for (int i=0; i<Sectors; i++)
            {
                int k=(i+1)%Sectors;
                for(int j=0; j<levels-1; j++)
                {
                    float value=Random(.96f,1.04f);
                    Face(shell[i,j],shell[k,j],shell[k,j+1],tones[i,j]*value,tones[i,j+1]*value,shell[i,j+1]);
                }
                Face(shell[i,levels-1],shell[k,levels-1],point,tones[i,levels-1],dark*.87f);
            }

            // A torn block has a battered shoulder, a chipped belt and a leaning tip.
            // The broad end is driven inside the surface; the sides protrude as a buttress.
            void Block(Vector3 start, Vector3 end, float a, float width, float relief, Color stone, bool gem)
            {
                int count=rng.Next(5,8);
                float turn=Random(-.6f,.6f);
                bool broken = !gem && Cos(turn * 6 + a * 4) > -.31f;
                float taper=gem ? .77f : Random(.52f,.84f);
                float split=broken ? Random(.78f,.88f) : Random(.39f,.68f);
                float drop=start.y-end.y;
                Vector3 side=Ray(a), along=Ray(a+PI*.5f);
                Vector3 lean=along*width*Random(-.25f,.25f);
                var facet=new Vector3[count,3];
                for(int k=0;k<count;k++)
                {
                    float phi=turn+2*PI*k/count+Random(-.14f,.14f);
                    Vector3 rimPoint=(side*(Cos(phi)*relief)+along*(Sin(phi)*width))*Random(.83f,1.12f);
                    facet[k,0]=start+rimPoint*.69f-Vector3.up*(drop*Random(.005f,.06f));
                    facet[k,1]=Vector3.Lerp(start,end,Random(.14f,.24f))+rimPoint;
                    float splitHeight = split + Random(-.073f,.073f);
                    if (broken) splitHeight += Sin(phi)*.039f;
                    facet[k,2]=Vector3.Lerp(start,end,splitHeight)+rimPoint*taper+lean;
                }
                for(int k=0;k<count;k++)
                {
                    int next=(k+1)%count;
                    float shade=Random(.89f,1.1f);
                    Color bright=stone*(shade*1.18f);
                    Color low=Color.Lerp(stone,gem ? mineral : dark,gem ? .62f : .42f)*shade;
                    Face(facet[next,0],facet[k,0],start,bright,bright);
                    Face(facet[k,0],facet[next,0],facet[next,1],bright,stone*shade,facet[k,1]);
                    Face(facet[k,1],facet[next,1],facet[next,2],stone*shade,low,facet[k,2]);
                    Face(facet[k,2],facet[next,2],end,low,low*(gem ? 1.18f : .79f));
                }
            }

            // Large fissures separate clusters. Secondary splinters follow the fault
            // instead of placing one column at every sample around the shore.
            int first=rng.Next(0,6);
            for (int i=first;i<Sectors;i+=rng.Next(7,14))
            {
                float a=i*Step;
                float bulk=Random(.139f,.205f);
                int j=rng.Next(3,7);
                var root=shell[i,j]-Ray(a)*bulk*.47f;
                float drop=Min(depth*.735f+root.y,Random(.17f,.386f));
                var tip=root-Vector3.up*drop+Ray(a+Random(-.9f,.9f))*Random(-.106f,.041f);
                var colour=Color.Lerp(middle,rim,Random(.04f,.59f));
                Block(root,tip,a,bulk,bulk*.81f,colour,false);
                int splinters=rng.Next(4,8);
                for(int k=0;k<splinters;k++)
                {
                    int index=(i+(k%2==0?1:-1)*rng.Next(1,5)+Sectors)%Sectors;
                    float angle=index*Step;
                    int level=rng.Next(2,9);
                    float w=bulk*Random(.30f,.66f);
                    Vector3 basePoint=shell[index,level]-Ray(angle)*w*.45f;
                    var end=basePoint-Vector3.up*Random(.115f,.258f)+Ray(angle)*Random(-.067f,.005f);
                    bool gem=name=="MoonResonance" && k%4==0;
                    Block(basePoint,end,angle,w,w*.84f,gem?Color.Lerp(middle,mineral,.62f):colour*Random(.86f,1.13f),gem);
                }
            }
            for (int i=0;i<16;i++)
            {
                int sector=rng.Next(Sectors);
                float a=Step*sector;
                var basePoint=shell[sector,rng.Next(8,11)]-Ray(a)*.045f;
                var end=Vector3.Lerp(basePoint,point,Random(.36f,.78f))-Vector3.up*Random(.028f,.108f);
                Block(basePoint,end,a,Random(.057f,.142f),Random(.064f,.12f),Color.Lerp(middle,dark,.24f),false);
            }

            // Thin rock flakes and plants in the cracks soften the rim at miniature scale.
            for (int i=0; i<Sectors; i+=rng.Next(1,4))
            {
                float a=Step*i;
                int band=rng.Next(1,5);
                Vector3 ledge=shell[i,band]-Ray(a)*.016f;
                float w=Random(.027f,.080f);
                Block(ledge,ledge-Vector3.up*Random(.055f,.16f),a,w,w*.63f,Color.Lerp(middle,rim,.61f),false);
                if (rng.Next(4)!=0) continue;
                // Root the hanging shoots just inside the rim. Alternate pairs of
                // leaves taper into the shade under the lip of the island.
                Vector3 side=Ray(a+PI*.5f), normal=Ray(a);
                int stems=rng.Next(1,4);
                for(int l=0; l<stems; l++)
                {
                    Vector3 root=shell[i,0]-.01f*normal;
                    Vector3 p=root;
                    int leaves=rng.Next(5,14);
                    float bend=Random(-.072f,.072f);
                    for (int n=0;n<leaves;n++)
                    {
                        float t=(n+1f)/leaves;
                        Vector3 q=root+normal*(.058f-.042f*Exp(-n))+
                            side*(bend*t+.008f*Sin(n*.9f+l*3)) - Vector3.up*(.018f*n+.004f);
                        var hue=Color.Lerp(Tint(plant),dark,t*.67f)*Random(.89f,1.18f);
                        var stem=Tint(plant)*.49f;
                        var span=.003f*side;
                        Face(p-span,p+span,q+span,stem,stem,q-span);
                        float size=Random(.016f,.035f)*(1-.53f*t);
                        var tip=q+((n%2==0?1:-1)*side-.79f*Vector3.up+.42f*normal)*size;
                        var mid=(q+tip)*.5f+.012f*normal;
                        var rise=Vector3.up*(size*.52f);
                        Face(q,mid+rise,tip,hue,hue*1.12f);
                        Face(q,tip,mid-rise,hue*.8f,hue*.63f);
                        // The reverse is visible as each stem passes the silhouette.
                        Face(tip,mid+rise,q,hue,hue*.8f);
                        Face(mid-rise,tip,q,hue*.68f,hue*.75f);
                        p=q;
                    }
                }
            }

            for (int i=0;i<6;i++)
            {
                int sector=rng.Next(Sectors);
                float a=Step*sector;
                var anchor=Ray(a)*radius(a)*Random(.8f,1.02f)-Vector3.up*Random(.343f,.47f);
                for(int k=0;k<3;k++)
                {
                    float size=Random(.019f,.044f)/(k+1);
                    var p=anchor + k*(.039f*Ray(a+1.12f)-.051f*Vector3.up);
                    Block(p,p-Vector3.up*(size*2.35f),a,size,size*.78f,middle,false);
                }
            }
        }

        private static Color Tint(int rgb) =>
            new Color((rgb>>16)/255f, ((rgb>>8)&255)/255f, (rgb&255)/255f, 1);
        private static Vector3 Ray(float angle) => new Vector3(Cos(angle),0,Sin(angle));
    }
}
