Shader "BelowTheSurface/OuterIsles"
{
    Properties { _Estuary ("Mineral grain",2D)="gray" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../Shaders/MarineAir.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Estuary);
            SAMPLER(sampler_Estuary);

            // 0 skyline, 1 navigable bank, 2 headland, followed by passage progress, visibility, variation.
            float4 _Island;
            float4 _PelagicWeather;
            float _SpringFlush;
            float4 _BTS_SurfaceLight;
            float3 _BTS_SkyTint;

            struct V
            {
                float4 clip:SV_POSITION;
                float3 pos:TEXCOORD0;
                float3 n:TEXCOORD1;
                float2 uv:TEXCOORD2;
                float3 local:TEXCOORD3;
                half4 paint:COLOR;
            };

            V Vert(float3 p:POSITION, float3 n:NORMAL, float2 uv:TEXCOORD0, half4 c:COLOR)
            {
                V o;
                o.paint=c;
                o.pos=TransformObjectToWorld(p);
                if (_Island.x<.5)
                {
                    // Sink the most distant terrain into the horizon before
                    // it reaches the camera's far clipping plane.
                    float distanceXZ=length(o.pos.xz-_WorldSpaceCameraPos.xz);
                    float visible=1-smoothstep(1210,1670,distanceXZ);
                    o.pos.y-=max(0,o.pos.y-GetObjectToWorldMatrix()._m13+3)*(1-visible);
                }
                o.clip=TransformWorldToHClip(o.pos);
                o.n=TransformObjectToWorldNormal(n);
                o.uv=uv;
                o.local=p;
                return o;
            }

            float hash(float2 x)
            {
                float3 a=frac(x.xyx*float3(.1031,.11369,.13787));
                a+=dot(a,a.yzx+19.19);
                return frac((a.x+a.y)*a.z);
            }

            float noise(float2 x)
            {
                float2 p=floor(x), f=frac(x);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(p),hash(p+float2(1,0)),f.x),lerp(hash(p+float2(0,1)),hash(p+1),f.x),f.y);
            }

            // Sample the stone in the object's volume. Projection onto one
            // plane smears the snow into streaks on cliffs facing away from it.
            float RockNoise(float3 p)
            {
                float2 a=p.xy+floor(p.z)*float2(41,13);
                float f=frac(p.z);
                return lerp(noise(a),noise(a+float2(41,13)),f*f*(3-2*f));
            }

            half4 Frag(V i):SV_Target
            {
                float range=length(i.pos-_WorldSpaceCameraPos);
                float day=_BTS_SurfaceLight.x, dusk=_BTS_SurfaceLight.y, storm=_BTS_SurfaceLight.z;
                float3 horizon=_BTS_SkyTint;
                float3 n=normalize(i.n);
                float3 plane=normalize(cross(ddy(i.pos),ddx(i.pos)));
                if (dot(plane,n)<0) plane=-plane;
                n=normalize(lerp(n,plane,_Island.x<.5 ? .31 : .245));
                Light sun=GetMainLight();
                float3 key=normalize(sun.direction*.3+float3(-.78,.47,-.42));
                float t=i.uv.y;
                float height=i.pos.y-TransformObjectToWorld(float3(0,0,0)).y;
                float2 stone=float2(i.pos.x+.67*i.pos.z,height);
                float vein=noise(stone*float2(.127,.041)+_Island.w*15);
                float crack=noise(stone*.34);
                float fold=noise(stone*float2(.043,.017)+vein*.68);
                float brush=.55*fold+.31*vein+.14*crack;
                float light=dot(n,key)+.32*(brush-.5);
                float warm=smoothstep(.09,.22,light)*.66+.34*saturate(light);
                float3 color;
                float beacon=0;

                if (_Island.x<.5)
                {
                    float alpine=smoothstep(.05,.94,_Island.y);
                    float3 ridgeKey=normalize(float3(-.19,.48,-.87)+sun.direction*.25);
                    float face=dot(normalize(lerp(n,plane,.34)),ridgeKey);
                    warm=.48*smoothstep(-.32,.77,face)+.52*smoothstep(.14,.32,face);
                    if (i.uv.x<-1.5)
                    {
                        float forest=noise(i.local.zy*float2(37,42)+fold*1.7);
                        float crown=saturate(warm*.67+smoothstep(.39,.58,forest)*.34);
                        float3 green=lerp(float3(.005,.038,.062),float3(.055,.19,.126),crown);
                        float3 cold=lerp(float3(.015,.048,.113),float3(.125,.214,.23),crown);
                        color=lerp(green,cold,alpine)*(.5+.87*brush);
                        if (i.uv.x<-3.5)
                        {
                            float3 pine=lerp(float3(.011,.054,.079),float3(.084,.215,.139),warm);
                            color=lerp(pine,color,.51+.23*forest);
                        }
                        else if (i.uv.x<-2.5) color*=.55+.27*t;
                    }
                    else
                    {
                        // Break up the faces along the fall line, with long
                        // ribs of exposed stone between the snow gullies.
                        float3 stonePos=float3(i.local.z*30+t*5,i.local.x*15-t*3,t*8);
                        float gully=RockNoise(stonePos);
                        float strata=RockNoise(stonePos*2.46+gully*.62);
                        float grit=.61*gully+.39*strata;
                        float chip=smoothstep(.34,.59,grit+.19*plane.y-.08);
                        float3 slate=lerp(float3(.021,.049,.115),float3(.265,.30,.332),warm);
                        float3 meadow=lerp(float3(.009,.073,.094),float3(.12,.25,.139),warm);
                        float green=1-smoothstep(.22,.68,t+.35*(.52-grit));
                        color=lerp(slate,meadow,green*(1-.83*alpine));
                        color*=.49+.52*grit+.26*chip+.19*saturate(plane.y);
                        float snowLine=.832-.35*alpine+.126*(_Island.w-.5);
                        if (i.uv.x<-.5) snowLine-=.11;
                        float pitch=lerp(n.y,plane.y,.52);
                        float shelf=t+.4*(pitch-.55)+.47*(grit-.5)+.13*(gully-.5);
                        float snow=smoothstep(snowLine-.023,snowLine+.015,shelf);
                        float rock=1-smoothstep(.26,.55,pitch+.57*(grit-.55));
                        // UV elevation is relative to each ridge. Keep snow off
                        // low spurs and the parts that sink into the horizon haze.
                        snow*=_PelagicWeather.x*smoothstep(47,97,height)*(1-rock*(1-smoothstep(.77,.975,t)));
                        float3 cap=lerp(float3(.188,.366,.61),float3(1.12,1.10,1.03),warm);
                        color=lerp(color,cap*(.69+.31*grit+.13*chip),snow);
                    }
                }
                else
                {
                    // Rock, turf, lamp and waterfall all inherit Blender's
                    // pigment and baked contact. The moving sky is shared.
                    float mat=i.uv.x;
                    float slope=saturate(dot(n,normalize(sun.direction+float3(-.17,.52,-.33))));
                    float2 grainUV=float2(i.local.x+.72*i.local.z,i.local.y+.37*i.local.z);
                    float size=_Island.x>1.5?.083:.49;
                    float3 relief=SAMPLE_TEXTURE2D(_Estuary,sampler_Estuary,grainUV*size).rgb;
                    float pigment=.63+.38*relief.x+.27*relief.b+.091*crack;
                    half3 bounce=lerp(half3(.16,.32,.53),half3(.53,.69,.82),saturate(n.y*.54+.56));
                    half3 keyLight=half3(1.47,1.23,.89)*pow(slope,1.42);
                    color=i.paint.rgb*(bounce+keyLight)*pigment*i.paint.a;
                    if(mat>.5 && mat<1.5)
                    {
                        float joint=noise(float2(stone.x*.25,height*.81+vein*1.9));
                        float bedding=height+.38*stone.x+1.13*fold+.54*crack;
                        float strata=sin(bedding*3.8)*.5+.5;
                        float split=smoothstep(.021,.09,relief.g+.047*(joint-.5));
                        float flakes=smoothstep(.5,.69,joint+.11*(strata-.5));
                        color*=(.31+.38*joint+.24*warm+.19*strata+.23*split+.14*flakes);
                        color*=.51+.49*smoothstep(-.2,2.3,height);
                        float moss=smoothstep(.28,.75,n.y)*smoothstep(.27,.66,brush+.41*crack-.17*strata);
                        half3 green=lerp(half3(.011,.048,.024),half3(.25,.29,.051),slope);
                        color=lerp(color,green*relief.x*1.51,moss*smoothstep(3,9,height)*.84);
                    }
                    else if(mat>1.5 && mat<2.5)
                    {
                        color*=.32+.65*relief.x+.46*crack+.38*warm;
                        color+=half3(.053,.075,.008)*smoothstep(.58,.78,vein+.19*relief.x)*slope;
                    }
                    else if(mat>2.5 && mat<3.5)
                    {
                        float jet=noise(float2(i.local.x*1.46,t*8.3-_Time.y*3.4));
                        float mist=noise(float2(i.local.x*.87+fold,t*3.1-_Time.y*1.8));
                        color=lerp(color*half3(.41,.64,.86),half3(.86,1,1.15),saturate(.065+.51*jet+.24*mist+.25*t));
                    }
                    else if(mat>8.5)
                    {
                        float drift=smoothstep(.4,.81,.48*t+.3*plane.y+.44*vein);
                        color=lerp(color*half3(.27,.82,1.41),half3(.75,.87,1.17),drift)*(.74+.57*relief.r);
                    }
                    else if(mat>4.5 && mat<5.5)beacon=.63+.17*sin(_Time.y*1.65);
                    float swash=.43+.22*sin(_Time.y*1.8+stone.x*.41+vein)+.46*crack;
                    color=lerp(color,float3(.48,.88,1),.77*(1-smoothstep(.04,swash,height)));
                }
                float3 twilight=float3(.355,.21,.426)+warm*float3(1.04,.47,.16);
                color*=lerp(lerp(float3(.16,.25,.49),float3(1,1,1),day),twilight,dusk);
                color+=color.b*float3(.024,.14,.125)*_Island.y*(1-day)*(1-dusk);
                color*=lerp(1,float3(.31,.48,.49),storm);
                float cloud=noise(float2(stone.x*.015+_Time.y*.014,height*.056)+fold*.74+vein*.38);
                float wisp=smoothstep(.58,.91,cloud)*smoothstep(10,56,height)*(1-smoothstep(82,205,height));
                float fog;
                float3 air;
                if (_Island.x<.5)
                {
                    float bank=smoothstep(0,1,_Island.y);
                    float low=1-smoothstep(0,56+48*bank,height);
                    float haze=1-exp2(-range*(.00054+.0032*storm));
                    if (i.uv.x<-1.5)
                        fog=saturate(haze*.71+.074*wisp+.13*exp2(-height*.067)+(i.uv.x<-3.5?.084:0));
                    else
                        fog=saturate(haze+.09*wisp+.245*low+(i.uv.x<-.5 ? .104 : 0));
                    fog=lerp(fog,1,smoothstep(1180,1600,range));
                    air=lerp(horizon,horizon*float3(.49,.68,1.014),saturate(height*.0046));
                    air=lerp(air,float3(.58,.278,.31),dusk*.55*(1-storm));
                }
                else
                {
                    // Keep the near coves saturated.
                    float mist=.17*exp2(-max(height,0)*.043);
                    fog=1-exp2(-range*(.00049+.0029*storm));
                    fog=saturate(fog+.13*wisp+mist);
                    fog*=1-.42*(1-smoothstep(190,510,range))*(1-storm);
                    if(_Island.x>1.5)fog*=.37+.63*storm;
                    air=lerp(horizon,horizon*float3(.43,.64,.90),saturate(height*.0026));
                    air=lerp(air,float3(.49,.23,.32),dusk*.6*(1-storm));
                }
                air+=float3(.01,.049,.057)*_Island.y*(1-day)*(1-dusk)*(1-storm);
                if(i.uv.x<3.5)
                {
                    float foliage=saturate((color.g-color.r)*6);
                    color=lerp(color,color.grb*float3(1.83,.83,.37),foliage*_PelagicWeather.y);
                    color*=1+float3(.11,.27,.03)*_SpringFlush*foliage;
                    float drift=smoothstep(.34,.66,n.y*.7+.43*brush+.12*t)*smoothstep(0,6,height);
                    color=lerp(color,float3(.48,.66,.85)*(.71+.63*warm)*(.14+.86*day),drift*_PelagicWeather.x);
                }
                air=lerp(air,horizon,_PelagicWeather.z);
                color=lerp(color,air,fog);
                color+=beacon*float3(1.95,.785,.127)*(1-storm);
                return half4(MarineHorizon(lerp(horizon,color,smoothstep(.02,.81,_Island.z)),range),1);
            }
            ENDHLSL
        }
    }
}
