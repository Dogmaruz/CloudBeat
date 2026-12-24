Shader "RadioArchipelago/Sky Trail Weather"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-15" }
        Cull Off
        ZWrite Off
        // Premultiplied air and dust. Stars and light shafts only add light.
        Blend One OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _RA_SkyTime;
            struct V { float4 position:POSITION; float2 uv:TEXCOORD0; half4 data:COLOR; };
            struct O { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; half4 data:TEXCOORD1; };

            O Vert(V v)
            {
                O o;
                float t=_RA_SkyTime.x, type=v.data.r, seed=v.data.b;
                float phase=seed*6.2831853;
                float3 p=TransformObjectToWorld(v.position.xyz);
                float2 uv=v.uv;
                float size=4.*v.data.g;
                float fade=1.;
                float3 view;
                if(type>.75 && type<.9)
                {
                    // The veil undulates over distant ridges. Pin the lower
                    // hem and let the upper folds travel farther in the wind.
                    p.y+=1.34*sin(19*uv.x+phase+.57*t)+2.6*uv.y*sin(7*uv.x+t*.27);
                    p.z+=uv.y*4.*cos(11*uv.x+.41*t);
                    view=TransformWorldToView(p);
                    fade=smoothstep(14.,42.,-view.z)*(1.-smoothstep(102.,145.,-view.z));
                }
                else
                {
                    p.xy-=uv*.02;
                    if(type>.9)
                    {
                        float age=frac(seed+t*.28);
                        p+=float3(2.1*age*age,4.4*age,.46*age*sin(t));
                        size*=.33+age;
                        fade=sin(age*3.141593);
                    }
                    else if(type>.55)
                    {
                        // Wind is shared over each clearing. Separate drift and
                        // fall speeds keep flakes from descending in rows.
                        float gust=sin(.61*t+.038*p.z+.052*p.x);
                        float age=frac(seed+t*(.093+.079*frac(seed*19.1)));
                        p.y-=age*(type>.68 ? 9.65 : 10.1);
                        p.x+=1.05*gust+.42*sin(t*1.52+phase)+.86*age;
                        p.z+=.46*cos(phase+t*.92);
                        fade=smoothstep(.01,.14,age)*(1.-smoothstep(.79,.99,age));
                        if(type>.68)
                        {
                            float sn,cs;
                            sincos(phase+t*(seed-.5)*2.1,sn,cs);
                            uv=mul(float2x2(cs,-sn,sn,cs),uv);
                        }
                    }
                    else if(type>.4)
                    {
                        float age=frac(seed+t*.15);
                        p.y-=age*12.2;
                        p.x+=age*8.7;
                        fade=smoothstep(0,.14,age)*(1.-smoothstep(.64,.99,age));
                    }
                    else
                    {
                        fade=.82+.13*sin(t*2.7+phase)+.05*cos(_RA_SkyTime.y*6.283185);
                        if(type<.25 && size<.57)
                            p+=float3(.19*sin(t+phase),.34+.3*cos(.54*t+phase),.11*sin(t*.72));
                    }
                    view=TransformWorldToView(p);
                    fade*=smoothstep(2.,6.,-view.z)*(1.-smoothstep(43.,89.,-view.z));
                    if(type>.55 && type<.75)
                    {
                        // Keep the hero, notes and the next landing legible.
                        float2 screen=view.xy/max(1.,-view.z);
                        float focus=1.-smoothstep(.07,.23,length((screen+float2(0.,.11))*float2(1.,.52)));
                        fade*=(1.-.7*focus)*(1.-smoothstep(23.,54.,-view.z));
                        size=min(size,max(.002,-view.z*.019));
                    }
                    if(type>.4 && type<.55)
                    {
                        float2 dir=normalize(mul((float3x3)UNITY_MATRIX_V,float3(-.72,1.,0)).xy);
                        view.xy+=size*(float2(dir.y,-dir.x)*uv.x+dir*(2.5*uv.y+1.5));
                    }
                    else view.xy+=uv*size;
                }
                o.clip=mul(UNITY_MATRIX_P,float4(view,1));
                o.uv=uv;
                o.data=half4(type,fade,seed,size);
                return o;
            }

            half4 Frag(O i):SV_Target
            {
                float2 p=i.uv;
                half type=i.data.x, fade=i.data.y;
                float seed=i.data.z;
                float t=_RA_SkyTime.x;
                if(type>.75 && type<.9)
                {
                    float u=p.x+.03*sin(p.y*3.+t*.32)+.03*t;
                    float rays=.49+.24*sin(u*98.+3.*sin(u*23.))+.18*cos(u*164.+t*.49)+.09*sin(325.*u);
                    float v=p.y+.034*sin(u*31.+t)-.071;
                    half hem=smoothstep(-.018,.04,v)*(1.-smoothstep(.03,.93,v));
                    half light=smoothstep(.03,.24,p.x)*(1.-smoothstep(.76,.97,p.x));
                    half3 hue=lerp(half3(.09,.84,.59),half3(.43,.18,.77),saturate(p.y*1.35+.14*sin(16*u)));
                    return half4(hue*(.21+.53*rays)*hem*light*fade,0);
                }
                float r=dot(p,p);
                if(type>.9)
                {
                    half alpha=.23*fade*pow(saturate(1.-r),2.);
                    return half4(half3(.72,.83,1.)*alpha,alpha);
                }
                if(type>.55)
                {
                    half d=sqrt(r);
                    half mist=saturate(1.-d);
                    half core=1.-smoothstep(.17,.70,d);
                    if(type>.68)
                    {
                        // Fold onto the closest of six arms. Slender branches
                        // dissolve into a soft speck at distance.
                        float2 q=abs(p);
                        if(q.y>q.x*.57735)
                            q=abs(mul(float2x2(.5,.866025,-.866025,.5),q));
                        float branch=abs(q.x-.43-q.y)*.7071;
                        float twig=min(q.y,max(branch,q.y-.19));
                        half ice=(1.-smoothstep(.034,.12,twig))*(1.-smoothstep(.72,.93,d));
                        core=max(ice,core*.72);
                    }
                    half alpha=fade*(.78*core+.21*mist);
                    half3 hue=lerp(half3(.54,.77,1.),half3(1.,1.,1.),core);
                    return half4(hue*alpha,alpha*.95);
                }
                if(type>.4)
                {
                    p.y=p.y*2.5+1.5;
                    float a=atan2(p.x,p.y+.00001);
                    float d=length(p);
                    float tip=.41+.18*cos(5.*a);
                    half star=1.-smoothstep(tip-.04,tip+.04,d);
                    half tail=saturate(1.-p.y*.25)*smoothstep(0.,.42,p.y)*exp2(-49.*p.x*p.x);
                    return half4(half3(1.,.61,.12)*(star+tail+.87*exp2(-4.*d)),0)*fade;
                }
                half3 tint=type<.15 ? half3(1.,.59,.094) : type<.25 ? half3(.15,.93,.91) : half3(1.,.39,.06);
                half spark=type<.25 && i.data.w<.58 ? exp2(-96.*r) : 0.;
                return half4(tint*(spark+.41*exp2(-8.*r))*fade,0);
            }
            ENDHLSL
        }
    }
}
