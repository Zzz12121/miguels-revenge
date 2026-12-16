// 揮刀切開空氣的扭曲：沿著刀掃過的弧做一條看不見的帶子，帶子中線兩側的畫面往外推開（像空氣被刀從中間劈開），
// 沿著刀的方向還有隨時間流動的波紋，讓扭曲微微晃動。
// 由 AnimeSwordArc.cs 產生網格：uv.x = 沿著刀弧（0 最舊 → 1 最新）、uv.y = 橫跨帶子（0 內側 → 1 外側）、
// uv1.xyz = 橫跨帶子的方向（物件空間）、頂點顏色 a = 這一段的淡出。不要直接拿去貼在模型上。
// 需要 URP 的 Opaque Texture（PC_RPAsset 已經開著）；沒開的話 AnimeSwordArc 不會產生它。
Shader "GeminiGrowUp/SlashDistortion"
{
    Properties
    {
        _Strength ("Strength (推開多少，畫面寬度的比例)", Range(0, 0.1)) = 0.018
        _Wobble ("Wobble (波紋晃動的比例)", Range(0, 1)) = 0.6
        _WobbleFreq ("Wobble Frequency (沿著刀弧有幾道波紋)", Range(1, 60)) = 22
        _WobbleSpeed ("Wobble Speed", Range(0, 80)) = 34
        _Tint ("Tint (切口上的一點點亮光)", Color) = (0.85, 0.97, 1, 0.12)
        _Opacity ("Opacity (整體透明度：Opaque Texture 是霧、透明物件疊上去之前的畫面，整片蓋上會變暗；只混一部分)", Range(0, 1)) = 0.7
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+40" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "SlashDistortion"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Strength;
                float _Wobble;
                float _WobbleFreq;
                float _WobbleSpeed;
                float4 _Tint;
                float _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float3 cross : TEXCOORD1;
                float4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float2 crossScreen : TEXCOORD2;   // 橫跨帶子的方向在畫面上（已換成畫面 uv 的比例）
                float fade : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                o.screenPos = ComputeScreenPos(o.positionCS);
                float4 b = TransformObjectToHClip(input.positionOS.xyz + input.cross * 0.1);
                float2 d = b.xy / b.w - o.positionCS.xy / o.positionCS.w;
                d.y *= _ProjectionParams.x;   // 平台的 y 方向（有的平台畫面 uv 上下顛倒）
                float len = length(d);
                o.crossScreen = len > 1e-5 ? d / len : float2(0, 1);
                o.fade = input.color.a;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float s = i.uv.y * 2.0 - 1.0;                     // -1 內側 .. 0 切口 .. 1 外側
                float a = abs(s);
                float bump = sin(saturate(a) * 3.14159);          // 切口和兩側邊緣是 0，中間最強
                float wobble = 1.0 + _Wobble * sin(i.uv.x * _WobbleFreq - _Time.y * _WobbleSpeed + s * 2.0);
                float k = bump * wobble * i.fade;
                // 往兩側推開：取樣的位置往切口靠 = 背後的畫面看起來被往外推
                float2 off = i.crossScreen * sign(s) * k * _Strength;
                off.y *= _ScreenParams.x / _ScreenParams.y;
                float2 uv = i.screenPos.xy / i.screenPos.w;
                half3 col = SampleSceneColor(uv - off);
                float cutLine = exp(-a * a * 60.0) * i.fade;       // 切口那一條細細的亮光
                col += _Tint.rgb * (_Tint.a * cutLine);
                float alpha = saturate((bump * 1.4 + cutLine) * i.fade) * saturate((1.0 - a) / 0.1) * _Opacity;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
