Shader "RadioArchipelago/Amber Flow Water"
{
    Properties
    {
        _BaseColor ("Clear water", Color) = (.12,.48,.50,1)
        _FoamColor ("Aerated water", Color) = (.86,.97,.94,1)
        _UseLakeSurface ("Joined lake region in UV1", Range(0,1)) = 0
        _LakeColor ("Clear lake tint", Color) = (.10,.52,.57,1)
        _CurrentSpeed ("Downstream metres per second", Range(.1,10)) = 4.8
        _FoamStrength ("Travelling foam", Range(0,1)) = .85
        _RippleNormal ("Ripple normal data", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        // One connected sheet and one render mode from the stream to the foot.
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha
        // Depth keeps the rear of the curved water volume behind the front.
        ZWrite On
        Pass
        {
            Name "ContinuousAmberWater"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_RippleNormal); SAMPLER(sampler_RippleNormal);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _FoamColor, _LakeColor;
                float _CurrentSpeed, _FoamStrength, _UseLakeSurface;
            CBUFFER_END

            #include "IslandWaterOptics.hlsl"
            struct Attributes
            {
                float4 positionOS:POSITION;
                float3 normalOS:NORMAL;
                float2 uv:TEXCOORD0;
                float2 region:TEXCOORD1;
                float3 flow:TEXCOORD2;
                half4 color:COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 normal:TEXCOORD1;
                float2 uv:TEXCOORD2;
                half4 state:TEXCOORD3; // lake, downstream fade, wave height, fog
                half4 current:TEXCOORD4; // XZ direction, bank distance, shell depth
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings o=(Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input); UNITY_TRANSFER_INSTANCE_ID(input,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = TransformObjectToWorld(input.positionOS.xyz);
                float3 normal = TransformObjectToWorldNormal(input.normalOS);
                // Keep one continuous projected wave field over the lake. Only
                // the physical bend of the welded sheet reveals the waterfall.
                float horizontal = smoothstep(.44, .994, abs(normal.y));
                float lake = _UseLakeSurface > .5 ? max(1 - saturate(input.region.x), horizontal) : 0;
                bool fitted = dot(input.flow.xy, input.flow.xy) > .5;
                float2 direction = fitted ? input.flow.xy : float2(1, 0);
                float bank = fitted ? input.region.y : 2;
                float clock = IslandWaterClock();
                float wave = IslandWaterMotion(o.world, normal, input.uv, direction, bank,
                    input.flow.z, lake, clock, clock * _CurrentSpeed);
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = normal;
                o.uv = input.uv;
                o.state = half4(lake, input.color.a, wave, ComputeFogFactor(o.positionCS.z));
                o.current = half4(direction, bank, input.flow.z);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 view = GetWorldSpaceNormalizeViewDir(input.world);
                float3 facing = normalize(input.normal);
                facing *= dot(facing, view) >= 0 ? 1 : -1;
                Light sun = GetMainLight();
                float clock = IslandWaterClock();
                float travel = clock * _CurrentSpeed;
                half lake = input.state.x;
                half3 pool = 0;
                half4 curtain = 0;
                // Transition colours over the roll. Never interpolate unrelated
                // coordinate fields, which would stretch a seam across a pool.
                if (lake > .001h)
                    pool = IslandPool(input.world, input.world.xz, input.current.xy, clock, travel * .41,
                        _LakeColor.rgb, facing, view, sun, _FoamStrength, input.current.z, input.state.z);
                if (lake < .999h)
                    curtain = IslandCurtain(input.world, input.uv, travel, _BaseColor.rgb, _FoamColor.rgb,
                        _FoamStrength, facing, view, sun);
                half3 rgb = lerp(curtain.rgb, pool, lake);
                // Tint below the waterline without darkening the falling spray.
                rgb *= lerp(1, half3(.44h, .62h, .74h), saturate(input.current.w) * lake);
                half alpha = lerp(curtain.a, 1, lake) * input.state.y;
                clip(alpha - .008h);
                return half4(MixFog(rgb, input.state.w), alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
