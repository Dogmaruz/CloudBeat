Shader "RadioArchipelago/Waterfall Spindrift"
{
    Properties
    {
        _Weather ("Turbulence", 2D) = "gray" {}
        _SprayClock ("Local water clock", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+6" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Aerated water"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/RadioArchipelago/Art/IslandWaterResponse.hlsl"
            TEXTURE2D(_Weather);
            SAMPLER(sampler_Weather);
            CBUFFER_START(UnityPerMaterial)
                float _SprayClock;
            CBUFFER_END

            struct Input
            {
                float3 anchor : POSITION;
                float4 shape : TEXCOORD0; // corner or stream distance, phase, mode
                float4 motion : TEXCOORD1;
                float2 life : TEXCOORD2;
            };
            struct Output
            {
                float4 position : SV_POSITION;
                float4 shape : TEXCOORD0;
                half4 amounts : TEXCOORD1;
            };

            Output Vert(Input v)
            {
                Output o;
                float3 p = TransformObjectToWorld(v.anchor);
                float2 uv = v.shape.xy;
                float seed = v.shape.z;
                float mode = v.shape.w;
                float time = _SprayClock;
                float age = 0;
                float opacity;
                float energy = dot(IslandWaterImpulse(p),float2(.58,.42));
                if (mode < .5)
                {
                    float stream = max(0,uv.y);
                    // Inverse distance-to-time for a jet under gravity: the
                    // same packet elongates as it accelerates below the roll.
                    float fallTime = 2*stream/(4.8 + sqrt(23.04 + 13.4*stream));
                    uv.y = (min(0,uv.y)/4.8 + fallTime) - time;
                    float sway = sin(uv.y*8 + seed*78) + .43*sin(uv.y*13 + seed*25);
                    p += v.motion.xyz*sway*(.028+.052*v.life.x+.036*energy);
                    opacity = v.motion.w * (.5 + .24*v.life.x + .21*energy);
                }
                else
                {
                    age = frac(time*v.life.y+seed);
                    float seconds = v.life.x*age;
                    float3 velocity = v.motion.xyz;
                    float radius = v.motion.w * (1. + energy*.25);
                    float3 right = UNITY_MATRIX_V[0].xyz;
                    float3 up = UNITY_MATRIX_V[1].xyz;
                    if (mode == 4.)
                    {
                        // Only the one real plunge pool receives spreading rings.
                        p.xz += uv*radius*(.21+age);
                        p.y += .035*sin(time*5+seed*22);
                        opacity = .55 * smoothstep(0,.15,age)*(1-age);
                    }
                    else
                    {
                        bool mist = mode == 3.;
                        bool drop = mode == 1.;
                        bool jet = mode == 5.;
                        bool bubble = mode == 6.;
                        if (jet)
                        {
                            float tail=min(seconds,.42)*(1.-.86*smoothstep(.33,.64,age));
                            seconds=max(0.,seconds-uv.y*tail);
                        }
                        float accel = mist ? 0 : (mode==2. ? 6.7 : 9.81);
                        float3 offsetWS=velocity*seconds;
                        offsetWS.y-=accel*seconds*seconds*.5;
                        // Preserve the launch time and the return to water.
                        // Only lift the part of a splash above its emitter.
                        offsetWS.y+=max(0.,offsetWS.y)*(.24*energy);
                        offsetWS.xz*=1.+.11*energy;
                        p+=offsetWS;
                        velocity.y -= accel*seconds;
                        if (drop || jet)
                        {
                            float2 projected = float2(dot(velocity,right),dot(velocity,up));
                            float speed = length(projected);
                            float2 dir = speed > .001 ? projected/speed : float2(0,1);
                            float2 across = float2(dir.y,-dir.x);
                            float width=(.23+1.6*sin(3.14159*uv.y)+1.4*uv.y)*(1.26-.53*age);
                            float2 offset = jet ? uv.x * across * width :
                                uv.x * across * .82 + uv.y * dir * (1.23+.14*speed);
                            p += (right*offset.x + up*offset.y)*radius;
                        }
                        else if (bubble)
                        {
                            p+=(right*uv.x+up*uv.y)*radius*(.54+.77*sin(3.14159*age));
                        }
                        else
                        {
                            float swirl = sin(seconds*3.1+seed*72);
                            if (mist) p += float3(swirl*.41,seconds*.23,cos(seconds+seed*38)*.37);
                            p += (right*uv.x + up*uv.y*(mist ? .96 : 1.11))*radius*(.63+age*.91);
                        }
                        opacity = smoothstep(0,.10,age)*(1-smoothstep(.42,1,age));
                        if(jet) opacity*=1.-smoothstep(.42,.71,age);
                        else opacity *= drop ? .98 : (mist ? .28 : (bubble ? .89 : .76));
                    }
                }
                float range = distance(p,GetCameraPositionWS());
                opacity *= smoothstep(1.7,5.2,range)*(1-smoothstep(63,100,range));
                o.position = TransformWorldToHClip(p);
                o.shape = float4(uv,seed,mode);
                o.amounts = half4(opacity,age,ComputeFogFactor(o.position.z),energy);
                return o;
            }

            half4 Frag(Output v) : SV_Target
            {
                float2 uv = v.shape.xy;
                half opacity = v.amounts.x;
                float seed = v.shape.z;
                float mode = v.shape.w;
                half3 colour = half3(.88,.975,1);
                if (mode < .5)
                {
                    float2 at = float2(uv.x*.034+seed*3.64,uv.y*.42+seed*.79);
                    half2 motion = SAMPLE_TEXTURE2D(_Weather,sampler_Weather,at).rg;
                    half body = smoothstep(.29,.69,motion.r*.7+motion.g*.3);
                    half narrow = saturate(1-uv.x*uv.x);
                    opacity *= narrow*narrow*(.08+.91*body);
                    colour = lerp(half3(.47,.81,.94),half3(1.,1.,.98),motion.g);
                    colour += half3(.39,.29,.12)*v.amounts.w*body;
                }
                else if (mode < 1.5)
                {
                    half coverage = saturate(1-dot(uv,uv));
                    opacity *= smoothstep(.045,.49,coverage);
                    colour = lerp(half3(.34,.75,.91),half3(1.16,1.14,1.06),coverage);
                }
                else if (mode>5.5)
                {
                    half coverage=saturate(1-dot(uv,uv));
                    opacity*=smoothstep(.025,.27,coverage);
                    colour=IslandBubbleTint(uv,v.amounts.y);
                }
                else
                {
                    float2 at = uv*.17 + seed*float2(7.23,1.52) + v.amounts.y*float2(.072,-.13);
                    half2 mist = SAMPLE_TEXTURE2D(_Weather,sampler_Weather,at).rg;
                    half breakup = .71*mist.r+.29*mist.g;
                    half rr = dot(uv,uv);
                    if (mode > 4.5)
                    {
                        half crest = saturate(1-uv.x*uv.x+(mist.g-.5)*.49);
                        opacity*=smoothstep(.03,.46,crest)*smoothstep(0,.17,uv.y)
                            *(1.-smoothstep(.72,1.,uv.y))*(.36+.64*breakup);
                        colour=lerp(half3(.15,.55,.72),half3(1.12,1.15,1.09),crest);
                    }
                    else if (mode < 3.5)
                    {
                        half soft = saturate(1-rr);
                        if (mode<2.5)
                        {
                            opacity*=smoothstep(.07,.77,soft)*smoothstep(.09,.59,breakup);
                            colour=lerp(half3(.20,.64,.77),half3(1.,1.,1.),saturate(.51*soft+.72*breakup));
                        }
                        else
                        {
                            opacity*=soft*soft*smoothstep(.03,.61,breakup);
                            colour=lerp(half3(.61,.86,.96),half3(1.,.97,.94),breakup);
                        }
                    }
                    else
                    {
                        half edge = abs(rr-.62 + (mist.r-.5)*.24);
                        opacity *= (1-smoothstep(.03,.24,edge))*smoothstep(.2,.6,breakup);
                    }
                }
                return half4(MixFog(colour,v.amounts.z)*opacity,opacity);
            }
            ENDHLSL
        }
    }
}
