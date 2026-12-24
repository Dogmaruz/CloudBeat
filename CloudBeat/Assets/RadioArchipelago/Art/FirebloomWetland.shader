Shader "RadioArchipelago/Firebloom water garden"
{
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
            #include "IslandWaveMotion.hlsl"
            #include "IslandWaterResponse.hlsl"

            float4 _RA_WeatherParams;

            struct Input
            {
                float3 position : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                half4 colour : COLOR;
            };
            struct Output
            {
                float4 clip : SV_POSITION;
                half3 tint : COLOR;
                half fog : TEXCOORD0;
            };

            Output Vert(Input v)
            {
                Output o;
                float t = _RA_WeatherParams.x > .5 ? _RA_WeatherParams.z : _Time.y;
                float3 p = TransformObjectToWorld(v.position);
                half3 n = TransformObjectToWorldNormal(v.normal);
                half glint = 0;
                if (v.uv.y >= 0)
                {
                    // Same signed arc coordinates, three waves and landing impulse
                    // as FirebloomWater. The blossom shares its leaf centre's phase.
                    float2 metres = float2(v.uv.x * 6., -v.uv.y);
                    float bank = (1. - abs(v.uv.x)) * 6.;
                    p.y += .70 * IslandWaveHeight(metres, float2(0,1), t, bank) + IslandLandingHeight(p);
                    if (v.colour.a < .34h)
                        glint = .50h + .48h * sin(t*3.1 + metres.x*3. + metres.y*4.8);
                }
                else if (v.uv.x > 0)
                {
                    // Reed roots are fixed; the rush heads bend with the same phase
                    // as their stems. A passing courier adds a short, gentle gust.
                    float wind = sin(t*1.67 + p.x*.32 + p.z*.25 + v.uv.y*.43);
                    wind += .31*sin(t*3.45 + v.uv.y*1.26);
                    float lean = v.uv.x*v.uv.x * (.064 + .032*IslandWaterImpulse(p).x);
                    p.xz += float2(wind, wind*.54 + .23*sin(t*2.2 + v.uv.y))*lean;
                }
                Light sun = GetMainLight();
                half wrap = abs(dot(n,sun.direction));
                half3 soft = half3(.61,.67,.67) + sun.color*(.24h + .35h*wrap);
                o.tint = lerp(v.colour.rgb * soft,half3(.81,1.,.98),glint);
                o.clip = TransformWorldToHClip(p);
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                return half4(MixFog(i.tint,i.fog),1);
            }
            ENDHLSL
        }
    }
}
