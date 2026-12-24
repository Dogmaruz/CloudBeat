Shader "RadioArchipelago/Amber Water Spray"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; half fog:TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings o; o.positionCS=TransformObjectToHClip(input.positionOS.xyz);
                o.color = input.color;
                o.uv = input.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings input):SV_Target
            {
                half2 p = input.uv * 2 - 1;
                half falloff = saturate(1 - dot(p, p));
                // Mist uses low-alpha billboards. Denser spray uses the
                // particle system's stretched sprites and catches a hard glint.
                half droplet = smoothstep(.18h, .55h, input.color.a);
                half2 offset = p + half2(.17h, -.21h);
                half gleam = saturate(1 - 8 * dot(offset, offset));
                half3 tint = input.color.rgb * lerp(half3(.56h, .89h, 1), half3(.96h, 1, 1), falloff);
                tint += gleam * droplet * .35h;
                half opacity = lerp(falloff * falloff, smoothstep(0, .68h, falloff), droplet);
                return half4(MixFog(tint, input.fog), input.color.a * opacity);
            }
            ENDHLSL
        }
    }
}
