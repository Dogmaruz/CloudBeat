Shader "RadioArchipelago/Drum Valley Notes"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-15" }
        Cull Off
        ZWrite Off
        Blend One One
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _RA_DrumTime; // song seconds, beat position
            struct VertexData { float4 position:POSITION; float2 uv:TEXCOORD0; half4 data:COLOR; };
            struct Interpolators
            {
                float4 clip:SV_POSITION;
                float2 uv:TEXCOORD0;
                half3 data:TEXCOORD1;
            };

            Interpolators Vert(VertexData v)
            {
                Interpolators o;
                float t = _RA_DrumTime.x;
                float beats = _RA_DrumTime.y;
                float age = frac(v.data.g + beats / 3.);
                float seed = v.data.b * 6.2832;
                float3 p = TransformObjectToWorld(v.position.xyz);
                float fade = 1;
                float2 uv = v.uv;
                float3 view;
                if (v.data.r > .8)
                {
                    // The silhouette of each shaft is built into the mesh.
                    view = TransformWorldToView(p);
                    fade = (.66 + .33 * sin(t * 1.21 + seed)) * smoothstep(5.,14.,-view.z);
                }
                else
                {
                    bool note = v.data.r > .35;
                    float progress = note ? age : frac(v.data.g + t * (.37 + .15*v.data.b));
                    float pulse = exp(-7 * frac(beats));
                    p.xy -= .02 * uv;
                    p.y += .19 + progress * (note ? 3.6 : 3.1);
                    p.xz += float2(sin(progress*5+seed),cos(seed+progress*4))*progress*.91;
                    float scale = note ? .53 + .15*v.data.b + .087*pulse : .17 + .14*v.data.b;
                    fade = smoothstep(0,.15,progress)*(1.-smoothstep(.59,1.,progress));
                    view = TransformWorldToView(p);
                    view.xy += uv*scale;
                    float angle = -.28+.39*sin(t*2.7 + seed);
                    uv = mul(float2x2(cos(angle),-sin(angle),sin(angle),cos(angle)),uv);
                }
                fade *= 1.-smoothstep(41.,86.,-view.z);
                o.clip = mul(UNITY_MATRIX_P,float4(view,1));
                o.uv = uv;
                o.data = half3(v.data.r,fade,v.data.g);
                return o;
            }

            half4 Frag(Interpolators i):SV_Target
            {
                float2 p = i.uv;
                half3 gold = half3(1.,.51,.062);
                if (i.data.x > .8)
                {
                    half band = pow(saturate(1.-abs(p.x)),2.);
                    half spread = smoothstep(-1.,.12,p.y) * (1.-smoothstep(.54,1.,p.y));
                    return half4(half3(.98,.73,.28)*(.155*band*spread*i.data.y),0);
                }
                if (i.data.x < .35)
                {
                    float d = dot(p,p);
                    return half4(i.data.y * (half3(1.,.89,.32) * exp2(-89*d) + .58*gold*exp2(-7*d)),0);
                }
                // A tilted notehead and stem with a curved pennant, rendered
                // analytically so the silhouette remains smooth near the lens.
                float2 head = p - float2(-.18,-.34);
                float bowl = length(float2(head.x,1.35*head.y-.35*head.x))-.237;
                float stem = length(float2(p.x-.011,p.y-clamp(p.y,-.32,.56)))-.047;
                float u = saturate((p.x-.01)*2.46);
                float flag = length(p-float2(.011+.406*u,.531-.41*u+.09*sin(u*3.14159)))-(.087-.048*u);
                float dist = min(bowl,min(stem,flag));
                float core = 1.-smoothstep(-.02,max(.016,.54*fwidth(dist)),dist);
                half3 glow = gold*exp2(-10*max(0.,dist))*.89 + half3(1.34,.93,.29)*core;
                return half4(glow*i.data.y*(1.-smoothstep(.7,.99,length(p))),0);
            }
            ENDHLSL
        }
    }
}
