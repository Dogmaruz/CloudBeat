Shader "CloudBeat/Pearl"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "Enamel"
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 position:SV_POSITION; float3 normal:TEXCOORD0; float3 view:TEXCOORD1; };
            Varyings Vertex(float3 pos:POSITION, float3 normal:NORMAL)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(pos);
                o.position=TransformWorldToHClip(world);
                o.normal=TransformObjectToWorldNormal(normal);
                o.view=GetWorldSpaceViewDir(world);
                return o;
            }
            half4 Fragment(Varyings i) : SV_Target
            {
                half3 n=normalize(i.normal), v=normalize(i.view);
                half3 l=normalize(half3(-.44h,.86h,-.26h));
                half3 base=lerp(half3(.98h,.51h,.15h),half3(1,.95h,.74h),saturate(.62h+.68h*dot(n,l)));
                half rim=1-saturate(dot(n,v));
                half glint=pow(saturate(dot(n,normalize(l+v))),18);
                return half4(lerp(base,half3(.64h,1,1),rim*rim)+.58h*glint,1);
            }
            ENDHLSL
        }
    }
}
