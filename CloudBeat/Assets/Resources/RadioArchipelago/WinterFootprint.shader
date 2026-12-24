Shader "RadioArchipelago/Winter Footprint"
{
    SubShader
    {
        Tags { "Queue"="Transparent-35" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; };
            V Vert(float3 p:POSITION)
            {
                V v;
                v.clip=TransformObjectToHClip(p);
                v.uv=p.xz;
                return v;
            }
            half4 Frag(V i):SV_Target
            {
                half d=dot(i.uv,i.uv);
                half falloff=saturate(1.-d);
                return half4(.058,.096,.247,.37*falloff*falloff);
            }
            ENDHLSL
        }
    }
}
