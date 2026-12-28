// Per-renderer morph and healed flank scars. Preserve scale contrast and local light.
float _Specimen;
half3 SpecimenColor(half3 color, float3 p)
{
    half3 tint=color;
    [branch] if (_Specimen>=.5)
    {
        half kind=fmod(_Specimen,8);
        half l=dot(color,half3(.24,.64,.12));
        float2 u=float2(p.z,p.y+.19*abs(p.x));
        float2 cell=floor(u*78);
        half star=step(.91,frac(sin(dot(cell,float2(3.59,27.41)))*1527.2))*
            (1-smoothstep(.05,.32,length(frac(u*78)-.5)));
        half wave=.5+.5*cos(u.x*93-u.y*52+sin(47*u.y)+_Time.y*1.35);
        if(kind==1)tint=half3(1,.81,.77)*(.28+1.38*l);
        if(kind==2)tint=half3(.045,.068,.125)*(.42+1.53*l)+color*.09;
        if(kind==3)tint=half3(1,.55,.065)*(.19+1.65*l)+wave*wave*half3(.15,.08,.007);
        if(kind==4)tint=color*.4+half3(.02,.96,.85)*(star+pow(wave,8)*.8+.09);
        if(kind==5)tint=lerp(half3(.25,.39,.94),half3(.65,.98,1),step(.45,wave))*(.27+1.4*l)+star;
        if(kind==6)tint=lerp(half3(.25,.6,.9),half3(.71,1,.79),wave)*(.35+1.21*l);
        if(kind==7)tint=lerp(half3(.08,.055,.38),half3(.76,.19,.62),wave)*(.33+l)+star*half3(1.9,1.61,.75);
        half injury=floor(_Specimen/16);
        if(injury==1 || injury==2)
        {
            half flecks=smoothstep(.63,.95,.5+.5*cos(u.x*116+u.y*93+sin(u.y*64)));
            half patch=1-smoothstep(.017,.064,length((u-float2(-.04,.015))*float2(.74,1.3)));
            tint=lerp(tint,half3(.71,.69,.55),patch*(.23+.16*injury)+star*.33+flecks*.08);
        }
        if(fmod(_Specimen,16)>=8)
        {
            float ridge=abs(u.x+u.y*.52-.023);
            tint=lerp(tint,half3(.83,.52,.4),step(abs(ridge-.009),.002)*step(abs(u.y-.015),.035));
        }
    }
    return tint;
}

half4 _StormVeins;
float4 _PelagicWeather;
TEXTURE2D(_LunarSeal);
SAMPLER(sampler_LunarSeal);

half3 StormVeins(float3 p, half lunarCoverage, half3 skin)
{
    // Storm and Blood Moon bonuses can belong to the same fish.
    half3 result = skin;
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
        half3 lunar = lunarCoverage*_PelagicWeather.w*pulse*
            (half3(2.05,.004,.012)*fine+half3(.58,.001,.008)*halo);
        // Frost is a surface layer. Keep the raised ice between the lines
        // and let the light organs shine through it, including a frozen catch.
        half seal = saturate(lunar.r*1.6)*saturate(_PelagicWeather.x*6);
        result = lerp(skin,skin*half3(.46,.026,.06),seal)+lunar;
    }
    [branch] if (dot(_StormVeins.rgb,_StormVeins.rgb)>=.001)
    {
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
        result+=(_StormVeins.rgb*(.34*exp2(-fissure*13)+core*1.16)+.19*core)*pulse*saturate(.22/aa);
    }
    return result;
}


// Short overlapping strokes of rime along the flank. Keep the head and eye readable.
half3 WinterScales(float3 p, half3 skin)
{
    [branch] if (_PelagicWeather.x>.01)
    {
        float brush=sin(p.z*123+p.y*54)+.4*sin(p.z*282-p.y*71);
        float band=p.y+.006*brush+.003*sin(208*p.y);
        float body=smoothstep(-.204,-.11,p.z)*(1-smoothstep(.08,.14,p.z));
        float frost=saturate(.18+.62*smoothstep(.016,.052,band)+.28*(1-smoothstep(-.05,-.02,band)));
        float flake=smoothstep(.92,1,cos(260*p.z+sin(p.y*98))*cos(p.y*242));
        float2 cell=abs(frac(float2(p.z*14,p.y*20+sin(p.z*63)*.4))-.5);
        float star=1-smoothstep(.023,.044,cell.x*cell.y*6+dot(cell,cell)*.42);
        half3 ice=lerp(half3(.12,.54,.81),half3(.86,.99,1),saturate(.44+band*6+.18*brush+flake));
        float coverage=body*saturate(_PelagicWeather.x*6);
        skin=lerp(skin,ice,coverage*frost)+half3(.65,.88,1)*star*coverage*smoothstep(.005,.034,band);
    }
    return skin;
}
