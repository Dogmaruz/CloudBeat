Shader "CloudBeat/Angel Plumes"
{
    Properties { [HideInInspector] _Flight("Spread, stroke, sweep, progress", Vector)=(1,0,1,.5) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+15" }
        // Each feather is closed. Its opposite surface already covers a
        // reverse view, so only shade one shell to preserve translucency.
        Cull Back
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            Name "Pearl"
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Flight;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                half3 normal : TEXCOORD0;
                half2 feather : TEXCOORD1;
            };
            float2 Rotate(float2 p, float s, float c)
            {
                return float2(c*p.x-s*p.y, s*p.x+c*p.y);
            }
            Varyings Vert(float3 vertexOS : POSITION, float3 normal : NORMAL, float2 feather : TEXCOORD0)
            {
                // Mirror the same local shoulder movement to both sides. A
                // softer, phase-lagged tip flexes independently of the root.
                float side = sign(vertexOS.x);
                float3 p = float3(abs(vertexOS.x)-.16, vertexOS.y, vertexOS.z);
                float3 n = float3(normal.x*side,normal.yz);
                float spread = _Flight.x;
                float distal = saturate(p.x * .87);
                float stroke = _Flight.y - _Flight.z * (.33*distal + .12*(1-feather.y));
                float opening = .315 * stroke + (1-spread) * .68;
                float sweep = .28 * _Flight.z + distal * .12;
                float s,c;
                sincos(opening,s,c);
                p.xy=Rotate(p.xy,s,c);
                n.xy=Rotate(n.xy,s,c);
                sincos(sweep,s,c);
                p.xz=Rotate(p.xz,s,c);
                n.xz=Rotate(n.xz,s,c);
                p *= lerp(.28,1,spread);
                p.x = side * (.16 + p.x);
                Varyings o;
                o.position=TransformObjectToHClip(p);
                o.normal=half3(n.x*side,n.yz);
                o.feather=feather;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 n=normalize(i.normal);
                half facing=saturate(abs(n.z));
                half rim=1-facing;
                half tier=i.feather.y;
                half t=i.feather.x;
                half light=saturate(.66h+.52h*n.y+.09h*tier-.38h*rim);
                half3 shade=lerp(half3(.18h,.46h,.80h),half3(.38h,.48h,.91h),tier);
                half3 colour=lerp(shade,half3(1.13h,1.10h,1.01h),light);
                // Tiny pearl highlights travel along the upper edge with the stroke.
                half sparkle=saturate(1-abs(t-.64h-.22h*_Flight.z)*7);
                colour+=half3(.34h,.30h,.23h)*sparkle*saturate(n.y+.12h);
                colour+=half3(.39h,.40h,.38h)*rim*rim*saturate(n.y+.35h);
                half alpha=(_Flight.x*_Flight.x)*(.62h+.17h*t+.06h*tier);
                return half4(colour*alpha,alpha);
            }
            ENDHLSL
        }
    }
}
