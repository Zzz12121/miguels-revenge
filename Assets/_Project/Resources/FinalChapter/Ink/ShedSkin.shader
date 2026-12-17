Shader "Project/FinalChapter/ShedSkin"
{
    Properties
    {
        _BaseMap("Robe",2D)="white"{}
        _BaseColor("Pigment",Color)=(1,1,1,1)
        _Change("Saturation",Range(0,1))=0
        _Anchor("Chest",Vector)=(0,1,0,1)
        _Slip("Current",Vector)=(1,0,0,0)
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest"}
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "../../../VFX/InkboundTown/Shaders/WetPaper.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST,_BaseColor,_Anchor,_Slip;
            float _Change;
        CBUFFER_END
        TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
        struct A{float3 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;};
        struct V{float4 p:SV_POSITION;float3 n:TEXCOORD0;float2 uv:TEXCOORD1;float3 local:TEXCOORD2;float3 world:TEXCOORD3;};
        V vert(A i)
        {
            V o;
            o.world=TransformObjectToWorld(i.p);
            o.n=TransformObjectToWorldNormal(i.n);
            o.uv=TRANSFORM_TEX(i.uv,_BaseMap);
            float3 d=o.world-_Anchor.xyz;
            o.local=d;
            float4 warp=SAMPLE_TEXTURE2D_LOD(_IT_Swirls,sampler_IT_Swirls,i.uv*.523+d.xy*.136,1);
            float amount=saturate(_Change*(1.08-saturate(length(d))*.43)+_Change*_Change*.46);
            float3 force=_Slip.xyz*(.1+.71*warp.b)+.36*(warp.rgb-.46)-d*.218;
            o.world+=force*amount;
            o.p=TransformWorldToHClip(o.world);
            return o;
        }
        half4 surface(V i):SV_Target
        {
            half4 cloth=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv)*_BaseColor;
            float4 field=Swirl(i.uv*.98+i.local.zy*.142);
            float4 fine=Fibre(i.local.zy*float2(.75,.188)+field.rg*.063+i.uv*.34);
            float dist=length(i.local*float3(1.18,.75,1));
            float seed=.433*field.b+.27*fine.r+.147*fine.a+.33*saturate(dist*.81);
            float dissolve=seed-(_Change*1.309-.078);
            clip(dissolve);
            float border=1-smoothstep(.0,.122,dissolve);
            float3 n=normalize(i.n);
            float rim=pow(saturate(1-abs(dot(n,GetWorldSpaceNormalizeViewDir(i.world)))),3);
            half shade=.62+.54*saturate(dot(n,GetMainLight().direction));
            half3 dye=cloth.rgb*shade;
            float soft=smoothstep(.0,.47,_Change);
            dye=lerp(dye,float3(.009,.016,.023)+.136*field.r*rim,soft*.85);
            dye+=rim*.197+border*float3(.419,.422,.392)*(.33+fine.b);
            return half4(dye,1);
        }
        ENDHLSL
        Pass
        {
            Tags{"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment surface
            ENDHLSL
        }
        Pass
        {
            Tags{"LightMode"="DepthOnly"}
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment depth
            half4 depth(V i):SV_Target{surface(i);return 0;}
            ENDHLSL
        }
        Pass
        {
            Tags{"LightMode"="DepthNormalsOnly"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment depthN
            half4 depthN(V i):SV_Target{surface(i);return half4(normalize(i.n),0);}
            ENDHLSL
        }
    }
}
