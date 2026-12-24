Shader "RadioArchipelago/Island Joinery"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Grain ("Workshop surfaces", 2D) = "gray" {}
        _Craft ("Finish", Float) = 0
        _Cull ("Cull", Float) = 0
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
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Craft, _Cull;
            CBUFFER_END
            TEXTURE2D(_Grain);
            SAMPLER(sampler_Grain);
            struct MeshData { float3 pos:POSITION; float3 n:NORMAL; half4 color:COLOR; float2 uv:TEXCOORD0; };
            struct Varyings
            {
                float4 clip:SV_POSITION;
                float3 pos:TEXCOORD0;
                half3 n:TEXCOORD1;
                float2 uv:TEXCOORD2;
                half fog:TEXCOORD3;
                half3 color:COLOR;
            };
            Varyings Vert(MeshData i)
            {
                Varyings o;
                o.pos=TransformObjectToWorld(i.pos);
                o.clip=TransformWorldToHClip(o.pos);
                o.n=TransformObjectToWorldNormal(i.n);
                o.fog=ComputeFogFactor(o.clip.z);
                o.color=i.color.rgb;
                o.uv=i.uv;
                return o;
            }
            half4 Frag(Varyings i, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                half3 n=normalize(i.n)*IS_FRONT_VFACE(face,1,-1)*GetOddNegativeScale();
                half3 tint=max(i.color*_BaseColor.rgb,.002h);
                half3 eye=GetWorldSpaceNormalizeViewDir(i.pos);
                // UV.y tags a material section. Faces in a single section
                // always have the same tag, so their boundaries remain crisp.
                bool clay=_Craft<.5 && i.uv.y>3 && i.uv.y<9;
                bool glass=_Craft<.5 && i.uv.y>9;
                bool hide=_Craft>.5 && _Craft<1.5 && i.uv.y>3;
                float2 planar=abs(n.y)>.68 ? i.pos.xz : float2(i.pos.x*.83+i.pos.z*.61,i.pos.y);
                float2 uv=planar*.38;
                if(clay) uv=i.uv-float2(0,5);
                else if(hide)uv=i.uv-float2(0,5);
                else if(_Craft>.5 && _Craft<1.5 && i.uv.y<-.5)uv=float2(i.uv.x,i.uv.y+3);
                else if(_Craft>2.5) uv*=.69;
                half4 tex=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv);
                half glossiness=.21h;
                half metal=0;
                half relief=tex.g;
                if(_Craft>2.5)
                {
                    relief=tex.b;
                    tint*=.55h+.85h*relief;
                    tint=lerp(tint,tint*half3(.69h,.94h,.71h),saturate((tex.g-.58h)*4)*saturate(n.y));
                }
                else if(hide)
                {
                    float r=length(uv-.5)*2;
                    half sun=1-smoothstep(.61,.99,r);
                    half groove=1-smoothstep(.006,.022,abs(r-.851));
                    tint*=(.82h+sun*.18h-.17h*groove)*(.69h+.61h*tex.g);
                    glossiness=.29h;
                }
                else if(_Craft>.5)
                {
                    relief=tex.r;
                    tint*=.47h+1.04h*relief;
                    glossiness=.26h+.28h*relief;
                }
                else if(clay)
                {
                    relief=tex.a;
                    tint*=.48h+.98h*relief;
                    glossiness=.32h;
                }
                else if(glass)
                {
                    float2 pane=i.uv-float2(0,10);
                    half fresnel=pow(1-saturate(dot(n,eye)),3);
                    half streak=smoothstep(.43,.49,pane.x+.41*pane.y)*(1-smoothstep(.57,.65,pane.x+.41*pane.y));
                    tint=lerp(half3(.011,.054,.132),half3(.19,.54,.77),saturate(.14+pane.y*.77+fresnel*.3));
                    tint+=half3(.23,.37,.47)*streak;
                    glossiness=.71h; metal=.42h;
                }
                else tint*=.60h+.74h*relief;
                // Recover fine normals from filtered height derivatives without
                // tangents or an extra set of vertex attributes.
                float3 dx=ddx(i.pos), dy=ddy(i.pos);
                float3 bx=cross(dy,n), by=cross(n,dx);
                float det=dot(dx,bx);
                float3 slope=(ddx(relief)*bx+ddy(relief)*by)*sign(det)/max(abs(det),.00001);
                half amplitude=clay?.043h:_Craft>2.5?.067h:glass?0:.013h;
                n=normalize(n-clamp(slope*amplitude,-.24,.24));
                InputData data=(InputData)0;
                data.positionWS=i.pos; data.normalWS=n; data.viewDirectionWS=eye;
                data.shadowCoord=TransformWorldToShadowCoord(i.pos);
                data.bakedGI=SampleSH(n);
                data.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                data.shadowMask=half4(1,1,1,1);
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=tint; surface.alpha=1; surface.smoothness=glossiness;
                surface.metallic=metal; surface.normalTS=half3(0,0,1); surface.occlusion=1;
                half3 lit=UniversalFragmentPBR(data,surface).rgb;
                return half4(MixFog(lit+tint*half3(.044,.053,.076),i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
