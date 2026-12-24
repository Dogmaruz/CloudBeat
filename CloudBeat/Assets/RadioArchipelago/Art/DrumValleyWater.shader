Shader "RadioArchipelago/Drum Valley Pools"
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
                float3 position : POSITION;
                float3 normal : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Output
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                half4 surface : TEXCOORD1;
                half3 bankLeafFog : TEXCOORD2;
                half3 color : COLOR;
            };

            Output Vert(Input v)
            {
                Output o;
                float3 world = TransformObjectToWorld(v.position);
                float t = IslandWaterClock();
                // This shallow channel is only 22 cm deep. The pad and its flower
                // use the same local water displacement and touchdown ripples.
                float3 wave = IslandWaveSurface(world.xz, float2(.8,.6), t, v.uv.x) * .22;
                world.y += wave.x + .39 * IslandLandingHeight(world);
                o.world = world;
                o.position = TransformWorldToHClip(world);
                o.bankLeafFog = half3(v.uv, ComputeFogFactor(o.position.z));
                o.surface = half4(v.uv.y > .5 ? TransformObjectToWorldNormal(v.normal)
                    : normalize(float3(-wave.y, 1, -wave.z)), wave.x);
                o.color = v.color.rgb;
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                Light sun = GetMainLight();
                half3 color;
                if (i.bankLeafFog.y > .5)
                {
                    half light = abs(dot(i.surface.xyz, sun.direction));
                    color = i.color * (half3(.57,.65,.64) + sun.color * (.22h + .38h * light));
                }
                else
                {
                    float time = IslandWaterClock();
                    float bank = i.bankLeafFog.x;
                    half3 view = GetWorldSpaceNormalizeViewDir(i.world);
                    half3 stream = IslandPool(i.world, i.world.xz, float2(.8,.6), time, time * .24,
                        half3(.018,.28,.32), normalize(i.surface.xyz), view, sun, .16, bank, i.surface.w);
                    half grain = IslandRipple(i.world.xz * .61).a - .5h;
                    half shoal = max(0, bank + grain*.24h);
                    half shore = 1 - smoothstep(.06h, 1.36h, shoal);
                    half3 sand = lerp(half3(.08,.27,.25), half3(.44,.55,.18), shore);
                    color = lerp(stream, sand, .14h + shore*.31h);
                    color *= .68h + .32h*smoothstep(.03h,.28h,shoal);
                    color += half3(.14h,.18h,.10h)*smoothstep(.02h,.14h,shoal)
                        *(1-smoothstep(.14h,.21h,shoal))*saturate(.6h+grain);
                }
                return half4(MixFog(color, i.bankLeafFog.z), 1);
            }
            ENDHLSL
        }
    }
}

