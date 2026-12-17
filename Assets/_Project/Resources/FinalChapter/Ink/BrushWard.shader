Shader "Project/FinalChapter/Brush Ward"
{
    Properties
    {
        _IT_Swirls("Water",2D)="gray"{}
        _IT_Xuan("Fibre",2D)="white"{}
        _Lift("Clock, show, split and pressure",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+7"}
        Pass
        {
            Name "Silk"
            Tags{"LightMode"="UniversalForward"}
            Blend One OneMinusSrcAlpha
            ZTest LEqual ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vertex
            #pragma fragment paint
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Lift;
            float4 _Chimes[6];
            CBUFFER_END
            TEXTURE2D(_IT_Xuan); SAMPLER(sampler_IT_Xuan);
            TEXTURE2D(_IT_Swirls); SAMPLER(sampler_IT_Swirls);
            struct A{float4 p:POSITION;half4 tint:COLOR;};
            struct V{float4 pos:SV_POSITION;float2 flatUV:TEXCOORD0;float band:TEXCOORD1;};
            V vertex(A v)
            {
                V o;
                float3 p=v.p.xyz;
                float t=_Lift.x;
                o.flatUV=p.xy;
                float r=length(p.xy);
                o.band=step(.61,v.tint.r);
                p.xy*=1+smoothstep(.64,1,r)*(.043*sin(7*p.y+9*p.x+4*t)+.037*cos(13*p.y-5*p.x-2*t));
                p.z+=.021*cos(18*r-8*t)+.043*_Lift.w*sin(28*r-17*t);
                p.xy*=1+_Lift.z*.32;
                p.z+=_Lift.z*(.51+.45*sin(p.y*21+p.x*9));
                o.pos=TransformObjectToHClip(p);
                return o;
            }
            half4 paint(V i):SV_Target
            {
                float2 p=i.flatUV;
                float r=length(p);
                float t=_Lift.x;
                float2 v=float2(-p.y,p.x);
                float2 grain=p*.53+v*.17*sin(6*r-t);
                float4 w=SAMPLE_TEXTURE2D(_IT_Swirls,sampler_IT_Swirls,grain+float2(.031,-.04)*t);
                float4 ink=SAMPLE_TEXTURE2D(_IT_Xuan,sampler_IT_Xuan,grain*.36-.17*w.rg);
                float pressure=0,raindrop=0;
                [unroll] for(int k=0;k<6;k++)
                {
                    float4 signal=_Chimes[k];
                    float age=max(0,t-signal.z);
                    float spread=length(p-signal.xy);
                    float rim=abs(spread-age*2.64);
                    float wave=exp2(-rim*17)*exp2(-age*3.72)*signal.w;
                    pressure+=wave;
                    raindrop+=exp2(-spread*9-age*7.3)*signal.w;
                }
                float curl=sin(7.72*r-2.13*t+w.g*2.43);
                float2 comb=p+v*(.37*curl+.067*sin(t*4.3));
                float4 split=SAMPLE_TEXTURE2D(_IT_Swirls,sampler_IT_Swirls,comb*.847+w.gr*.069);
                float rings=sin((r-.079*w.b)*83-9*t+2.57*split.r);
                float plume=saturate(.32+.68*w.a+.3*rings);
                float edge=r+.27*(w.b-.5)+.16*(ink.g-.5);
                float wet=.28+.47*plume+.36*ink.r;
                float core=saturate(.37+.48*wet-.34*(1-r)+.27*pressure+.19*raindrop);
                float seam=sin(27*p.y+13*ink.g+sin(17*p.x))+cos(41*p.x+9*p.y+w.a*7);
                float shell=smoothstep(.61,.89,edge);
                float teeth=smoothstep(.416,.81,split.b*.44+split.a*.31+.53*w.g+.098*rings);
                float outer=i.band*(.121+.46*ink.a)*teeth;
                float survive=1-smoothstep(.97,1.16,edge);
                float peel=smoothstep(-.14,.23,_Lift.y*1.32-r+.24*w.a-.22);
                float crack=smoothstep(.13,.22,.37+w.r*.48+seam*.09-_Lift.z);
                float erosion=lerp(1,.091+.91*teeth,smoothstep(.71,.95,edge));
                float density=saturate(((core-.166+.442*teeth+.091*shell)*survive+outer)*erosion);
                density*=peel*crack*_Lift.y;
                half3 soot=lerp(half3(.005,.012,.024),half3(.062,.11,.135),saturate(w.b*wet-.16));
                half3 porcelain=half3(.961,1.082,1.103);
                float rim=exp2(-abs(edge-.924)*39)*plume*teeth;
                float glow=.826*(1-exp2(-pressure*1.64-raindrop*1.98))+.14*rim+.058*outer;
                soot*=.36+.97*split.g;
                half3 col=soot+porcelain*glow+half3(1.54,.75,.21)*_Lift.z*smoothstep(1.02,1.41,seam);
                return half4(col*density,density);
            }
            ENDHLSL
        }
    }
}
