Shader "Project/InkboundTown/Painted River"
{
    Properties{_BaseColor("Paper water",Color)=(.957,.949,.918,1) _ReflectionStrength("Reflection",Range(0,1))=.32}
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10"}
        Cull Off
        Pass
        {
            Tags{"LightMode"="UniversalForward"}
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Debug/DebuggingCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;float _ReflectionStrength;
            CBUFFER_END
            TEXTURE2D(_InkTownReflection);SAMPLER(sampler_InkTownReflection);
            float4x4 _InkTownReflectionVP;
            float _InkTownReflectionReady;
            float4 _InkBoat0,_InkBoat1,_IT_MoorA,_IT_MoorB;
            #include "WetPaper.hlsl"
            float noise(float2 p){return Fibre(p*.136).r;}
            float wake(float2 p,float4 boat)
            {
                float2 d=p-boat.xy;float back=-dot(d,boat.zw),side=abs(dot(d,float2(-boat.w,boat.z)));
                float envelope=smoothstep(0,.6,back)*(1-smoothstep(2.5,7,back))*step(.1,dot(boat.zw,boat.zw));
                float wakeLine=abs(side-(.55+back*.22+sin(back*2-_Time.y*.8)*.035));
                float broken=smoothstep(.25,.7,noise(float2(back*3,side*.8)));
                return (1-smoothstep(.025,.13,wakeLine))*envelope*broken;
            }
            float mooring(float2 p,float2 centre,float turbulence)
            {
                float2 at=p-centre;
                if(abs(at.x)>2.69 || abs(at.y)>4.51)return 0;
                float d=length(float2(at.x-at.y*.16,at.y*.284))-.754+.143*turbulence;
                float tide=frac(d*3.49-_Time.y*.35+.12*turbulence);
                return (.26*exp2(-4.6*abs(d))+.34*exp2(-20*abs(tide-.47)))*(1-smoothstep(.16,.81,d));
            }
            struct A{float4 p:POSITION;float2 uv:TEXCOORD0;};
            struct V{float4 p:SV_POSITION;float3 world:TEXCOORD0;float4 reflection:TEXCOORD1;float2 uv:TEXCOORD2;};
            V vert(A i){V o;o.world=TransformObjectToWorld(i.p.xyz);o.p=TransformWorldToHClip(o.world);o.reflection=mul(_InkTownReflectionVP,float4(o.world,1));o.uv=i.uv;return o;}
            half4 frag(V i):SV_Target
            {
                #if defined(DEBUG_DISPLAY)
                    half4 debugColor;if(CalculateColorForDebugSceneOverride(debugColor))return debugColor;
                #endif
                float2 uv=i.reflection.xy/max(.001,i.reflection.w)*.5+.5;
                #if UNITY_UV_STARTS_AT_TOP
                    uv.y=1-uv.y;
                #endif
                float2 p=i.world.xz;
                float bank=pow(saturate(2*abs(i.uv.x-.5)),1.63);
                float d=distance(i.world,_WorldSpaceCameraPos);
                float detail=1-smoothstep(18,65,d);
                float t=_Time.y;
                float2 flow=p*float2(.048,.19)+float2(.002,-.018)*t;
                half4 veil=Fibre(p*.083);
                half4 drift=Swirl(flow*.68+.036*veil.rg);
                half4 brush=Swirl(p*float2(.135,.122)+drift.rg*.012-float2(.004,.013)*t);
                half4 crests=Fibre(p.yx*float2(.59,.034)+.009*drift.rg-float2(.036*t,0));
                float2 delta=(_IT_Focus.xyz-i.world).xz;
                float pull=Withdrawal(i.world,drift.b);
                float climb=saturate(pull*1.35)*sin(length(delta)*1.87+_Time.y*4.8);
                float undulation=(crests.b-.5)*.87+(brush.a-.5)*1.12;
                float2 ripple=(drift.rg-.5)*float2(.039,.012)
                               +undulation*float2(.023,.016)*(.69+.31*detail)
                               +climb*delta/max(.05,length(delta))*.058;
                float2 q=uv+ripple;
                half3 reflected=SAMPLE_TEXTURE2D(_InkTownReflection,sampler_InkTownReflection,saturate(q)).rgb;
                half3 bleed=SAMPLE_TEXTURE2D(_InkTownReflection,sampler_InkTownReflection,saturate(q+ripple*.45)).rgb;
                half3 wet=lerp(reflected,bleed,.29);
                float dark=saturate(1.13-dot(wet,half3(.31,.56,.13))*1.28);
                float broken=smoothstep(.09,.61,.59*brush.a+.31*drift.b+.27*crests.b);
                float silver=smoothstep(.665,.866,.69*brush.a+.27*veil.r+.18*crests.b);
                float whitecap=smoothstep(.671,.883,crests.b*.74+brush.b*.36)*smoothstep(.33,.56,drift.r);
                float window=smoothstep(0,.09,min(min(q.x,q.y),min(1-q.x,1-q.y)));
                float ink=dark*broken*_InkTownReflectionReady*window;
                ink*=saturate(_ReflectionStrength*1.92+.19)*(.66+.48*bank);
                float sediment=pow(saturate(bank),2.3)*smoothstep(.2,.88,veil.g);
                float strength=.06+.20*bank+.29*sediment+.16*(drift.b-.42)+ink*1.79;
                strength+=.14*smoothstep(.56,.83,brush.a)*(.56+.44*bank);
                float boat=wake(p,_InkBoat0)+wake(p,_InkBoat1);
                float2 origin=(_IT_Rake.xyz-i.world).xz;
                float energy=RakeWash(i.world);
                float eddy=mooring(p,_IT_MoorA.xy,undulation)+mooring(p,_IT_MoorA.zw,undulation)
                          +mooring(p,_IT_MoorB.xy,undulation)+mooring(p,_IT_MoorB.zw,undulation);
                strength+=.54*boat+.56*energy+eddy*(.31+broken);
                float trail=pow(saturate(1-bank),2);
                float still=1-smoothstep(0,.87,abs(p.x)*.12);
                strength*=1-.13*trail-.13*still;
                half3 base=lerp(IT_Paper,_BaseColor.rgb,.21);
                half3 color=lerp(IT_Soot,base,exp2(-max(0,strength)*1.48));
                color=lerp(color,base,(silver*.68+.58*whitecap)*(.48+.52*detail));
                color=lerp(color,IT_Paper,saturate(.296*pull+FarewellWash(i.world,8,0,veil.r,drift.b)));
                color+=(crests.a-.5)*.029*detail;
                float fog=smoothstep(22,115,d);
                return half4(lerp(color,IT_Paper,fog),1);
            }
            ENDHLSL
        }
    }
}
