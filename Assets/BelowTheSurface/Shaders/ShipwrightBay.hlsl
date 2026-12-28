#ifndef BTS_SHIPWRIGHT_BAY
#define BTS_SHIPWRIGHT_BAY
// Shared by the water, reflected hull and dry hull of the small offscreen
// display. Keep coordinates, clock and exposure local to this inspection.
float4 _Seaway; // light, seconds, tide height on screen, roll in radians
float2 BayRotate(float2 p, float a)
{
    float s,c;
    sincos(a,s,c);
    return float2(c*p.x-s*p.y,s*p.x+c*p.y);
}

float BayHash(float2 p)
{
    float3 f=frac(p.xyx*float3(.123,.182,.127));
    f+=dot(f,f.yzx+19.171);
    return frac((f.x+f.z)*f.y);
}
float BayNoise(float2 p)
{
    float2 a=floor(p),b=frac(p);
    b=b*b*(3-2*b);
    return lerp(lerp(BayHash(a),BayHash(a+float2(1,0)),b.x),
                lerp(BayHash(a+float2(0,1)),BayHash(a+1),b.x),b.y);
}

half3 BayBackdrop(float2 screen)
{
    float time=_Seaway.y;
    bool night=_Seaway.x==2;
    bool gale=_Seaway.x==3;
    float horizon=lerp(.28,.72,saturate(.6+_Seaway.z*.5));
    float2 pt=float2(screen.x*2,screen.y-horizon);
    float setting=length(pt-float2(-1.43,.245));
    float haze=BayNoise(pt*float2(1.8,4)+time*.016)+.43*BayNoise(pt*float2(4.14,14)-time*.018);
    half3 mist=night?half3(.064,.135,.207):gale?half3(.189,.262,.282):half3(.66,.771,.70);
    half3 sky=night?half3(.006,.017,.061):gale?half3(.04,.064,.103):half3(.115,.364,.538);
    half3 light=night?half3(.317,.587,.83):gale?half3(.186,.193,.198):half3(1.34,.862,.354);
    half3 col=lerp(mist,sky,saturate(.19+1.56*pt.y+.33*(haze-.7)));
    col+=light*(.21*exp2(-3.21*setting)+(gale?0:.84*(1-smoothstep(.068,.076,setting))));
    if(pt.y>0 && night)
    {
        float2 cell=pt*37;
        col+=.44*smoothstep(.961,.992,BayHash(floor(cell)))*(1-smoothstep(.01,.134,length(frac(cell)-.5)));
    }
    // Two headlands frame the open channel in the middle of the scene.
    float bank=smoothstep(.44,2.11,abs(pt.x));
    float farBank=bank*(.23+.24*BayNoise(float2(pt.x*3,12))+.067*BayNoise(float2(pt.x*19,5)));
    float nearBank=bank*(.07+.17*BayNoise(float2(pt.x*6,4))+.057*BayNoise(float2(pt.x*67,3)));
    col=lerp(col,lerp(mist,sky,.58)*.69,1-smoothstep(farBank-.008,farBank+.008,pt.y));
    col=lerp(col,(night?half3(.006,.019,.023):half3(.018,.075,.094))*(.64+.78*haze),
             1-smoothstep(nearBank-.006,nearBank+.006,pt.y));
    float shore=abs(pt.y-.021);
    if(pt.y>0 && night)col+=half3(1,.474,.159)*bank*smoothstep(.82,.987,BayNoise(float2(pt.x*81,15)))*exp2(-135*shore);
    if(pt.y<0)
    {
        float d=-pt.y;
        float travel=time*(gale?1.12:.53);
        float2 ripple=float2(pt.x*2.19,log(.28+d)*14.54);
        float chop=BayNoise(ripple+float2(travel,-travel*.45));
        float crossChop=BayNoise(ripple*2.81+float2(-travel,time*.27)+chop*.63);
        float slope=.62*chop+.38*crossChop;
        float shade=smoothstep(.21,.69,slope);
        half3 trough=night?half3(.003,.011,.032):gale?half3(.009,.027,.046):half3(.006,.103,.156);
        half3 crest=night?half3(.009,.061,.104):gale?half3(.077,.169,.195):half3(.042,.324,.324);
        col=lerp(lerp(mist,sky,.33)*.53,lerp(trough,crest,shade),smoothstep(0,.47,d));
        col+=light*pow(saturate(.22+1.08*slope),5)*exp2(-7*abs(pt.x+1.43+crossChop*.32-.16))*(gale?.18:.77);
        float glint=smoothstep(gale?.72:.812,.89,slope);
        col+=glint*(night?.071:gale?.381:.342)*half3(.69,.91,.96);
        float at=screen.y-_Seaway.z;
        col*=1-.6*saturate(1-abs(pt.x*.58))*exp2(-4*abs(at+.061));
    }
    if(gale)
    {
        float2 rain=float2(pt.x*101+pt.y*39,pt.y*6+time*6.17);
        col+=.14*smoothstep(.927,1,BayHash(floor(rain)))*(1-abs(frac(rain.x)*2-1))*sin(frac(rain.y)*3.14159);
    }
    return col;
}
#endif
