#ifndef INK_SUSPENSION_INCLUDED
#define INK_SUSPENSION_INCLUDED
// Four spectral simulations in the channels, 8 x 8 cells per simulation.
// Crop only the empty margin. Both neighbours sample the same warped local coordinate.
TEXTURE2D(_Suspension); SAMPLER(sampler_Suspension);
half4 SuspendedWash(float2 uv, float seed, float age, float time, bool broken, float4 flow, float4 detail)
{
    float2 q=uv-.5;
    float2 bent=q+.256*(flow.rg-.5)+.113*(detail.gb-.5);
    float2 coord=clamp(bent*(broken?.503:.716)+float2(.5,.48),.027,.973);
    if(frac(seed*3.1)>.5)coord.x=1-coord.x;
    float phase=min(62.99,age*63);
    float frame=floor(phase);
    float2 a=float2(fmod(frame,8),floor(frame*.125));
    float2 b=float2(fmod(frame+1,8),floor((frame+1)*.125));
    // Explicit gradients cap the mip at the edge of a single cell.
    float footprint=max(length(ddx(uv)),length(ddy(uv)));
    float lod=clamp(log2(max(1,footprint*106)),0,3.5);
    half4 prev=SAMPLE_TEXTURE2D_LOD(_Suspension,sampler_Suspension,(a+coord)*.125,lod);
    half4 next=SAMPLE_TEXTURE2D_LOD(_Suspension,sampler_Suspension,(b+coord)*.125,lod);
    float value=lerp(prev,next,frac(phase))[(int)(frac(seed*17.31)*4)];
    float rim=1-smoothstep(.365,.493,max(abs(q.x),abs(q.y)));
    float mottling=detail.b*.38+detail.a*.28+flow.b*.34;
    float depth=value*(.331+1.218*mottling);
    float rag=(.58-age*.31)*(.44-mottling);
    float body=smoothstep(.11,.76,depth-rag);
    float mist=sqrt(saturate(depth))*smoothstep(0,.085,depth);
    float alpha=broken ? body*.93+mist*.13 : body*.36+mist*.61;
    float light=(1-body)*(.083+.063*flow.a)+.007*detail.a;
    return half4(light*.93,light,light*1.06,rim*alpha);
}
#endif
