using UnityEngine;
using static UnityEngine.Mathf;

namespace RadioArchipelago.Editor
{
    public sealed partial class DrumValleyImporter
    {
        // The narrow crests after the root tunnels frame a long view of the
        // airborne groves. The centre strip is sampled at 50 cm on both axes.
        static float Vista(float s)
        {
            float a = Window(29,91), b = Window(202,268), c = Window(375,458);
            return Max(Max(a,b),Max(c,Max(Window(572,642),Ease(681,707,s))));
            float Window(float start, float end) => Ease(start-8,start+15,s)*Ease(end+11,end-9,s);
        }

        static float Radius(float s, int side)
        {
            float seed = s*.042f+side*7;
            float ridges = 6+9*PerlinNoise(seed,11.31f)+1.4f*Sin(.13f*s+side*1.16f);
            return 10.1f+1.6f*Sin(.066f*s+side)*.51f+ridges*(1-.89f*Vista(s));
        }

        float Marsh(float s, float x)
        {
            float depth = 0;
            Basin(s,x,ref depth);
            return depth;
        }

        float Relief(float s, float x, float depth)
        {
            if (depth>0) return -depth;
            float along = Abs(x);
            float finish = Ease(679,693,s);
            float loose = PerlinNoise(s*.113f+8,x*.26f+21);
            float edge = Ease(3.55f+finish*2.15f,8.5f,along);
            float rise = .37f+1.23f*loose;
            float hills = 1.4f+5.6f*PerlinNoise(s*.039f+91,x*.11f+84);
            return (loose-.5f)*.075f*(1-finish)+edge*rise+
                Ease(7.5f,17,along)*hills*(1-Vista(s));
        }

        Vector3 Ground(float s, float x)
        {
            var f = route.Evaluate(s);
            return f.Position+f.Right*x+Up*Relief(s,x,Marsh(s,x));
        }

        // Surface and cliff shoulders use identical seam samples. Broad beds
        // alternate with thin undercut bands, and meet below the valley.
        static readonly (float drop,float reach)[] Strata = {
            (0,1),(.027f,1.017f),(.072f,1.012f),(.083f,.952f),(.106f,.987f),
            (.21f,.984f),(.27f,.936f),(.28f,.843f),(.312f,.866f),(.45f,.824f),
            (.474f,.709f),(.493f,.751f),(.61f,.665f),(.75f,.49f),(.87f,.30f),(1,0) };

