Shader "RadioArchipelago/Winter Cloth"
{
    Properties
    {
        [HideInInspector] _Cull("Cull", Float)=2
        [HideInInspector] _BaseColor("Base",Color)=(1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "FeltAndWool"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Attributes { float3 pos:POSITION; float3 normal:NORMAL; half4 colour:COLOR; };
            struct Varyings
            {
                float4 clip:SV_POSITION;
                float3 local:TEXCOORD0;
                float3 n:TEXCOORD1;
                float3 view:TEXCOORD2;
                half3 tint:COLOR;
                half fog:TEXCOORD3;
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 pos=TransformObjectToWorld(v.pos);
                o.clip=TransformWorldToHClip(pos);
                o.local=v.pos;
                o.view=GetWorldSpaceViewDir(pos);
                o.n=TransformObjectToWorldNormal(v.normal);
                o.tint=v.colour.rgb;
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }
            float fibreNoise(float3 coord)
            {
                float3 p=frac(coord*float3(.1031,.11369,.13787));
                p+=dot(p,p.yzx+19.19);
                return frac((p.x+p.y)*p.z);
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 n=normalize(i.n), v=normalize(i.view);
                half3 c=i.tint;
                float3 p=i.local;
                float wool=smoothstep(.35,.8,min(c.b,min(c.r,c.g)));
                float metal=smoothstep(.24,.63,c.r)*smoothstep(.18,.31,c.g)*(1.-smoothstep(.02,.16,c.b));
                float skin=smoothstep(.58,.93,c.r)*smoothstep(.12,.28,c.g)*(1.-smoothstep(.39,.73,c.b))*(1.-metal);
                float pigment=1.-saturate(wool+metal+skin);
                // Object-space fibres stay anchored to the sleeves and beard.
                float grain=fibreNoise(floor(p*float3(123,79,113)))-.5;
                float nap=fibreNoise(floor(p*float3(52,37,48)))-.5;
                float stitch=sin((p.x+p.z)*193.+cos(p.y*137.)*2.)*cos(p.y*132.);
                float fade=1.-smoothstep(.008,.045,length(fwidth(p)));
                float textureWeight=saturate(wool+pigment);
                c*=1.+textureWeight*(.14*nap+.22*grain+.075*stitch)*fade;
                float edge=1.-saturate(dot(n,v));
                float3 key=normalize(mul((float3x3)UNITY_MATRIX_I_V,float3(-.54,.71,.55)));
                float diffuse=saturate(.49+.51*dot(n,key));
                half3 tint=lerp(half3(.4,.45,.64),half3(1.09,1.015,.94),diffuse);
                tint+=half3(.03,.07,.09)*saturate(n.y);
                half3 color=c*tint;
                float rim=edge*edge*saturate(.54+.46*n.y);
                color+=rim*(wool*.26+.12*sqrt(c))*half3(.86,.95,1.);
                color+=skin*half3(.14,.034,.013)*(1.-diffuse);
                // Only polished details receive a hard highlight.
                float glint=pow(saturate(dot(normalize(v+key),n)),32.);
                color+=metal*(.62*glint+.08*rim)*half3(1.,.88,.5);
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
