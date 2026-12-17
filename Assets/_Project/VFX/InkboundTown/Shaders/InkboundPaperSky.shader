Shader "Project/InkboundTown/Paper Sky"
{
    Properties { _Tint("Unpainted xuan paper",Color)=(.957,.949,.918,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            CBUFFER_END
            struct A{float4 p:POSITION;};
            struct V{float4 p:SV_POSITION;float3 ray:TEXCOORD0;};
            V vert(A i){V o;o.p=TransformObjectToHClip(i.p.xyz);o.ray=i.p.xyz;return o;}
            #include "WetPaper.hlsl"
            half4 frag(V i):SV_Target
            {
                float3 ray=normalize(i.ray);
                float2 uv=float2(atan2(ray.x,ray.z)*.95493,asin(ray.y)*.932);
                half4 warp=Swirl(uv*.5);
                half4 wash=Fibre(uv+.043*(warp.rg-.5));
                half4 fibre=Fibre(uv*float2(2,5.7));
                float mist=wash.r*.42+wash.g*.31+warp.b*.21+fibre.g*.15;
                float layer=smoothstep(.38,.82,mist)*(.042+.109*smoothstep(.03,.32,ray.y));
                float cloud=1-smoothstep(.23,.88,ray.y);
                float air=smoothstep(.0,.24,ray.y);
                half3 tint=lerp(IT_Paper,_Tint.rgb,.16);
                tint*=1-(.052*air+layer*cloud)*(1-smoothstep(0,.38,_IT_Atmosphere.z));
                tint+=(fibre.a-.5)*.039;
                return half4(lerp(tint,IT_Paper,smoothstep(.4,.9,_IT_Atmosphere.z)),1);
            }
            ENDHLSL
        }
    }
}
