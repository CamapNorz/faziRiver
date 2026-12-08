Shader "FaziRiver/GravelBank"
{
    Properties
    {
        _Fade("Tracking fade",Range(0,1))=1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" "RenderType"="Opaque" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; half4 c:COLOR; };
            struct V { float4 p:SV_POSITION; float3 wp:TEXCOORD0; float3 n:TEXCOORD1; float2 uv:TEXCOORD2; half4 c:COLOR; };
            CBUFFER_START(UnityPerMaterial)
            float _Fade;
            CBUFFER_END
            V vert(A i)
            {
                V o;o.wp=TransformObjectToWorld(i.p.xyz);o.p=TransformWorldToHClip(o.wp);
                o.n=TransformObjectToWorldNormal(i.n);o.uv=i.uv;o.c=i.c;
                return o;
            }
            float hash(float2 p)
            {
                float3 p3=frac(p.xyx*.1031);
                p3+=dot(p3,p3.yzx+33.33);
                return frac((p3.x+p3.y)*p3.z);
            }
            float perlin(float2 p)
            {
                float2 cell=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(hash(cell),hash(cell+float2(1,0)),f.x),lerp(hash(cell+float2(0,1)),hash(cell+1),f.x),f.y);
            }
            half4 frag(V i):SV_Target
            {
                float3 view=GetCameraPositionWS()-i.wp;
                float distanceFromEye=length(view);
                float optical=1-exp(-distanceFromEye*1.08);
                float2 f=i.uv*float2(57,43);
                float2 tiled=floor(f),local=frac(f)-.5;
                float seed=hash(tiled);
                float stone=1-smoothstep(.20,.52,length(local*float2(.76,1.24)));
                stone*=1-saturate(fwidth(f.x)*.52);
                float broad=perlin(i.uv*5.4+float2(3,7));
                float grain=perlin(i.uv*110)*(1-saturate(fwidth(i.uv.x)*50));
                float3 c=i.c.rgb*(.35+broad*.32+grain*.10+(stone*(.14+seed*.23)));
                c*=lerp(1,.91,i.c.a);
                float3 n=normalize(i.n);
                c*=.58+.42*saturate(dot(n,normalize(float3(-.49,.76,-.29))));
                float2 water=i.uv+float2(0,-_Time.y*.031);
                float layerA=sin(water.x*52+sin(water.y*36)*1.62)+sin(water.y*49-water.x*17);
                float layerB=sin(water.y*43+sin(water.x*21)*1.31)+sin(water.x*38+water.y*24);
                float caustic=smoothstep(1.32,1.99,max(layerA,layerB));
                caustic*=1-saturate(max(length(ddx(water)),length(ddy(water)))*51);
                c+=caustic*float3(.077,.20,.158)*(1-optical*.6)*(1-i.c.a*.51);
                // Genuine world-space depth attenuation makes distant rocks
                // dissolve instead of exposing a tabletop or ground edge.
                half3 depthTint=lerp(half3(.009,.041,.051),half3(.031,.117,.122),saturate(i.wp.y+.62));
                c=lerp(c*half3(.55,.92,.84),depthTint,optical);
                return half4(c,_Fade);
            }
            ENDHLSL
        }
    }
}
