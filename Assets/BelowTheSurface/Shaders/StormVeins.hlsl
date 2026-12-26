half4 _StormVeins;
float4 _PelagicWeather;
TEXTURE2D(_LunarSeal);
SAMPLER(sampler_LunarSeal);

half3 StormVeins(float3 p, half lunarCoverage)
{
    // Storm and Blood Moon bonuses can belong to the same fish.
    half3 lunar = 0;
    [branch] if (_PelagicWeather.w>.005)
    {
        // Keep every raised scale in the same frame as the skin. Wrap the
        // orbits around the cheeks, meeting on the centre of the snout.
        float cheek = smoothstep(.117,.203,p.z);
        float along = p.z + cheek*(.020-.53*abs(p.x));
        float tail = smoothstep(.105,.238,-p.z);
        float height = p.y-.008*smoothstep(-.119,-.036,p.z);
        float distanceFromTail = abs(along+.119);
        float u = .496-height/(.174+.062*tail);
        // Reflect inside the dotted moon's diameter, omitting the straight
        // border of the source. Fan the pointed end back out along the tail.
        float v = .016+distanceFromTail*(4.15-.71*tail);
        float2 lunarUV = float2(u,.981-abs(.981-v));
        half ink = SAMPLE_TEXTURE2D_BIAS(_LunarSeal,sampler_LunarSeal,lunarUV,-.32).r;
        half glow = SAMPLE_TEXTURE2D_BIAS(_LunarSeal,sampler_LunarSeal,lunarUV,2.65).r;
        half fine = saturate((ink-.009)*2.65);
        half halo = saturate((glow-.01)*2.8);
        // Paired filaments carry the central point into both lobes, including
        // forked tails where there is no membrane along the centreline.
        float run = max(0,-p.z-.116);
        float thread = abs(abs(height)-run*(.19+3.2*run));
        float aa = max(.0004,fwidth(thread));
        half fade = smoothstep(.002,.031,run)*(1-smoothstep(.096,.16,run));
        fine = max(fine,fade*.85*(1-smoothstep(.0004,.0012+aa,thread))*saturate(.0026/aa));
        halo = max(halo,fade*exp2(-210*thread));
        half pulse = .89+.11*sin(2.25*_Time.y-16*p.z);
        lunar = lunarCoverage*_PelagicWeather.w*pulse*
            (half3(2.05,.004,.012)*fine+half3(.58,.001,.008)*halo);
    }
    [branch] if (dot(_StormVeins.rgb,_StormVeins.rgb)<.001) return lunar;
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
    return lunar+(_StormVeins.rgb*(.34*exp2(-fissure*13)+core*1.16)+.19*core)*pulse*saturate(.22/aa);
}


// Short overlapping strokes of rime along the flank. Keep the head and eye readable.
half3 WinterScales(float3 p, half3 skin)
{
    [branch] if (_PelagicWeather.x <= .01) return skin;
    float brush=sin(p.z*123+p.y*54)+.4*sin(p.z*282-p.y*71);
    float band=p.y+.006*brush+.003*sin(208*p.y);
    float body=smoothstep(-.204,-.11,p.z)*(1-smoothstep(.08,.14,p.z));
    float frost=saturate(.18+.62*smoothstep(.016,.052,band)+.28*(1-smoothstep(-.05,-.02,band)));
    float flake=smoothstep(.92,1,cos(260*p.z+sin(p.y*98))*cos(p.y*242));
    float2 cell=abs(frac(float2(p.z*14,p.y*20+sin(p.z*63)*.4))-.5);
    float star=1-smoothstep(.023,.044,cell.x*cell.y*6+dot(cell,cell)*.42);
    half3 ice=lerp(half3(.12,.54,.81),half3(.86,.99,1),saturate(.44+band*6+.18*brush+flake));
    float coverage=body*saturate(_PelagicWeather.x*6);
    return lerp(skin,ice,coverage*frost)+half3(.65,.88,1)*star*coverage*smoothstep(.005,.034,band);
}
