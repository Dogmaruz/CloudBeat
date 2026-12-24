Shader "CloudBeat/House/Lantern"
{
    Properties
    {
        [PerRendererData] _MainTex ("Ruins", 2D) = "black" {}
        _Window ("Portrait crop", Vector) = (0,0,1,1)
        _Phase ("Time in foreground", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Paint
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Window;
            float _Phase;
            struct Varyings { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(appdata_base input)
            {
                Varyings output;
                output.vertex=UnityObjectToClipPos(input.vertex);
                output.uv=input.texcoord.xy;
                return output;
            }
            half4 Paint(Varyings input) : SV_Target
            {
                float depth=1-input.uv.y;
                float2 sampleUV=_Window.xy+float2(input.uv.x,depth)*_Window.zw;
                half3 paint=tex2D(_MainTex,float2(sampleUV.x,1-sampleUV.y)).rgb;
                // The light follows the staff and its reflection in the original 1280x720 painting.
                float2 px=sampleUV*float2(1280,720);
                half pulse=.5+.5*sin(_Phase*2.7);
                float2 delta=px-float2(302,235);
                half glow=saturate(1-dot(delta,delta)/2500);
                half ripple=saturate(1-abs(px.y-512)/46)*saturate(1-abs(px.x-343)/100);
                half shine=glow*glow*glow*(.17+.28*pulse)+ripple*ripple*(.18+.13*sin(px.y*.36-_Phase*4));
                paint+=(1-paint)*half3(.035,.68,.94)*shine;
                half3 ink=lerp(half3(.015,.043,.075),half3(.026,.108,.135),input.uv.y*1.6);
                #ifndef UNITY_COLORSPACE_GAMMA
                    ink=GammaToLinearSpace(ink);
                #endif
                half edge=(input.uv.x-.5)*(input.uv.x-.5);
                paint*=1-.76*edge;
                paint*=.59+.41*smoothstep(0,.15,depth);
                half veil=smoothstep(.485,.706,depth);
                return half4(lerp(paint,ink,veil),1);
            }
            ENDCG
        }
    }
}
