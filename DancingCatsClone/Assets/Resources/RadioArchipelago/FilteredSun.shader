Shader "RadioArchipelago/Filtered Sun"
{
    SubShader
    {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend One One
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/RadioArchipelago/Art/IslandSkylight.hlsl"
            struct Input { float3 position : POSITION; float4 data : TEXCOORD0; };
            struct Output
            {
                float4 position : SV_POSITION;
                half4 data : TEXCOORD0;
                half3 tint : TEXCOORD1;
                float3 source : TEXCOORD2;
            };

            Output Vert(Input v)
            {
                Output o;
                float3 anchor = TransformObjectToWorld(v.position);
                float3 toEye = GetCameraPositionWS() - anchor;
                float distanceToEye = length(toEye);
                float width = v.data.z;
                float phase = v.data.w;
                float t = _RA_WeatherParams.z;
                half moon = abs(_RA_WeatherParams.y - 2) < .1;
                half amber = _RA_WeatherParams.y > 2.5;
                float2 uv = v.data.xy;
                float3 position = anchor;
                half visibility = smoothstep(5,11,distanceToEye)*(1-smoothstep(29,48,distanceToEye));
                o.tint = lerp(half3(1,.79,.43),half3(1,.55,.18),amber);
                o.tint = lerp(o.tint,half3(.43,.64,1),moon);
                o.source = 0;
                if (width < -1)
                {
                    // Same azimuth as the sky. No pass over the whole view.
                    float3 axis = CelestialDirection(_RA_WeatherParams.y,moon);
                    float4 clip = mul(UNITY_MATRIX_VP,float4(axis,0));
                    float2 ndc = clip.xy/max(.01,clip.w);
                    float2 radial = uv*float2(1,2)-float2(0,1);
                    float aspect = _ScaledScreenParams.y/_ScaledScreenParams.x;
                    half strength = saturate(clip.w*4)*(1-moon);
                    strength *= 1-smoothstep(1.05,1.58,max(abs(ndc.x),abs(ndc.y)));
                    o.position = strength > 0
                        ? float4(ndc+radial*float2(aspect,1)*.92, UNITY_NEAR_CLIP_VALUE, 1)
                        : float4(-2,-2,0,1);
                    o.source.xy = ndc*.5+.5;
                    o.data = half4(radial,strength,width);
                    return o;
                }
                // Only nearby shafts and particles reach rasterisation.
                if (visibility <= 0)
                {
                    o.position = float4(-2,-2,0,1);
                    o.data = 0;
                    return o;
                }
                if (width > 0)
                {
                    float3 incident = normalize(GetMainLight().direction + float3(0,.06,0));
                    float3 across = SafeNormalize(cross(incident,toEye));
                    float length = 13 + 3*phase;
                    float flutter = sin(t*.43+phase);
                    position += incident*(length*uv.y-1.6);
                    position += across*(width*uv.x*(1-uv.y*.63) + flutter*.4);
                    float alignment = saturate(dot(incident,-toEye/distanceToEye));
                    visibility *= (.58+.40*alignment)*(.85+.15*flutter);
                    visibility *= lerp(.245,.061,moon);
                    o.source = position;
                }
                else
                {
                    float symbol = t * (.37+phase*.06)+phase*3;
                    position += float3(sin(symbol),.64*sin(.81*symbol+phase),cos(symbol*1.1));
                    position += (UNITY_MATRIX_V[0].xyz*uv.x + UNITY_MATRIX_V[1].xyz*(uv.y*2-1))*(-width);
                    visibility *= smoothstep(-.38,.95,sin(t*1.45+phase*12))*.75;
                }
                o.position = TransformWorldToHClip(position);
                o.data = half4(uv,visibility,width);
                return o;
            }

            // Integrate light through real gaps in foliage, cliffs and roofs.
            // UVs here are pixel-space texture coordinates including the RT flip.
            half SunThroughLeaves(float2 uv, float2 centre, half2 local)
            {
                float depth = LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
                float r2 = dot(local,local);
                if (r2 >= 1 || depth < 8) return 0;
                float farPlane = _ProjectionParams.z;
                half transmitted = 0;
                float jitter = frac(52.982 * frac(dot(uv*_ScaledScreenParams.xy,float2(.06711,.005837))));
                #if defined(SHADER_API_MOBILE)
                    const int taps = 5;
                #else
                    const int taps = 9;
                #endif
                UNITY_UNROLL
                for (int i=0; i<taps; ++i)
                {
                    float f = .13+.86*(i+jitter)/taps;
                    float2 sampleUV = lerp(uv,centre,f);
                    float sky = LinearEyeDepth(SampleSceneDepth(saturate(sampleUV)),_ZBufferParams);
                    transmitted += smoothstep(farPlane*.65,farPlane*.96,sky);
                }
                transmitted /= taps;
                half falloff = 1-r2;
                half edge = 1-smoothstep(farPlane*.65,farPlane*.96,depth);
                half ray = transmitted*falloff*falloff*(.052+.23*edge);
                half glow = exp2(-r2*53)*transmitted*.29;
                return (glow+ray)*smoothstep(8.,20.,depth);
            }

            half4 Frag(Output v) : SV_Target
            {
                half x = v.data.x;
                half y = v.data.y;
                half alpha = v.data.z;
                if (v.data.w < -1)
                {
                    float2 centre = v.source.xy;
                    #if UNITY_UV_STARTS_AT_TOP
                        centre.y = 1-centre.y;
                    #endif
                    alpha *= SunThroughLeaves(GetNormalizedScreenSpaceUV(v.position),centre,v.data.xy);
                }
                else if (v.data.w > 0)
                {
                    half band = saturate(1-x*x);
                    float3 p = v.source;
                    Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                    float2 projected = p.xz-p.y*sun.direction.xz/max(.22,sun.direction.y);
                    float2 drift = float2(.015,.006)*_RA_WeatherParams.z;
                    half2 haze = SAMPLE_TEXTURE2D(_RA_WeatherMap,sampler_RA_WeatherMap,projected*.046+drift).rg;
                    half gaps = smoothstep(.25,.74,haze.x*.76+haze.y*.24);
                    half shafts = (.26+.74*gaps)*(.20+.80*sun.shadowAttenuation);
                    alpha *= shafts*band*band*smoothstep(0,.19,y)*(1-smoothstep(.43,1,y));
                }
                else
                {
                    half2 uv = half2(x,y*2-1);
                    half rr = dot(uv,uv);
                    half halo = saturate(1-rr);
                    alpha *= halo*halo*.18 + .95*saturate(1-rr*12);
                }
                return half4(v.tint*alpha,0);
            }
            ENDHLSL
        }
    }
}
