Shader "RadioArchipelago/Sunlit Vapour"
{
    Properties
    {
        _CloudVolume ("Density and skylight", 3D) = "black" {}
        _Turbulence ("Weather", 2D) = "gray" {}
        _Island ("Island", Float) = 0
        _CloudTime ("Local wind time", Float) = 0
        _CloudProfile ("Width, crown, seed, altitude", Vector) = (.5,.5,.5,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-40" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "WaterVapour"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE3D(_CloudVolume);
            SAMPLER(sampler_CloudVolume);
            TEXTURE2D(_Turbulence);
            SAMPLER(sampler_Turbulence);
            CBUFFER_START(UnityPerMaterial)
                float _CloudTime, _Island;
            CBUFFER_END
            UNITY_INSTANCING_BUFFER_START(Clouds)
                UNITY_DEFINE_INSTANCED_PROP(float4, _CloudProfile)
            UNITY_INSTANCING_BUFFER_END(Clouds)

            struct Input
            {
                float3 pos : POSITION;
                float4 volume : TEXCOORD0;
                float4 scale : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                float4 uvw : TEXCOORD0;
                float3 viewRay : TEXCOORD1;
                float3 world : TEXCOORD3;
                float4 profile : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Output Vert(Input v)
            {
                Output o = (Output)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float4 shape = UNITY_ACCESS_INSTANCED_PROP(Clouds, _CloudProfile);
                float3 p = v.pos;
                // Sky shapes can billow upward. On the route the silhouette
                // only recedes inside the mesh tested for tile clearance.
                float height = lerp(.79, 1.0, shape.y) + shape.w * .19;
                float width = lerp(.87, 1.0, shape.x) + shape.w * .14;
                float3 stretch = float3(width, height, width);
                p.xz *= width;
                p.y = v.scale.w + (p.y-v.scale.w)*stretch.y;
                o.world = TransformObjectToWorld(p);
                o.pos = TransformWorldToHClip(o.world);
                o.uvw = v.volume;
                float3 view = unity_OrthoParams.w > .5 ? -UNITY_MATRIX_V[2].xyz : o.world - GetCameraPositionWS();
                o.viewRay = TransformWorldToObjectDir(view, false) * v.scale.xyz / stretch;
                o.profile = shape;
                return o;
            }

            half4 Frag(Output v) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(v);
                float3 ray = normalize(v.viewRay);
                float3 eye = GetWorldSpaceNormalizeViewDir(v.world);
                float3 uvw = v.uvw.xyz;
                float2 wind = _CloudTime * float2(.0031,.0013) + v.profile.zy * float2(4.1,2.3);
                float3 mid = uvw-ray*dot(uvw-.5,ray);
                float2 surface = mid.xy + mid.z*float2(.37,.73);
                half2 ripple = SAMPLE_TEXTURE2D(_Turbulence, sampler_Turbulence, surface*.73+wind).rg - .5;
                half2 curl = SAMPLE_TEXTURE2D(_Turbulence, sampler_Turbulence, surface*1.35-wind*.57+ripple*.038).rg - .5;
                float3 warp = float3(ripple.x, ripple.y, curl.x)*.065 + float3(curl, ripple.y)*.027;
                warp.y += .034*sin(10*mid.x+v.profile.z*17+mid.z*7)*sin(6.8*mid.z+v.profile.y*9);
                float altitude = v.profile.w;
                // Integrate from the convex bounds into the optical atlas.
                float3 farSide = (step(0,ray)-uvw) / (ray + .000001);
                float lengthInBox = saturate(min(farSide.x,min(farSide.y,farSide.z)));
                #if defined(SHADER_API_MOBILE)
                    const int steps = 9;
                #else
                    const int steps = 15;
                #endif
                float stepSize = lengthInBox / steps;
                float3 stride = ray * stepSize;
                float3 samplePos = uvw + stride * (.36 + .42*ripple.y);
                half extinction = lerp(10.2, 8.5, altitude) * stepSize * (.86 + v.profile.z*.33);
                half transmission = 1;
                half scattering = 0;
                [loop] for (int i=0; i<steps; i++)
                {
                    float3 at = (samplePos-.5)*1.13+.5+warp;
                    at.z = (clamp(at.z,.011,.989)+v.uvw.w)*.2;
                    half2 density = SAMPLE_TEXTURE3D_LOD(_CloudVolume,sampler_CloudVolume,at,0).rg;
                    half absorbed = transmission * (1.0h - exp2(-density.x*extinction*1.443h));
                    scattering += absorbed*density.y;
                    transmission -= absorbed;
                    samplePos += stride;
                }
                Light sun = GetMainLight();
                float sunward = saturate(dot(-eye,sun.direction));
                half warm = _Island>2.5;
                half night = (_Island>1.5 && _Island<2.5) || (_Island>6.5 && _Island<8.5);
                half3 shade = lerp(half3(.39,.61,.83), half3(.61,.55,.56),warm);
                half3 glow = lerp(half3(1.0,.991,.95),half3(1.12,.91,.65),warm);
                shade = lerp(shade,half3(.255,.27,.57),night);
                glow = lerp(glow,half3(.93,.85,1.08),night);
                if (_Island > 6.5 && _Island < 7.5)
                {
                    shade=half3(.05,.085,.23);
                    glow=half3(.51,.42,.78);
                }
                if (_Island > 9.5 && _Island < 10.5)
                {
                    shade = half3(.44,.235,.51);
                    glow = half3(1.31,.79,.69);
                }
                half depth = 1-transmission;
                half light = scattering/max(.012h,depth);
                light = saturate(.055 + light*.86 + .24*(mid.y-.3) + curl.x*.12 + .14*sunward);
                half3 color = lerp(shade,glow,light);
                color += (.10h + .22h*sunward*sunward)*transmission*glow;
                half opacity = depth * lerp(.96h,.90h,altitude);
                float distanceToEye = length(v.world-GetCameraPositionWS());
                opacity *= smoothstep(1.0,4.0,distanceToEye);
                opacity *= 1 - smoothstep(_ProjectionParams.z*.68, _ProjectionParams.z*.99,distanceToEye);
                return half4(color*opacity,opacity);
            }
            ENDHLSL
        }
    }
}
