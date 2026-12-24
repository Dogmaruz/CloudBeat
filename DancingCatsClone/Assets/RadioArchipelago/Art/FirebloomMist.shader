Shader "RadioArchipelago/Steam and petals"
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
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float4 position:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Output { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            Output Vert(Input v)
            {
                Output o;
                float3 p=TransformObjectToWorld(v.position.xyz);
                float seed=dot(p.xz,float2(1.773,3.54));
                float a=frac(seed+.19*_Time.y);
                float fade=sin(a*3.14159);
                float2 size;
                if(v.color.b>.6)
                {
                    size=float2(1.2,1.87)*(.6+a);
                    p.y+=3.8*a;
                    p.x+=.56*sin(seed+5*a)+.96*a;
                }
                else
                {
                    size=float2(.085,.04)*(.8+.55*sin(seed+13*a));
                    p.y-=7.8*a;
                    p.xz+=float2(2.6*a+1.35*sin(seed+a*8),cos(a*13+seed));
                }
                float3 vs=TransformWorldToView(p);
                vs.xy+=v.uv*size;
                o.clip=mul(UNITY_MATRIX_P,float4(vs,1));
                o.uv=v.uv;
                o.color=half4(v.color.rgb,v.color.a*fade*(1.-smoothstep(37.,95.,-vs.z)));
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                float f=saturate(1.-dot(i.uv,i.uv));
                return half4(i.color.rgb,i.color.a*(i.color.b>.6?f*f:smoothstep(.05,.4,f)));
            }
            ENDHLSL
        }
    }
}
