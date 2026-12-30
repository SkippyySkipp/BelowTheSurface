#ifndef BTS_SHORE_SAND
#define BTS_SHORE_SAND
#include "WaterColumn.hlsl"
TEXTURE2D(_Brush);
SAMPLER(sampler_Brush);

// Both the hand-built beach and the streamed bed use the very same ripples,
// normal bake, caustics and water column through their contact band. Never
// project in island space. Adjacent islands have different scales and yaw.
half3 ShoreSand(float3 p, float3 normal, half2 relief)
{
    float2 axis=float2(.43,.902);
    float crossSea=dot(p.xz,axis);
    float along=dot(p.xz,float2(axis.y,-axis.x));
    float t=_Time.y;
    float2 q=p.xz+p.y*.24;
    float2 flow=float2(.86*q.x+.52*q.y,-.52*q.x+.86*q.y);
    half3 wash=SAMPLE_TEXTURE2D(_Brush,sampler_Brush,flow*.063).rgb-.5;
    half3 brush=SAMPLE_TEXTURE2D(_Brush,sampler_Brush,q*.224+.17*wash.g+.026*sin(flow.yx*1.54)).rgb-.5;
    float dune=14.6*crossSea+1.45*sin(along*1.46+.7*sin(crossSea))+
               .43*sin(along*3.3+crossSea*1.4)+1.8*wash.g;
    float envelope=1-smoothstep(.6,2.7,fwidth(dune));
    float swell=sin(dune)+.28*sin(2*dune-.45);
    float lace=sin(.39*dune+t*.62+1.7*sin(.91*along+t*.6))+
               .61*sin(4.19*along+.31*dune-t*.45);
    half fleck=exp2(-23*lace*lace);
    float2 slope=(relief*2-1)*.86-axis*.15*envelope*(cos(dune)+.56*cos(2*dune-.45));
    float3 n=normalize(lerp(float3(0,1,0),normal,.34)+float3(slope.x,0,slope.y));
    half mottling=sin(.86*along+sin(crossSea))+sin(1.14*crossSea+sin(along*.5));
    half3 pigment=half3(.79,.603,.351)*(1+.067*mottling+.24*slope.y+.12*swell*envelope);
    // Carry the little shell flecks and pockmarks from the deeper bed all
    // the way to the foam using the same brush coordinates on either side.
    half grit=brush.b+.36*wash.b;
    half stroke=brush.r+.46*wash.r;
    pigment*=max(.25,1+.83*stroke+.52*grit);
    pigment+=half3(.26,.20,.11)*smoothstep(.12,.37,grit);
    pigment*=1-.44*smoothstep(.12,.43,-grit);
    half3 daylight=pigment*(.49+.54*saturate(dot(n,float3(.42,.8,.35))));
    daylight+=half3(.25,.32,.29)*fleck*envelope;
    if(_BTS_WaterColumn.w>.5)return SubmergedSurface(p,n,pigment,daylight,0);
    return daylight;
}
#endif
