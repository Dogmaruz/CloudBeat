Shader "RadioArchipelago/Star Grove Spring"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        // These globals come from IslandStagePresentation. The song clock,
        // unlike _Time, stops at the exact phase when the game is paused.
        float4 _RA_SkyTime, _RA_WeatherParams;
        float3 _LightDirection;

        struct Input
        {
            float3 p:POSITION;
            float3 n:NORMAL;
            float2 star:TEXCOORD0;
            float4 foot:TEXCOORD1;
            float2 note:TEXCOORD2;
            half4 color:COLOR;
        };
        struct Output
        {
            float4 clip:SV_POSITION;
            half4 tint:COLOR;
            half fog:TEXCOORD0;
        };

        // One compression, a quick lift to the beat and two smaller overshoots.
        // Each join has zero velocity, including the return to the rest pose.
        float Spring(float t)
        {
            return -.24*smoothstep(-.86,-.47,t)
                   +1.24*smoothstep(-.47,0.,t)
                   -1.19*smoothstep(0.,.50,t)
                   +.34*smoothstep(.50,.90,t)
                   -.19*smoothstep(.90,1.26,t)
                   +.04*smoothstep(1.26,1.62,t);
        }

        Output Project(Input v, bool shadow)
        {
            Output o;
            float t=_RA_SkyTime.y-v.note.x;
            float part=v.note.y;
            float h=v.foot.w;
            float3 local=v.p-v.foot.xyz;
            float spring=0.;
            bool alive=_RA_WeatherParams.x>.5 && abs(_RA_WeatherParams.y-7.)<.1;
            if(alive && t>-.86 && t<1.62) spring=Spring(t);
            float3 normal=v.n;
            float3 origin=TransformObjectToWorld(v.p);
            half energy=max(0.,spring);
            half3 tint=v.color.rgb;
            if(part<2.5)
            {
                float anchor=part<.5 ? smoothstep(0.,.45*h,local.y) : 1.;
                float width=part<.5 ? 1.-.19*spring*anchor :
                    1.+.14*energy+.51*max(0.,-spring);
                float rise=.97*spring;
                float height=1.+(part<.5 ? rise*anchor : .15*spring);
                local.xz*=width;
                if(part<.5) local.y*=height;
                else local.y=.81*h*(1.+rise)+(local.y-.81*h)*height;
                origin=TransformObjectToWorld(v.foot.xyz+local);
                normal=TransformObjectToWorldNormal(normal/float3(width,height,width));
                if(part<1.5)
                {
                    Light sun=GetMainLight();
                    half nl=saturate(dot(normal,sun.direction)*.5h+.5h);
                    half edge=1.-abs(dot(normal,GetWorldSpaceNormalizeViewDir(origin)));
                    half3 sky=half3(.25,.33,.52)+.22*saturate(normal.y);
                    tint*=sky+(.13+.62*nl)*sun.color;
                    tint+=v.color.rgb*(.25*energy+.18*edge*edge);
                }
                else tint=tint*(1.15+.81*energy)+half3(.065,.037,.018);
            }
            else
            {
                // Nine tiny four-point spores follow separate ballistic arcs
                // instead of detaching static spot lights from the cap.
                float i=part-3.;
                float a=i*2.399963+v.note.x*.69;
                float seed=frac(i*.381966+v.note.x*.31);
                float age=saturate((t+.018-.084*seed)/(.95+.48*seed));
                float glow=4.*age*(1.-age);
                float radius=(.073+.057*seed)*glow;
                float scatter=h*(.042+.51*age);
                float3 d=float3(sin(a),0,cos(a));
                float up=h*(.784+age*(1.37+.55*seed)-2.38*age*age);
                origin+=d*scatter+float3(0,up,0);
                float2 sparkle=v.star*float2(.76,1.);
                origin+=mul((float3x3)UNITY_MATRIX_I_V,float3(sparkle*radius,0));
                if(shadow || !alive || age<=0. || age>=1.) origin=TransformObjectToWorld(v.foot.xyz);
                normal=float3(0,1,0);
                tint*=1.14+.62*glow;
            }
            if(shadow)
            {
                o.clip=TransformWorldToHClip(ApplyShadowBias(origin,normal,_LightDirection));
                #if UNITY_REVERSED_Z
                    o.clip.z=min(o.clip.z,o.clip.w*UNITY_NEAR_CLIP_VALUE);
                #else
                    o.clip.z=max(o.clip.z,o.clip.w*UNITY_NEAR_CLIP_VALUE);
                #endif
            }
            else o.clip=TransformWorldToHClip(origin);
            o.tint=half4(tint,1);
            o.fog=ComputeFogFactor(o.clip.z);
            return o;
        }
        Output Vert(Input v) { return Project(v,false); }
        Output Cast(Input v) { return Project(v,true); }
        half4 Frag(Output i):SV_Target { return half4(MixFog(i.tint.rgb,i.fog),1); }
        half4 Depth(Output i):SV_Target { return 0; }
        ENDHLSL
        Pass
        {
            Name "Spring"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Depth
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Cast
            #pragma fragment Depth
            ENDHLSL
        }
    }
}
