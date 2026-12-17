Shader "Project/FinalChapter/Spindrift"
{
    Properties
    {
        [NoScaleOffset]_Weather("Ink granules",2D)="gray"{}
        [HideInInspector]_SpiritSight("Keep clear",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+6" "RenderType"="Transparent" "DisableBatching"="True"}
        ZWrite Off Cull Off ZTest LEqual
        Blend One OneMinusSrcAlpha
        Pass
        {
            Tags{"LightMode"="SRPDefaultUnlit"}
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "InkSight.hlsl"
            TEXTURE2D(_Weather); SAMPLER(sampler_Weather);
            CBUFFER_START(UnityPerMaterial)
                float4 _SpiritSight;
            CBUFFER_END
            float _InkReflectionPass;
            struct A {float3 world:POSITION; half4 tint:COLOR; float2 uv:TEXCOORD0;float4 stamp:TEXCOORD1;float4 axis:TEXCOORD2;};
            struct V {float4 p:SV_POSITION;half4 tint:COLOR;float2 uv:TEXCOORD0;float3 stamp:TEXCOORD1;float eyeZ:TEXCOORD2;};
            V vert(A i)
            {
                V o;
                float2 r=(2*i.uv-1)*i.axis.xy;
                float2 q=r.x*i.axis.zw+r.y*float2(-i.axis.w,i.axis.z);
                o.uv=i.uv*2-1;
                float3 centre=i.world;
                i.world+=UNITY_MATRIX_V[0].xyz*q.x+UNITY_MATRIX_V[1].xyz*q.y;
                o.eyeZ=-TransformWorldToView(i.world).z;
                o.p=TransformWorldToHClip(i.world);
                o.stamp=i.stamp.xyz;
                o.tint=i.tint;
                o.tint.a*=lerp(.085,1,SpiritSight(centre,_SpiritSight))*smoothstep(.22,1.24,o.eyeZ);
                if(_InkReflectionPass>.5)o.p=float4(0,0,-2,1);
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float seed=i.stamp.y,age=i.stamp.z;
                float2 uv=i.uv;
                float3 ink=i.tint.rgb;
                float z=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.p)),_ZBufferParams);
                float alpha=saturate((z-i.eyeZ)*58+.058)*i.tint.a;
                float density;
                [branch] if(i.stamp.x>.5)
                {
                    // A pin of light in a halo. Its size stays independent of the speed of the blade.
                    float d=dot(uv,uv);
                    float hot=exp2(-22*d);
                    density=(hot+.163*exp2(-4.5*d))*(1-smoothstep(.54,.95,d));
                    ink*=.91+hot*.81;
                    alpha*=saturate(1-age*age);
                }
                else
                {
                    // Sample inside the chosen cell at all mip levels. Small droplets retain a
                    // fractional coverage, the large ones separate into grains around a wet edge.
                    float index=floor(15.999*seed);
                    float2 cell=float2(fmod(index,4),floor(index*.25));
                    float2 tile=.5+.491*uv;
                    float footprint=max(length(ddx(tile)),length(ddy(tile)));
                    float mip=clamp(log2(max(1,footprint*126)),0,5);
                    float guard=.004*exp2(mip);
                    float2 coord=cell+clamp(tile,guard,1-guard);
                    float4 dye=SAMPLE_TEXTURE2D_LOD(_Weather,sampler_Weather,.25*coord,mip);
                    float noise=.43*dye.a+.57*dye.b;
                    float body=dye.r*(1-smoothstep(.16,.8,age-noise));
                    float grains=dye.g*(.87-.51*age);
                    float rim=1-smoothstep(.847,.993,max(abs(uv.x),abs(uv.y)));
                    density=saturate(body*1.25+grains+dye.b*.23)*rim;
                    ink=ink*(.54+.52*dye.a+.14*dye.b)+.027*(1-body);
                }
                float a=saturate(density*alpha);
                return half4(ink*a,a);
            }
            ENDHLSL
        }
    }
}
