Shader "RadioArchipelago/Regatta Paving"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _DetailMap ("Shell limestone and grass", 2D) = "gray" {}
        _DetailStrength ("Relief", Range(0,1)) = .92
        _DetailScale ("Repeat", Float) = .125
        _Smoothness ("Smoothness", Range(0,1)) = .16
        _Metallic ("Metallic", Range(0,1)) = 0
        _Road ("Metric paving", Float) = 0
        _SurfaceKind ("Surface treatment", Float) = 0
        _ProtectGameplaySurface ("Protect ground", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Cull [_Cull]
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "IslandWeathering.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _DetailStrength, _DetailScale, _Smoothness, _Metallic, _Road, _Cull, _ProtectGameplaySurface, _SurfaceKind;
            CBUFFER_END
            TEXTURE2D(_DetailMap); SAMPLER(sampler_DetailMap);

            struct Attributes { float4 position:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; half4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 clip:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 normal:TEXCOORD1;
                float2 metres:TEXCOORD2;
                half fog:TEXCOORD3;
                half4 pigment:COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o=(Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world=TransformObjectToWorld(v.position.xyz);
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.clip=TransformWorldToHClip(o.world);
                o.metres=v.uv;
                o.pigment=v.color;
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n=normalize(i.normal)*IS_FRONT_VFACE(face,1,-1);
                // The arc courses follow the ribbon around bends. World-space
                // flecks break their repetition without sliding on the ground.
                half4 block=SAMPLE_TEXTURE2D(_DetailMap,sampler_DetailMap,i.metres*_DetailScale);
                half4 grain=SAMPLE_TEXTURE2D(_DetailMap,sampler_DetailMap,i.world.xz*.381);
                half road=smoothstep(.04h,.79h,i.pigment.a+.36h*(grain.a-.5h));
                half3 baseColor=i.pigment.rgb*_BaseColor.rgb;
                half3 stone=lerp(half3(.98,.68,.70),half3(1.09,1.21,1.37),block.b);
                half lightness=.99h+1.62h*(block.r-.49h)+.27h*(grain.a-.5h);
                half3 meadow=lerp(half3(.55,.53,.73),half3(1.34,1.49,1.12),.6h*block.a+.4h*grain.a);
                half3 albedo=baseColor*lerp(1,lerp(meadow,stone*lightness,road),_DetailStrength);
                n=ReliefNormal(i.world,n,_DetailStrength*lerp(.016*block.a,.035*block.g,road)+.005*grain.a);

                InputData input=(InputData)0;
                input.positionWS=i.world;
                input.normalWS=n;
                input.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.world);
                input.shadowCoord=TransformWorldToShadowCoord(i.world);
                input.bakedGI=SampleSH(n);
                input.vertexLighting=VertexLighting(i.world,n);
                input.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                input.shadowMask=half4(1,1,1,1);
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=max(albedo,.001);
                surface.alpha=1; surface.metallic=_Metallic;
                surface.smoothness=_Smoothness*(.63h+.82h*road*block.g);
                surface.normalTS=half3(0,0,1);surface.occlusion=1;
                half4 pixel=UniversalFragmentPBR(input,surface);
                pixel.rgb=MixFog(pixel.rgb,i.fog);
                return pixel;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "RadioArchipelago/Island Surface/DepthOnly"
        UsePass "RadioArchipelago/Island Surface/DepthNormals"
    }
}
