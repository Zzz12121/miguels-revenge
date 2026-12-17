Shader "Project/FinalChapter/ChasedInk"
{
    Properties
    {
        [NoScaleOffset]_IT_Xuan("Mulberry paper",2D)="gray"{}
        [NoScaleOffset]_IT_Swirls("Wet fibres",2D)="gray"{}
        _Body("Base",Color)=(1,1,1,1)
        [HDR]_Light("Reflected sky",Color)=(1,1,1,1)
        _Show("Reveal",Range(0,1))=1
        [HideInInspector]_Spine("Reveal from the point",Float)=0
        _Glow("Shine",Range(0,3))=.16
        _Weather("Wear",Range(0,1))=.2
        [HideInInspector]_SpiritSight("Hero",Vector)=(0,0,0,0)
        [HideInInspector]_Wick("Blade contact",Vector)=(0,0,0,0)
        _Relief("Beaten metal",Range(0,1))=.43
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Geometry+17" "RenderType"="Opaque"}
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #define IT_LOCAL_INK
        #include "../../../VFX/InkboundTown/Shaders/WetPaper.hlsl"
        #include "InkSight.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _SpiritSight,_Wick;
            half4 _Body,_Light;
            half _Show,_Glow,_Weather,_Relief;
            float _Spine;
        CBUFFER_END
        struct A {
            float3 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0;half4 dye:COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct V {
            float4 p:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;
            float2 uv:TEXCOORD2;half4 dye:COLOR;float axial:TEXCOORD3;
        };
        V vert(A i)
        {
            UNITY_SETUP_INSTANCE_ID(i);
            V o;
            o.world=TransformObjectToWorld(i.p);
            o.p=TransformWorldToHClip(o.world);
            o.normal=TransformObjectToWorldNormal(i.n);
            o.dye=i.dye;
            o.uv=i.uv;
            o.axial=saturate((1-i.p.z)*.7496);
            return o;
        }
        float fibreCut(V i)
        {
            float2 uv=i.uv;
            float amount=_Show*SpiritSight(i.world,_SpiritSight);
            float show=1;
            if(amount<.999)
            {
                float4 erosion=Swirl(uv*float2(.47,.261)+.027);
                float wash=erosion.b*.32+erosion.r*.22+.461*Fibre(uv*.71).r;
                wash=lerp(wash,i.axial*.78+.22*wash,_Spine);
                show=(amount*1.23-.11)-wash;
                clip(show);
            }
            return show;
        }
        ENDHLSL
        Pass
        {
            Tags{"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            half4 frag(V i, FRONT_FACE_TYPE front : FRONT_FACE_SEMANTIC):SV_Target
            {
                float show=fibreCut(i);
                half4 drift=Swirl(i.uv*float2(.423,.222)+.32);
                half4 grain=Fibre(i.uv*float2(1.21,.468)+.046*drift.rg);
                half surface=i.dye.a;
                half gold=smoothstep(.53,.59,surface)*(1-smoothstep(.67,.71,surface));
                half gem=smoothstep(.701,.764,surface);
                half metal=smoothstep(.345,.414,surface);
                half paper=1-smoothstep(.032,.112,surface);
                float3 view=SafeNormalize(_WorldSpaceCameraPos-i.world);
                float3 n=SafeNormalize(i.normal);
                n=dot(view,n)<0?-n:n;
                float3 light=SafeNormalize(GetMainLight().direction+float3(.11,.12,-.28));
                float3 h=SafeNormalize(view+light);
                float dotH=saturate(dot(h,n));
                float edge=1-saturate(dot(n,view));
                float ndl=saturate(dot(n,light));
                float rim=pow(edge,3);
                float3 reflection=reflect(-view,n);
                float horizon=pow(saturate(1-abs(reflection.y-.13)*1.23),10);
                float sheen=pow(dotH,lerp(18,119,metal))*(.78+grain.z*.36)+.123*pow(dotH,7);
                float wear=(_Weather*(.46*grain.g+.34*grain.b+.59*drift.b-.78));
                float pearl=lerp(1,1.25,gem);
                float scar=smoothstep(.41,.59,drift.a*.65+grain.a*.39);
                float3 diffuse=i.dye.rgb*_Body.rgb;
                float3 reflected=lerp(float3(.87,.937,.988),float3(1,.76,.411),gold)*_Light.rgb;
                float tone=.628+ndl*.459+.117*n.y+wear;
                float3 c=diffuse*max(.173,tone+paper*.14);
                float etch=smoothstep(.679,.77,drift.b+.16*grain.r)*smoothstep(.51,.74,grain.a);
                c+=.051*etch*_Weather+.003;
                c*=lerp(1,.843+.194*scar,metal*_Relief);
                c+=reflected*((.038+metal*.95)*sheen+metal*pow(horizon,1.34)*(.11+.17*_Relief)+(.046+metal*.19)*rim);
                c+=(diffuse*.67+reflected*.29)*_Glow*(.14+metal*.72+scar*.31)*pearl;
                c+=_Light.rgb*(.05+.46*_Glow)*(1-smoothstep(.0,.079,show));
                // The ground-facing third of the final blade wicks ink from the
                // point where the actor folds over it. Preserve the bevel highlights.
                if(_Wick.w>.0001)
                {
                    float3 p=i.world-_Wick.xyz;
                    half4 stain=Swirl(i.world.xz*.37+i.world.y*float2(.21,.382)+.073*grain.rb);
                    half wet=saturate(.53*stain.a+.42*stain.r+.28*drift.b);
                    half radius=length(p*float3(.91,.69,.91))+.131*(.5-wet);
                    half band=1-smoothstep(.131,.367,radius);
                    half runs=1-smoothstep(.316,.66,-p.y);
                    half pool=max(band,runs*step(p.y,-.07)*smoothstep(.61,.888,wet));
                    half3 pigment=half3(.009,.011,.016)+.037*scar+.089*sheen;
                    c=lerp(c,pigment,saturate(pool*_Wick.w*(.57+.48*wet)));
                }
                return half4(c,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags{"LightMode"="DepthOnly"}
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment depth
            #pragma multi_compile_instancing
            half4 depth(V i):SV_Target{fibreCut(i);return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags{"LightMode"="DepthNormalsOnly"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment normals
            #pragma multi_compile_instancing
            half4 normals(V i):SV_Target{fibreCut(i);return half4(normalize(i.normal),0);}
            ENDHLSL
        }
    }
}
