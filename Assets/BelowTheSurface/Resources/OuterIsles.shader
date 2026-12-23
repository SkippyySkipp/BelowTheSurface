Shader "BelowTheSurface/OuterIsles"
{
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // Near coast flag, passage progress, visibility, variation.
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
            };

            V Vert(float3 p:POSITION, float3 n:NORMAL, float2 uv:TEXCOORD0)
            {
                V o;
                if (uv.x==13) p.z+=.86*uv.y*sin(_Time.y*2.6-uv.y*6);
                o.pos=TransformObjectToWorld(p);
                if (uv.x<.5)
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
                n=normalize(lerp(n,plane,i.uv.x<.5 ? .37 : .57));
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

                if (i.uv.x<.5)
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
                else if (i.uv.x<1.5)
                {
                    float strata=noise(float2(height*.42+fold*1.4,stone.x*.052));
                    float joint=noise(stone*float2(.25,.037)+.26*strata);
                    float slope=saturate(.45+.4*plane.y+.32*dot(plane,key));
                    float shade=saturate(.62*warm+.38*slope+.17*(vein-.5));
                    float3 basalt=lerp(float3(.023,.046,.085),float3(.39,.323,.256),shade);
                    // Intermittent bands of weathered stone and a dark seam below the sod.
                    float bed=frac(height*.153+fold*1.53+vein*.29+crack*.038);
                    float stratum=smoothstep(.08,.19,bed)-smoothstep(.19,.35,bed);
                    basalt*=.58+.58*joint+.22*smoothstep(.46,.55,joint)+stratum*(.08+.33*strata);
                    float top=t+.16*(vein-.5)+.07*(crack-.5);
                    float turf=smoothstep(.835,.91,top)*smoothstep(.11,.56,n.y);
                    basalt*=1-.39*smoothstep(.79,.85,top);
                    float3 moss=lerp(float3(.047,.208,.115),float3(.39,.59,.14),shade);
                    moss*=.83+.38*smoothstep(.38,.69,vein+.14*crack);
                    color=lerp(basalt,moss,turf)*(.43+.64*brush+.29*strata);
                    color*=.58+.42*smoothstep(0,12,height);
                }
                else if (i.uv.x<3.5)
                {
                    float bough=saturate(.36*warm+.25*n.y+.23*plane.x+.5*t+.21*vein);
                    color=lerp(float3(.004,.037,.048),float3(.124,.41,.165),bough*bough);
                }
                else if (i.uv.x<4.5) color=lerp(float3(.51,.58,.65),float3(1.23,1.07,.85),warm);
                else if (i.uv.x<5.5) color=lerp(float3(.364,.025,.023),float3(.975,.094,.025),warm);
                else if (i.uv.x<6.5)
                {
                    color=float3(.94,.42,.083);
                    beacon=t<.15 ? .31 : (.75+.48*sin(t*3.14159))*(.66+.34*cos(_Time.y*2));
                }
                else if (i.uv.x<7.5) color=lerp(float3(.008,.016,.033),float3(.041,.082,.103),warm);
                else if (i.uv.x<8.5)
                {
                    float spray=noise(float2(i.local.x*1.38,t*6-_Time.y*2.9));
                    float streak=noise(float2(i.local.x*.65,t*2-_Time.y*.95));
                    color=lerp(float3(.046,.335,.44),float3(.98,1.07,1.12),
                        saturate(.45*spray+.42*streak+smoothstep(.88,1,t)*.47+.22*smoothstep(.5,.56,streak)));
                }
                else if (i.uv.x<9.5)
                {
                    float seam=noise(float2(stone.x*.32,height*.034)+.44*fold);
                    float striae=smoothstep(.41,.6,seam+.13*(crack-.5));
                    float3 blueIce=lerp(float3(.007,.123,.254),float3(.083,.64,.79),warm);
                    float frost=smoothstep(.54,.88,.51*t+.33*n.y+.26*seam+.18*brush);
                    float3 snowCap=lerp(float3(.32,.59,.79),float3(1.13,1.15,1.19),warm);
                    color=lerp(blueIce*(.53+.59*seam+.24*striae),snowCap,frost);
                }
                else if (i.uv.x<10.5) color=lerp(float3(.66,.226,.029),float3(1.39,.819,.173),warm);
                else if (i.uv.x<11.5)
                {
                    float grain=noise(float2(stone.x*.2,height*1.21));
                    color=lerp(float3(.16,.041,.014),float3(.61,.24,.071),warm)*(.67+.55*grain);
                }
                else
                {
                    color=lerp(float3(.007,.135,.151),float3(.036,.49,.5),warm);
                    if (i.uv.x>12.5 && t<.17) color=float3(1,.62,.071);
                }

                // Stone courses, weathered cedar and overlapping glazed roof tiles.
                float mat=i.uv.x;
                if ((mat>3.5 && mat<5.5) || (mat>10.5 && mat<12.5))
                {
                    float2 grainUV=float2(i.local.x+i.local.z*.93,i.local.y);
                    float row=grainUV.y*(mat<5.5?.9:1.36);
                    float2 grid=float2(grainUV.x*(mat<5.5?.38:.64)+floor(row)*.5,row);
                    float2 edge=abs(frac(grid)-.5);
                    float split=mat>10.5 && mat<11.5?edge.y:max(edge.x,edge.y);
                    float mortar=(1-smoothstep(.06,.64,fwidth(row)))*smoothstep(.39,.49,split);
                    float brushwork=noise(grainUV*float2(.89,4.8)+vein);
                    color*=.75+.36*noise(floor(grid))+.19*brushwork-.34*mortar;
                }
                if (((i.uv.x>.5 && i.uv.x<1.5) || (i.uv.x>8.5 && i.uv.x<9.5)) && height<3)
                {
                    float wash=.35+.91*vein+.37*sin(_Time.y*1.63+stone.x*.61+fold);
                    color=lerp(color,float3(.53,.93,1),.72*smoothstep(.12,.93,wash-height+.32*crack));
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
                fog=max(fog,1-exp2(-range*range*.00145*_PelagicWeather.z*_PelagicWeather.z));
                color=lerp(color,air,fog);
                color+=beacon*float3(1.95,.785,.127)*(1-storm);
                return half4(lerp(horizon,color,smoothstep(.02,.81,_Island.z)),1);
            }
            ENDHLSL
        }
    }
}
