#ifndef BTS_ECHO_INCLUDED
#define BTS_ECHO_INCLUDED
// xyz origin, expanding radius, maximum range, decay and enable flag.
float4 _BTS_EchoOrigin, _BTS_EchoWave;
float EchoAt(float range)
{
    return _BTS_EchoWave.z * (1-smoothstep(_BTS_EchoWave.x-.25,_BTS_EchoWave.x+.32,range))
        * (1-smoothstep(_BTS_EchoWave.y-1,_BTS_EchoWave.y,range));
}
half3 ShelfEcho(float3 world,float3 normal,float3 view)
{
    if (_BTS_EchoWave.w<.5) return 0;
    float d=distance(world,_BTS_EchoOrigin.xyz);
    float ripple=abs(frac(d*.52)-.5);
    float isobar=abs(frac(world.y*1.35)-.5);
    // Keep a readable range cue over nearly level sand, where depth contours
    // can be metres apart. Leave the unscanned water and fish glow untouched.
    float strata=1-smoothstep(.007,.023+min(.21,fwidth(world.y)*2),isobar);
    float rings=1-smoothstep(.009,.018+min(.14,fwidth(d)*1.2),ripple);
    float crest=1-smoothstep(.06,.48,abs(d-_BTS_EchoWave.x));
    float edge=pow(1-saturate(abs(dot(view,normal))),3);
    float strength=(.044+.44*strata+.32*rings+.39*edge+1.1*crest)*EchoAt(d);
    return half3(.043,.72,.78)*strength;
}
half3 FishEcho(float3 world,half rim,half grade)
{
    if (grade<.5) return 0;
    float border=sqrt(saturate(rim));
    float glint=grade>1.5 ? (.035+.18*border)*(.61+.39*sin(5*_Time.y+world.y*6)) : 0;
    float contact=_BTS_EchoWave.w>.5 ? (.24+2.7*border)*EchoAt(distance(world,_BTS_EchoOrigin.xyz)) : 0;
    return half3(1,.52,.061)*(glint+contact);
}
#endif
