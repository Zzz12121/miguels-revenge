Shader "Project/InkboundTown/Painted Surface"
{
    Properties
    {
        _BaseColor("Pigment tone",Color)=(.8,.8,.77,1)
        _BaseMap("Original painted detail",2D)="white"{}
        _TextureWeight("Texture luminance",Range(0,1))=0
        _OpacityMap("Leaf silhouette",2D)="white"{}
        _AlphaClip("Leaf cutout",Float)=0
        _Cutoff("Silhouette threshold",Range(0,1))=.35
        _BrushAtlas("Hand painted pigment atlas",2D)="gray"{}
        _BrushPanel("Atlas quadrant",Vector)=(0,0,0,0)
        _BrushWeight("Pigment atlas strength",Range(0,1))=0
        [HideInInspector]_Authored("Pigment vertex colours",Float)=0
        _Pattern("0 plaster 1 timber 2 tile 3 paving 4 cloth 5 mountain 6 foliage",Float)=0
        _Grain("Dry brush",Range(0,1))=.35
        _Wash("Wash variation",Range(0,1))=.18
        _Outline("Contour pigment",Range(0,1))=.2
        _PaperColor("Paper",Color)=(.94,.935,.90,1)
        _FadeNear("Atmospheric fade start",Float)=55
        _FadeFar("Atmospheric fade end",Float)=185
        _StrokeScale("Brush scale",Float)=1
        _DirectionalUV("Follow curved brush UV",Range(0,1))=0
        [HideInInspector]_MountainWorldSpace("Continuous mountain brush coordinates",Float)=0
        [HideInInspector]_EchoStrength("Echo disturbance",Float)=0
        [HideInInspector]_InkRebuild("Reassembled pigment",Float)=1
        [HideInInspector]_InkRebuildMin("Reassembly bounds minimum",Vector)=(0,0,0,0)
        [HideInInspector]_InkRebuildSize("Reassembly bounds size",Vector)=(1,1,1,0)
        [HideInInspector]_TouchRadius("Influence radius",Float)=.88
        [HideInInspector]_TouchPosition("Influence position",Vector)=(0,0,0,0)
        [HideInInspector]_TouchDirection("Advection",Vector)=(0,0,0,0)
        [HideInInspector]_Canopy("Near-view parasol paper",Float)=0
        _ContactInk("Contact and waterline accumulation",Range(0,1.5))=.55
        [HideInInspector]_HeightMist("Mountain foot mist",Range(0,1))=0
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Debug/DebuggingCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor,_PaperColor;
        float4 _BaseMap_ST,_TouchPosition,_TouchDirection,_BrushPanel;
        float4 _InkFrom[4],_InkTo[4];
        float4 _InkRebuildMin,_InkRebuildSize;
        float _Authored,_InkRebuild,_MountainWorldSpace,_ContactInk,_HeightMist,_Canopy;
        float _TextureWeight,_Pattern,_Grain,_Wash,_Outline,_FadeNear,_FadeFar,_EchoStrength,_TouchRadius,_StrokeScale,_DirectionalUV,_BrushWeight,_AlphaClip,_Cutoff;
        CBUFFER_END
        TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
        TEXTURE2D(_OpacityMap);SAMPLER(sampler_OpacityMap);
        TEXTURE2D(_BrushAtlas);SAMPLER(sampler_BrushAtlas);
        float _InkReflectionPass;
        float4 _IT_Caster;
        #include "WetPaper.hlsl"
        #include "InkTears.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
        TEXTURE2D(_IT_ContactMap); SAMPLER(sampler_IT_ContactMap);
        float _IT_ContactWeight;
        TEXTURE2D(_IT_SeepMap); SAMPLER(sampler_IT_SeepMap);
        float4 _IT_Seep;
        struct A{float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;half4 tint:COLOR;};
        struct V{float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;float3 normal:TEXCOORD1;float2 uv:TEXCOORD2;float3 original:TEXCOORD3;half4 tint:TEXCOORD4;};
        float influence(float3 p)
        {
            float result=0;
            [unroll] for(int k=0;k<4;k++)
            {
                float3 segment=_InkTo[k].xyz-_InkFrom[k].xyz;
                float t=saturate(dot(p-_InkFrom[k].xyz,segment)/max(.0001,dot(segment,segment)));
                float d=distance(p,_InkFrom[k].xyz+segment*t)/max(.01,_InkFrom[k].w);
                result=max(result,_InkTo[k].w*(1-smoothstep(.18,1,d)));
            }
            return result;
        }
        V vert(A i)
        {
            V o;
            o.original=o.world=TransformObjectToWorld(i.positionOS.xyz);
            o.tint=i.tint;
            o.normal=TransformObjectToWorldNormal(i.normalOS);
            if(_EchoStrength>.001)
            {
                float m=influence(o.world);
                float3 ripple=sin(o.world.zxy*float3(11,6,9)+o.world.yzx*3.8+_Time.y*3.4);
                float3 wind=clamp(_TouchDirection.xyz*.021,-.136,.136);
                // Keep shared corners welded; let the pigment, not the planks, break apart.
                o.world+=m*(wind+ripple*.037);
            }
            if(_Pattern>5.5 && _Pattern<6.5)
                o.world.xz+=sin(_Time.y*.88+o.world.y*.9+o.world.z*.17)*.036*lerp(1,saturate((i.tint.a-.38)*2),saturate(_Authored));
            if(_Pattern>3.5 && _Pattern<4.5 && _TextureWeight<.1)
            {
                float bend=sin(_Time.y*.92+o.world.x*2.1+o.world.y*.74)*.049;
                if(_Authored>.5)o.world.y+=bend*.67*saturate(i.uv.x)*smoothstep(.16,.19,i.tint.a);
                else o.world.z+=bend*(1-i.uv.y);
            }
            o.positionCS=TransformWorldToHClip(o.world);o.uv=TRANSFORM_TEX(i.uv,_BaseMap);return o;
        }
        // A paper-edged foreground cutaway for uncollidable screens, vines, lanterns and eaves.
        // The physical walls still constrain the camera and player. Shadows remain continuous.
        void foreground(V i)
        {
            if(_InkReflectionPass>.5)return;
            // A parasol can fill a complete frame while the lens crosses its edge.
            // The paper breaks at the eye in both the depth and colour passes, including
            // the cutaway cameras. Leave the foot, the pole base and cast shadow intact.
            if(_Canopy>.5 && i.original.y>1.77)
            {
                float closeDepth=-TransformWorldToView(i.world).z;
                if(closeDepth<1.83)
                {
                    half4 fleece=Fibre(i.world.xz*.76+i.world.y*.12);
                    clip(closeDepth-(1.13+.46*fleece.g+.21*fleece.a));
                }
            }
            if(_IT_User.w<=0 || (_Pattern>2.5&&_Pattern<3.5) || _Pattern>6.5)return;
            bool walker=_Pattern>3.5 && _Pattern<4.5 && _TextureWeight>.1 && _Authored>=0;
            float3 camera=_WorldSpaceCameraPos;
            if(distance(camera,_IT_Lens.xyz)>.35)return;
            float3 sight=_IT_User.xyz-camera;
            float range=length(sight);
            float3 samplePoint=i.world-camera;
            if(_IT_Caster.w>.01 && (_Pattern>5.5 || _EchoStrength>.001 && !walker))
            {
                float3 focus=_IT_Caster.xyz-camera;
                float u=dot(focus,samplePoint)/max(.2,dot(focus,focus));
                if(u>.015 && u<1.045)
                {
                    float3 gap=samplePoint-u*focus;
                    gap.y*=.635;
                    float r=_IT_Caster.w*(.09+.96*u);
                    if(dot(gap,gap)<1.91*r*r)
                    {
                        float4 paper=Fibre(i.world.xz*.522+i.world.y*float2(.19,.64));
                        clip(length(gap)-r*(.74+.35*paper.g+.17*paper.a));
                    }
                }
            }
            float depth=dot(samplePoint,sight)/max(range,.01);
            // Deeper clearance for the two translucent-looking wooden screens.
            // Measured along the sightline, so the trim also recedes with a steep pitch.
            float minGap=walker?.565:(_Authored>=.99 || _Authored<-.5?.094:.314);
            if(depth<=0 || depth>range-minGap)return;
            float3 offset=samplePoint-sight*(depth/max(range,.01));
            offset.y*=.69;
            float wood=(_Pattern>.5&&_Pattern<1.5)?1:0;
            float close=1-smoothstep(.24,1.23,depth);
            float width=.41+.92*(depth/max(.1,range))+.27*close+.088*wood;
            if(walker)width=width*.49+.12*close;
            float opening=length(offset)/max(.1,width);
            if(opening>1.49)return;
            float4 f=Fibre(i.world.xz*.34+i.world.y*float2(.038,.51));
            float edge=opening+.25*(f.g-.5)+.18*(f.a-.5);
            float nearSurface=smoothstep(minGap,minGap+(_Authored!=0?.194:.331),range-depth);
            clip(edge-1.03*nearSurface);
        }
        float echoClip(V i)
        {
            #if defined(LOD_FADE_CROSSFADE)
                LODFadeCrossFade(i.positionCS);
            #endif
            if(_AlphaClip>.5)clip(SAMPLE_TEXTURE2D(_OpacityMap,sampler_OpacityMap,i.uv).r-_Cutoff);
            if(_Pattern>5.5&&_Pattern<6.5)
            {
                float nearLeaf=distance(_WorldSpaceCameraPos,i.world);
                if(nearLeaf<1.06)clip(smoothstep(.31,1.06,nearLeaf)-Fibre(i.uv*.16).g*.84);
            }
            if(_IT_Atmosphere.z>0)
            {
                float human=(_Pattern>3.5&&_Pattern<4.5&&_Authored>=0)?_TextureWeight:0;
                float3 p=i.original;
                float2 xy=p.xz+p.y*float2(.371,.693);
                float4 edge=Swirl(xy*.13);
                float4 paper=Fibre(xy*.629+.142*edge.rg);
                float lifted=FarewellWash(p,_Pattern,human,edge.r,paper.g);
                // A closed opaque white shape would cover the witnesses on the far side.
                // Dissolve through both faces and their shadow/depth pass as the grain releases.
                clip(.823+.25*(paper.a-.5)+.084*(edge.r-.5)-lifted);
            }
            float torn=PartPigment(i.original);
            // Only the wet crest is torn away. All three passes see the identical moving gap.
            if(_EchoStrength<=.001 && _InkRebuild>=.9999)return torn;
            float3 base=i.original;
            float signal=influence(base);
            float2 uv=base.xz*.814+base.y*float2(.328,-.591);
            float2 crossUV=base.zy*.56+base.x*float2(-.52,.461);
            float4 flow=Swirl(crossUV*.562+_Time.y*float2(.052,-.076));
            float4 streak=Swirl(uv*.718+(flow.rg-.5)*.25+_Time.y*float2(-.115,.071));
            float4 fibre=Fibre(uv*1.26+(streak.rg-.5)*.127);
            float level=.336+.322*(flow.b-.5)+.356*(streak.g-.5)+.25*(fibre.g-.5)+.176*(fibre.a-.5);
            float boundary=clamp(level,.112,.782)-signal;
            if(_InkRebuild<.9999)
            {
                float3 unit=(i.original-_InkRebuildMin.xyz)/max(.01,_InkRebuildSize.xyz);
                boundary=min(boundary,_InkRebuild*1.03-saturate(unit.y)*.62-.36*fibre.g-.025);
            }
            clip(boundary);
            return max(torn,(1-smoothstep(0,.206,boundary))*smoothstep(.009,.144,signal));
        }
        ENDHLSL
        Pass
        {
            Name "PaintedForward"
            Tags{"LightMode"="UniversalForward"}
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #include "SurfacePigment.hlsl"
            half4 frag(V i):SV_Target
            {
                foreground(i);
                float edge=echoClip(i);
                #if defined(DEBUG_DISPLAY)
                    half4 debugColor;if(CalculateColorForDebugSceneOverride(debugColor))return debugColor;
                #endif
                if(_InkReflectionPass>.5)
                {
                    // An impression of the bank. No need to resolve paper fibres twice.
                    if(abs(normalize(i.normal).y)>.7 && (_Pattern<.5 || (_Pattern>2.5 && _Pattern<3.5) || _Pattern>6.5))clip(-1);
                    half tone=(_Authored>.5?dot(i.tint.rgb,half3(.3,.56,.14)):_BaseColor.g);
                    tone*=lerp(1,.24+SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).g,_TextureWeight);
                    tone=lerp(tone*.91,.96,smoothstep(13,87,distance(i.world,_WorldSpaceCameraPos)));
                    return half4(HandTint(tone),1);
                }
                return half4(PaintedSurface(i,edge),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags{"LightMode"="ShadowCaster"}
            Cull Back
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex shadowVert
            #pragma fragment shadowFrag
            #pragma target 3.0
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            float3 _LightDirection;
            V shadowVert(A input)
            {
                V o=vert(input);o.positionCS=TransformWorldToHClip(ApplyShadowBias(o.world,o.normal,_LightDirection));
                #if UNITY_REVERSED_Z
                    o.positionCS.z=min(o.positionCS.z,UNITY_NEAR_CLIP_VALUE*o.positionCS.w);
                #else
                    o.positionCS.z=max(o.positionCS.z,UNITY_NEAR_CLIP_VALUE*o.positionCS.w);
                #endif
                return o;
            }
            half4 shadowFrag(V i):SV_Target{echoClip(i);return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags{"LightMode"="DepthOnly"}
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment depth
            #pragma target 3.0
            half4 depth(V i):SV_Target{foreground(i);echoClip(i);return 0;}
            ENDHLSL
        }
    }
}
