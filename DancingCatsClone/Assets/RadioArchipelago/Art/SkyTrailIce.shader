Shader "RadioArchipelago/Sky Trail Ice"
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
            struct V { float4 position:POSITION; float2 uv:TEXCOORD0; half4 data:COLOR; };
            struct O { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; half3 tint:COLOR; half fog:TEXCOORD1; float3 world:TEXCOORD2; };

            O Vert(V v)
            {
                O o;
                o.world=TransformObjectToWorld(v.position.xyz);
                o.clip=TransformWorldToHClip(o.world);
                o.uv=v.uv;
                o.tint=v.data.rgb;
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }

            float2 Scatter(float2 x)
            {
                float3 q=frac(x.xyx*float3(.1215,.17322,.238));
                q+=dot(q,q.yzx+32.57);
                return frac((q.xx+q.yz)*q.zy);
            }

            half4 Frag(O i):SV_Target
            {
                float2 p=i.uv*float2(.45,.32);
                p+=.021*sin(p.yx*14.)+.006*sin(p.yx*56.);
                float2 cell=floor(p);
                float2 f=frac(p);
                float first=10.,second=10.;
                // Two nearest fracture centres determine the thickness and
                // location of a streak. Fade the cracks before they shimmer.
                [unroll] for(int y=-1;y<=1;y++)
                [unroll] for(int x=-1;x<=1;x++)
                {
                    float2 g=float2(x,y);
                    float2 d=g+.12+.76*Scatter(cell+g)-f;
                    float d2=dot(d,d);
                    second=min(second,max(first,d2));
                    first=min(first,d2);
                }
                float edge=second-first;
                float aa=max(fwidth(edge),.003);
                float fracture=(1.-smoothstep(.001,.012+aa,edge))*saturate(1.-aa*8.);
                float ridge=sin(1.7*i.uv.x+.63*i.uv.y+sin(.73*i.uv.y));
                float glow=saturate(.32+.45*ridge+.23*cos(i.uv.y*2.));
                half3 colour=lerp(i.tint*half3(.52,.72,.92),i.tint,glow);
                float3 view=normalize(GetCameraPositionWS()-i.world);
                half fresnel=pow(saturate(1.-abs(view.y)),3.);
                half3 reflection=lerp(half3(.29,.64,.98),half3(.12,.79,.64),glow);
                colour=lerp(colour,reflection,.18+.39*fresnel);
                colour+=half3(.59,.86,1.)*(.46*fracture+.11*exp2(-14.*edge));
                return half4(MixFog(colour,i.fog),1.);
            }
            ENDHLSL
        }
    }
}
