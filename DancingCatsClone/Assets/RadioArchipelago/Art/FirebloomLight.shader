Shader "RadioArchipelago/Firebloom Light"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 position:POSITION; float4 tint:COLOR; float2 uv:TEXCOORD0; };
            struct O { float4 position:SV_POSITION; half4 tint:COLOR; float2 uv:TEXCOORD0; };
            O Vert(V v)
            {
                O o;
                o.position=TransformObjectToHClip(v.position.xyz);
                o.tint=v.tint;
                o.uv=v.uv;
                return o;
            }
            half4 Frag(O v):SV_Target
            {
                float rim = pow(abs(v.uv.x),10);
                float a = v.uv.y;
                float vein = pow(saturate(1.-abs(v.uv.x)*7),2.)*(1.-a);
                float pulse=.5+.5*sin(a*22-_Time.y*4.6);
                return half4(v.tint.rgb+half3(.33,.51,.23)*(rim+vein+.17*pulse),1);
            }
            ENDHLSL
        }
    }
}