        void Land(float start, float end)
        {
            const int half = 24, columns = half*2+1;
            for (float s=start;s<=end;s+=.5f)
            {
                var f = route.Evaluate(s);
                float left=Radius(s,-1), right=Radius(s,1);
                int first=terrain.vertices.Count;
                for (int j=-half;j<=half;j++)
                {
                    float x = .5f*j;
                    if (Abs(j)>16)
                        x = Sign(j)*Lerp(8,j<0?left:right,(Abs(j)-16)/8f);
                    float depth = Marsh(s,x);
                    var pos=f.Position+f.Right*x+Up*Relief(s,x,depth);
                    float sun=.36f+.38f*PerlinNoise(s*.19f,x*.6f+38)+
                        .23f*Cos(x*.81f+s*.16f)+.12f*Sin(x*2.2f+s*.68f);
                    var moss=Color.Lerp(C(0x397833),C(0xb9d75c),sun);
                    moss=Color.Lerp(moss,C(0x125845),.75f*Ease(3.3f,9,Abs(x)));
                    moss=Color.Lerp(moss,C(0x73572d),Ease(0,.15f,depth));
                    int v=terrain.Vertex(pos,moss);
                    if (j>-half && s>start) terrain.Quad(v-columns-1,v-1,v,v-columns);
                }

                float keel=f.Position.y-42-10*Sin(s*.083f)-7*PerlinNoise(3,s*.061f);
                int wall = cliffs.vertices.Count;
                for (int side=-1;side<=1;side+=2)
                {
                    var lip = terrain.vertices[first+(side>0?columns-1:0)];
                    for (int j=0;j<Strata.Length;j++)
                    {
                        var (drop,reach)=Strata[j];
                        float face=PerlinNoise(s*.26f+side*2,8+drop*2);
                        float ridge=Sin(s*.65f+drop*4.3f+side*1.46f);
                        float d=drop==1 ? 0 : Sin(PI*drop);
                        float x=(side>0?right:-left)*(reach+d*(.05f*ridge+.25f*(face-.5f)));
                        float y=Lerp(lip.y,keel,drop)+d*((face-.5f)*2.7f+1.66f*Sin(s*.19f));
                        var pos=f.Position+f.Right*x;
                        pos.y=y;
                        var colour=Color.Lerp(C(0x393e51),C(0xbc9361),(.63f+.31f*face+.1f*ridge)*(1-.69f*drop));
                        if (j<3) colour=Color.Lerp(colour,C(0x598631),1-.4f*j);
                        if (j==3 || j==7 || j==10) colour*=.60f;
                        if (j==4 || j==8 || j==11) colour*=1.24f;
                        int k=cliffs.Vertex(pos,colour);
                        if (s==start || j==0) continue;
                        int stride=2*Strata.Length;
                        if (side>0) cliffs.Quad(k-stride-1,k-1,k,k-stride);
                        else cliffs.Quad(k-stride-1,k-stride,k,k-1);
                    }
                }
                if (s==0 || s==length)
                {
                    int cap=cliffs.Vertex(f.Position-Up*16+f.Tangent*(s==0?-9:9),C(0x665144));
                    for (int j=0;j<columns;j++)
                    {
                        int n=cliffs.Vertex(terrain.vertices[first+j],C(0x609342));
                        if (j>0) cliffs.Tri(cap,n-1,n);
                    }
                    for (int j=0;j<2;j++)
                    {
                        int k=wall+Strata.Length*j;
                        for (int i=1;i<Strata.Length;i++) cliffs.Tri(cap,k+i-1,k+i);
                    }
                }
            }

            // Overlapping, terrace-cut outcrops follow the changing width of
            // the ridge. Each main shelf has a lower spur toward the trail.
            for (int side=-1;side<=1;side+=2)
            {
                for (float s=start+R(1,5);s<end;s+=R(4.5f,9))
                {
                    float width=Radius(s,side);
                    if (width<14) continue;
                    float r=R(.2f,.34f)*width;
                    float rise=R(5,14)*(1-Vista(s));
                    Boulder(default,r,rise+r,true,s,side);
                    Boulder(default,r*.68f,rise*.55f+r,true,s+r*.75f,side,true);
                }
            }
        }

        static readonly (float t,float width)[] BoulderProfile = {
            (0,.79f),(.12f,.96f),(.46f,1),(.70f,.85f),(.88f,.64f),(.97f,.38f) };
        static readonly (float t,float width)[] LedgeProfile = {
            (0,.99f),(.13f,1),(.28f,.86f),(.32f,.78f),(.35f,.715f),(.38f,.76f),
            (.51f,.69f),(.57f,.63f),(.59f,.50f),(.62f,.54f),(.76f,.435f),
            (.80f,.30f),(.84f,.33f),(.94f,.205f),(.985f,.089f) };

