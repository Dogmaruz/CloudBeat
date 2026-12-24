Shader "Hidden/RadioArchipelago/Menu elevation"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varying { float4 pos : SV_POSITION; float height : TEXCOORD0; };
            Varying Vert(float4 v : POSITION)
            {
                Varying o;
                o.pos=TransformObjectToHClip(v.xyz);
                o.height=TransformObjectToWorld(v.xyz).y;
                return o;
            }
            float4 Frag(Varying i):SV_Target { return float4((i.height+64)/160,0,0,1); }
            ENDHLSL
        }
    }
}
