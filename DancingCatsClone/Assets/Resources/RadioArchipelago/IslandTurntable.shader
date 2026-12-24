Shader "RadioArchipelago/Island Turntable"
{
    Properties
    {
        _TerrainMap ("Baked terrain", 2D) = "white" {}
        _CoverageMap ("Resolved coverage", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Cull Off
        Blend Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4x4 _IslandToClip;
            float4x4 _IslandToView;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Miniature"
            // Opaque fragments keep unit alpha; the last stream vertices use
            // premultiplied coverage for mist and grazing views of the rock face.
            Blend One OneMinusSrcAlpha
            ZWrite On
            ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            TEXTURE2D(_TerrainMap);
            SAMPLER(sampler_TerrainMap);

            struct VertexData
            {
                float3 position : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            struct FragmentData
            {
                float4 clip : SV_POSITION;
                float3 position : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half3 color : TEXCOORD3;
            };

            FragmentData Vert(VertexData v)
            {
                FragmentData o;
                o.clip = mul(_IslandToClip, float4(v.position,1));
                o.position = v.position;
                o.normal = mul((float3x3)_IslandToView, v.normal);
                o.uv = v.uv;
                o.color = v.color.rgb;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    o.color = SRGBToLinear(o.color);
                #endif
                if (v.uv.x < -1.5)
                {
                    float3 outward=normalize(float3(v.position.x,0,v.position.z));
                    o.color.x=mul((float3x3)_IslandToView,outward).z;
                }
                return o;
            }

            half4 Frag(FragmentData i) : SV_Target
            {
                half3 n = SafeNormalize(i.normal);
                // The reverse sides of thin leaves are lit toward the viewer as well.
                if (n.z < 0) n = -n;
                half key = saturate(dot(n,half3(-.57h,.71h,.41h)));
                half sky = saturate(.5h + .5h*n.y);
                half edge = 1 - saturate(n.z);
                edge *= edge;
                if (i.uv.x < -1.5)
                {
                    float u=i.uv.x+3, t=i.uv.y;
                    float age=sqrt(max(0,t)+.07);
                    float wave=sin(age*27.-_Time.y*10.+u*2.);
                    float ribbons=.5+.3*sin(10*u+wave)+.2*sin(17*u+age*18.-_Time.y*7.);
                    float crest=1.-smoothstep(.0,.125,abs(t));
                    half3 pool=lerp(half3(.012,.29,.37),half3(.14,.72,.68),.52+.22*sin(t*14.-_Time.y*5.+4*u));
                    half white=saturate(.10+.59*ribbons+.16*abs(u)+.29*t+.12*wave);
                    half3 water=lerp(half3(.018,.40,.53),half3(.77,.96,1.),white);
                    water=lerp(pool,water,smoothstep(-.18,0.,t));
                    water=lerp(water,half3(.91,.995,1),crest*(.52+.23*ribbons));
                    // Occluding rock hides a distant outlet before its taper.
                    // Retire that curtain smoothly at grazing incidence so a
                    // disconnected sliver cannot appear from behind the cliff.
                    half facing=smoothstep(.03,.34,i.color.x);
                    half fade=lerp(1.,facing,smoothstep(.0,.075,t));
                    half mist=smoothstep(.64,.99,t+.19*(.6-ribbons));
                    half alpha=(1.-mist)*fade;
                    return half4(lerp(water,half3(.91,.98,1.),mist)*alpha,alpha);
                }
                if (i.uv.x >= 0 && i.uv.y >= 0)
                {
                    half3 baked = SAMPLE_TEXTURE2D(_TerrainMap, sampler_TerrainMap, i.uv).rgb;
                    return half4(baked * i.color * (.925h + .115h*key + .05h*sky), 1);
                }

                half3 stone = i.color;
                if (i.position.y < -.07)
                {
                    // Bedrock grain stays fixed to the stone through the entire turn.
                    float seam = i.position.y + .016*sin(dot(i.position.xz,float2(8,10))) +
                        .005*sin(dot(i.position.xz,float2(23,-42)));
                    float phase = seam*139;
                    float fade = saturate(1.4-fwidth(phase)) * smoothstep(.07,.17,-i.position.y);
                    float band = sin(phase+.68*sin(phase*.33));
                    stone *= 1 + fade*(.043*band + .055*smoothstep(.78,.97,band));
                }
                half3 ambient = lerp(half3(.39h,.52h,.63h),half3(.71h,.79h,.88h),sky);
                half3 sunlight = half3(1,.86h,.67h) * (key*.94h);
                half3 reflected = half3(.018h,.055h,.083h) * saturate(-n.y) * saturate(-i.position.y*2);
                half3 glint = lerp(half3(.055h,.11h,.16h),half3(.22h,.17h,.10h),key) * edge;
                return half4(stone*(ambient+sunlight) + reflected + glint, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Straight alpha for UI"
            ZWrite Off
            ZTest Always
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertCopy
            #pragma fragment FragCopy
            TEXTURE2D(_CoverageMap);

            float4 VertCopy(uint index : SV_VertexID) : SV_POSITION
            {
                return GetFullScreenTriangleVertexPosition(index);
            }

            half4 FragCopy(float4 pixel : SV_POSITION) : SV_Target
            {
                // MSAA against a transparent clear premultiplies silhouette pixels.
                // The regular RawImage material multiplies by alpha at composition.
                half4 sampleColor = LOAD_TEXTURE2D(_CoverageMap, uint2(pixel.xy));
                sampleColor.rgb /= max(sampleColor.a, .001h);
                return sampleColor;
            }
            ENDHLSL
        }
    }
}
