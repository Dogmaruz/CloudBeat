Shader "RadioArchipelago/Harbor Beacon and Lanterns"
{
    Properties
    {
        [HDR] _BaseColor ("Lantern tint", Color) = (1,.68,.22,.9)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            float4 _RA_WeatherParams;
            struct Input { float3 position:POSITION; float2 uv:TEXCOORD0; half4 data:COLOR; };
            struct Output { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; half4 fx:COLOR; };

            Output Vert(Input v)
            {
                Output o;
                float3 p=TransformObjectToWorld(v.position);
                float time=_RA_WeatherParams.x>.5 ? _RA_WeatherParams.z : _Time.y;
                float phase=6.283185*v.data.g;
                half strength=1;
                if (v.data.a<.2)
                {
                    // Keep the lamp end fixed and sweep the complete cone around it.
                    float radius=.44+1.51*v.uv.x;
                    float2 local=float2(12*v.uv.x, radius*cos(v.uv.y*6.283185));
                    float s,c;
                    sincos(phase+time*.87,s,c);
                    p.xz+=float2(local.x*c-local.y*s,local.x*s+local.y*c)-local;
                    strength=.14h*(1-.24h*v.uv.x);
                }
                else if (v.data.a<.7)
                {
                    float age=frac(v.data.g+time*(.26+v.data.r*.14));
                    p+=float3(.46*sin(phase+age*4),1.8*age,.57*cos(phase+age*3));
                    strength=sin(3.14159*age)*(.64+.34*sin(phase+time*5));
                }
                else strength=.91h+.09h*sin(time*2.9);
                o.clip=TransformWorldToHClip(p);
                o.uv=v.uv;
                o.fx=half4(v.data.a,strength,0,1);
                return o;
            }

            half4 Frag(Output i):SV_Target
            {
                half radius=length(i.uv*2-1);
                half shape=saturate(1-radius);
                half opacity=i.fx.x<.2h ? pow(saturate(1-i.uv.x),1.74h)
                    : i.fx.x<.7h ? shape*(.45h+shape) : shape*shape*shape;
                return half4(_BaseColor.rgb,opacity*i.fx.y*_BaseColor.a);
            }
            ENDHLSL
        }
    }
}
