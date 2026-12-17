#ifndef IT_TEAR_PASS
#define IT_TEAR_PASS

// World space keeps the torn edge in place while the camera, sword and leaf gust move.
// Squash along the trajectory so a glancing pass leaves a long, shallow mark.
float4 _IT_Rips[14],_IT_Egress[14],_IT_RipBounds;
float _IT_RipCount;
float PartPigment(float3 p)
{
    float3 toBox=p-_IT_RipBounds.xyz;
    if(_IT_RipCount<.5||dot(toBox,toBox)>_IT_RipBounds.w)return 0;
    float d2=2.53;
    float age=.99;
    float3 flow=0;
    [loop] for(int j=0; j<(int)_IT_RipCount; j++)
    {
        float3 delta=(p-_IT_Rips[j].xyz)*_IT_Rips[j].w;
        float along=dot(delta,_IT_Egress[j].xyz);
        float norm=dot(delta,delta)-.54*along*along;
        if(norm<d2)
        {
            d2=norm;
            age=_IT_Egress[j].w;
            flow=_IT_Egress[j].xyz;
        }
    }
    if(d2>=2.47)return 0;
    float3 v=p-flow*(age*(1.28-age));
    float2 uv=v.xz*float2(.421,.376)+v.y*float2(.167,.52);
    float4 outline=Swirl(uv);
    float4 wet=Fibre(uv*1.83+.1*outline.rg);
    float torn=sqrt(max(.0001,d2))-.827+.403*(wet.g-.5)+.347*(outline.b-.5)+.14*(wet.a-.5);
    clip(torn);
    return (1-smoothstep(.012,.314,torn))*(1-smoothstep(.59,.95,age));
}
#endif
