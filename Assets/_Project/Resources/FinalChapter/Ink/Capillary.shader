Shader "Project/FinalChapter/Capillary"
{
    Properties
    {
        [HideInInspector]_IT_Floating("Rising",Float)=0
        [HideInInspector]_SpiritSight("Hero",Vector)=(0,0,0,0)
        [NoScaleOffset]_IT_Xuan("Fibre",2D)="gray"{}
        [NoScaleOffset]_IT_Swirls("Advection",2D)="gray"{}
        [NoScaleOffset]_Suspension("Floating pigment",2D)="black"{}
        [NoScaleOffset]_IT_Billow("Billow",2D)="gray"{}
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+1" "RenderType"="Transparent" "DisableBatching"="True"}
        ZWrite Off Cull Off ZTest LEqual
        Blend One OneMinusSrcAlpha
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
            #include "InkSight.hlsl"
            #include "Suspension.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _SpiritSight;
                float _IT_Floating;
            CBUFFER_END
            float _InkReflectionPass;
            struct A {float3 p:POSITION;float4 rgba:COLOR;float2 uv:TEXCOORD0;float4 paint:TEXCOORD1;float4 axis:TEXCOORD2;};
            struct V {float4 p:SV_POSITION;half4 rgba:COLOR;float2 uv:TEXCOORD0;float4 paint:TEXCOORD1;float eyeZ:TEXCOORD2;float3 world:TEXCOORD3;};
            V vert(A i)
            {
                V o;
                if(i.axis.x>0)
                {
                    float2 q=(2*i.uv-1)*i.axis.xy;
                    float2 spun=float2(q.x*i.axis.z-q.y*i.axis.w,q.x*i.axis.w+q.y*i.axis.z);
                    i.p+=UNITY_MATRIX_V[0].xyz*spun.x+UNITY_MATRIX_V[1].xyz*spun.y;
                }
                o.p=TransformWorldToHClip(i.p);
                o.rgba=i.rgba;o.uv=i.uv;o.paint=i.paint;
                if(i.paint.x<2.5||i.paint.x>8.5)o.rgba.a*=GuardPlayer(i.p);
                o.world=i.p;
                o.eyeZ=-TransformWorldToView(i.p).z;
                if(_InkReflectionPass>.5)o.p=float4(0,0,-2,1);
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float kind=i.paint.x;
                float seed=i.paint.y;
                float age=saturate(i.paint.z);
                float clock=i.paint.w;
                float2 uv=i.uv;
                float v=uv.y*2-1;
                float x=uv.x;
                float opacity=0;
                float3 color=i.rgba.rgb;
                float2 flow=float2(x*.48-clock*.17,v*.117+seed*1.56);
                float4 folds=Swirl(flow+float2(seed,.04*clock));
                float2 highUV=float2(x*.64-clock*.22,v*.246+seed*2.16)+.031*(folds.rg-.5);
                float4 fine=Swirl(highUV);
                float y=abs(v+(folds.g-.5)*.28+(fine.r-.5)*.087);
                float border=1-smoothstep(.76,1,abs(v));
                float endFade=smoothstep(0,.052,x)*(1-smoothstep(.88,1,x));
                float bristle=smoothstep(.15,.83,fine.a*.69+folds.a*.42);
                [branch] if(kind>11.5)
                {
                    // A glint follows the grip, then separates into broken, pigmented wisps.
                    // Keep the metal legible as the light source. No long central hot stripe.
                    float drift=sin(x*8.13+clock*2.63+seed*17.0);
                    float scatter=.065+.282*x;
                    float ridge=v+scatter*(folds.g-.5)*1.81+.13*drift*x;
                    float track=abs(ridge);
                    float feather=smoothstep(.19,.81,.59*fine.g+.51*folds.a+.27*bristle);
                    float hair=abs(ridge-(.14+.43*x)*drift+.21*(fine.b-.46));
                    float vein=exp2(-track*18)*(1-smoothstep(.031,.426,x));
                    float wisps=exp2(-hair*24)*(.43+.70*bristle);
                    float pool=exp2(-ridge*ridge*5.17);
                    float tears=smoothstep(.04,.51,bristle+feather*.63-.77*x);
                    float stroke=pool*(.18+.57*feather)*tears;
                    opacity=(stroke+vein*.571+wisps*.683)*border*(1-smoothstep(.34,1,x));
                    color=lerp(color*.87,half3(1.45,1.26,.874),saturate(vein*.632+wisps*.19));
                }
                else if(kind>10.5)
                {
                    // Irregular dry islands speckled by liquid at the outside. No ring contour.
                    float2 d=2*uv-1;
                    float grains=Swirl(uv*.65+folds.rg*.145+float2(seed,.023*clock)).g;
                    float pool=.5+.62*(grains-.52)+.724*(folds.g-.5)+.65*(fine.a-.47);
                    float depth=pool-dot(d,d)*1.073-.137*age;
                    opacity=(smoothstep(.019,.175,depth)*.86+.104*smoothstep(-.17,.17,depth))
                        *border*endFade;
                    color+=.036*(1-smoothstep(.058,.276,depth));
                }
                else if(kind>8.5)
                {
                    half4 suspended=SuspendedWash(uv,seed,age,clock,kind>9.5,folds,fine);
                    color+=suspended.rgb;
                    opacity=suspended.a;
                }
                else if(kind<.5)
                {
                    // Attached liquid ligament; ink is darkest just inside the thin reflected lip.
                    float thick=saturate(.55+.21*(folds.b-.44)+.16*(fine.b-.47)+.23*(1-x));
                    float lip=exp2(-abs(y-thick)*63)*smoothstep(.33,.68,folds.a);
                    float dense=1-smoothstep(thick*.26,thick,y);
                    float diffusion=(1-smoothstep(.09,.93,y))*(.25+.71*bristle);
                    opacity=(dense*(.38+.58*bristle)+.53*diffusion+lip*.27)*border*endFade;
                    color+=.095*lip+.048*(1-dense)+.023*bristle*(1-diffusion);
                }
                else if(kind<1.5||kind>7.5)
                {
                    float2 q=uv+(folds.rg-.5)*.12;
                    if(seed>.5)q.x=1-q.x;
                    half4 b=InkBloom(q,age);
                    float tail=smoothstep(.0,.12,x)*(1-smoothstep(.87,1,x))*border;
                    float wet=kind>7.5?.31:.96;
                    opacity=tail*(b.r*.58*wet+b.g*.51+b.b*.21+b.a*.16);
                    color+=float3(.056,.059,.062)*(1-b.r)+.072*b.b;
                }
                else if(kind<2.5)
                {
                    float deviation=v+(folds.r-.5)*.37;
                    float thread=abs(deviation+sin(x*8+clock+seed*9)*.093);
                    float split=abs(deviation-.31*sin(3.14159*x));
                    float width=max(.052,fwidth(v)*.51);
                    opacity=((1-smoothstep(.032,width+.23,thread))*.78+
                        (1-smoothstep(.012,width+.067,split))*.39)*(.53+.63*bristle)*endFade*border;
                }
                else if(kind<3.5)
                {
                    // History is head first: a sharp silver core, translucent coloured paint and dry forks.
                    float core=exp2(-y*15);
                    float body=exp2(-y*y*6.12)*(.45+.68*bristle);
                    float thread=exp2(-abs(y-.43-.09*folds.r)*44)*bristle;
                    float opened=smoothstep(-.1,.22,.71+bristle*.51+fine.b*.22-x);
                    opacity=(core*.79+body*.52+thread*.61)*opened*border*(1-smoothstep(.55,1,x));
                    color=lerp(color,half3(1.65,1.57,1.39),core*.75);
                }
                else if(kind<4.5)
                {
                    float2 q=2*uv-1;
                    q.x*=1+q.y*.26;
                    float d=length(q)+.13*(fine.r-.5);
                    float bead=1-smoothstep(.64,.934,d);
                    float light=exp2(-78*dot(q-float2(-.22,.43),q-float2(-.22,.43)));
                    opacity=bead;
                    color+=light*.53+.045*smoothstep(.4,.81,d);
                }
                else if(kind<6.5)
                {
                    float breakage=smoothstep(age*.71-.14,age*.71+.37,bristle+.22*folds.b);
                    float body=1-smoothstep(.22,.86,y-.33*(bristle-.5));
                    float cable=exp2(-abs(y-.65)*36);
                    opacity=(body*.89+bristle*.23+cable*.57)*breakage*border;
                    opacity*=kind<5.5?endFade:1;
                    color+=cable*.17+.071*(1-body);
                }
                else
                {
                    // A curled piece torn off a wet brush stroke. Fade every edge of
                    // the supporting card, then carve inward along the grain.
                    float h=saturate(x*4*(1-x));
                    float lift=(seed-.5)*.57*(1-h)+.15*sin(seed*12+x*4.8);
                    float sideways=abs(v+lift+.16*(fine.r-.5));
                    float grain=Swirl(float2(.6*x+seed,1.11*v+seed)).a;
                    float blade=.80*pow(h,.76)*lerp(.63,1.08,x)+.19*(grain-.41);
                    float edge=sideways-blade;
                    float fibers=smoothstep(.13,.44,grain+.14*bristle);
                    float rim=1-smoothstep(-.05,.10,edge);
                    opacity=rim*border*endFade*(.72+.25*fibers)*smoothstep(.02,.31,h);
                    opacity*=1-smoothstep(.74,.99,x+.27*(1-fibers));
                    color+=.19*exp2(-abs(edge)*23)*fibers+.043*(1-bristle);
                }
                float z=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.p)),_ZBufferParams);
                float fade=saturate((z-i.eyeZ)*31+.113)*smoothstep(.12,.91,i.eyeZ);
                // A large wash can straddle the complete silhouette even though
                // all four corners are clear. Evaluate at the pixel, not the corners.
                float sight=SpiritSight(i.world,_SpiritSight);
                fade*=lerp(.037,1,sight);
                float alpha=saturate(opacity*i.rgba.a*fade)*(1-smoothstep(.08,.77,_IT_Atmosphere.z)*(1-_IT_Floating));
                return half4(color*alpha,alpha);
            }
            ENDHLSL
        }
    }
}
