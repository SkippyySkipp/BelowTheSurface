#ifndef BTS_PASSAGE_RELIEF
#define BTS_PASSAGE_RELIEF
// Linear tangent data, baked against flat receivers in PassageRelief.blend.
// Project in metres so the grain stays the same size on differently scaled
// islands. Project the slope onto the actual face before adding to the normal.
TEXTURE2D(_SlateNormal);
TEXTURE2D(_SandNormal);
float3 PassageNormal(float3 p,float3 n,bool sand,float range)
{
    float amount=1-smoothstep(18,88,range);
    if(amount<=0)return n;
    float3 slope;
    if(sand)
    {
        float2 ripple=SAMPLE_TEXTURE2D(_SandNormal,sampler_Estuary,p.xz/2.4).rg*2-1;
        slope=float3(ripple.x,0,ripple.y)*.88;
    }
    else
    {
        float3 w=n*n;
        w*=w;
        w/=max(.001,w.x+w.y+w.z);
        float3 q=p/5.2;
        float2 side=SAMPLE_TEXTURE2D(_SlateNormal,sampler_Estuary,q.zy).rg*2-1;
        float2 cap=SAMPLE_TEXTURE2D(_SlateNormal,sampler_Estuary,q.xz).rg*2-1;
        float2 face=SAMPLE_TEXTURE2D(_SlateNormal,sampler_Estuary,q.xy).rg*2-1;
        slope=(float3(0,side.y,side.x)*w.x+float3(cap.x,0,cap.y)*w.y+
               float3(face.x,face.y,0)*w.z)*.79;
    }
    return SafeNormalize(n+(slope-n*dot(n,slope))*amount);
}
#endif
