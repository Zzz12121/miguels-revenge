Shader "Project/FinalChapter/InkDepth"
{
    Properties
    {
        [NoScaleOffset]_InkBath("Local density",3D)="black"{}
        _BathMin("Corner",Vector)=(0,0,0,1)
        _BathSize("Extent",Vector)=(1,1,1,1)
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-2" "RenderType"="Transparent" "DisableBatching"="True"}
        Cull Front ZWrite Off ZTest Always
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
            #include "../../../VFX/InkboundTown/Shaders/WetPaper.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _BathMin,_BathSize;
            CBUFFER_END
            TEXTURE3D(_InkBath);SAMPLER(sampler_InkBath);
            float _InkReflectionPass;
            struct A {float3 pos:POSITION;};
            struct V {float4 pos:SV_POSITION;float3 world:TEXCOORD0;};
            V vert(A i)
            {
                V o;
                o.world=TransformObjectToWorld(i.pos);
                o.pos=TransformWorldToHClip(o.world);
                if(_InkReflectionPass>.5)o.pos=float4(0,0,-2,1);
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float3 eye=_WorldSpaceCameraPos;
                float3 ray=normalize(i.world-eye);
                float3 inv=rcp(ray+1e-7);
                float3 lo=(_BathMin.xyz-eye)*inv,hi=(_BathMin.xyz+_BathSize.xyz-eye)*inv;
                float3 f=min(lo,hi),g=max(lo,hi);
                float inside=max(.18,max(f.x,max(f.y,f.z)));
                float outside=min(g.x,min(g.y,g.z));
                float z=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos)),_ZBufferParams);
                outside=min(outside,z/max(.015,-mul((float3x3)UNITY_MATRIX_V,ray).z));
                clip(outside-inside-.01);
                float stride=max(_BathSize.w,(outside-inside)/64);
                float noise=frac(52.982*frac(dot(floor(i.pos.xy),float2(.06711056,.00583715))));
                float t=inside+stride*noise;
                float depth=0;
                float front=0;
                float flakes=0;
                float edge=0;
                float3 lastVelocity=0;
                float lastMass=0;
                [loop] for(int k=0;k<65;k++)
                {
                    if(t>outside||depth>5.8)break;
                    float3 p=eye+t*ray;
                    float3 uv=(p-_BathMin.xyz)/_BathSize.xyz;
                    float4 basin=SAMPLE_TEXTURE3D_LOD(_InkBath,sampler_InkBath,uv,0);
                    if(basin.w>.004)
                    {
                        float2 projected=p.xy+float2(.53,-.62)*p.z-basin.xy*.029;
                        half4 warp=SAMPLE_TEXTURE2D_LOD(_IT_Swirls,sampler_IT_Swirls,projected*.29+_Time.y*.053,0);
                        float2 grainUV=p.zy+float2(-.59,.38)*p.x-basin.zy*.027;
                        half4 fold=SAMPLE_TEXTURE2D_LOD(_IT_Swirls,sampler_IT_Swirls,grainUV*.813+warp.rg*.14-_Time.y*.036,0);
                        // Stretch the aqueous veil at shear boundaries. Gently curl
                        // the second density lookup across the local flow direction.
                        float3 turn=cross(basin.xyz-lastVelocity,ray);
                        float shearing=saturate(length(turn)*.55);
                        float3 d=float3(warp.rg,warp.b)-.5+.32*(float3(fold.brg)-.5);
                        d+=clamp(turn,-1,1)*.21*fold.a;
                        lastVelocity=basin.xyz;
                        float density=SAMPLE_TEXTURE3D_LOD(_InkBath,sampler_InkBath,uv+d*.042,0).w;
                        float threads=warp.b*.49+.31*fold.b+.23*fold.a;
                        float folded=.15+1.62*smoothstep(.264,.731,threads);
                        float mass=lerp(basin.w,density,.83)*folded;
                        // Isolated darker pockets in a translucent wash.
                        mass*=.74+.91*smoothstep(.051,.43,mass);
                        mass*=smoothstep(.001,.089,basin.w+(.061*threads-.033));
                        float layer=mass*stride*_BathMin.w*smoothstep(.24,.84,t);
                        front+=layer*exp2(-depth*1.36)*smoothstep(.48,.91,warp.b);
                        flakes+=layer*exp2(-depth*1.75)*smoothstep(.54,.82,fold.a)*(1-smoothstep(.09,.37,density));
                        // The buried dye absorbs light. Thin layers turning into
                        // the light catch a narrow reflection from the paper sky.
                        float surface=saturate(.5+5*(mass-lastMass));
                        edge+=layer*exp2(-depth*2.36)*surface*(.24+shearing)*smoothstep(.42,.76,warp.g+.17*fold.a);
                        lastMass=mass;
                        depth+=layer;
                    }
                    else { lastMass=0;lastVelocity=0; }
                    t+=stride;
                }
                float a=(1-exp2(-1.45*depth))*GuardPlayer(eye+ray*min(outside,distance(eye,_IT_User.xyz)-.56));
                float3 tint=lerp(float3(.159,.169,.182),float3(.0042,.0054,.0071),smoothstep(.074,1.05,depth));
                tint+=saturate(front)*.024+saturate(flakes)*.104;
                tint+=float3(.144,.156,.157)*saturate(edge);
                a*=1-smoothstep(.08,.77,_IT_Atmosphere.z);
                return half4(tint*a,a);
            }
            ENDHLSL
        }
    }
}
