Shader "CloudBeat/Backpack Finish"
{
    Properties
    {
        [MainTexture] _BaseMap("Case", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _BumpScale("Normal strength", Float) = .7
        _MetallicGlossMap("Metal and finish", 2D) = "white" {}
        _Metallic("Metal", Range(0,1)) = 1
        _Smoothness("Smoothness", Range(0,1)) = .75
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _Cutoff("Cutoff", Float) = .5
        [HideInInspector] _Surface("Surface", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Backpack"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex LitPassVertex
            #pragma fragment BackpackFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #define _NORMALMAP 1
            #define _METALLICSPECGLOSSMAP 1
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            half4 BackpackFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                SurfaceData surface;
                InitializeStandardLitSurfaceData(input.uv, surface);
                InputData lighting;
                InitializeInputData(input, surface.normalTS, lighting);
                InitializeBakedGIData(input, lighting);
                half3 color = UniversalFragmentPBR(lighting, surface).rgb;

                // Two broad studio reflections in camera space. The sculpted
                // normals move the highlights over the metal as the case turns.
                half3 n = TransformWorldToViewDir(lighting.normalWS, true);
                half3 v = TransformWorldToViewDir(lighting.viewDirectionWS, true);
                half3 r = reflect(-v,n);
                half key = saturate(dot(r,normalize(half3(-.48h,-.65h,.64h))));
                half edge = saturate(dot(r,normalize(half3(.72h,.53h,.48h))));
                half shine = pow(key,13.0h) * .30h + pow(key,52.0h) * .74h;
                half accent = pow(edge,14.0h) * .65h;
                half rim = pow(1.0h-saturate(dot(n,v)),3.0h);
                half3 tint = lerp(half3(1,.91h,.72h),sqrt(saturate(surface.albedo)),.52h);
                half strength = (.16h + .84h * surface.metallic) * (.58h + .8h * surface.smoothness);
                half3 highlights = strength * (shine * tint + accent * half3(.65h,.88h,1))
                    + rim * half3(.10h,.12h,.14h);
                color += (highlights + .18h * surface.albedo) * saturate(1.0h-color);
                return half4(MixFog(color,lighting.fogCoord),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Universal Render Pipeline/Lit"
}
