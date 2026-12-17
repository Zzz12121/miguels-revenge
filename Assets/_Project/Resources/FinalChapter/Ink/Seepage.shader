Shader "Project/FinalChapter/Seepage"
{
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline"}
        ZTest Always ZWrite Off Cull Off
        Blend One One
        BlendOp Max
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../../VFX/InkboundTown/Shaders/WetPaper.hlsl"
            float4 _IT_Seep;
            struct A {float3 vertexOS:POSITION; float4 uv:TEXCOORD0;half4 dye:COLOR;};
            struct V {float4 p:SV_POSITION;float4 uv:TEXCOORD0;half4 dye:COLOR;float2 world:TEXCOORD1;};
            V vert(A i)
            {
                V o;
                o.p=float4((i.vertexOS.xz-_IT_Seep.xy)*_IT_Seep.z*2,0.5,1);
                #if UNITY_UV_STARTS_AT_TOP
                    o.p.y=-o.p.y;
                #endif
                o.world=i.vertexOS.xz;
                o.uv=i.uv;o.dye=i.dye;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float age=i.uv.z;
                float2 q=i.uv.xy;
                float2 grain=i.world*.28;
                float4 fibre=Fibre(grain);
                float4 flow=Swirl(grain*.38+i.uv.w+q*.187);
                float4 tip=Swirl(grain*1.26+flow.rg*.11);
                float2 mark=q+.28*(fibre.rg-.5)+.33*(flow.rg-.5);
                float2 t=float2(1-i.uv.w,i.uv.w);
                float tooth=Swirl(grain*1.6+q*float2(.69,.17)+t).a;
                mark.x*=1.14+.19*mark.y+.177*sin(13*mark.y+t.x*18);
                float ink=flow.b*.69+fibre.a*.31;
                float crest=length(mark)-.389*(ink-.52)-.173*(tip.g-.46)-.16*(tooth-.5);
                float spread=.447+.196*sqrt(age)+.091*i.dye.z;
                float fill=1-smoothstep(spread*.65,spread,crest);
                float water=1-smoothstep(.13,spread+.21,crest);
                float stain=smoothstep(age-.32,age+.19,ink+.176*tip.b);
                float edge=exp2(-57*abs(crest-spread*.87));
                float w=(1-smoothstep(.53,1,age));
                float dryCore=(.196+.423*tip.a+.37*tooth)*fill;
                float pigment=w*(dryCore+.73*edge+.226*water)*(.33+.67*stain);
                float wet=fill*(1-smoothstep(0,.68,age))*stain;
                float bounds=1-smoothstep(.82,1,max(abs(q.x),abs(q.y)));
                return half4(pigment*i.dye.r,wet*i.dye.g,edge*wet*i.dye.r,0)*bounds;
            }
            ENDHLSL
        }
    }
}
