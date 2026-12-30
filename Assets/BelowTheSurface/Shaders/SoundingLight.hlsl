#ifndef BTS_SOUNDING_LIGHT
#define BTS_SOUNDING_LIGHT

// Site-local lamps cast across both the streamed sediment and the hand-set
// dressing. Nothing is shared across cameras, ordinary water or menu previews.
float4 _BTS_DiveMark;
half3 LandingLight(float3 world,half3 n)
{
    float tag=_BTS_DiveMark.w;
    if(tag<.5)return 0;
    float3 p=world-_BTS_DiveMark.xyz;
    float square=dot(p,p);
    if(square>1156)return 0;
    float radial=1-smoothstep(190,1156,square);
    float path=(p.x-.58*sin(p.z*.33));
    float lace=sin(p.z*1.6+_Time.y*.65)+sin(p.x*2.48+p.y+_Time.y*.34);
    half ray=saturate(dot(n,half3(.328,.82,-.456)));
    float shaft=exp2(-.066*path*path)*(.92+.08*lace);
    half3 skylight=half3(.124,.311,.443);
    if(tag<2.5)skylight=tag<1.5?half3(.566,.69,.723):half3(.623,.75,.298);
    if(abs(tag-3)<.5)skylight=half3(.135,.425,.55);
    if(tag>4.5)skylight=half3(.051,.153,.296);
    half3 illumination=skylight*radial*(.33+.9*ray)*(.09+.86*shaft);
    if(tag>6.5)
    {
        // A cool grazing light picks out the lip of the scarp. Its far
        // shoulder separates the dark water in the fault from the sky.
        float edge=exp2(-.029*pow(abs(abs(p.x)-8),2)-.007*pow(abs(p.z-12),2));
        float shelf=saturate(.24+.66*n.y-.31*n.z+.13*lace);
        illumination+=half3(.117,.49,.83)*edge*(.17+.83*shelf)*smoothstep(-1,6,p.y);
    }
    if(abs(tag-6)<.5)
    {
        // Amber reflection from the two rows of hot mineral deposits.
        float hot=.39*exp2(-.65*abs(abs(p.x)-3.6)-.26*abs(p.y));
        float flicker=.93+.07*sin(.8*p.x+p.z*1.63+_Time.y*1.39);
        illumination+=half3(1.61,.302,.039)*hot*radial*flicker;
    }
    if(abs(tag-8)<.5 || abs(tag-3)<.5 || abs(tag-7)<.5)
    {
        float3 emitter=tag>7.5?float3(.4,1.97,2.21):tag>6.5?float3(-2.95,1.12,1.6):float3(-1.32,2.47,.68);
        float3 d=p-emitter;
        float fall=exp2(-dot(d,d)*.095);
        float facing=saturate(dot(n,SafeNormalize(-d)));
        illumination+=half3(1.52,.63,.19)*fall*(.29+.96*facing);
        if(tag>7.5)
        {
            float r=length(float2(abs(d.x)-1.17,d.z+2.47));
            illumination+=half3(1,.521,.164)*exp2(-r*r*.8)*saturate(-d.y);
        }
    }
    return illumination;
}
#endif
