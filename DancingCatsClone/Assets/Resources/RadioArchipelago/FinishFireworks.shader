Shader "RadioArchipelago/Finish fireworks"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float4 vertex : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Output { float4 clip : SV_POSITION; half4 color : COLOR; half2 uv : TEXCOORD0; };
            Output Vert(Input v)
            {
                Output o;
                o.clip=TransformObjectToHClip(v.vertex.xyz);
                o.color=v.color; o.uv=v.uv;
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                half d=dot(i.uv,i.uv);
                half aura=saturate(1-d);
                return half4(i.color.rgb+.34h*pow(aura,7),i.color.a*aura);
            }
            ENDHLSL
        }
    }
}
