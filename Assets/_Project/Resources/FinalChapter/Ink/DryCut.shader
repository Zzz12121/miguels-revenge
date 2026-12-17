Shader "Project/FinalChapter/Travelling Brush"
{
    Properties
    {
        _Tone("Water light",Color)=(.34,.82,.87,1)
        _Beat("Head / drying / shape / strength",Vector)=(1,0,0,1)
        _SpiritSight("Keep clear",Vector)=(0,0,0,0)
        [NoScaleOffset]_IT_Xuan("Fibre",2D)="gray"{}
        [NoScaleOffset]_IT_Swirls("Ink pressure",2D)="gray"{}
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4" "RenderType"="Transparent" "DisableBatching"="True"}
        ZWrite Off Cull Off ZTest LEqual
        Blend One OneMinusSrcAlpha
        Pass
        {
            Tags{"LightMode"="SRPDefaultUnlit"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #define IT_LOCAL_INK
            #include "../../../VFX/InkboundTown/Shaders/WetPaper.hlsl"
            #include "InkSight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Beat,_Tone,_SpiritSight;
            CBUFFER_END
            float _InkReflectionPass;
            struct A {float3 p:POSITION;float3 n:NORMAL;float4 rgba:COLOR;float2 uv:TEXCOORD0;};
            struct V {float4 p:SV_POSITION;float3 world:TEXCOORD0;float2 uv:TEXCOORD1;float4 rgba:COLOR;half3 normal:TEXCOORD2;};
            V vert(A a)
            {
                V o;
                float3 p=a.p;
                if(_Beat.z>.5&&_Beat.z<1.5)
                {
                    float phase=a.uv.x*9.1-_Time.y*4.5+a.rgba.z*8;
                    p.xz+=float2(.089*sin(phase),.084*cos(phase*.84))*a.uv.x;
                }
                o.world=TransformObjectToWorld(p);
                if(_Beat.z>1.5)
                {
                    float3 water=sin(o.world.yzx*float3(28,19,7)+a.uv.y*7.61);
                    o.world+=_Beat.y*_Beat.y*.184*water;
                }
                o.p=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(a.n);
                o.rgba=a.rgba;o.uv=a.uv;
                if(_InkReflectionPass>.5)o.p=float4(0,0,-2,1);
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float safety=lerp(.08,1,SpiritSight(i.world,_SpiritSight));
                float age=saturate(_Beat.y);
                float3 black=float3(.004,.008,.014);
                float3 pigment;
                float a;
                if(_Beat.z>1.5)
                {
                    // World-fixed silhouettes evaporate in the direction of the original stride.
                    float2 uv=i.world.xz*.626+i.world.y*float2(.17,.453);
                    float4 f=Swirl(uv+float2(.03,-age*.29));
                    float4 e=Fibre(uv*.749+f.xy*.127);
                    float rim=pow(1-abs(dot(SafeNormalize(i.normal),GetWorldSpaceNormalizeViewDir(i.world))),2.8);
                    float opacity=1-smoothstep(.58,1.34,age+.61*f.b+.35*e.g);
                    a=opacity*(.23+rim*.42)*_Beat.w;
                    pigment=lerp(black,_Tone.rgb,saturate(.08+.28*e.b+rim*.96));
                }
                else
                {
                    float curtain=step(.5,_Beat.z);
                    float u=i.uv.x,v=i.uv.y,id=i.rgba.b;
                    float2 coord=float2(u*.397-_Beat.x*.12,v*.138+id*1.17);
                    float4 eddy=Swirl(coord+float2(.036,0));
                    float4 fibre=Fibre(float2(.22*u-.027*_Time.y,.516*v+id)+.048*eddy.xy);
                    float4 jet=Swirl(float2(u*.617-_Time.y*lerp(.39,1.23,curtain),v*.57+id*.83)+.043*eddy.gb);
                    float w=v+.164*(eddy.g-.5)+.08*(jet.b-.5);
                    float shock=jet.a*.68+eddy.a*.43+.29*fibre.g;
                    float margin=_Beat.x-u+.138*(eddy.b-.53)+.052*(fibre.g-.43);
                    float head=smoothstep(-.036,.045,margin);
                    float trail=smoothstep(-.08,.147,u-.91*age+.24*(jet.g-.41));
                    float erode=smoothstep(.041,.56,shock+.273*w-age*.65);
                    float sheet=smoothstep(-.02,.27,w)*(1-smoothstep(.69,1,w));
                    float band=lerp(smoothstep(-.05,.61,w)*(1-smoothstep(.88,1.07,w)),sheet,curtain);
                    float density=i.rgba.a*lerp(.43+band*.7,.33+band*.78,curtain);
                    a=head*trail*erode*density*_Beat.w;
                    float ridge=1-smoothstep(.018,.122,abs(w-.815));
                    float plume=1-smoothstep(.007,.041,abs(w-.913+eddy.a*.03));
                    float shine=(ridge*.55+plume*.73+pow(saturate(1-margin*6),4)*.48)*(.49+shock);
                    float pressure=smoothstep(.433,.88,w)*smoothstep(.11,.75,shock);
                    pigment=lerp(black,_Tone.rgb,(.24*pressure+.047*fibre.b)*(.84+.24*jet.r));
                    pigment+=lerp(_Tone.rgb*1.61,2.4,plume)*shine;
                    if(curtain>.5)
                    {
                        pigment=lerp(black,_Tone.rgb*.55,jet.a*.22)+_Tone.rgb*.65*smoothstep(.62,.85,shock)*ridge;
                        a*=1.46*(1-smoothstep(.83,1,u));
                    }
                }
                a=saturate(a*safety);
                return half4(pigment*a,a);
            }
            ENDHLSL
        }
    }
}
