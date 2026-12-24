Shader "RadioArchipelago/Sky Trail Lantern"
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
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _RA_SkyTime;
            struct V { float4 position:POSITION; half4 data:COLOR; };
            struct O { float4 clip:SV_POSITION; half3 tint:COLOR; half fog:TEXCOORD0; };
            O Vert(V v)
            {
                O o;
                o.clip=TransformObjectToHClip(v.position.xyz);
                float pulse=.11*sin(_RA_SkyTime.x*2.7+v.position.y*.5)+.07*cos(_RA_SkyTime.y*6.283185);
                o.tint=v.data.rgb*(1.15+pulse)+half3(.065,.037,.018);
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 Frag(O i):SV_Target { return half4(MixFog(i.tint,i.fog),1); }
            ENDHLSL
        }
    }
}
