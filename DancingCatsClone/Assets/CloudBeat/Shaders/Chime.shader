Shader "CloudBeat/Chime"
{
    Properties { [MainTexture] _MainTex("Chime", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            struct Vertex { float3 position : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings Vert(Vertex input)
            {
                Varyings o;
                o.position = TransformObjectToHClip(input.position);
                o.uv = input.uv;
                o.color = half4(input.color.rgb * input.color.a, input.color.a);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                // Baked premultiplied colour. The low-alpha fringe adds a soft halo.
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;
            }
            ENDHLSL
        }
    }
}
