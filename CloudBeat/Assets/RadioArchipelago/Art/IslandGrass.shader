Shader "RadioArchipelago/Island Grass"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Smoothness ("Smoothness", Range(0,1)) = .16
        _WindStrength ("Tip sway metres", Range(0,.5)) = .12
        _WindSpeed ("Wind speed", Range(0,4)) = 1.6
        _WindScale ("Wind spatial scale", Range(.05,3)) = .65
        _WindDirection ("Wind direction XZ", Vector) = (.85,0,.53,0)
        _ProtectGameplaySurface ("Keep walkable relief opaque", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"
        #include "IslandWeathering.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float4 _WindDirection;
            float _Smoothness, _WindStrength, _WindSpeed, _WindScale, _Cull, _ProtectGameplaySurface;
        CBUFFER_END
        // Same presentation globals as Island Surface; shared grass materials
        // retain the actor/landing visibility corridor and SRP Batcher layout.
        float4 _RA_ClearViewCamera;
        float4 _RA_ClearViewActor;
        float4 _RA_ClearViewLanding;
        float _RA_ClearViewFloor;
        float4 _RA_GrassCourier;     // world position, gameplay enabled
        float4 _RA_GrassLandings[3]; // world position, seconds since landing
        float3 _LightDirection;
        float3 _LightPosition;

        float GrassClearViewCoverage(float3 positionWS, float4 target)
        {
            if (target.w <= 0) return 0;
            float3 axis = target.xyz - _RA_ClearViewCamera.xyz;
            float3 offset = positionWS - _RA_ClearViewCamera.xyz;
            float along = dot(offset, axis) / max(dot(axis, axis), .0001);
            if (along <= 0 || along >= 1) return 0;
            float3 radial = offset - axis * along;
            float radius = target.w * along;
            float radiusSquared = radius * radius;
            return 1 - smoothstep(radiusSquared * .64, radiusSquared, dot(radial, radial));
        }

        void GrassClipClearView(float3 positionWS, float2 positionSS)
        {
            [branch] if (_RA_ClearViewCamera.w < .5) return;
            if (_ProtectGameplaySurface > .5) return;
            float3 cameraOffset = GetCameraPositionWS() - _RA_ClearViewCamera.xyz;
            [branch] if (dot(cameraOffset, cameraOffset) > .0001) return;
            if (positionWS.y <= _RA_ClearViewFloor) return;
            float coverage = max(GrassClearViewCoverage(positionWS, _RA_ClearViewActor),
                GrassClearViewCoverage(positionWS, _RA_ClearViewLanding));
            if (coverage <= 0) return;
            clip(InterleavedGradientNoise(positionSS, 0) - coverage);
        }

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            half4 color : TEXCOORD2;
            half fog : TEXCOORD3;
            half crest : TEXCOORD4;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        // Bound the displacement by the blade's own height scale. Both visible
        // and shadow/depth passes evaluate the same wind with pinned roots.
        void GrassWindVertex(Attributes input, out float3 positionWS, out float3 normalWS, out half crest)
        {
            positionWS = TransformObjectToWorld(input.positionOS.xyz);
            normalWS = TransformObjectToWorldNormal(input.normalOS);
            crest = 0;
            float2 windAxis = _WindDirection.xz;
            windAxis *= rsqrt(max(dot(windAxis, windAxis), .0001));
            float time = _RA_WeatherParams.x > .5 ? _RA_WeatherParams.z : _Time.y;
            float phase = time * _WindSpeed - dot(positionWS.xz, float2(.61,.39)) * _WindScale;
            // Vertex alpha is wind weight, never transparency. Root alpha 0
            // pins each tuft; squared weight gives tips a gentle curved sway.
            float weight = saturate(input.color.a);
            if (_RA_GrassCourier.w < .5)
            {
                float wave = sin(phase) * .65 + sin(phase * 1.67 + positionWS.z * .39) * .35;
                float sway = _WindStrength * weight * weight * wave;
                positionWS.xz += windAxis * sway;
                positionWS.y -= abs(sway) * .13;
                return;
            }
            if (weight < .002) return;
            float2 across = float2(-windAxis.y,windAxis.x);
            float crossWind = dot(across,positionWS.xz);
            float broad = sin(phase*1.43 + .82*sin(crossWind*.52 + time*.69));
            float gust = smoothstep(.21,1.,broad);
            float ripple = sin(phase*3.6 - crossWind*1.7 + sin(phase));
            float flutter = sin(time*9 + dot(positionWS.xz,float2(6.1,-3.9)));
            float2 field = windAxis*(.32+.48*broad+.34*gust+.19*ripple)
                         + across*(.38*sin(phase*.81+crossWind*.26)+.14*flutter);
            float2 push = 0;
            float3 delta = positionWS-_RA_GrassCourier.xyz;
            [branch] if (dot(delta,delta)<441.)
            {
                float d = sqrt(max(.0001,dot(delta.xz,delta.xz)));
                push = delta.xz/d * (1.-smoothstep(1.1,6.2,d)) *
                    (1.-smoothstep(1.6,4.3,abs(delta.y))) * 1.62;
                // Each contact sends a short wave down the bank, with a gentler
                // negative wake as the stalks spring back into the prevailing wind.
                [unroll] for (int k=0;k<3;k++)
                {
                    float4 impact = _RA_GrassLandings[k];
                    float3 ray = positionWS-impact.xyz;
                    float distanceXZ = sqrt(max(.0001,dot(ray.xz,ray.xz)));
                    float wave = impact.w*13.-distanceXZ;
                    float pressure = max(0.,1.-abs(wave)*.63) - .44*max(0.,1.-abs(wave-1.9)*.68);
                    pressure *= 1.-smoothstep(.49,.97,impact.w);
                    pressure *= 1.-smoothstep(2.,6.,abs(ray.y));
                    push += ray.xz/distanceXZ * (1.76*pressure);
                }
            }
            float2 bend = field+push;
            bend *= min(1.,1.96*rsqrt(max(.001,dot(bend,bend))));
            bend *= _WindStrength*weight*weight;
            positionWS.xz += bend;
            positionWS.y -= dot(bend,bend)*.96;
            normalWS = normalize(normalWS+float3(-bend.x,.08*weight,-bend.y)*.81);
            crest = saturate(.65*gust+.10*ripple+.35*length(push))*weight;
        }

        Varyings Vert(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            GrassWindVertex(input, output.positionWS, output.normalWS, output.crest);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.color = input.color;
            output.fog = ComputeFogFactor(output.positionCS.z);
            return output;
        }

        half4 Frag(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            GrassClipClearView(input.positionWS, input.positionCS.xy);
            half3 normal = normalize(input.normalWS);
            if (_Cull < .5) normal *= IS_FRONT_VFACE(face, 1, -1) * GetOddNegativeScale();
            if (_RA_WeatherParams.x > .5)
                normal = normalize(normal + half3(0, .74h + .16h * input.color.a, 0));
            InputData data = (InputData)0;
            data.positionWS = input.positionWS;
            data.normalWS = normal;
            data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
            data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            data.bakedGI = SampleSH(normal);
            data.vertexLighting = VertexLighting(input.positionWS, normal);
            data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
            data.shadowMask = half4(1,1,1,1);
            SurfaceData surface = (SurfaceData)0;
            surface.albedo = max(input.color.rgb, .002) * _BaseColor.rgb;
            if (_RA_WeatherParams.x > .5)
            {
                half tip = saturate(input.color.a);
                half4 gust = WeatherAt(input.positionWS.xz * .042 - _RA_WeatherParams.z * float2(.012, .008));
                half3 tips = _RA_WeatherParams.y < .5 ? half3(.28h, .51h, .055h)
                    : _RA_WeatherParams.y < 1.5 ? half3(.35h, .56h, .15h)
                    : _RA_WeatherParams.y < 2.5 ? half3(.52h, .24h, .79h)
                    : _RA_WeatherParams.y < 3.5 ? half3(.95h, .47h, .066h)
                    : half3(.59h, .62h, .078h);
                surface.albedo = lerp(surface.albedo, tips, (.11h + .24h * tip) * (.58h + gust.r));
                surface.albedo *= .81h + .34h * tip + .21h * gust.g;
                surface.albedo = lerp(surface.albedo, tips*1.19h+.10h, input.crest*.38h);
            }
            surface.alpha = 1;
            surface.metallic = 0;
            surface.smoothness = _Smoothness;
            surface.normalTS = half3(0,0,1);
            surface.occlusion = 1;
            half4 result = UniversalFragmentPBR(data, surface);
            if (_RA_WeatherParams.x > .5)
                result.rgb += surface.albedo * half3(.26h, .24h, .20h) * (.62h + .38h * input.color.a);
            result.rgb = MixFog(result.rgb, input.fog);
            return result;
        }

        half DepthFrag(Varyings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            GrassClipClearView(input.positionWS, input.positionCS.xy);
            return input.positionCS.z;
        }

        void DepthNormalsFrag(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC,
            out half4 outNormalWS : SV_Target0
        #ifdef _WRITE_RENDERING_LAYERS
            , out uint outRenderingLayers : SV_Target1
        #endif
        )
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            GrassClipClearView(input.positionWS, input.positionCS.xy);
            float3 normal = normalize(input.normalWS);
            if (_Cull < .5) normal *= IS_FRONT_VFACE(face, 1, -1) * GetOddNegativeScale();
        #if defined(_GBUFFER_NORMALS_OCT)
            float2 octNormal = saturate(PackNormalOctQuadEncode(normal) * .5 + .5);
            outNormalWS = half4(PackFloat2To888(octNormal), 0);
        #else
            outNormalWS = half4(normal, 0);
        #endif
        #ifdef _WRITE_RENDERING_LAYERS
            outRenderingLayers = EncodeMeshRenderingLayer();
        #endif
        }

        Varyings GrassShadowVert(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            GrassWindVertex(input, output.positionWS, output.normalWS, output.crest);
        #if _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 lightDirectionWS = normalize(_LightPosition - output.positionWS);
        #else
            float3 lightDirectionWS = _LightDirection;
        #endif
            output.positionCS = TransformWorldToHClip(ApplyShadowBias(output.positionWS, output.normalWS, lightDirectionWS));
            output.positionCS = ApplyShadowClamping(output.positionCS);
            return output;
        }

        half4 GrassShadowFrag(Varyings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            return 0;
        }
        ENDHLSL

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
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex GrassShadowVert
            #pragma fragment GrassShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
