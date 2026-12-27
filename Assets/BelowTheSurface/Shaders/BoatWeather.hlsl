#ifndef BTS_BOAT_WEATHER
#define BTS_BOAT_WEATHER

// Accumulated snow, retained moisture, current rainfall, sea level.
float4 _BTS_BoatWeather;

float DeckHash(float2 p)
{
    float3 v=frac(p.xyx*float3(.1031,.1030,.0973));
    v+=dot(v,v.yzx+33.33);
    return frac((v.x+v.y)*v.z);
}

float DeckNoise(float2 p)
{
    float2 cell=floor(p), f=frac(p);
    f=f*f*(3-2*f);
    return lerp(lerp(DeckHash(cell),DeckHash(cell+float2(1,0)),f.x),
                lerp(DeckHash(cell+float2(0,1)),DeckHash(cell+1),f.x),f.y);
}

// Fixed to the moving planks. Each impact flashes, spreads in a thin broken ring and fades.
half DeckDrops(float2 p, float rain)
{
    float2 cell=floor(p), local=frac(p)-.5;
    float tick=_Time.y*2.65+DeckHash(cell);
    float age=frac(tick);
    float2 seed=cell+floor(tick)*float2(13,41);
    float2 delta=local-.52*(float2(DeckHash(seed+1),DeckHash(seed+7))-.5);
    float d=length(delta);
    float rim=abs(d-(.032+.20*age));
    float width=max(.016,fwidth(d));
    float ripple=1-smoothstep(.006,.006+width,rim);
    float flash=(1-smoothstep(.02,.105,d))*saturate(1-age*6);
    return (flash+ripple*(1-age)*(.65+delta.x))*
        step(DeckHash(seed+23),rain*.57)*(1-smoothstep(.065,.22,width));
}

// Surface coordinates travel with the vessel. Leave clear glass and working surfaces legible.
half4 DeckCoating(float3 p, float3 world, half3 normal, half up, half snowArea, half3 lightTint)
{
    half4 coat=0;
    half wet=_BTS_BoatWeather.y;
    half snow=_BTS_BoatWeather.x*snowArea;
    if (snow+wet<=0) return coat;
    float2 grain=p.xz+p.y*float2(.63,1.17);
    half patch=DeckNoise(grain*4.2);
    half3 eye=GetWorldSpaceNormalizeViewDir(world);
    if (wet>0)
    {
        half3 reflected=reflect(-eye,normal);
        half fresnel=pow(1-saturate(dot(normal,eye)),3);
        half band=pow(saturate(1-abs(reflected.y-.35+.08*reflected.x+.11*reflected.z+.13*(patch-.5))*2.6),3);
        half highlight=pow(saturate(dot(reflected,GetMainLight().direction)),72);
        half film=wet*(.23+.14*patch+.08*saturate(up));
        half sheen=smoothstep(.49,.78,patch)*smoothstep(.58,.97,up);
        half glaze=pow(saturate(1-abs(reflected.y+.16*reflected.x-.71)*4),4);
        half3 gleam=half3(.52,.79,1)*(.035+.56*fresnel+.76*band+.14*sheen)+highlight*1.6;
        gleam+=half3(.68,.88,1)*glaze*(.1+.8*sheen);
        if (_BTS_BoatWeather.z>.01 && up>.53 && distance(world,_WorldSpaceCameraPos)<24)
            gleam+=half3(1,1.54,1.76)*DeckDrops(p.xz*2.55,_BTS_BoatWeather.z)*smoothstep(.53,.86,up);
        coat=half4(gleam*lightTint,film);
    }
    if(snow>0)
    {
        // Wind catches the top of the rope lay and leaves narrow drifts along sail folds.
        half crystals=DeckNoise(grain*34);
        half slope=smoothstep(.08,.75,up);
        half high=smoothstep(2.1,3.05,p.y);
        half frost=smoothstep(.52,.86,patch)*high*smoothstep(-.18,.16,up);
        half depth=.52*slope+.43*patch+.22*crystals;
        half cover=snow*saturate(1.58*slope+.4*frost)*smoothstep(.56-.25*snow,.9,depth);
        cover*=1-.63*high*(1-smoothstep(.69,.98,up));
        cover*=smoothstep(-.02,.14,world.y-_BTS_BoatWeather.w);
        half3 powder=lerp(half3(.39,.59,.82),half3(.88,.96,1),saturate(.18+.42*slope+.36*patch));
        powder*=lightTint/(.8+.65*lightTint)*(.89+.21*crystals);
        half alpha=cover+(1-cover)*coat.a;
        coat=half4(lerp(coat.rgb,powder,cover/max(.0001,alpha)),alpha);
    }
    return coat;
}

#endif
