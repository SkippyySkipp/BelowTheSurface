Shader "BelowTheSurface/TradeSky"
{
    Properties {
        _Banks ("Cumulus relief", 2D) = "black" {}
        [HideInInspector] _TitleMoonClearance ("Title moon clearance", Float) = 0
        [HideInInspector] _TitleMoonHalf ("Title half moon", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../Shaders/MarineAir.hlsl"
            TEXTURE2D(_Banks); SAMPLER(sampler_Banks);
            float4 _SkyClock; // seconds, daylight, twilight, storm
            float3 _ToSun;
            float _TitleMoonClearance;
            float _TitleMoonHalf;
            float4 _PelagicWeather;
            float _BTS_SnowCloud;
            float3 _Horizon, _Zenith;
            #include "../Shaders/PolarLight.hlsl"
            struct Varyings { float4 clipPos:SV_POSITION; float3 ray:TEXCOORD0; };
            Varyings Vert(float3 p:POSITION)
            {
                Varyings o;
                o.clipPos = TransformObjectToHClip(p);
                o.ray = p;
                return o;
            }

            float Hash(float2 xy)
            {
                float3 p = frac(xy.xyx * float3(.1031,.1030,.0973));
                p += dot(p,p.yzx + 33.33);
                return frac((p.x+p.y)*p.z);
            }
            float Noise(float2 p)
            {
                float2 a = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(Hash(a),Hash(a+float2(1,0)),f.x),
                            lerp(Hash(a+float2(0,1)),Hash(a+1),f.x),f.y);
            }

            half4 Frag(Varyings i):SV_Target
            {
                float3 d = normalize(i.ray);
                float t = _SkyClock.x, day = _SkyClock.y, dusk = _SkyClock.z, storm = _SkyClock.w;
                float h = saturate(d.y);
                float s = saturate(dot(d,_ToSun)), m = saturate(dot(d,-_ToSun));
                float3 sky = lerp(_Horizon,_Zenith,pow(saturate(h*1.32),.49));
                float3 sunlight = lerp(float3(1,.91,.66),float3(1,.39,.105),dusk);
                sky += sunlight * (.23*pow(s,8)+.58*pow(s,90)+3*smoothstep(.99947,.99961,s)) * day;
                float blood=_PelagicWeather.w;
                sky += float3(.55,.8,1)*(.21*pow(m,85)+1.65*smoothstep(.99964,.99974,m))*(1-day)*(1-blood);
                if(blood>.001 && m>.76) {
                    float3 east=normalize(cross(_ToSun,float3(.06,1,.013)));
                    float2 face=float2(dot(d,east),dot(d,cross(east,_ToSun)))*17.9;
                    float2 crust=face*3.4+Noise(face*4)*.44;
                    float maria=Noise(crust)*.5+Noise(crust*3)*.32+Noise(crust*10)*.18;
                    float disk=smoothstep(.99838,.99853,m);
                    float rim=pow(saturate(length(face)),5);
                    float3 lava=lerp(float3(.34,.012,.004),float3(1.54,.18,.045),smoothstep(.33,.72,maria));
                    float phase=lerp(1,smoothstep(-.035,.035,face.x),_TitleMoonHalf);
                    sky+=blood*(float3(1.14,.042,.011)*(.33*pow(m,51)+.64*pow(m,485))*(1-disk)*lerp(1,.45,_TitleMoonHalf)
                          +disk*phase*(lava+rim*float3(.99,.16,.042)));
                }
                float2 plane = d.xz / (.24+h);
                float2 star = d.xz/(1+h)*176;
                float seed = Hash(floor(star));
                float sparkle = saturate(1-length(frac(star)-.5)*4);
                float occult=smoothstep(lerp(.99964,.99838,blood),lerp(.99974,.99853,blood),m);
                sky += (1-occult)*step(.981,seed)*sparkle*(.62+.3*sin(t*1.8+seed*737))*(1-day)*(1-dusk)*(1-storm)*smoothstep(.04,.32,h);

                // Two slowly folding curtains behind the cloud banks.
                float polar=_BTS_NorthernReach*(1-day)*(1-dusk)*(1-storm);
                if(polar>.001 && h>.045)
                {
                    float ripple=Noise(plane*float2(6,2)+float2(t*.042,0));
                    float fine=Noise(plane*float2(46,3)+float2(t*.13,0));
                    float rays=smoothstep(.05,.97,ripple*.71+fine*.45);
                    sky+=PolarCurtain(plane,h,t,ripple)*polar*(.34+rays);
                }

                // High cloud cover gradually closes the gaps between the two banks.
                float2 p = plane*3.4+t*float2(.033,.01);
                float veil = .62*Noise(p)+.26*Noise(p*2.4)+.12*Noise(p*5.1);
                sky += .10*day*smoothstep(.58,.79,veil)*smoothstep(.1,.5,h);
                float3 cover = lerp(float3(.012,.032,.064),float3(.11,.28,.30),veil*veil);
                sky = lerp(sky,cover*(.32+.68*day),storm*smoothstep(.0,.22,h)*.95);

                // A continuous ceiling above the billowing horizon banks. Two
                // scales drift past each other, with diffuse light through thin spots.
                float snow=_BTS_SnowCloud;
                if(snow>0)
                {
                    float2 layer=plane*float2(4.8,7.8)-t*float2(.012,.005);
                    float2 curl=float2(veil,Noise(layer*.7+.32))-.5;
                    float2 billow=layer+curl*1.3;
                    float folds=Noise(billow)*.64+Noise(billow*2.8)*.36;
                    float2 wisp=mul(float2x2(.8,.6,-.6,.8),layer+curl*.52);
                    float scud=.67*Noise(wisp*6.1)+.33*Noise(wisp*13.4);
                    float density=.44*veil+.38*folds+.18*scud;
                    float strata=.66*smoothstep(.16,.82,density)+.2*smoothstep(.37,.53,density)
                                +.14*smoothstep(.51,.68,density);
                    float3 shadow=lerp(float3(.009,.016,.035),float3(.145,.193,.257),day);
                    float3 light=lerp(float3(.041,.063,.098),float3(.55,.615,.663),day);
                    float3 sheet=lerp(light,shadow,strata);
                    sheet=lerp(sheet,_Horizon*(.35+.52*(1-strata)),.68*dusk);
                    sheet+=sunlight*day*pow(s,6)*(.055+.14*(1-strata));
                    sheet+=float3(.24,.018,.021)*blood*(.12+pow(m,8))*(1-.5*strata);
                    sheet=lerp(sheet,_Horizon*(.6+.34*(1-strata)),storm*.86);
                    sky=lerp(sky,lerp(_Horizon,sheet,smoothstep(.015,.38,h)),snow);
                }

                float az = atan2(d.x,d.z+.000001)*.15915494;
                float el = asin(h)*1.27324;
                float drift = t*.00052;
                // Explicit gradients avoid a mip stripe across the azimuth seam.
                float2 uv = float2(az+drift,el*1.15-.026);
                float2 dx=float2(length(ddx(d))*.159,ddx(el));
                float2 dy=float2(length(ddy(d))*.159,ddy(el));
                half4 farBank = SAMPLE_TEXTURE2D_GRAD(_Banks,sampler_Banks,
                    uv*float2(-2,2.8)+float2(.31+drift*2.51,.105),dx*2.6,dy*2.6);
                half4 bank = SAMPLE_TEXTURE2D_GRAD(_Banks,sampler_Banks,uv,dx,dy);
                // Only the title's material instance clears a small gap around its authored moon.
                float clearance=1-_TitleMoonClearance*.96*smoothstep(.986,.99838,m)*blood;
                farBank.a*=clearance;
                bank.a*=clearance;
                float3 shade = lerp(float3(.014,.026,.08),float3(.28,.51,.81),day);
                float3 crest = lerp(float3(.11,.21,.37),float3(1.045,1.02,.92),day);
                shade = lerp(shade,float3(.23,.135,.30),dusk);
                crest = lerp(crest,float3(1.38,.55,.24),dusk);
                shade = lerp(shade,float3(.013,.047,.072)*(.4+.6*day),storm);
                crest = lerp(crest,float3(.17,.39,.39)*(.38+.62*day),storm);
                shade=lerp(shade,_Horizon*float3(.38,.43,.51),snow);
                crest=lerp(crest,_Horizon*1.06,snow);
                float3 farColor = lerp(shade,crest,farBank.r*.76+.22);
                sky = lerp(sky,farColor,farBank.a*.70);
                float3 cloud = lerp(shade,crest,bank.r);
                cloud += bank.b*(.08+.55*pow(s,4))*sunlight*day*(1-storm)*(1-snow);
                cloud = lerp(cloud,_Horizon,.21*(1-bank.g));
                sky = lerp(sky,cloud,bank.a);
                // The sea and distant islands both scatter toward _Horizon.
                // Let the weather close over the low cloud bank as well, so
                // a fully obscured mountain cannot cut a silhouette into it.
                // The mountains lose contrast at their own 500–800 m
                // range. Close the cloud bank at the same optical depth
                // or a bright mountain-shaped cutout remains in light mist.
                float sheet=1-exp2(-_BTS_WeatherAir.w*610*610);
                float edge=lerp(smoothstep(-.008,.075,d.y),smoothstep(.26,.58,d.y),sheet);
                return half4(lerp(_Horizon,sky*(1-.52*storm),edge),1);
            }
            ENDHLSL
        }
    }
}
