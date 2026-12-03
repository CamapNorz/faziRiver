Shader "FaziRiver/GravelBank"
{
    Properties { _BaseColor("Sand and stone",Color)=(.61,.52,.39,1) _Fade("Fade",Range(0,1))=1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" "RenderType"="Opaque" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct A {float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;float4 c:COLOR;};
            struct V {float4 p:SV_POSITION;float3 n:TEXCOORD1;float2 uv:TEXCOORD0;float4 c:COLOR;};
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;float _Fade;
            CBUFFER_END
            V vert(A i){V o;o.p=TransformObjectToHClip(i.p.xyz);o.n=TransformObjectToWorldNormal(i.n);o.uv=i.uv;o.c=i.c;return o;}
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            half4 frag(V i):SV_Target
            {
                float2 p=i.uv*175,cell=floor(p),local=frac(p);
                float nearest=10,seed=0;
                for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)
                {
                    float2 g=float2(x,y),id=cell+g;
                    float h=hash(id),h2=hash(id+31);
                    float d=length(g+float2(.2+.6*h,.2+.6*h2)-local);
                    if(d<nearest){nearest=d;seed=h;}
                }
                float grain=hash(floor(i.uv*1800));
                float stone=smoothstep(.49,.34,nearest);
                float3 colour=_BaseColor.rgb*(.69+.42*seed+.10*grain);
                colour=lerp(colour*.84,colour,stone);
                colour*=i.c.rgb;
                Light light=GetMainLight();float shade=.65+.45*saturate(dot(normalize(i.n),light.direction));
                return half4(colour*shade,_BaseColor.a*_Fade);
            }
            ENDHLSL
        }
    }
}
