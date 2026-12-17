#ifndef FC_INK_SIGHT
#define FC_INK_SIGHT

// Keep a window through a diving spirit to the hero's silhouette. The main view
// and off-axis cameras may be on opposite sides of the same section of the tail.
float SpiritSight(float3 world, float4 focus)
{
    if (focus.w < .001) return 1;
    float3 ray = world - _WorldSpaceCameraPos;
    float3 segment = focus.xyz - _WorldSpaceCameraPos;
    float lengthSq = max(dot(segment,segment),.001);
    float t = dot(ray,segment) / lengthSq;
    float3 local = ray - segment * saturate(t);
    local.y *= .54;
    float width = focus.w * lerp(.48,1,saturate(t*1.39));
    float clear = smoothstep(.37,1.17,length(local)/width);
    float beyond = smoothstep(-.39,.18,(t-1)*sqrt(lengthSq));
    return min(smoothstep(.95,2.57,length(ray)),max(clear,beyond));
}
#endif
