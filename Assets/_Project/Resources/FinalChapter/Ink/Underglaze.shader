Shader "Project/FinalChapter/Underglaze"
{
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent"}
        ZTest Always ZWrite Off Cull Off
        Blend One OneMinusSrcColor
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A {float3 vertexOS:POSITION;float2 uv:TEXCOORD0;half4 shape:COLOR;};
            struct V {float4 positionCS:SV_POSITION;float2 dir:TEXCOORD0;half4 shape:TEXCOORD1;};
            V vert(A i)
            {
                V o;
                o.positionCS=float4(i.vertexOS.x/96,(i.vertexOS.z-9)/96,.5,1);
                #if UNITY_UV_STARTS_AT_TOP
                    o.positionCS.y=-o.positionCS.y;
                #endif
                o.dir=i.uv;o.shape=i.shape;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float2 p=abs(i.dir);
                float r=lerp(length(p),max(p.x,p.y),i.shape.y);
                float spread=1-smoothstep(i.shape.z*.64,1,r);
                float core=exp2(-10*r*r);
                return saturate((.74*spread+.38*core)*i.shape.x);
            }
            ENDHLSL
        }
    }
}
