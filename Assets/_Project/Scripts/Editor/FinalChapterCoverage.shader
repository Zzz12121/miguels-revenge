Shader "Hidden/ChapterQA/Transparent coverage"
{
    Properties { [Enum(UnityEngine.Rendering.CullMode)] _Faces ("Cull", Float) = 0 }
    SubShader
    {
        Pass
        {
            ZTest Always ZWrite Off Cull [_Faces]
            Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4x4 _EyeVP;
            float4 _EyeSide, _EyeUp, _Channel;
            struct Attributes { float3 pos: POSITION; float2 uv:TEXCOORD0; float4 axes:TEXCOORD2; };
            float4 vert(Attributes v):SV_POSITION
            {
                float3 p=v.pos;
                if(_Channel.z>0)p=TransformObjectToWorld(p);
                else if(v.axes.x>0)
                {
                    float2 corner=(2*v.uv-1)*v.axes.xy;
                    float2 spin=corner.x*v.axes.zw+corner.y*float2(-v.axes.w,v.axes.z);
                    p+=_EyeSide.xyz*spin.x+_EyeUp.xyz*spin.y;
                }
                return mul(_EyeVP,float4(p,1));
            }
            float4 frag():SV_Target { return _Channel; }
            ENDHLSL
        }
    }
}
