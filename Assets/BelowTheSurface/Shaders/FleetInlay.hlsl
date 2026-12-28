#ifndef BTS_INLAY_INCLUDED
#define BTS_INLAY_INCLUDED
// Projection lives in hull space, in metres. Trim islands can be arbitrarily
// rotated, mirrored and reused across hulls without rotating the design.
TEXTURE2D(_Inlay); SAMPLER(sampler_Inlay);


bool PaintedPanel(float2 uv,int code,float3 p)
{
    if (_Register.z>0)
    {
        bool cell=_Register.z==2 ? (uv.y>.099 && uv.y<.184) : abs(code-_Register.w)<.01;
        return cell && p.y < (_Register.z==5?1.24:1.02+.053*p.z*p.z);
    }
    bool blue=uv.y>.379 && uv.y<.464;
    if(_Fleet<.5)
    {
        // The starter's marine-blue strake sits largely below the waves.
        // Carry the inlay onto its two topside planks, keeping the raised rail bare.
        bool strake=uv.y<.184 && p.y>.086 && p.y<.49+.035*p.z*p.z &&
            (abs(p.x)>.31 || abs(p.z)>2.42);
        return blue || (_Register.w==1 && strake);
    }
    // Only the paint chips and lapstrakes receive artwork. Keep the controls,
    // lensed lights, timber deck, side lettering, metal rim and red dial areas.
    bool oak=uv.y<.184 && p.y<.35 && abs(p.x)>1.28;
    return code==6 || blue || oak || (code==14 && p.y<.72);
}

void Engrave(float3 position,half3 worldNormal,inout half3 col,inout half3 n,inout half metal)
{
    float3 p=(position-float3(0,_Register.y,0))*_Register.x;
    if(_Register.z==0 && _Register.w>=17 && position.y>1.45 && position.z>-.87)
    {
        // A flagship's fan receives one sail-sized crest rather than a repeat
        // at the much smaller waterline scale.
        p=(position-float3(0,5.24,4.8))*.128;
    }
    half3 w=abs(TransformWorldToObjectNormal(worldNormal));
    w*=w;w*=w;
    w/=max(.0001,w.x+w.y+w.z);
    // Two ink masks and a tangent-space relief normal on each plane.
    half4 a=SAMPLE_TEXTURE2D(_Inlay,sampler_Inlay,p.zy*float2(.5,1)+float2(.235,.5));
    half4 b=SAMPLE_TEXTURE2D(_Inlay,sampler_Inlay,p.zx*float2(.5,1)+float2(.235,.5));
    half4 c=SAMPLE_TEXTURE2D(_Inlay,sampler_Inlay,p.xy*float2(.5,1)+float2(.235,.5));
    half2 ink=saturate(w.x*a.rg+w.y*b.rg+w.z*c.rg);
    half3 dn=w.x*half3(0,a.a,a.b)+w.y*half3(b.a,0,b.b)+w.z*half3(c.b,c.a,0);
    dn=2*dn-(1-w);
    half3 delta=TransformObjectToWorldDir(dn,false);
    n=normalize(n+.79*(delta-n*dot(n,delta)));
    // Pigment follows the underlying plank grain. Only the burnished inlay is metal.
    half grain=clamp(.9+.25*dot(col,half3(.55,.86,.45)),.82,1.13);
    col=lerp(lerp(_HullInk.rgb,_StripeInk.rgb,ink.r),_FoilInk.rgb,ink.g)*grain;
    metal=ink.g;
}
#endif