        void Boulder(Vector3 foot, float radius, float height, bool moss=true,
            float station=0, int bank=0, bool spur=false)
        {
            bool tower=height>4;
            int sides=tower ? 15 : radius>.58f ? 11 : 8;
            var profile=tower ? LedgeProfile : BoulderProfile;
            float angle=R(0,Tau), stretch=R(.68f,1.03f);
            var toward=Radial(angle);
            var across=Vector3.Cross(toward,Up);
            var slant=Radial(angle+.73f)*(R(-.26f,.26f)*radius);
            var cool=Color.Lerp(C(0x3e4543),C(0x45495a),R(0,1));
            var warm=Color.Lerp(C(0x98835d),C(0xb39772),R(0,1));
            var grassTint=Color.Lerp(C(0x538932),C(0xb9cf59),R(.06f,.91f));
            float run=radius*(1.55f+stretch*.44f);
            float centre=Clamp(station,run*1.32f,length-run*1.32f);
            float relief=(height-radius/(spur?.68f:1))*(.60f+.23f*Sin(angle+.94f)+.11f*Cos(centre*.19f));
            var fern=Color.Lerp(C(0x24604a),C(0x99bc40),.48f+Sin(angle)*.41f);
            // The base and all the shelves are expressed in route coordinates.
            // Even along a tight bend or a pinched ridge, each skirt enters
            // solid ground. Lower the outer cheek as it approaches the lip.
            Vector3 Slope(float t,float span,float a,float lobe)
            {
                float fluting=span*(.91f+.10f*lobe+.055f*Sin(a*7+angle));
                float s=centre+run*(bank*Sin(a)*fluting+.17f*Cos(angle)*t);
                float acrossBank=(spur?.29f:.56f)+(spur?.25f:.374f)*fluting*Cos(a)+.045f*t*Sin(angle);
                float width=Radius(s,bank);
                float x=Lerp(7.35f,width-.48f,acrossBank);
                float taper=Ease(10.25f,16.3f,width)*(1-.83f*Ease(.59f,.96f,acrossBank));
                float folds=Sin(PI*t)*(.089f*Sin(2*a+angle)+.056f*Cos(a-2*angle)+.033f*lobe);
                return Ground(s,bank*x)+Up*Lerp(-1.17f,(.74f+relief)*taper,t+folds);
            }
            if (bank!=0) foot=Slope(0,0,0,0);
            int first=cliffs.vertices.Count;
            for (int i=0;i<profile.Length;i++)
            {
                var (t,width)=profile[i];
                int ring=cliffs.vertices.Count;
                for (int j=0;j<sides;j++)
                {
                    float a=j*Tau/sides;
                    float lobe=Sin(3*a+angle)+.53f*Cos(5*a+2*t);
                    var dir=toward*Cos(a)+across*stretch*Sin(a);
                    var point=foot+dir*(radius*width*(1+.11f*lobe))+slant*(t*t);
                    point.y+=height*(t+Sin(PI*t)*(.048f*Cos(a+angle)+.017f*lobe));
                    float light=.18f+.74f*t+.16f*lobe;
                    Color c=Color.Lerp(cool,warm,light);
                    if (tower && (i==4 || i==8)) c*=.64f;
                    if (moss) c=Color.Lerp(c,grassTint,Ease(.65f+.15f*lobe,1,t)*.84f);
                    if (bank!=0)
                    {
                        point=Slope(t,width,a,lobe);
                        float seam=PerlinNoise(point.x*.42f+point.y*.19f,point.z*.34f);
                        float wet=Ease(.26f,.80f,seam+.12f*lobe);
                        bool shelf=i==3 || i==7 || i==11;
                        bool cleft=i==4 || i==8 || i==12;
                        var shale=Color.Lerp(C(0x695161),warm,.44f+.25f*lobe+.26f*seam);
                        c=Color.Lerp(cool,shale,.29f+.64f*t);
                        c=Color.Lerp(c,fern,wet*(shelf?.96f:.63f));
                        c=Color.Lerp(c,grassTint,Ease(.73f+.12f*lobe,.985f,t));
                        c*=cleft?.62f:shelf?1.19f:.96f+.20f*seam;
                        c.a=1;
                    }
                    int k=cliffs.Vertex(point,c);
                    if (i==0) continue;
                    int next=ring+(j+1)%sides;
                    cliffs.Quad(k-sides,k,next,next-sides);
                }
            }
            var peak=bank!=0?Slope(1,0,0,0):foot+Up*height+slant;
            int top=cliffs.Vertex(peak,moss?grassTint:warm);
            int baseIndex=cliffs.Vertex(foot,cool*.55f);
            for (int j=0;j<sides;j++)
            {
                int next=(j+1)%sides;
                cliffs.Tri(top,top-sides+next,top-sides+j);
                cliffs.Tri(baseIndex,first+j,first+next);
            }
            if (!tower || !moss) return;
            for (int i=0;i<4;i++)
            {
                int j=(int)R(0,sides-.001f);
                Vector3 edge=cliffs.vertices[top-(bank!=0?8:2)*sides+j];
                var outward=edge-foot;
                outward.y=0;
                Ivy(edge,outward.normalized,R(1.7f,4.6f),.77f);
            }
            if (R(0,1)<.64f) Palm(peak-Up*.15f,R(3,6));
            else Bamboo(peak-Up*.18f,R(2.6f,4.8f));
        }
    }
}
