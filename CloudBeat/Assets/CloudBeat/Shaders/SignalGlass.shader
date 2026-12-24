Shader "CloudBeat/Signal Glass"
{
    Properties
    {
        _Color("Glaze", Color) = (1,1,1,1)
        Alpha("Opacity", Range(0,1)) = 1
        _SoftEdge("Feathered inlay", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+1" }
        Pass
        {
            Name "Wake"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half Alpha, _SoftEdge;
            CBUFFER_END
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vertex(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.uv = uv;
                return o;
            }
            half4 Fragment(Varyings i) : SV_Target
            {
                half coverage = 1;
                if (_SoftEdge > .5h)
                {
                    // Across the spine y is zero. At each end the same falloff
                    // follows a circular rim independent of the filled length.
                    half2 radial = 2*i.uv - 1;
                    coverage = 1-smoothstep(.75h,1.0h,dot(radial,radial));
                }
                return half4(_Color.rgb,_Color.a*Alpha*coverage);
            }
            ENDHLSL
        }
    }
}
