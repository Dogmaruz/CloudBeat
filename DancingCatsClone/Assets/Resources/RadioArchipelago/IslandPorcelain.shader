Shader "RadioArchipelago/Island Porcelain"
{
    Properties
    {
        [MainColor] _BaseColor ("Enamel tint", Color) = (.31, .87, .80, 1)
        [Enum(Glaze,0,Ceramic,1,Brass,2)] _Finish ("Finish", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Finish;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Glazed porcelain"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 profile : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float4 shape : TEXCOORD2;
                half fog : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                // Each cross section is measured in tile radii. A round jump
                // has a zero-length spine, so it uses the same rounded inlay.
                float2 panel = v.uv * 2 - 1;
                panel.y *= v.profile.x > 0 ? v.profile.x : 1;
                o.shape = float4(panel, v.profile);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings v) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(v);
                half3 normal = normalize(v.normalWS);
                Light key = GetMainLight(TransformWorldToShadowCoord(v.positionWS));
                half sun = saturate(dot(normal, key.direction));
                half brightness = (.84h + .22h * sun) * (.74h + .26h * key.shadowAttenuation);
                half3 color = _BaseColor.rgb;
                half height = v.shape.w;

                if (_Finish < .5h)
                {
                    float2 cap = float2(v.shape.x, max(abs(v.shape.y) - v.shape.z, 0));
                    float radial = length(cap) / .88;
                    float footprint = max(fwidth(radial), .002);
                    half rim = 1 - smoothstep(.018, .018 + footprint, abs(radial - .835));
                    half strength = saturate(1 - footprint * 3);
                    half pearl = saturate(1 - radial * radial);
                    // The moving receiver shares this material but has no lip
                    // profile. Keep the fine lines exclusive to tile faces.
                    half inlay = strength * rim * height;
                    color *= lerp(.76h, 1.02h, pearl);
                    color = lerp(color, half3(.89h, 1, .99h), .12h * pearl + .48h * inlay);
                    color += half3(.15h, .18h, .18h) * smoothstep(.90, 1, radial) * height;
                }
                else if (_Finish < 1.5h)
                {
                    half lip = 1 - smoothstep(.018h, .10h, abs(height - .32h));
                    color *= .52h + .68h * height;
                    color = lerp(color, half3(.72h, .44h, .14h), .85h * lip);
                }
                else
                {
                    half3 view = GetWorldSpaceNormalizeViewDir(v.positionWS);
                    half facing = saturate(dot(normal, view));
                    half glint = 1 - abs(facing - .64h) * 3;
                    glint = saturate(glint);
                    color *= .70h + .35h * sun;
                    color = lerp(color, half3(1, .93h, .63h), glint * glint * .78h);
                }
                return half4(MixFog(color * brightness, v.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
