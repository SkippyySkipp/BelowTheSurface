half4 _StormVeins;
half3 StormVeins(float3 p)
{
    [branch] if (dot(_StormVeins.rgb,_StormVeins.rgb)<.001) return 0;
    // Object-space warped fracture field. Lock the veins to the skin as the tail bends.
    float2 q=float2(p.z+.25*p.x,p.y+.65*p.x)*17;
    q+=.19*sin(3.1*q.yx+.54*sin(7*q))+.039*sin(q.yx*19);
    float2 cell=floor(q), f=frac(q);
    float2 nearest=8;
    [unroll] for(int y=-1;y<=1;y++)
    [unroll] for(int x=-1;x<=1;x++)
    {
        float2 g=float2(x,y);
        float3 h=frac((cell+g).xyx*float3(.1031,.1030,.0973));
        h+=dot(h,h.yzx+33.33);
        float2 d=g+.13+.74*frac((h.xx+h.yz)*h.zy)-f;
        float dist=dot(d,d);
        nearest=float2(min(nearest.x,dist),min(nearest.y,max(nearest.x,dist)));
    }
    float fissure=nearest.y-nearest.x;
    float aa=max(.006,fwidth(fissure));
    float core=1-smoothstep(.011,.028+aa*.42,fissure);
    float pulse=.8+.2*sin(2.8*_Time.y+q.x*1.7+q.y);
    return (_StormVeins.rgb*(.34*exp2(-fissure*13)+core*1.16)+.19*core)*pulse*saturate(.22/aa);
}
