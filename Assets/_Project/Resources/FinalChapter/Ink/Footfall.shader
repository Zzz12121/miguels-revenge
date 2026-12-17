Shader "Project/FinalChapter/Footfall"
{
    Properties { [NoScaleOffset] _Weather("Erosion",2D)="gray"{} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off Cull Off Blend One OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_Weather); SAMPLER(sampler_Weather);
            struct Input{float3 p:POSITION;half4 tint:COLOR;float2 uv:TEXCOORD0;float4 effect:TEXCOORD1;};
            struct Vary{float4 p:SV_POSITION;half4 tint:COLOR;float2 uv:TEXCOORD0;float4 effect:TEXCOORD1;float z:TEXCOORD2;};
            Vary vert(Input v)
            {
                Vary o;
                o.p=TransformWorldToHClip(v.p);
                o.z=-TransformWorldToView(v.p).z;
                o.tint=v.tint;o.uv=v.uv;o.effect=v.effect;
                return o;
            }
            half4 frag(Vary i):SV_Target
            {
                float k=i.effect.x;
                float seed=i.effect.y;
                float age=i.effect.z;
                float2 p=i.uv*2-1;
                half3 c=i.tint.rgb;
                float mask=0;
                float flare=0;
                float r2=dot(p,p);
                float aa=max(.014,fwidth(p.x)+fwidth(p.y));
                if(k<.5)mask=exp2(-r2*4.73)*saturate((1-r2)*3);
                else
                {
                    half4 g=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,i.uv*.227+seed);
                    float n=g.a-.5;
                    if(k<1.5)
                    {
                        float2 local=p;
                        local.x-=seed*.11*p.y;
                        float heel=length((local+float2(.024,.478))*float2(1.88,2.837));
                        float toe=length((local-float2(.028,.302))*float2(1.48,1.78));
                        float arch=length((local+float2(seed*.123,.165))*float2(3.23,2.16));
                        float d=min(arch,min(heel,toe))+n*(.21+age*.33);
                        float rim=smoothstep(.73-aa,.96+aa,d);
                        c=lerp(c,half3(.92,.593,.26),rim*.43);
                        mask=(1-smoothstep(.91-aa,1.13+aa,d))*(.87+.23*g.b);
                    }
                    else if(k<2.5)
                    {
                        float d=r2*(1+n*.28)+.266*n;
                        mask=pow(saturate(1-d),2)*(.48+g.b*.81);
                    }
                    else if(k<3.5)
                    {
                        mask=exp2(-r2*6.07)+.57*exp2(-r2*49);
                        flare=.875;
                    }
                    else if(k<4.5)
                    {
                        float edge=abs(p.y+.187*sin(3.24*p.x+seed*13))-.68*(1-r2*.89);
                        mask=(1-smoothstep(-.15,.071+aa*.43,edge))*(.83+g.b*.22);
                        c*=.71+.48*saturate(.56+p.y)+.25*n;
                    }
                    else if(k<5.5)
                    {
                        float rad=sqrt(r2)+n*.11;
                        float edge=abs(rad-.75+.036*sin(p.x*12+age*3));
                        mask=(1-smoothstep(.014,.073+aa,edge))*smoothstep(.16,.72,g.b+.22*g.r);
                        mask+=.378*(1-smoothstep(.008,.139+aa,abs(rad-.48)))*g.a;
                    }
                }
                float z=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.p)),_ZBufferParams);
                float soften=k<1.5?1:saturate((z-i.z)*(k>5.5?2.04:11.5));
                half a=saturate(mask*i.tint.a*soften*smoothstep(.28,1.33,i.z));
                return half4(c*a,a*(1-flare));
            }
            ENDHLSL
        }
    }
}
