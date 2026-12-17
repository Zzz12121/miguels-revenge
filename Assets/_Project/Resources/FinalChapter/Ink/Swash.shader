Shader "Project/FinalChapter/Swash"
{
    Properties { [NoScaleOffset] _Erosion("Sand pores",2D)="gray"{} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-4" "RenderType"="Transparent" }
        ZWrite Off Cull Off Blend One OneMinusSrcAlpha
        Pass
        {
            Name "Shallows"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Erosion);SAMPLER(sampler_Erosion);
            struct Vtx {float4 p:POSITION;float2 uv:TEXCOORD0;};
            struct Out {float4 p:SV_POSITION;float3 world:TEXCOORD0;float2 uv:TEXCOORD1;};
            Out vert(Vtx v)
            {
                Out o;
                o.world=TransformObjectToWorld(v.p.xyz);
                o.uv=v.uv;
                o.p=TransformWorldToHClip(o.world);
                return o;
            }
            half4 rock(float2 uv) {return SAMPLE_TEXTURE2D(_Erosion,sampler_Erosion,uv);}
            half4 frag(Out i):SV_Target
            {
                // The resting contour comes from the actual terrain height, independent
                // of the camera. Swash travels faster up the beach than the return.
                float2 p=i.world.xz;
                float x=i.uv.x;
                float d=i.uv.y*9.09;
                float t=_Time.y;
                float range=distance(GetCameraPositionWS(),i.world);
                half4 mottling=rock(p*.0874+.001);
                half4 runup=rock(p*.206+float2(.035,-.061)*t);
                float phase=t*1.78+x*.107+.38*sin(x*.514-t*.388);
                float crest=sin(phase)+.34*sin(phase*1.986+.82);
                float drift=.19*sin(x*.63+t*.97)+.172*cos(x*1.073-t*.86);
                float v=d-(.796+.73*crest+.49*(mottling.a-.5)+.46*(runup.b-.5)+drift);
                half4 wash=rock(p*float2(.785,1.15)+float2(.132*t,-.089*t-.21*crest)+runup.rg*.054);
                half4 brine=rock(p*.622+float2(-.136*t,-.177*t)+wash.rg*.109);
                float aa=clamp(fwidth(v),.032,.35);
                float signedEdge=v-.296*(wash.b-.41)-.231*(brine.a-.46);
                half sheet=1-smoothstep(-aa,aa+.095,signedEdge);
                float inner=abs(signedEdge+.147-.116*runup.b);
                half lip=1-smoothstep(.046,.147+aa,inner);
                float pores=smoothstep(.426,.782,brine.b*.72+wash.a*.54);
                half trace=exp2(-2.26*abs(v+.35))*(.15+.85*pores);
                float breaker=abs(v+1.06+.41*(wash.a-.38)+.19*sin(x*2.67+t));
                half scum=(1-smoothstep(0,.248+aa,breaker))*pores;
                float back=d+.628+.377*drift+.491*(wash.b-.5)+.534*(brine.a-.5)-crest*.525;
                half undertow=exp2(-1.61*abs(back))*(.37+.94*pores);
                half foam=saturate(lip*.751+trace+.53*scum+undertow)*(.369+.49*wash.b);
                half wet=(1-smoothstep(1.85,3.67,d+mottling.a*.81+wash.a*.246))*.527;
                half tide=lerp(.916,saturate(.537*sheet+wet*.88-.377*sheet*wet),smoothstep(-.16,1.166,d));
                float3 view=SafeNormalize(GetCameraPositionWS()-i.world);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 light=sun.color*lerp(.09,.744,sun.shadowAttenuation)+SampleSH(half3(0,1,0))*.57;
                half3 pool=lerp(half3(.133,.086,.046),half3(.087,.199,.169),sheet);
                pool*=.797+.66*brine.b;
                float3 n=normalize(float3(wash.r-.5,5.2,wash.g-.5));
                half gleam=pow(1-saturate(dot(view,n)),4);
                half3 reflected=half3(.789,.913,.968)*(gleam*.67+pow(saturate(dot(view,reflect(-sun.direction,n))),128));
                half3 col=lerp(pool+reflected*(.527+.47*sheet),half3(.953,.98,.947),foam)*light;
                float a=saturate(tide+foam*(1-tide));
                a*=smoothstep(-4.11,-.396,d)*(1-smoothstep(73,147,range))*(1-smoothstep(105,125,abs(x)));
                return half4(col*a,a);
            }
            ENDHLSL
        }
    }
}
