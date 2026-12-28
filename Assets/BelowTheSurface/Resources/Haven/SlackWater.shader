Shader "Haven/Slack water"
{
    Properties
    {
        [HideInInspector] _DistrictReefs ("District shallow water", 2D) = "black" {}
        [HideInInspector] _District ("Local chart", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Lake, _Chart, _Gale, _Caldera, _District;
            float4 _DistrictMood;
            TEXTURE2D(_DistrictReefs);
            SAMPLER(sampler_DistrictReefs);
            float Shore(float2 at,float4 shelf)
            {
                float2 radius=max(.15,shelf.zw);
                return (length((at-shelf.xy)/radius)-1)*min(radius.x,radius.y);
            }
            float4 _ReefA, _ReefB, _ReefC;
            float4 _CurrentRule, _CurrentGates, _Inlet;
            float4 _Islets[14];
            float Bank(float2 uv,float4 rock)
            {
                return length(uv-rock.xy)-rock.z;
            }
            struct Surface {float4 position:SV_POSITION;float3 world:TEXCOORD0;float2 uv:TEXCOORD1;};
            Surface vert(float3 p:POSITION)
            {
                Surface o;
                o.uv=p.xy*2;
                o.world=TransformObjectToWorld(p);
                o.position=TransformWorldToHClip(o.world);
                return o;
            }
            half4 frag(Surface i):SV_Target
            {
                float2 p=i.uv*(_Lake>.5?3.86:13);
                float time=_Time.y*.63;
                float2 swell=0;
                float amplitude=.12;
                for(int j=0;j<5;j++)
                {
                    p=mul(float2x2(1.62,1.06,-1.06,1.62),p);
                    float wave=p.x+time+sin(p.y*.86-time*.77);
                    swell+=float2(cos(wave),sin(p.y+time*.68))*amplitude;
                    amplitude*=.66;
                    time*=1.36;
                }
                float3 normal=normalize(float3(swell.x,1,swell.y));
                float3 eye=GetWorldSpaceNormalizeViewDir(i.world);
                float3 ray=reflect(-eye,normal);
                half facing=pow(1-saturate(dot(normal,eye)),3);
                half streak=pow(saturate(dot(ray,normalize(float3(-.89,.33,.46)))),144);
                float2 edge=i.uv*float2(1.16,.83);
                half coast=1-smoothstep(.56,.997,length(edge));
                half3 deep=lerp(half3(.011,.091,.143),half3(.033,.245,.279),saturate(.5+1.7*swell.y));
                if(_Lake>.5)
                {
                    float r=length(i.uv);
                    coast=1-smoothstep(.928,.991,r);
                    deep=lerp(half3(.006,.107,.133),half3(.096,.548,.441),saturate(r*r+.92*swell.y));
                    half foam=smoothstep(.768,.89,r+swell.x*.145);
                    deep+=half3(.41,.586,.55)*foam*saturate(.37+swell.x*2);
                }
                // Seen almost straight down from the airship, the open ocean
                // must mask the sky. The ridge pools still show the submerged lip.
                if(_Chart>.5 && _Lake<.5)
                {
                    if(_District>.5)
                    {
                        // Local XY maps to the horizontal plane after the 90 degree rotation.
                        float2 here=i.uv*24.5;
                        float2 tide=here+.18*swell+.071*sin(here.yx*3.3+_Time.y*.59);
                        half bed=SAMPLE_TEXTURE2D(_DistrictReefs,sampler_DistrictReefs,.5+tide/32).r;
                        half shoal=smoothstep(.02,.73,bed);
                        half glint=saturate(.52+1.18*swell.x+.83*swell.y);
                        half3 blue=lerp(half3(.006,.047,.09),half3(.021,.192,.234),glint);
                        half3 shallows=lerp(half3(.023,.202,.195),half3(.103,.471,.381),glint);
                        half3 channel=lerp(blue,shallows,shoal);
                        half wave=sin(59*bed+_Time.y*2.37+swell.y*6.1);
                        half surf=smoothstep(.38,.81,bed)*(1-smoothstep(.77,.92,bed));
                        half flecks=smoothstep(.13,.78,wave+.43*sin(7.39*here.x+4.16*here.y));
                        channel+=half3(.43,.61,.56)*surf*(.15+.62*flecks);
                        // The shoal contour is shared. Reflections pick up the
                        // prevailing sky and the stronger outer coast weather.
                        half weather=saturate(_DistrictMood.y*.26+_DistrictMood.z*.27);
                        if(_DistrictMood.x==5)
                        {
                            half dusk=lerp(.18,.68,weather);
                            channel*=lerp(half3(.48,.78,.93),half3(.48,.54,.79),dusk);
                            channel+=half3(.19,.068,.021)*pow(saturate(.39+.32*glint+.29*streak),6);
                        }
                        else if(_DistrictMood.x==7)
                        {
                            channel*=half3(.85,.82,.73);
                            half patina=saturate(.5+.5*sin(2.6*tide.y-.38*tide.x+swell.x*12));
                            channel+=half3(.076,.046,.019)*patina*shoal;
                        }
                        else
                        {
                            channel=lerp(channel,channel*half3(.61,.96,1.24)+half3(.024,.045,.094),.56+.28*weather);
                        }
                        channel+=half3(.21,.31,.36)*facing+half3(.83,.67,.432)*streak;
                        return half4(channel,1-smoothstep(.716,.986,length(i.uv)));
                    }
                    float2 surface=i.uv*(_Chart>1.5?46:24.5);
                    float d=_Chart>1.5?min(Bank(surface,_ReefA),min(Bank(surface,_ReefB),Bank(surface,_ReefC))):(_ReefA.z>.1?Bank(surface,_ReefA):length(surface)-5.18);
                    float wash=d+.23*sin(surface.x*2+_Time.y*1.3)+swell.x*.52;
                    float sand=1-smoothstep(.36,2.63,wash);
                    half3 water=lerp(half3(.009,.094,.141),half3(.036,.281,.297),saturate(swell.x+.64*swell.y+.41));
                    water=lerp(water,half3(.085,.389,.368),sand*.79);
                    half surf=pow(saturate(1-abs(wash-.397)),4)*saturate(.491+2.79*swell.y);
                    water+=half3(.37,.57,.574)*surf;
                    if(_Caldera>.5)
                    {
                        // A shallow shelf seen through the top 2 m of water.
                        // The different bank widths match the flight map scales.
                        float beach=Shore(surface,_ReefA);
                        if(_Chart>1.5)
                        {
                            beach=min(beach,min(Shore(surface,_ReefB),Shore(surface,_ReefC)));
                            beach=min(beach,length(surface-float2(-3.2,-13.51))-2.08);
                        }
                        float w=beach+.13*sin(dot(surface,float2(2.31,3.07)))+.28*sin(surface.x*1.18-surface.y*.65)
                            +.18*sin(surface.x*.834+surface.y*1.09)+.117*cos(surface.y*4.39);
                        half basin=smoothstep(-.23,4.17,w+.52*swell.x);
                        half ledge=saturate(.38+.72*swell.x+1.32*swell.y+.116*sin(surface.x*2.24-surface.y));
                        half3 shoal=lerp(half3(.022,.197,.207),half3(.132,.509,.386),ledge);
                        half3 sea=lerp(half3(.007,.067,.113),half3(.019,.156,.193),saturate(.58+1.07*swell.y+.53*swell.x));
                        half wind=sin(surface.x*2.37+surface.y*3.93+_Time.y*.74);
                        float swash=w+.071*wind+.49*swell.y+.27*sin(_Time.y*.88+surface.y*.57);
                        half lace=1-smoothstep(.024,.23,abs(swash-.58));
                        half outer=1-smoothstep(.04,.39,abs(swash-1.207+.063*wind));
                        half crest=saturate(.119+2.13*swell.x+.29*wind+.21*cos(surface.x*2.1+surface.y*.64));
                        half contact=1-smoothstep(-1.31,.613,w);
                        water=lerp(shoal,sea,basin)*(1-.79*contact);
                        water+=half3(.48,.66,.59)*crest*(.86*lace+.29*outer);
                    }
                    if(_Chart>1.5)
                    {
                        half wall=saturate(1-smoothstep(-1.63,1.46,surface.y-_Gale+sin(surface.x*1.51)*.218+.417*swell.y));
                        water=lerp(water,half3(.01,.033,.065)+half3(.39,.516,.574)*pow(saturate(.39+1.5*swell.x),2),wall);
                    }
                    return half4(water+half3(.128,.293,.35)*facing+half3(1,.754,.414)*streak,
                        _Chart>1.5?1:1-smoothstep(.736,.994,length(i.uv)));
                }
                if(_Inlet.z>.5 && _Inlet.z<2.5)
                {
                    // Sample the nearby part of this seeded course. Coasts
                    // travel past the fixed camera, the skiff stays at z=0.
                    float2 here=i.uv*24+float2(0,3.5);
                    float2 route=here+float2(0,3.41*_Inlet.y);
                    int nearest=clamp((int)round((route.y+.88)/1.053),0,13);
                    float d=4;
                    [unroll]
                    for(int island=-2;island<=2;island++)
                        d=min(d,Shore(route,_Islets[clamp(nearest+island,0,13)]));
                    float shelved=d+.081*sin(route.x*11+2*route.y)+.052*sin(13*route.y+4*route.x)+.174*swell.x;
                    half inletLine=1-smoothstep(.06,.74,shelved);
                    float reach=1-smoothstep(9.5,19.8,here.y);
                    float2 behind=float2(here.x-_Inlet.x,here.y);
                    float wake=abs(behind.x)-.131+.214*behind.y+.052*swell.x;
                    half curve=saturate(1-abs(wake)*10);
                    half split=curve*curve*smoothstep(-1.7,-.25,behind.y)*(1-smoothstep(-.21,.057,behind.y))*_Inlet.w;
                    half drag=1-smoothstep(.54,1.13,length(behind*float2(4.24,1.56)));
                    half lapping=saturate(.35+2.41*swell.y+.112*sin(route.y*14.17+_Time.y*1.61));
                    half lace=1-smoothstep(.013,.118,abs(shelved-.15-.021*sin(route.x*3.4+_Time.y)));
                    half3 tone=lerp(half3(.62,.759,.762),half3(1,.61,.494),_Inlet.z-1);
                    deep*=.63+.26*reach;
                    deep=lerp(deep,half3(.105,.386,.312),.7*inletLine);
                    deep*=.68+.32*smoothstep(-.1,.083,d);
                    deep*=1-.63*drag;
                    deep+=half3(.53,.728,.739)*(lace*lapping+split*(.35+.53*lapping));
                    deep=lerp(half3(.268,.419,.529),deep,.38+.62*reach);
                    deep*=tone;
                    streak*=.59;
                    coast=lerp(.1,1,1-smoothstep(15.4,22.9,here.y));
                }
                if(_CurrentRule.x>.5)
                {
                    // The offing study renders on a 48 m quad centred 3.5 m
                    // ahead. Keep the water signal registered to its gate.
                    float2 at=i.uv*24+float2(0,3.5+3.41*_CurrentGates.w);
                    float leg=clamp(round(at.y/3.41)-1,0,2);
                    float2 rel=at-float2(leg<.5?_CurrentGates.x:leg<1.5?_CurrentGates.y:_CurrentGates.z,3.41*(leg+1));
                    if(_CurrentRule.x<1.5)
                    {
                        float buoy=_CurrentRule.w>.5?.73:.662;
                        float d=length(float2(abs(rel.x)-buoy,rel.y));
                        float rings=pow(saturate(.5+.5*cos(d*38-_Time.y*2)),4);
                        deep+=half3(.29,.22,.114)*rings*(1-smoothstep(.06,.36,d));
                    }
                    else if(_CurrentRule.x<2.5)
                    {
                        float r=length(float2(rel.x/_CurrentRule.z,rel.y*1.43));
                        float shade=1-smoothstep(.81,1.12,r+swell.x*.22);
                        deep=lerp(deep,deep*half3(.21,.39,.55),shade);
                        deep+=half3(.012,.163,.133)*pow(saturate(1-abs(r-1)),19);
                        streak*=1-shade;
                    }
                    else
                    {
                        float drift=rel.x*_CurrentRule.y;
                        float rib=pow(saturate(cos(drift*78-abs(rel.y)*5-_Time.y*2)),7);
                        deep+=half3(.12,.217,.218)*rib*saturate(1-length(rel)*1.06)*saturate(abs(_CurrentRule.y)*11);
                    }
                }
                return half4(deep+half3(.16,.406,.524)*facing+half3(1,.754,.414)*streak,(_Inlet.z>.5?.984:(.77+.2*facing))*coast);
            }
            ENDHLSL
        }
    }
}
