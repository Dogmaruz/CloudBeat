Shader "RadioArchipelago/Valley waterfall spray"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _RA_WeatherParams;
            struct Input { float3 position:POSITION; float2 uv:TEXCOORD0; half4 data:COLOR; };
            struct Output { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; half2 spray:TEXCOORD1; };
            Output Vert(Input v)
            {
                Output o;
                float3 p=TransformObjectToWorld(v.position);
                float time=_RA_WeatherParams.x>.5 ? _RA_WeatherParams.z : _Time.y;
                float seed=v.data.g;
                float size=v.data.b;
                float drop=v.data.r;
                float t=frac(seed+time*lerp(.29,1.23,drop)*(.85+.4*size));
                float age=sin(t*3.141593);
                float angle=seed*31.416;
                float2 drift=float2(cos(angle),sin(angle));
                float2 extent;
                if (drop>.5)
                {
                    // Droplets leave the breaking sheet and accelerate downwards.
                    p.xz+=drift*t*(.55+1.23*size);
                    p.y+=t*(.53+size-3.68*t);
                    extent=float2(.087+.13*size,.099+.15*size+.062*t);
                }
                else
                {
                    p.y+=t*(1.9+1.85*size);
                    p.xz+=drift*t*(1.32+1.6*size);
                    extent=float2(1.37,1.87)*(.67+size)*(.72+t);
                }
                float3 view=TransformWorldToView(p);
                view.xy+=v.uv*extent;
                o.clip=mul(UNITY_MATRIX_P,float4(view,1));
                o.uv=v.uv;
                o.spray=half2(drop,v.data.a*age*(1.-smoothstep(74.,128.,-view.z)));
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                half light=saturate(1-dot(i.uv,i.uv));
                half mist=light*light;
                half bead=mist*(.26h + .90h*mist*mist);
                half3 tint=lerp(half3(.81h,.96h,1),half3(1.34h,1.41h,1.53h),i.spray.x*mist);
                return half4(tint,saturate(i.spray.y*lerp(mist,bead,i.spray.x)));
            }
            ENDHLSL
        }
    }
}
