Shader "FaziRiver/FlowingWater"
{
    Properties
    {
        [HideInInspector] _BaseColor("Legacy colour",Color)=(.04,.32,.35,.27)
        _Fade("Tracking fade",Range(0,1))=1
        _Immersive("Offline scene",Float)=0
        _FrameAspect("Frame aspect",Float)=1.78
        _ParticleMode("Particle draw",Float)=0
        [HideInInspector] _FullViewOptics("Full-view optics pass",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            CBUFFER_START(UnityPerMaterial)
            float _Fade;
            float _Immersive;
            float _FrameAspect;
            float _ParticleMode;
            float _FullViewOptics;
            CBUFFER_END
            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS=TransformObjectToHClip(i.positionOS.xyz);
                // A target or aspect change can occur between Tick and Render.
                // Cover the entire active viewport, but keep the quad behind the fish.
                if(_FullViewOptics>.5)
                {
                    float2 viewport=i.uv*2-1;
                    viewport.y*=_ProjectionParams.x;
                    o.positionCS.xy=viewport*o.positionCS.w;
                }
                o.uv=i.uv;o.color=i.color;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                if(_ParticleMode>.5)
                {
                    float2 p=(i.uv-.5)*2;
                    half mark=1-smoothstep(.12,.99,dot(p,p));
                    return half4(i.color.rgb,mark*i.color.a*_Fade*lerp(.48,1,_Immersive));
                }
                float2 uv=i.uv;
                float viewAspect=lerp(_FrameAspect,_ScreenParams.x/max(_ScreenParams.y,1),_FullViewOptics);
                float2 p=float2((uv.x-.41)*viewAspect,uv.y-1.21);
                // Filtered bands from an off-frame sun, not bright pipes placed in the scene.
                float rayAngle=atan2(p.x,-p.y);
                float swaying=sin(rayAngle*3.5+_Time.y*.39)*.07;
                float a=rayAngle+swaying;
                float rays=pow(saturate(.5+.5*sin(a*28+1.1)),6)
                         +pow(saturate(.5+.5*sin(a*57-2.1)),12)*.37;
                rays*=1-saturate(fwidth(a)*20);
                float cone=saturate(1-abs(rayAngle)*.79);
                float depth=smoothstep(.00,1.02,uv.y);
                float transmission=exp(-max(0,-p.y)*2.48);
                float scatter=cone*transmission*(.36+.64*depth);
                half3 dark=half3(.006,.028,.035);
                half3 mist=half3(.028,.185,.184);
                half3 scene=lerp(dark,mist,pow(depth,1.35));
                scene+=half3(.13,.31,.24)*scatter*(.54+.76*rays);
                float fine=frac(sin(dot(floor(i.positionCS.xy),float2(.06711056,.00583715)))*52.9829189)-.5;
                scene+=fine*.003;
                half3 tint=lerp(half3(.045,.28,.27),half3(.24,.61,.51),saturate(scatter*.58+rays*scatter*.36));
                half opacity=lerp(.14+scatter*.21+rays*scatter*.11,1,_Immersive)*_Fade;
                return half4(lerp(tint,scene,_Immersive),opacity);
            }
            ENDHLSL
        }
    }
}
