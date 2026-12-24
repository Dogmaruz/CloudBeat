Shader "RadioArchipelago/Coral Water"
{
    Properties
    {
        _BaseColor ("Water tint", Color) = (1,1,1,1)
        _FlowSpeed ("Flow speed", Float) = .8
        _Fall ("Vertical cascade", Range(0,1)) = 0
        _FoamStrength ("Foam", Range(0,1)) = .35
        _FoamLayer ("Dissolve legacy foam ribbons", Range(0,1)) = 0
        _VertexFoam ("Dissolve bright vertex-colour ribbons", Range(0,1)) = 0
        _RippleNormal ("Shared linear ripple normal data", 2D) = "bump" {}
        _CurrentSpeed ("Current travel, metres per flow second", Range(0,6)) = 3.2
        _FlowDirection ("Surface current direction XZ", Vector) = (.8,0,.6,0)
        _UseFlowUV ("Stream UV: U across, V downstream metres", Range(0,1)) = 0
        _FallFadeRange ("Fall height fade: invisible, fully visible", Vector) = (-55,-33,0,0)
        [HideInInspector] _SrcBlend ("Source blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination blend", Float) = 0
        [HideInInspector] _ZWrite ("Depth write", Float) = 1
        [HideInInspector] _WaterPreviewTime ("Editor capture clock", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        Cull Off
        Blend [_SrcBlend] [_DstBlend]
        ZWrite [_ZWrite]
        Pass
        {
            Name "LivingArchipelagoWater"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_RippleNormal); SAMPLER(sampler_RippleNormal);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _FlowDirection;
                float4 _FallFadeRange;
                float _FlowSpeed, _Fall, _FoamStrength, _FoamLayer, _VertexFoam, _WaterPreviewTime, _SrcBlend, _DstBlend, _ZWrite;
                float _CurrentSpeed, _UseFlowUV;
            CBUFFER_END

            #include "IslandWaterOptics.hlsl"

            float WaterTime()
            {
                return _WaterPreviewTime >= 0 ? _WaterPreviewTime : IslandWaterClock();
            }
            struct Attributes
            {
                float4 positionOS:POSITION;
                float3 normalOS:NORMAL;
                float4 color:COLOR;
                float2 uv:TEXCOORD0;
                float2 region:TEXCOORD1;
                float3 flow:TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 normal:TEXCOORD1;
                half4 color:TEXCOORD2;
                float2 uv:TEXCOORD3;
                half4 current:TEXCOORD4;
                half3 state:TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v); UNITY_TRANSFER_INSTANCE_ID(v,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = TransformObjectToWorld(v.positionOS.xyz);
                float3 normal = TransformObjectToWorldNormal(v.normalOS);
                bool fitted = dot(v.flow.xy, v.flow.xy) > .5;
                float2 direction = fitted ? v.flow.xy : _FlowDirection.xz;
                direction = dot(direction, direction) > .001 ? normalize(direction) : float2(.8, .6);
                float bank = fitted ? v.region.y : 2;
                float time = WaterTime();
                float lake = (1 - _Fall) * smoothstep(.35, .9, abs(normal.y));
                float wave = IslandWaterMotion(o.world, normal, v.uv, direction, bank,
                    v.flow.z, lake, time, time * _FlowSpeed * _CurrentSpeed);
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = normal;
                o.color = v.color;
                o.uv = v.uv;
                o.current = half4(direction, bank, v.flow.z);
                o.state = half3(wave, lake, ComputeFogFactor(o.positionCS.z));
                return o;
            }
            half4 Frag(Varyings v) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(v);
                half3 tint = max(v.color.rgb, .003h) * _BaseColor.rgb;
                // Older standalone FBX previews can still contain legacy ribbons.
                if (_FoamLayer > .5) clip(-1);
                half luminance = dot(tint, half3(.2126h, .7152h, .0722h));
                if (_VertexFoam > .5 && (tint.r > tint.b * .4h || luminance < .20h)) clip(-1);
                float time = WaterTime();
                float3 view = GetWorldSpaceNormalizeViewDir(v.world);
                float3 facing = normalize(v.normal);
                facing *= dot(facing, view) >= 0 ? 1 : -1;
                Light sun = GetMainLight(TransformWorldToShadowCoord(v.world));
                float travel = time * _FlowSpeed * _CurrentSpeed;
                half3 rgb = IslandPool(v.world, v.world.xz, v.current.xy, time, travel,
                    tint, facing, view, sun, _FoamStrength, v.current.z, v.state.x);
                rgb *= lerp(1, half3(.44h, .62h, .74h), saturate(v.current.w));
                half alpha = 1;

                // Standalone lakes and the receiving basin only need the pool
                // samples. The seven joined outlets use Amber Flow Water.
                if (_Fall > .5 || _UseFlowUV > .5)
                {
                    float2 sheetUV = _UseFlowUV > .5 ? v.uv : float2(v.uv.x, -v.world.y);
                    half4 curtain = IslandCurtain(v.world, sheetUV, travel, tint, half3(.80h, .95h, 1),
                        _FoamStrength, facing, view, sun);
                    rgb = lerp(curtain.rgb, rgb, v.state.y);
                    if (_Fall > .5)
                    {
                        alpha = curtain.a * smoothstep(_FallFadeRange.x, _FallFadeRange.y, v.world.y);
                        clip(alpha - .008h);
                    }
                }
                return half4(MixFog(rgb, v.state.z), alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
