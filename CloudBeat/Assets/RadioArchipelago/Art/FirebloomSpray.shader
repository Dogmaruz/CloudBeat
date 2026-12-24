Shader "RadioArchipelago/Firebloom Spray"
{
    Properties
    {
        _RippleNormal ("Whitewater turbulence", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent+7" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "IslandWaterResponse.hlsl"
            TEXTURE2D(_RippleNormal);
            SAMPLER(sampler_RippleNormal);
            float4 _RA_WeatherParams;

            struct Input
            {
                float3 anchor:POSITION;
                float2 span:TEXCOORD0;
                float4 data:COLOR;
            };
            struct Output
            {
                float4 position:SV_POSITION;
                float4 shape:TEXCOORD0;
                half4 amounts:TEXCOORD1;
            };

            Output Vert(Input v)
            {
                Output o;
                float3 p=TransformObjectToWorld(v.anchor);
                float energy=dot(IslandWaterImpulse(p),float2(.55,.45));
                float t=_RA_WeatherParams.x>.5 ? _RA_WeatherParams.z : _Time.y;
                float seed=frac(dot(p,float3(11.763,7.036,4.967)));
                float mode=floor(v.data.r*5.+.5);
                float3 velocity=v.data.gab*float3(6.,10.,6.)-float3(3.,0.,3.);
                float radius=abs(v.span.x);
                bool mist=mode==3.;
                bool strand=mode==4.;
                bool ribbon=mode==1. || strand;
                // Coherent jets lift a sheet of white water; the smaller drops
                // clear its edge before breaking away under gravity.
                if(mode<1.5)
                {
                    velocity.y*=mode<.5?1.32:1.41;
                    velocity.xz*=mode<.5?1.29:1.25;
                }
                else if(mode==2.) velocity.y*=1.24;
                float duration=mist ? 1.6+seed*.35 : (strand ? velocity.y : velocity.y*(2/9.81));
                duration=max(duration,.16);
                float age=frac(t/duration+seed);
                float seconds=age*duration;
                float fade=smoothstep(0,.085,age)*(1.-smoothstep(.72,1.,age));
                float2 uv=float2(sign(v.span.x),v.span.y);
                if (ribbon)
                {
                    // Extrude backwards along the ballistic path instead of stretching
                    // a straight sprite. Foam sheets break apart as the jets crest.
                    float span=strand?.26:min(seconds,.44)*(1.-.83*smoothstep(.31,.59,age));
                    seconds=max(0.,seconds-v.span.y*span);
                    if(strand) velocity.y=0;
                    else fade*=1.-smoothstep(.48,.76,age);
                }
                else uv.y=sign(v.span.y);
                float3 displacement=velocity*seconds;
                float3 right=UNITY_MATRIX_V[0].xyz;
                float3 up=UNITY_MATRIX_V[1].xyz;
                if(!mist)
                {
                    displacement.y-=4.905*seconds*seconds;
                    velocity.y-=9.81*seconds;
                }
                // Keep the splash anchored at both ends of its arc, with an
                // extra burst of height and spray as the courier passes.
                displacement.y+=max(0.,displacement.y)*energy*.16;
                p+=displacement;
                v.span.x*=1.+energy*.16;
                if(!ribbon) v.span.y*=1.+energy*.16;
                if(ribbon || mode==0.)
                {
                    float2 projected=float2(dot(right,velocity),dot(up,velocity));
                    float speed=length(projected);
                    float2 axis=speed>.001?projected/speed:float2(0,1);
                    float2 normal=float2(axis.y,-axis.x);
                    float2 offset;
                    if(ribbon)
                    {
                        float tip=sin(v.span.y*3.14159);
                        float spread=strand ? .35+tip :
                            (.24+1.6*tip+1.4*v.span.y)*(1.36-age*.58);
                        offset=normal*v.span.x*spread;
                    }
                    else
                    {
                        offset=normal*v.span.x*1.49+axis*v.span.y*(1.46+.21*speed);
                    }
                    p+=right*offset.x+up*offset.y;
                }
                else
                {
                    if(mist)
                    {
                        p.xz+=float2(sin(seed*24.+seconds*2.5),cos(seed*12.+seconds*.96))*.31;
                        fade*=1.-age*.79;
                    }
                    p+=(right*v.span.x+up*v.span.y*(mist?1.18:1.09))*(mist?.68+age:1.26+age*.48);
                }
                float distance=length(_WorldSpaceCameraPos-p);
                fade*=1.-smoothstep(46.,94.,distance);
                o.position=TransformWorldToHClip(p);
                o.shape=float4(uv,seed,mode);
                o.amounts=half4(fade,age,ComputeFogFactor(o.position.z),seconds);
                return o;
            }

            half4 Frag(Output input):SV_Target
            {
                float2 uv=input.shape.xy;
                float seed=input.shape.z;
                float mode=input.shape.w;
                half alpha=input.amounts.x;
                half3 tint=half3(.91,1.,1.);
                if(mode<.5)
                {
                    half core=saturate(1.-dot(uv,uv));
                    tint=lerp(IslandBubbleTint(uv,input.amounts.y),half3(1.17,1.21,1.15),smoothstep(.16,.76,core));
                    alpha*=smoothstep(.00,.32,core);
                }
                else
                {
                    float2 at=uv*.21+seed*float2(3.11,7.19)+input.amounts.w*float2(.22,-.31);
                    half4 noise=SAMPLE_TEXTURE2D(_RippleNormal,sampler_RippleNormal,at);
                    half burst=smoothstep(.23,.69,.68*noise.a+.32*noise.r);
                    if(mode<1.5 || mode>3.5)
                    {
                        half body=saturate(1.-uv.x*uv.x+(noise.r-.5)*.49);
                        half border=smoothstep(.03,.62,body);
                        tint=lerp(half3(.11,.59,.65),half3(1.14,1.15,1.08),border);
                        alpha*=smoothstep(.01,.4,body)*smoothstep(0,.15,uv.y)
                            *(1.-smoothstep(.77,1.,uv.y))*(.36+.64*burst);
                    }
                    else
                    {
                        half edge=saturate(1.-dot(uv,uv)+(noise.r-.5)*.27);
                        half height=burst*.66+noise.g*.31;
                        half bubble=smoothstep(.15,.72,height);
                        if(mode<2.5)
                        {
                            alpha*=smoothstep(.05,.65,edge)*(.16+.73*bubble);
                            tint=lerp(half3(.10,.51,.60),half3(1.,1.,1.),bubble*.4+edge*.6);
                        }
                        else alpha*=edge*edge*(.08+.11*burst);
                    }
                }
                return half4(MixFog(tint,input.amounts.z)*alpha,alpha);
            }
            ENDHLSL
        }
    }
}
