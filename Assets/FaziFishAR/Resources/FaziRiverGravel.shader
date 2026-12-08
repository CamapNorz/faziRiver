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
            struct A { float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; float2 leaf:TEXCOORD1; half4 c:COLOR; };
            struct V { float4 p:SV_POSITION; float3 wp:TEXCOORD0; float3 n:TEXCOORD1; float2 uv:TEXCOORD2; float2 leaf:TEXCOORD3; half4 c:COLOR; };
            CBUFFER_START(UnityPerMaterial)
            float _Fade;
            CBUFFER_END
            V vert(A i)
            {
                // Motion weights are baked from the blade root, so each rooted
                // stem stays planted while small pulses travel through its tip.
                float3 p=i.p.xyz;
                float sway=sin(_Time.y*.77+i.uv.x*5.6+i.uv.y*2.9-i.leaf.y*2.2)
                    +.32*sin(_Time.y*1.40+i.uv.y*11);
                p.xz+=float2(.013,.027)*sway*i.leaf.y*i.leaf.y*i.c.a;
                V o;o.wp=TransformObjectToWorld(p);o.p=TransformWorldToHClip(o.wp);
                o.n=TransformObjectToWorldNormal(i.n);o.uv=i.uv;o.leaf=i.leaf;o.c=i.c;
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
                float optical=1-exp(-distanceFromEye*lerp(1.08,.93,i.c.a));
                float2 f=i.uv*float2(57,43);
                float2 tiled=floor(f),local=frac(f)-.5;
                float seed=hash(tiled);
                float stone=1-smoothstep(.20,.52,length(local*float2(.76,1.24)));
                stone*=1-saturate(fwidth(f.x)*.52);
                float broad=perlin(i.uv*5.4+float2(3,7));
                float grain=perlin(i.uv*110)*(1-saturate(fwidth(i.uv.x)*50));
                float3 c=i.c.rgb*(.35+broad*.32+grain*.10+(stone*(.14+seed*.23)));
                float thinMidrib=(1-smoothstep(.023,.095,abs(i.leaf.x-.5)))*(1-i.leaf.y*.64);
                float ribTrace=sin(i.leaf.y*123+abs(i.leaf.x-.5)*9);
                float ribs=smoothstep(.72,1,ribTrace)*.075*(1-saturate(fwidth(i.leaf.y)*16));
                float transmission=.52+.18*sin(i.leaf.x*3.14159)+thinMidrib*.21+ribs;
                c=lerp(c,i.c.rgb*transmission,i.c.a);
                float3 n=normalize(i.n);
                c*=.59+.41*saturate(lerp(dot(n,normalize(float3(-.49,.76,-.29))),abs(n.y),i.c.a*.67));
                float2 water=i.uv+float2(0,-_Time.y*.031);
                float layerA=sin(water.x*52+sin(water.y*36)*1.62)+sin(water.y*49-water.x*17);
                float layerB=sin(water.y*43+sin(water.x*21)*1.31)+sin(water.x*38+water.y*24);
                float caustic=smoothstep(1.32,1.99,max(layerA,layerB));
                caustic*=1-saturate(max(length(ddx(water)),length(ddy(water)))*51);
                c+=caustic*float3(.077,.20,.158)*(1-optical*.6)*(1-i.c.a*.51);
                // Genuine world-space depth attenuation makes distant rocks
                // dissolve instead of exposing a tabletop or ground edge.
                half3 depthTint=lerp(half3(.008,.037,.048),half3(.032,.125,.127),saturate(i.wp.y+.62));
                c=lerp(c*half3(.55,.92,.84),depthTint,optical);
                return half4(c,_Fade);
            }
            ENDHLSL
        }
    }
}
