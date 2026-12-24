Shader "RadioArchipelago/Thermal springs"
{
    Properties
    {
        _RippleNormal ("Wave slopes and height", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_RippleNormal);
            SAMPLER(sampler_RippleNormal);
            #include "IslandWaterOptics.hlsl"

            struct Input
            {
                float4 position:POSITION;
                float2 uv:TEXCOORD0;
                float4 data:COLOR;
                float3 normal:NORMAL;
            };
            struct Output
            {
                float4 clip:SV_POSITION;
                float3 world:TEXCOORD0;
                float2 uv:TEXCOORD1;
                float4 data:TEXCOORD2;
                half4 surface:TEXCOORD3;
                half fog:TEXCOORD4;
            };

            // Following the route's signed arc length keeps the current moving
            // towards the sea on both sides of a hairpin, including mesh seams.
            float2 RiverCoordinates(float2 uv) { return float2(uv.x*6.,-uv.y); }

            float PoolRadius(float2 signedMetres)
            {
                float2 p=float2(signedMetres.x, max(abs(signedMetres.y)-.77,0.)*1.95);
                return length(p);
            }

            Output Vert(Input v)
            {
                Output o;
                float3 p=TransformObjectToWorld(v.position.xyz);
                float t=IslandWaterClock();
                o.uv=v.uv;
                o.data=v.data;
                if(v.data.r>.5)
                {
                    float phase=v.uv.y-t;
                    float surge=sin(phase*14.+v.uv.x*7.)*.048
                               +sin(phase*25.-v.uv.x*17.)*.028;
                    float3 n=TransformObjectToWorldNormal(v.normal);
                    float2 response=IslandWaterImpulse(p);
                    p+=n*surge*(.67+v.data.g*.62+dot(response,float2(.14,.19)));
                    o.surface=half4(n,surge);
                }
                else
                {
                    float2 metres=RiverCoordinates(v.uv);
                    float bank=(1.-abs(v.uv.x))*6.;
                    float3 wave=IslandWaveSurface(metres,float2(0,1),t,bank);
                    float2 pool=v.data.gb*float2(12.,8.)-4.;
                    float radius=PoolRadius(pool);
                    float surge=sin(radius*4.8-t*8.+.42*sin(metres.y*2.9+t*2.7));
                    p.y+=wave.x*.70+v.data.a*exp2(-radius*1.27)*(.125+.17*surge)+IslandLandingHeight(p);
                    o.data.gb=pool;
                    o.surface=half4(normalize(float3(-wave.y*.72,1.,-wave.z*.72)),wave.x);
                }
                o.world=p;
                o.clip=TransformWorldToHClip(p);
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }

            half3 Sheet(Output i,float t,half3 view,Light light)
            {
                // Rows hold seconds from the lip. A narrow surface streak at
                // the crest naturally becomes a longer streak near the foot.
                float age=i.uv.y-t;
                float u=i.uv.x;
                half4 fold=IslandRipple(float2(u*.7,age*.48));
                float strand=u+(fold.g-.5)*.045;
                half4 thread=IslandRipple(float2(strand*3.48,age*.36));
                half4 churn=IslandRipple(float2(strand*1.75,age*1.32));
                half4 roll=IslandRipple(float2(strand*.39,age*.27));
                half packets=smoothstep(.33,.79,.62*roll.a+.38*churn.a);
                half lines=smoothstep(.32,.68,.6*thread.a+.4*fold.r);
                // Seen through the returning plume, the dense core below the
                // lip stays blue-green so individual white jets are legible.
                half base=smoothstep(.60,1.,i.data.g);
                half aeration=saturate(.035 + .38*lines + .47*packets*lines
                                      +.27*smoothstep(.4,.78,churn.a) + i.data.b*.58);
                aeration*=1.-base*(.63-.23*lines);
                half3 dark=half3(.008,.20,.29)+half3(.06,.22,.21)*fold.a;
                half3 froth=half3(.81,1.,1.);
                half3 n=normalize(i.surface.xyz+half3(fold.r-.5,churn.g-.5,thread.r-.5)*.52);
                half rim=1-saturate(abs(dot(n,view)));
                half shine=pow(saturate(abs(dot(n,SafeNormalize(view+light.direction)))),29.);
                half3 col=lerp(dark,froth,aeration);
                col+=half3(.27,.26,.18)*shine+rim*rim*.045;
                half glint=smoothstep(.57,.81,.56*thread.g+.44*churn.r)*lines;
                half sparkle=dot(IslandWaterImpulse(i.world),half2(.35,.52));
                col+=half3(1.,.88,.59)*glint*(.21+sparkle);
                return col;
            }

            half3 River(Output i,float t,half3 view,Light light)
            {
                float2 metres=RiverCoordinates(i.uv);
                // The wet beach covers part of the outer water grid. Follow the
                // actual sand contact so backwash traces each point and inlet.
                half bank=max(0.,(1.-abs(i.uv.x)-i.data.r)*6.-.65*i.surface.w);
                half3 col=IslandPool(i.world,metres,float2(0,1),t,t*1.94,
                    half3(.012,.35,.42),normalize(i.surface.xyz),view,light,.41,
                    bank,i.surface.w);
                // Hot springs remain turquoise even underneath overhanging basalt.
                col=col*half3(.89,.97,.94)+half3(.005,.102,.069);
                float2 p=i.data.gb;
                float d=PoolRadius(p);
                float2 outward=p*rsqrt(max(.05,dot(p,p)));
                float2 turbulent=metres*.32 - outward*.11*sin(d*3.8-t*6.2) - t*float2(.12,.58);
                half4 foam=IslandRipple(turbulent);
                half4 bubbles=IslandRipple(turbulent*2.18-t*float2(.21,.32));
                half shoal=1.-smoothstep(.06,.98,bank+.28*(foam.a-.5));
                half lip=1.-smoothstep(.01,.18,bank);
                col=lerp(col,half3(.20,.60,.38)+.21*bubbles.a,shoal*.38);
                col*=1.-.24*lip;
                half crest=sin(d*6.-t*8.+(foam.r-.5)*4.);
                half broken=saturate((.54*foam.a+.46*bubbles.a)*1.44-.16);
                half boil=1.-smoothstep(.43,1.82,d+.52*(foam.r-.5));
                half wash=1.-smoothstep(1.05,3.8,d);
                half spray=boil*(.51+.7*broken)+wash*saturate(crest)*smoothstep(.37,.83,broken);
                half strength=saturate(spray)*i.data.a;
                return lerp(col,half3(.69,.94,.93)+.31*broken,strength);
            }

            half4 Frag(Output i):SV_Target
            {
                Light light=GetMainLight();
                float t=IslandWaterClock();
                half3 view=GetWorldSpaceNormalizeViewDir(i.world);
                half3 col;
                if(i.data.r>.5) col=Sheet(i,t,view,light);
                else col=River(i,t,view,light);
                return half4(MixFog(col,i.fog),1);
            }
            ENDHLSL
        }
    }
}
