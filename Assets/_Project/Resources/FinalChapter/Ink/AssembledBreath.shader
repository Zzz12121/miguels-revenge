Shader "Project/FinalChapter/AssembledBreath"
{
    Properties
    {
        [NoScaleOffset]_IT_Xuan("Rice paper",2D)="gray"{}
        [NoScaleOffset]_IT_Swirls("Advection",2D)="gray"{}
        _Pulse("Time, weight, heat and visibility",Vector)=(0,.5,0,1)
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent"}
        Cull Back ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            Tags{"LightMode"="SRPDefaultUnlit"}
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #define IT_LOCAL_INK
            #include "../../../VFX/InkboundTown/Shaders/WetPaper.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Pulse;
            CBUFFER_END
            struct V{float4 pos:SV_POSITION;float3 model:TEXCOORD0;};
            V vert(float3 p:POSITION)
            {
                V o;
                o.model=p;
                o.pos=TransformObjectToHClip(p);
                return o;
            }
            // March inside the deformed unit volume. Inner highlights are attenuated by the
            // ink in front of them, so the luminous veins emerge between darker folded lobes.
            half4 frag(V i):SV_Target
            {
                float3 view=TransformWorldToObject(_WorldSpaceCameraPos);
                float3 d=normalize(i.model-view);
                float t=_Pulse.x;
                float x=dot(d,i.model);
                float h=max(.0,x*x+1-dot(i.model,i.model));
                float len=2*sqrt(h);
                float3 centre=i.model-x*d;
                float rr=dot(centre,centre);
                float3 p=centre-d*len*.5;
                float3 step=d*len/16;
                float z=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos)),_ZBufferParams);
                float dz=dot(UNITY_MATRIX_V[2].xyz,TransformObjectToWorldDir(step,false));
                float depth=-TransformWorldToView(TransformObjectToWorld(p)).z;
                float transmittance=1;
                float3 sum=0;
                float3 ember=lerp(float3(1.42,.857,.293),float3(2.9,2.67,1.67),_Pulse.z);
                [unroll(16)] for(int k=0;k<16;k++)
                {
                    p+=step;
                    depth-=dz;
                    float r=length(p);
                    float2 cell=p.xz;
                    float theta=t*(.57+1.09*_Pulse.y)+p.y*2.85-r*3.92;
                    float2 v=float2(cos(theta),sin(theta));
                    float2 spin=float2(dot(cell,v),dot(cell,v.yx*float2(-1,1)));
                    float2 q=spin*float2(.467,.31)+float2(.147*p.y,.231*p.y-.087*t);
                    float4 wind=SAMPLE_TEXTURE2D_LOD(_IT_Swirls,sampler_IT_Swirls,q,1.0);
                    float4 brush=SAMPLE_TEXTURE2D_LOD(_IT_Xuan,sampler_IT_Xuan,
                        float2(p.y*.27+spin.x,p.y*.46+spin.y*.18)+wind.rg*.209+float2(.039*t,r*.26),1.26);
                    float vortex=p.y+.21*sin(6.1*r-2.3*t+2.7*spin.y)+.24*(wind.r-.5);
                    float veil=.28*brush.r+.51*wind.b+.33*brush.g+.099*wind.a;
                    float at=r+.13*(.51-wind.b)+.046*(brush.b-.4);
                    float soft=1-smoothstep(.62,.976,at);
                    float dense=smoothstep(.49,.81,veil-.264*abs(vortex));
                    float outside=exp2(-109*(vortex*vortex))*smoothstep(.42,.721,veil);
                    float heart=1-smoothstep(.094,.459,at);
                    float feather=smoothstep(.35,.825,veil+wind.r*.261);
                    float seam=exp2(-abs(vortex+.105)*81)*smoothstep(.25,.63,brush.g);
                    float veilOpacity=soft*(.89*dense+.178*feather+.74*outside);
                    float opacity=(1-exp2(-(veilOpacity+heart*.527)*len*.757))*saturate((z-depth)*15);
                    float3 water=lerp(float3(.004,.009,.017),float3(.317,.354,.36),pow(1-dense,3)*(.61+brush.b*.39));
                    float3 tone=lerp(water,IT_Paper,feather*outside*.317);
                    tone+=ember*(heart*(1.13+1.271*_Pulse.z)+seam*.681)*(.48+_Pulse.y*.77);
                    tone+=float3(.61,.59,.513)*pow(saturate(brush.a),5)*feather*.22;
                    sum+=transmittance*opacity*tone;
                    transmittance*=1-opacity;
                }
                float flare=exp2(-16*rr)*.567+exp2(-75*rr)*.84;
                sum+=ember*flare*(.225+_Pulse.z*.475);
                return half4(sum,1-transmittance)*_Pulse.w;
            }
            ENDHLSL
        }
    }
}
