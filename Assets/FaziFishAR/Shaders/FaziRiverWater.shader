Shader "FaziRiver/FlowingWater"
{
    Properties { _BaseColor("Water",Color)=(0.045,0.23,0.39,0.74) _Fade("Fade",Range(0,1))=1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor; float _Fade;
            CBUFFER_END
            Varyings vert(Attributes i) { Varyings o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);o.uv=i.uv;return o; }
            half4 frag(Varyings i):SV_Target
            {
                // UV.y is distance down the whole river, shared across cards.
                float x=i.uv.x,y=i.uv.y-_Time.y*.055;
                float wave=sin(x*47+sin(y*19)*1.4)+sin(x*83-y*14)*.4;
                float streak=pow(saturate(sin(x*25+sin(y*16)*.9)),18);
                float broken=smoothstep(.1,.8,sin(y*110+x*5));
                float foam=streak*broken*(.24+.22*smoothstep(.64,1,abs(x)));
                float depth=1-saturate(abs(x));
                float3 colour=lerp(float3(.33,.43,.49),_BaseColor.rgb,smoothstep(0,.48,depth));
                colour+=foam*float3(.72,.82,.86);
                float bank=smoothstep(1,.92,abs(x));
                return half4(colour,(_BaseColor.a+foam*.3)*bank*_Fade);
            }
            ENDHLSL
        }
    }
}
