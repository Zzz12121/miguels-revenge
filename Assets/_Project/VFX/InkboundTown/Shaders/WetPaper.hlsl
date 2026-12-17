#ifndef FINAL_INK_PAPER
#define FINAL_INK_PAPER
#if defined(IT_LOCAL_INK)
    #define IT_READY 1
#else
    #define IT_READY _IT_Atmosphere.x
#endif
// Linear CHANNEL_PACKED masks, baked by Blender. UVs stay on the surface or the moving fluid.
TEXTURE2D(_IT_Xuan); SAMPLER(sampler_IT_Xuan);     // wash, deposits, torn grain, paper fibre
TEXTURE2D(_IT_Swirls); SAMPLER(sampler_IT_Swirls); // paired displacement, folded dye, bristles
TEXTURE2D(_IT_Billow); SAMPLER(sampler_IT_Billow); // dense core, diffusion, edge, milk
float4 _IT_Atmosphere; // source ready, ink withdrawal, farewell, clock
float4 _IT_User,_IT_Lens;
float4 _IT_Focus;      // xyz world centre of withdrawal, pulling radius
float4 _IT_Rake;       // transient visual disturbance, giant brush centre and angular offset
float4 _IT_RakeSize;   // range, half width, height and strength
float4 _IT_Undertow;   // forward XZ, previous angle and current angle

half4 Fibre(float2 uv)
{
    return lerp(.5, SAMPLE_TEXTURE2D(_IT_Xuan,sampler_IT_Xuan,uv),IT_READY);
}
half4 Swirl(float2 uv)
{
    return lerp(.5, SAMPLE_TEXTURE2D(_IT_Swirls,sampler_IT_Swirls,uv),IT_READY);
}
half4 InkBloom(float2 uv, float age)
{
    float f=saturate(age)*14.999;
    float index=floor(f);
    float2 first=float2(fmod(index,4),floor(index*.25));
    float2 next=float2(fmod(index+1,4),floor((index+1)*.25));
    float2 q=lerp(.018,.982,saturate(uv));
    half4 a=SAMPLE_TEXTURE2D(_IT_Billow,sampler_IT_Billow,(q+first)*.25);
    half4 b=SAMPLE_TEXTURE2D(_IT_Billow,sampler_IT_Billow,(q+next)*.25);
    return lerp(a,b,frac(f));
}
float GuardPlayer(float3 pointWS)
{
    if(_IT_User.w<=0 || distance(_WorldSpaceCameraPos,_IT_Lens.xyz)>.32)return 1;
    float3 direction=normalize(_IT_User.xyz-_WorldSpaceCameraPos);
    float3 v=pointWS-_IT_User.xyz;
    float approach=dot(direction,v);
    float3 radial=v-direction*approach;
    radial.y*=.49;
    float centre=1-smoothstep(.20,.65,length(radial));
    return 1-.84*centre*(1-smoothstep(-.42,.23,approach));
}
float RakeWash(float3 p)
{
    if (_IT_RakeSize.w<=0) return 0;
    float3 v=p-_IT_Rake.xyz;
    float2 axis=_IT_Undertow.xy;
    float d=length(v.xz);
    float a=atan2(dot(v.xz,float2(axis.y,-axis.x)),dot(v.xz,axis)+1.e-5);
    float a0=min(_IT_Undertow.z,_IT_Undertow.w),a1=max(_IT_Undertow.z,_IT_Undertow.w);
    float after=abs(a-_IT_Undertow.w);
    float outside=abs(a-clamp(a,a0,a1))*d;
    float edge=1-smoothstep(.3,1.2,outside/max(.1,_IT_RakeSize.y));
    return _IT_RakeSize.w*edge*(1-smoothstep(.82,1,d/max(.25,_IT_RakeSize.x)))*
        (1-smoothstep(.8,1,abs(v.y)/max(.5,_IT_RakeSize.z)))*exp(-after*1.2);
}
float Withdrawal(float3 p, float cloud)
{
    if(_IT_Atmosphere.y<=0) return 0;
    float3 delta=p-_IT_Focus.xyz;
    float radius=length(delta);
    float wave=sin(radius*.97+_IT_Atmosphere.w*4.1-cloud*4.5);
    return _IT_Atmosphere.y*(.16+.77*smoothstep(.0,1,cloud+.34*wave))*
        (1-smoothstep(_IT_Focus.w*.6,max(1,_IT_Focus.w),radius));
}
float FarewellWash(float3 p, float family, float human, float cloud, float fine)
{
    if (_IT_Atmosphere.z<=0) return 0;
    float d=distance(p,_IT_Focus.xyz);
    float order=lerp(.57,.18,smoothstep(6,80,d));
    order-=saturate(p.y*.075)*.135;
    if(family>4.5 && family<5.5)order=.116;
    if(family>1.5 && family<2.5)order-=.067;
    if(family>7.5)order=.27;
    order=lerp(order,lerp(.79,.59,smoothstep(5,35,d)),human);
    order+=.14*(cloud-.5)+.062*(fine-.5);
    order=clamp(order,.112,.862);
    return smoothstep(order-.105,order+.116,_IT_Atmosphere.z);
}
static const half3 IT_Paper = half3(.913,.891,.828);
static const half3 IT_Soot  = half3(.0065,.0080,.0105);
#endif
