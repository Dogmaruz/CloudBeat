Shader "RadioArchipelago/Sky Trail Surface"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _DetailMap ("Surface grain", 2D) = "gray" {}
        _DetailStrength ("Detail", Range(0,1)) = .9
        _DetailScale ("Repeat", Float) = .25
        _Smoothness ("Smoothness", Range(0,1)) = .18
        _Metallic ("Metallic", Range(0,1)) = 0
        [Enum(Bark,0,Snow,1,Crystal,2,Petals,3)] _SurfaceKind ("Surface", Float) = 0
        _ProtectGameplaySurface ("Protect ground", Float) = 0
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
                float2 uv:TEXCOORD2;
                half fog:TEXCOORD3;
                half3 color:COLOR;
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
                o.uv=v.uv;
                o.color=v.color.rgb*_BaseColor.rgb;
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }

            half4 Grain(float2 uv) { return SAMPLE_TEXTURE2D(_DetailMap,sampler_DetailMap,uv); }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n=normalize(i.normal)*IS_FRONT_VFACE(face,1,-1);
                half3 view=SafeNormalize(GetCameraPositionWS()-i.world);
                half3 tint=i.color;
                half3 scattering=0;
                half shine=_Smoothness;
                [branch] if (_SurfaceKind<.5)
                {
                    half3 w=n*n; w*=w; w/=max(dot(w,half3(1,1,1)),.0001h);
                    // Both vertical projections use height as V, including on
                    // mirrored models. Branching overhangs transition into XZ.
                    float3 p=i.world*float3(.39,.156,.39);
                    half4 bark=Grain(p.zy)*w.x+Grain(p.xy)*w.z+Grain(p.xz)*w.y;
                    n=ReliefNormal(i.world,n,.066*bark.g);
                    half grain=saturate(1.44h*bark.r-.18h);
                    tint*=lerp(half3(.39,.42,.55),half3(1.68,1.51,1.27),grain);
                    half lichen=saturate(bark.b*(.4h+.98h*max(0.h,n.y)));
                    tint=lerp(tint,half3(.097,.205,.048),lichen*.72);
                    scattering=tint*(.08+.18*grain)+half3(.011,.013,.024)*bark.a;
                }
                else if (_SurfaceKind<1.5)
                {
                    float2 p=(i.world.xz+float2(.21,.41)*i.world.y);
                    half4 wash=Grain(p*.146);
                    half4 detail=Grain(p*.67+wash.r*.12);
                    half powder=saturate(.49h+(wash.g-.48h)*1.48h+.32h*(detail.r-.48h));
                    n=ReliefNormal(i.world,n,.046*wash.g+.007*detail.r);
                    half grazing=pow(saturate(1.-abs(dot(n,view))),3.);
                    half glint=smoothstep(.72h,.99h,detail.a)*pow(saturate(dot(n,view)*.54h+.46h),6.);
                    tint*=lerp(half3(.63,.74,.92),half3(1.03,1.02,1.01),powder);
                    scattering=tint*half3(.045,.076,.125)*(.62+grazing)+half3(.22,.35,.47)*glint;
                    shine=.19h+.14h*powder;
                }
                else if (_SurfaceKind<2.5)
                {
                    // Opaque internal facets avoid sorting and scene-colour
                    // copies on phones. Edges light up as the eye moves past.
                    half3 reflected=reflect(-view,n);
                    half3 inside=refract(-view,n,.748h);
                    half edge=pow(saturate(1.-abs(dot(n,view))),2.);
                    half plane=saturate(.52+dot(reflected,half3(.32,.44,-.16)));
                    half layer=frac(i.uv.y*.73h+inside.y*.46h+inside.z*.26h+i.uv.x*.19h);
                    half fire=pow(saturate(1.-abs(layer-.57)*4.),3.);
                    tint*=lerp(half3(.17,.43,.75),half3(.77,.96,1.),plane);
                    scattering=half3(.04,.31,.52)*(.21+fire*.81)+half3(.28,.48,.59)*edge;
                    shine=.75;
                }
                else
                {
                    float x=abs(i.uv.x-.5);
                    float v=i.uv.y*8.-x*5.;
                    half rib=1.-smoothstep(.007,.03+fwidth(x),x);
                    half veins=(1.-smoothstep(.006,.057+fwidth(v),abs(frac(v+.5)-.5)))*saturate(1.-fwidth(v)*1.82);
                    half pigment=Grain((i.world.xz+i.world.y*.41)*.32).r;
                    tint*=.83+.34*pigment+.16*rib+.14*veins;
                    n=normalize(n+half3(0,.35,0));
                    scattering=tint*half3(.11,.18,.17);
                }
                InputData input=(InputData)0;
                input.positionWS=i.world;
                input.normalWS=n;
                input.viewDirectionWS=view;
                input.shadowCoord=TransformWorldToShadowCoord(i.world);
                input.bakedGI=SampleSH(n);
                input.vertexLighting=VertexLighting(i.world,n);
                input.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                input.shadowMask=half4(1,1,1,1);
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=max(tint,.001);
                surface.alpha=1; surface.metallic=_Metallic;
                surface.smoothness=shine;
                surface.normalTS=half3(0,0,1);surface.occlusion=1;
                half4 pixel=UniversalFragmentPBR(input,surface);
                pixel.rgb=MixFog(pixel.rgb+scattering,i.fog);
                return pixel;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "RadioArchipelago/Island Surface/DepthOnly"
        UsePass "RadioArchipelago/Island Surface/DepthNormals"
    }
}
