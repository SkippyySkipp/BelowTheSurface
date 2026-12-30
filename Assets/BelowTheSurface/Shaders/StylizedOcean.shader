Shader "BelowTheSurface/StylizedOcean"
{
    Properties
    {
        [NoScaleOffset] _RippleSlopes ("Ripple Slopes and Foam", 2D) = "gray" {}
        [NoScaleOffset] _BreakerFoam ("Crest bubbles", 2D) = "gray" {}
        _ShallowColor ("Shallow Color", Color) = (0.03, 0.48, 0.66, 1)
        _DeepColor ("Deep Color", Color) = (0.008, 0.12, 0.28, 1)
        _FoamColor ("Foam Color", Color) = (0.75, 0.95, 1, 1)
        _SurfaceParams ("Opacity Smoothness Reflection WaterLevel", Vector) = (0.72, 0.78, 0.7, 0)
        _FoamParams ("Foam Distance Strength Threshold", Vector) = (0.65, 0.5, 0.32, 0)
        _DetailParams ("Detail Strength Scale Speed", Vector) = (0.1, 0.42, 0.32, 0)
        _PatchSize ("Turquoise patch scale (m)", Range(5, 60)) = 16
        _RippleWarp ("Ripple warp (m)", Range(0, 2)) = 0.76
        _FoamSize ("Breaking foam scale (m)", Range(0.5, 8)) = 3.2
        _DetailDistance ("Ripple fade distance (m)", Range(40, 320)) = 126
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-10"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "OceanForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            // Let nearer wave crests occlude more distant parts of the same grid.
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "MarineAir.hlsl"
            float _RefractShelf;
            #include "WaterColumn.hlsl"

            TEXTURE2D(_RippleSlopes);
            SAMPLER(sampler_RippleSlopes);
            TEXTURE2D(_BreakerFoam);
            SAMPLER(sampler_BreakerFoam);
            float2 _DepartureWake; // speed weight and travelled metres, zero outside the film
            float4 _BTS_SurfaceLight; // day, dusk, storm, cycle active
            float3 _BTS_SkyTint;
            float _BTS_SnowCloud;
            float4 _PelagicWeather, _IceHulls[6], _IceTiming;
            float4 _BTS_Passage, _BTS_Tide, _BTS_Lead, _BTS_Phantom;
            float4 _BTS_Regatta, _BTS_RegattaLight[3];
            float4 _BTS_LanternWake, _BTS_LanternTail;
            // Same three breathing holes and permanently open slot as WinterLead.Edge.
            float iceDistance(float2 p)
            {
                float2 v=p-_BTS_Lead.xy;
                float r=length(v);
                float x=v.x,z=v.y;
                float side=length(float2((abs(x)-8)*.89,(x<0?z-3:z-1.36)*1.1));
                float tooth=sin(3.8*x+2.7*z)*cos(4.3*z-x)+.42*sin(7*x-9.2*z);
                float bend=.76*sin(.76*z)+.39*cos(1.48*z);
                float slit=min(1.65+.24*sin(1.81*z)-abs(x+bend),-z);
                float rim=r-_BTS_Lead.z+.74*sin(.62*x+.31*z)+.58*sin(1.16*z-.47*x)+.25*tooth;
                float holes=max(3.17-r+.36*sin(1.4*x-.91*z),2.28-side+.32*cos(2.4*z+.64*x));
                return max(rim,max(holes,slit)+tooth*.18);
            }
            float3 _BTS_MoonDirection;
            TEXTURE2D(_IceCrossings);
            TEXTURE2D(_SnowContacts);
            SAMPLER(sampler_SnowContacts);
            float4 _IcePoses[6], _IceLatest[6], _SnowArea;

            float crossing(float2 p, float ragged, float clock, int row)
            {
                int cell=(int)floor(p.y*_IceTiming.x);
                float4 mark=LOAD_TEXTURE2D(_IceCrossings,int2(cell & (int)_IceTiming.y,row));
                float age=(clock-mark.w)*_IceTiming.z;
                if(mark.y<=0 || mark.z!=cell || age<0 || age>=1)return 0;
                // The margins crust first, then smaller islands meet across the middle.
                float healed=smoothstep(.09,1,age);
                float width=(mark.y+.92)*(1-.83*healed);
                float iceEdge=width-abs(p.x-mark.x)+ragged*(1+healed);
                return smoothstep(-.38,.31,iceEdge)*(1-healed*healed);
            }

            float brokenIce(float2 p, float ragged, float clock, int last)
            {
                float openWater=0;
                [loop] for(int lane=0;lane<=last;lane++)
                {
                    float4 hull=_IceHulls[lane];
                    if(hull.y<=0)continue;
                    float4 pose=_IcePoses[lane];
                    float2 relative=p-pose.xy;
                    float along=dot(relative,pose.zw)+pose.y;
                    float across=relative.x*pose.w-relative.y*pose.z;
                    // The bow splits the ice at the waterline. An anchored
                    // boat displaces just its own outline, never a full lane.
                    float bowDistance=hull.w-along;
                    float sternDistance=along-hull.z;
                    float taper=saturate(bowDistance/max(.1,(hull.w-hull.z)*.39));
                    float extent=(hull.y+.92)*sqrt(taper*(2-taper));
                    float side=extent-abs(across);
                    float margin=min(side,min(bowDistance+.04,sternDistance+.54));
                    float cut=smoothstep(-.38,.31,margin+ragged);
                    openWater=max(openWater,cut);

                    float2 ages=(clock-_IceLatest[lane].xy)*_IceTiming.z;
                    if(ages.x<1)openWater=max(openWater,crossing(p,ragged,clock,lane));
                    if(ages.y<1)openWater=max(openWater,crossing(p.yx,ragged,clock,lane+6));
                }
                return openWater;
            }
            float2 floe(float2 p)
            {
                float2 id=floor(p), f=frac(p);
                float2 d=8;
                [unroll] for(int j=-1;j<=1;j++)
                [unroll] for(int i=-1;i<=1;i++)
                {
                    float2 g=float2(i,j);
                    float3 h=frac((id+g).xyx*float3(.1031,.1030,.0973));
                    h+=dot(h,h.yzx+33.33);
                    float2 a=g+.12+.76*frac((h.xx+h.yz)*h.zy)-f;
                    float q=dot(a,a);
                    d=float2(min(q,d.x),min(d.y,max(q,d.x)));
                }
                return float2(d.y-d.x,d.x);
            }
            #include "PolarLight.hlsl"
            TEXTURE2D(_BTS_Banks);
            SAMPLER(sampler_BTS_Banks);
            float _BTS_Underwater;
            float _BTS_ViewerDepth;
            float4 _DiveSun;
            float _BTS_DiveLight;
            float4x4 _CockpitWorldToLocal;
            float4 _FleetHull, _OtherHull, _ThirdHull, _FourthHull, _FifthHull, _SixthHull;
            float4 _PierRow; // First bridge XZ, signed run along Z, pier spacing.
            float4x4 _OtherWorldToLocal, _ThirdWorldToLocal, _FourthWorldToLocal, _FifthWorldToLocal, _SixthWorldToLocal;
            float _TwoVessels;
            // Packed once per frame by OceanRenderer using the buoyancy spectrum.
            float4 _WaveShape[8];  // direction, amplitude, wavenumber
            float4 _WaveMotion[8]; // phase, horizontal excursion, lag rotation

            float4 _Shelter[12];
            float4 _RigShore;
            float4 _BeachAxes[6];
            int _LodgeCount;
            int _ShelterCount;
            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                float4 _SurfaceParams;
                float4 _FoamParams;
                float4 _DetailParams;
                float _PatchSize;
                float _RippleWarp;
                float _FoamSize;
                float _DetailDistance;
                float _OceanTime;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                half4 crest : TEXCOORD4; // elevation, compression, two earlier samples
                float viewDepth : TEXCOORD5;
                half2 currents : TEXCOORD6;
                float2 parcel : TEXCOORD7;
                float bank : TEXCOORD8;
            };

            // Signed, continuous gradient noise. Hash the corners in full precision
            // so the noise remains anchored when the camera-following grid snaps.
            float2 GradientAt(float2 cell)
            {
                float3 h = frac(cell.xyx * float3(0.1031, 0.1030, 0.0973));
                h += dot(h, h.yzx + 33.33);
                float2 g = 2 * frac((h.xx + h.yz) * h.zy) - 1;
                return g * rsqrt(max(dot(g, g), 0.0001));
            }

            float GradientNoise(float2 uv)
            {
                float2 cell = floor(uv);
                float2 f = frac(uv);
                float2 w = f * f * (3 - 2 * f);
                float2 dx = float2(1, 0), dy = float2(0, 1);
                float a = dot(GradientAt(cell), f);
                float b = dot(GradientAt(cell + dx), f - dx);
                float c = dot(GradientAt(cell + dy), f - dy);
                float d = dot(GradientAt(cell + 1), f - 1);
                return lerp(lerp(a, b, w.x), lerp(c, d, w.x), w.y) * 1.5;
            }

            float2 Rotate(float2 p, float2 cs)
            {
                return p * cs.x + float2(-p.y, p.x) * cs.y;
            }

            struct Surface
            {
                float3 offset;
                float3 tangentX;
                float3 tangentZ;
                float3 compression;
            };

            void Gerstner(float4 wave, float4 motion, float2 xz,
                          float2 spacing, float range, inout Surface surface)
            {
                // Keep the near field identical to OceanWaveMath. Remove small waves
                // first, and filter any wave the expanding grid can no longer resolve.
                float phaseStep = length(spacing * wave.xy) * wave.w;
                float resolved = 1 - smoothstep(1.25, 2.65, phaseStep);
                float farLimit = clamp(115.0 / max(wave.w, 0.01), 53.0, 400.0);
                float strength = resolved * (1 - smoothstep(farLimit * 0.29, farLimit, range));
                float s, c;
                sincos(dot(wave.xy, xz) * wave.w + motion.x, s, c);
                float excursion = motion.y * strength * strength;
                float2 shift = wave.xy * excursion;
                surface.offset += float3(shift.x * c, wave.z * strength * s, shift.y * c);
                float3 derivative = float3(-shift.x * s, wave.z * strength * c, -shift.y * s) * wave.w;
                surface.tangentX += derivative * wave.x;
                surface.tangentZ += derivative * wave.y;
                // sin(phase + lag), then sin(phase + 2*lag) by recurrence.
                float previous = s * motion.z + c * motion.w;
                surface.compression += float3(s, previous, 2*motion.z*previous-s) * (wave.w * excursion);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float2 xz = positionWS.xz;
                float range = distance(xz, GetCameraPositionWS().xz);
                // The two slow fields are smooth over many grid cells. Evaluate them
                // once per vertex and let the ripples travel through the displaced water.
                float t = _OceanTime * _DetailParams.z;
                float2 field = xz / _PatchSize;
                float2 currents = float2(
                    GradientNoise(field + float2(7.43, 3.26) + t * float2(0.032, -0.023)),
                    GradientNoise(Rotate(field, float2(0.6, 0.8)) * 1.91 + float2(-4.72, 12.38)
                                  + t * float2(-0.046, 0.031)));
                output.currents = currents;
                output.parcel = xz;
                Surface surface;
                surface.offset = 0;
                surface.tangentX = float3(1, 0, 0);
                surface.tangentZ = float3(0, 0, 1);
                surface.compression = 0;
                [unroll] for (int i = 0; i < 8; i++)
                    Gerstner(_WaveShape[i], _WaveMotion[i], xz, input.uv, range, surface);
                // Damp the whole wave train, including horizontal compression and
                // crest foam. Keep small wind ripples even inside the breakwater.
                float exposure=1;
                output.bank=90;
                [loop] for(int j=0;j<_ShelterCount;j++)
                {
                    float4 lee=_Shelter[j];
                    if(j<_LodgeCount)
                    {
                        // Same elliptical base as Tidebank.DistanceToShore.
                        // Filter the far lip where view rays graze the sand.
                        float2 dir=_BeachAxes[j].xy;
                        float2 q=xz-lee.xy;
                        float z=dot(q,dir)-11;
                        output.bank=min(output.bank,length(float2(dot(q,float2(dir.y,-dir.x)),1.48*z)));
                    }
                    exposure=min(exposure,lerp(.12,1.0,smoothstep(0,1,(distance(xz,lee.xy)-lee.z)*lee.w)));
                }
                surface.offset*=exposure;
                surface.compression*=exposure;
                surface.tangentX=lerp(float3(1,0,0),surface.tangentX,exposure);
                surface.tangentZ=lerp(float3(0,0,1),surface.tangentZ,exposure);
                positionWS += surface.offset;
                float3 area = cross(surface.tangentZ, surface.tangentX);
                output.positionWS = positionWS;
                output.normalWS = normalize(area);
                output.crest = half4(surface.offset.y, surface.compression);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.viewDepth = -TransformWorldToView(positionWS).z;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half3 Ripple(float2 uv, float2 cs, float2 drift)
            {
                half3 texel = SAMPLE_TEXTURE2D(_RippleSlopes, sampler_RippleSlopes, Rotate(uv, cs) + drift).rgb;
                // RG stores signed slopes. Bring them back to world XZ before addition.
                return half3(Rotate(texel.rg * 2 - 1, float2(cs.x, -cs.y)), texel.b);
            }

            // One short-lived ring per cell, staggered in space and time.
            half RainRing(float2 xz, float seconds)
            {
                float2 uv = xz * 3.1;
                float3 seed = frac(floor(uv).xyx * float3(.1031,.103,.0973));
                seed += dot(seed,seed.yzx+33.33);
                seed = frac((seed.xxy+seed.yzz)*seed.zyx);
                float age = frac(seconds*(2.6+seed.x)+seed.z);
                float2 local = frac(uv)-.5+(seed.yz-.5)*.36;
                float ring = abs(length(local)-.19*age);
                return (1-smoothstep(.008,.048,ring))*(1-age)*(.055+.18*seed.y)*smoothstep(.32,.72,seed.x);
            }

            void ClipDeck(float4 hull, float4 shape)
            {
                if (shape.x > 0)
                {
                    if (hull.y > -.38 && hull.y < 3 && hull.z > -shape.z+.04 && hull.z < shape.y-.04)
                    {
                        float f = saturate((hull.z-2.12)/(shape.y-2.12));
                        float a = saturate((-hull.z-2.65)/(shape.z-2.65));
                        float beam = shape.x - (shape.x-.098)*pow(f,shape.w)
                            - (shape.w < 2 ? .19 : .28)*a*a;
                        clip(abs(hull.x)-beam+.036);
                    }
                }
                else if (hull.w > .5 && abs(hull.x)<.94*max(1,shape.w) && hull.z > -2.68 && hull.z < 2.78 && hull.y > -.42 && hull.y < 2.8)
                {
                    // Both skiffs use the stations in ArtSource/Tidefin/build.py.
                    // Undo the raked stem/transom, then fit the beam and raised
                    // keel at this wave height, not the width of the gunwale.
                    bool bow=hull.z>0;
                    float end=bow?1.9:1.8;
                    float reach=abs(hull.z);
                    float tail=max(0,reach-end);
                    float rake=(bow?.3927:.2246)*saturate(.646-.84*hull.y);
                    float s=reach-tail+2*tail/(1+sqrt(saturate(1-4*rake*tail)));
                    float square=s*s, cube=square*s;
                    float rocker=.006985*cube;
                    float keel=hull.y+.437-rocker;
                    if(keel<.01 || s>=(bow?2.78:2.68))return;
                    float beam=.923+(bow?-square*(.047+.00265*cube):s*(.0146-.0297*s));
                    float sheer=(bow?.044:.035)*square;
                    // Interpolate the four lower planks, leaving the cut
                    // inside their thickness even beside the narrow bow.
                    float spread=.22+.42*saturate(keel/.132)
                        +.20*saturate((keel-.132)/(.216+.34*sheer-rocker))
                        +.106*saturate((hull.y+.089-.34*sheer)/(.213+.21*sheer))
                        +.054*saturate((hull.y-.124-.55*sheer)/(.161+.225*sheer));
                    float inset=.032+(bow?.018*saturate((s-2.47)/.3):0);
                    clip(abs(hull.x)+inset-(.04+(beam-.04)*max(1,shape.w)*spread));
                }
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float4 hull = mul(_CockpitWorldToLocal, float4(input.positionWS, 1));
                ClipDeck(hull, _FleetHull);
                if (_TwoVessels > .5)
                    ClipDeck(mul(_OtherWorldToLocal, float4(input.positionWS, 1)), _OtherHull);
                if (_TwoVessels > 1.5)
                    ClipDeck(mul(_ThirdWorldToLocal, float4(input.positionWS, 1)), _ThirdHull);
                if (_TwoVessels > 2.5)
                    ClipDeck(mul(_FourthWorldToLocal, float4(input.positionWS, 1)), _FourthHull);
                if (_TwoVessels > 3.5)
                    ClipDeck(mul(_FifthWorldToLocal, float4(input.positionWS, 1)), _FifthHull);
                if (_TwoVessels > 4.5)
                    ClipDeck(mul(_SixthWorldToLocal, float4(input.positionWS, 1)), _SixthHull);
                float3 toEye = GetCameraPositionWS() - input.positionWS;
                float eyeDistance = length(toEye);
                half3 viewDir = toEye / max(0.001, eyeDistance);

                float2 xz = input.positionWS.xz;
                float t = _OceanTime * _DetailParams.z;
                half2 currents = input.currents;
                float2 wind = _WaveShape[0].xy;
                float2 warped = input.parcel + currents * _RippleWarp;
                float2 drift = wind * t;
                float tile = _DetailParams.y * 0.39;

                // Let ripples ride the moving water parcels, with a little crosswind shear.
                half3 fine = Ripple((warped-drift)*tile, float2(.956305,.292372), t*float2(-.011,.038));
                half3 chop = Ripple((warped-1.83*drift)*tile*.43, float2(.453991,.891007), t*float2(.013,-.021)+.37);
                half3 broad = Ripple((warped-2.65*drift)*tile*.19, float2(.788011,-.615661), .71);
                float range = eyeDistance / _DetailDistance;
                half fineFade = 1 - smoothstep(0.09, 0.52, range);
                half chopFade = 1 - smoothstep(0.16, 0.87, range);
                half broadFade = 1 - smoothstep(0.25, 1.39, range);
                half2 slope = fine.xy * (0.68h * fineFade) + chop.xy * (0.88h * chopFade) + broad.xy * broadFade;
                // Shelter reduces the wave height, but the wind still raises
                // short capillary waves. Keep their highlights independent.
                half rippleWeight = 1 + .62h*chopFade + .36h*_FoamParams.w;
                half3 N = normalize(input.normalWS + half3(slope.x, 0, slope.y) * _DetailParams.x * rippleWeight);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));

                float iceLip=1e3;
                [branch] if(_BTS_Lead.z>0 && distance(xz,_BTS_Lead.xy)<19)iceLip=iceDistance(xz);
                half plate=1-smoothstep(-.055,.055,iceLip);
                half rime=exp2(-abs(iceLip)*1.87);
                half2 contacts=0;
                [branch] if (_SnowArea.w>0 && _PelagicWeather.x>.001)
                {
                    float2 uv=(xz-_SnowArea.xy+.036*chop.xy)*_SnowArea.z;
                    float2 edge=min(uv,1-uv);
                    if(min(edge.x,edge.y)>0)
                        contacts=SAMPLE_TEXTURE2D_LOD(_SnowContacts,sampler_SnowContacts,uv,0).rg*
                            smoothstep(0,.065,min(edge.x,edge.y));
                    // Feather torn snow with the same moving grain as the sea.
                    contacts.r=smoothstep(.09,.86,contacts.r+.06*(fine.b-.5)+.09*(chop.b-.5));
                }
                half4 streak = 0;
                [branch] if (_BTS_Passage.x > .5)
                {
                    float2 rel = xz - _BTS_Tide.xz;
                    float age = _BTS_Passage.y;
                    float2 polar = (rel + .87*broad.xy + .22*fine.xy)*_BTS_Tide.w;
                    float radius = length(polar);
                    float fade = _BTS_Passage.w*(1-smoothstep(.77,1.05,radius));
                    float grain = .42*broad.b+.31*chop.b+.27*fine.b;
                    if (_BTS_Passage.x < 1.5)
                    {
                        float veins = .31*sin(1.39*rel.x+sin(rel.y*.73-age*.22)*1.7+grain*6);
                        streak = half4(.52+.28*grain,.054+.09*grain,.018,.83*fade*smoothstep(.02,.69,grain+veins+.22));
                    }
                    else if (_BTS_Passage.x < 2.5)
                    {
                        float wave = atan2(polar.y,polar.x+1e-6)*4 + 32*radius - age*.98 + 3*grain;
                        float foam = smoothstep(.21,.96,sin(wave))*smoothstep(.17,.64,grain);
                        foam += .71*smoothstep(.8,.99,cos(55*radius-1.44*age+grain*4));
                        streak = half4(half3(.57,.91,1.04)*(.16+.84*foam), fade*(.21+.73*saturate(foam)));
                    }
                    else
                    {
                        float lace = smoothstep(.85,.996,cos(44*radius - .93*age + 3.4*grain));
                        streak = half4(.74,.88,1.16,fade*(.13+.63*lace)*smoothstep(.12,.68,grain));
                    }
                }
                // Seen from below, the bright patch of sky narrows to a refracted window.
                if (_BTS_Underwater > 0.5)
                {
                    half skyWindow = smoothstep(0.62h, 0.73h, dot(-N, viewDir));
                    // Bend the window around the same refracted light that drives the shafts.
                    half3 throughWave = normalize(-viewDir + half3(N.x, 0, N.z) * .31h);
                    half focus = saturate(dot(throughWave, _DiveSun.xyz));
                    half sunSpot = pow(focus, 42) + 1.5h * pow(focus, 320);
                    half transmission = exp2(-_BTS_ViewerDepth * 0.075);
                    half ripple = smoothstep(.29h,.73h, .55h * fine.b + .45h * chop.b);
                    half3 sky = _ShallowColor.rgb * _BTS_DiveLight * (.73h+.40h*ripple);
                    sky += half3(.74h,1,.94h) * _DiveSun.w * (.3h+sunSpot*2.4h) * (.72h+.56h*ripple);
                    half3 underside = lerp(_DeepColor.rgb * _BTS_DiveLight, sky, 0.15h + 0.85h * skyWindow);
                    underside = lerp(underside, _BTS_WaterTint.rgb * _BTS_DiveLight * (.32 + .54*skyWindow), .47*_BTS_WaterTint.a);
                    underside = lerp(underside,streak.rgb,.75*streak.a);
                    [branch] if (_PelagicWeather.x>.001)
                    {
                        half winterGrain=.42*broad.b+.31*chop.b+.27*fine.b;
                        half hole=max(contacts.x,brokenIce(xz,.34*(.5-winterGrain),_OceanTime,(int)_TwoVessels));
                        float2 cells=floe(xz*.21+.057*sin(xz.yx*1.7)+.06*winterGrain);
                        half split=smoothstep(.02,.066,cells.x+.035*(winterGrain-.45));
                        half snow=_PelagicWeather.x*(1-hole)*lerp(split,.91,smoothstep(65,159,eyeDistance));
                        if(_BTS_Lead.z>0)snow*=smoothstep(_BTS_Lead.z-.32,_BTS_Lead.z+2.7,length(xz-_BTS_Lead.xy));
                        underside=lerp(underside,half3(.09,.26,.39)*(.52+.37*winterGrain+.26*cells.y)*_BTS_DiveLight,snow);
                        underside+=contacts.y*half3(.11,.19,.22)*_BTS_DiveLight*_PelagicWeather.x;
                    }
                    [branch] if(iceLip<3)
                    {
                        float2 cell=floe(xz*.37+.063*broad.xy);
                        half fissure=exp2(-cell.x*38);
                        half salt=.16+.27*broad.b+.13*fine.b+.26*cell.y;
                        half3 blue=lerp(half3(.012,.069,.124),half3(.13,.47,.53),salt);
                        underside=lerp(underside,blue*(.33+.67*_BTS_DiveLight)+half3(.19,.49,.56)*fissure,plate);
                        underside+=rime*half3(.18,.45,.51)*(.48+.52*chop.b);
                    }
                    // Attenuate the refracted light rather than the surface's
                    // coverage. Reducing alpha here exposed dry scenery through
                    // distant wave crests, particularly below the ice.
                    [branch] if(eyeDistance<16)
                    {
                        // The first metre above the wave occludes skylight at
                        // contact. Continue the shadow of posts and the pier
                        // across the underside without showing dry geometry.
                        float2 uv=input.screenPos.xy/max(input.screenPos.w,.0001);
                        float hitZ=LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
                        float gap=max(0,hitZ-input.viewDepth)*eyeDistance/max(.001,input.viewDepth);
                        half shade=(1-smoothstep(.06,1.84,gap))*(1-smoothstep(8,16,eyeDistance));
                        underside*=lerp(half3(1,1,1),half3(.33,.42,.49),shade);
                    }
                    transmission*=WaterTransmission(eyeDistance);
                    underside = lerp(WaterScatter(viewDir), underside, transmission);
                    return half4(underside,1);
                }

                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 0.0001);
                float sceneZ = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float thickness = max(0.0, sceneZ - input.viewDepth);
                // Vertical depth drives the shelf tint. The optical path controls
                // transmission so shallow water is clear without losing the horizon.
                float bottom=max(0,thickness*toEye.y/max(input.viewDepth,.001));
                half shallow = exp2(-bottom*.245-thickness*.066);
                // Depth against the submerged planks is not shallow seabed. Suppress
                // the rectangular turquoise silhouette while retaining contact foam.
                if (_FleetHull.x > 0 && thickness < 20)
                {
                    float3 hit = hull.xyz - mul((float3x3)_CockpitWorldToLocal, toEye) *
                        (thickness / max(input.viewDepth, .001));
                    half nearKeel = 1 - smoothstep(_FleetHull.x,_FleetHull.x+.48,abs(hit.x));
                    float lengthLimit = hit.z > 0 ? _FleetHull.y : _FleetHull.z;
                    nearKeel *= 1 - smoothstep(lengthLimit,lengthLimit+.62,abs(hit.z));
                    nearKeel *= smoothstep(-1.25,-1,hit.y);
                    shallow *= 1 - .95 * nearKeel;
                }
                // Submerged wreck ribs and island foundations are vertical surfaces.
                // Keep their contact foam without tinting the water in their outline.
                if (_PierRow.w > 0 && thickness < 20)
                {
                    float2 hit = xz - toEye.xz * (thickness / max(input.viewDepth,.001)) - _PierRow.xy;
                    float along = hit.y * sign(_PierRow.z);
                    if (along > 0 && along < abs(_PierRow.z) && abs(hit.x) < 34)
                    {
                        float across = abs(frac(along / _PierRow.w)-.5) * _PierRow.w;
                        shallow *= lerp(.045h,1.0h,smoothstep(12,15,across));
                    }
                }
                // Solid pilings cross the view ray behind the surface. Use
                // their real footprint for foam, never for the bank colour.
                float incidence=saturate(toEye.y/max(input.viewDepth,.01));
                half tidePool=1-smoothstep(.16,.88,incidence);
                half shoal=shallow;
                shallow=lerp(shallow,shallow*(.13+.79*smoothstep(.0,4.8,thickness)),tidePool);
                float beachRange=input.bank+.72*broad.x+1.14*currents.x;
                half localBeach=1-smoothstep(37,49,beachRange);
                half bankColor=.84*(1-smoothstep(25,43,beachRange));
                shallow=lerp(shallow,bankColor,localBeach*tidePool*.71);
                // A shallow sunlit apron surrounds the mine, while the two
                // exposed steel columns fall into deep, opaque water.
                float surf=99;
                half steel=0;
                if(_RigShore.z>.5)
                {
                    float2 q=xz-_RigShore.xy;
                    float2 c=q+float2(24,-5);
                    float l=length(c);
                    float theta=atan2(c.y,c.x+.0001);
                    float mine=l-(7.18+.18*sin(theta*3+1.1)+.10*cos(theta*7));
                    float reef=(length((q-float2(0,5.68))*float2(.51,1))-3.3);
                    float pile=length(float2(abs(q.x)-5,q.y+5))-.71;
                    surf=min(min(mine,reef),pile);
                    steel=1-smoothstep(.42,2.09,pile);
                    shallow=lerp(shallow,.74+.16*chop.b,1-smoothstep(-1.1,4.86,mine+.42*broad.x));
                    // Do not paint through the water column in the shape of
                    // the projected leg. The diver still sees the pumps.
                    float2 hit=q-toEye.xz*(thickness/max(.001,input.viewDepth));
                    float foot=length(float2(abs(hit.x)-5,abs(hit.y)-5));
                    steel=max(steel,(1-smoothstep(1.25,3.44,foot))*tidePool);
                    shallow*=1-.94*steel;
                }
                half ndv = saturate(dot(N, viewDir));
                half fresnel = 0.02h + 0.98h * pow(1.0h - ndv, 5.0h);
                // Use the moving water mass to place the colour, with a smaller lift
                // where several Gerstner components converge. Height alone cannot paint a row.
                half patchNoise = 0.72h * currents.x + 0.46h * currents.y;
                half patches = smoothstep(-0.37h, 0.48h, patchNoise);
                half lift = smoothstep(-0.27h, 0.39h, input.crest.x);
                half convergence = smoothstep(0.008h, 0.15h, input.crest.y);
                half glow = patches * (0.49h + 0.34h * lift + 0.17h * convergence);
                glow = lerp(0.33h, glow, broadFade);
                half scattering = (.034h + .21h * glow) * (.42h + .58h * ndv);
                half3 water = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate(shallow + scattering));
                half sunlight = saturate(dot(N, sun.direction)) * sun.shadowAttenuation;
                water *= 0.57h + sunlight * 0.72h;
                half backlight = saturate(dot(-viewDir.xz, sun.direction.xz));
                half rim = glow * (0.22h + 0.42h * lift * broadFade) * backlight * sun.shadowAttenuation;
                water += _ShallowColor.rgb * sun.color * rim;

                // Keep the reflection above the horizon even on the backs of steep ripples.
                half3 ray = reflect(-viewDir, N);
                ray.y = abs(ray.y);
                half roughness = saturate(1.0h - _SurfaceParams.y + 0.32h * smoothstep(24, 220, eyeDistance));
                half3 skyReflection = GlossyEnvironmentReflection(ray, roughness, 1.0h);
                half3 skyFloor = lerp(half3(0.28h, 0.47h, 0.62h), half3(0.06h, 0.25h, 0.48h), ray.y);
                skyReflection = max(skyReflection, skyFloor * 0.65h);
                half day = _BTS_SurfaceLight.x, dusk = _BTS_SurfaceLight.y, gale = _BTS_SurfaceLight.z;
                half cycle = _BTS_SurfaceLight.w;
                half illumination = lerp(1, (.14h+.86h*day)*(1-.46h*gale), cycle);
                if (cycle > .5h)
                {
                    // Soft reflection of the same moving cloud bank used by the sky.
                    float2 bankUV = float2(atan2(ray.x, ray.z+.00001)*.15915494+_OceanTime*.00052,
                                           asin(saturate(ray.y))*1.46423-.026);
                    half4 bank = SAMPLE_TEXTURE2D_LOD(_BTS_Banks,sampler_BTS_Banks,bankUV,4.5h);
                    half3 highSky = lerp(half3(.008,.026,.073),half3(.036,.28,.62),day);
                    highSky = lerp(highSky,half3(.21,.13,.31),dusk);
                    highSky *= 1-.66h*gale;
                    highSky=lerp(highSky,_BTS_SkyTint*half3(.52,.58,.65),_BTS_SnowCloud);
                    skyReflection = lerp(_BTS_SkyTint,highSky,saturate(ray.y*1.56h));
                    skyReflection += bank.a * (.12h+.42h*bank.r) * _BTS_SkyTint;
                    half polar = _BTS_NorthernReach*(1-day)*(1-dusk)*(1-gale)*(1-_BTS_SnowCloud);
                    if (polar > .001h)
                    {
                        float2 field = ray.xz/(.24+ray.y);
                        skyReflection += PolarCurtain(field,ray.y,_OceanTime,.5)*polar*(.88h-.65h*bank.a);
                    }
                    skyReflection *= .86h;
                    half crestLight = smoothstep(.26h,.72h,glow)*sunlight;
                    water *= lerp(half3(.72,1.09,1.29),half3(.76,1.36,1.21),crestLight)*illumination;
                    water += half3(.016,.16,.13)*crestLight*illumination;
                }
                float moonGlint=saturate(dot(ray,_BTS_MoonDirection));
                skyReflection+=half3(2.3,.13,.063)*_PelagicWeather.w*(pow(moonGlint,128)+.28*pow(moonGlint,16));
                half3 color = lerp(water, skyReflection, saturate((0.044h + fresnel * 0.69h) * _SurfaceParams.z));
                if(cycle>.5)
                {
                    half waterLight=day*(1-gale)*(1-dusk);
                    color*=lerp(1,lerp(half3(.51,.67,.987),half3(.86,1.09,.987),shallow),waterLight);
                    // Blue sky is darkest facing away from the sun. Narrow
                    // glints break the reflected horizon into short strokes.
                    half2 streakWave=.48h*slope+.64h*fine.xy+.17h*chop.xy;
                    half stripe=saturate(.44h+dot(streakWave,viewDir.xz));
                    half glimmer=smoothstep(.63h,.964h,stripe+.07h*fine.b);
                    half daylight=waterLight*(1-smoothstep(44,167,eyeDistance));
                    color*=lerp(1,.66h+.66h*stripe,daylight);
                    color+=daylight*glimmer*glimmer*half3(.155,.231,.271)*(.47+.53*fine.b);
                    color+=half3(.09,.18,.24)*waterLight*pow(saturate(ray.y*2.9),6)*fresnel;
                }
                half3 H = SafeNormalize(sun.direction + viewDir);
                half glint = pow(saturate(dot(N, H)), lerp(48.0h, 620.0h, _SurfaceParams.y));
                color += sun.color * (glint * sunlight * 1.7h * (1-.9h*_BTS_SnowCloud));
                if (gale > .01h && eyeDistance < 14)
                    color += half3(.42,.80,.82)*RainRing(xz,_OceanTime)*gale*illumination*
                        (1-smoothstep(5,14,eyeDistance));

                // Shore and hull contact remain independent of offshore whitecaps.
                half lace = fine.b * 0.44h + chop.b * 0.36h + broad.b * 0.20h;
                half edge = saturate(1 - thickness / max(_FoamParams.x, 0.01));
                half contact = edge * smoothstep(0.34h, 0.95h, edge + (lace - 0.5h) * 1.1h);
                // A plunging front forms only where the trains compress together.
                // Its trailing wash survives the peak, tears into streaks, then dissolves.
                half storm = _FoamParams.w;
                float2 foamXZ = warped - wind * (_OceanTime*.55) + broad.xy*.24;
                float2 front = Rotate(foamXZ, float2(wind.x,-wind.y)) / max(.1,_FoamSize);
                half3 cells = SAMPLE_TEXTURE2D(_BreakerFoam, sampler_BreakerFoam,
                    front*float2(1.12,.72)+.031*chop.xy).rgb;
                half grain = .51*cells.b + .29*lace + .20*cells.g;
                half face = saturate(.6 + 1.5*dot(input.normalWS.xz,wind));
                half start = lerp(.115,.23,storm);
                half tear = (grain-.5)*.31;
                half rise = smoothstep(_FoamParams.z*.47,_FoamParams.z*1.28+.01,input.crest.x);
                half lip = smoothstep(start-.045,start+.15,input.crest.y+tear) * rise;
                half froth = smoothstep(.34,.74,grain+.11*lip+.18*cells.r);
                half2 old = smoothstep(start-.055,start+.13,input.crest.zw+tear);
                half wash = max(old.x*.57,old.y*.29) * smoothstep(.34,.74,grain+.25*cells.r);
                half whitecap = (lip*(.5+.7*face)*(.08+.92*froth) + wash) *
                    _FoamParams.y * lerp(1.05,1.82,storm);
                whitecap *= .46 + .58*cells.g + .39*cells.r;
                float runup=.14+.07*sin(dot(xz,float2(1.24,.543))+_OceanTime*.87)+.08*cells.g;
                half wetEdge=(1-smoothstep(.028,runup,thickness*max(.32,incidence)))*shoal;
                half washEdge=wetEdge*(.24+.73*smoothstep(.26,.62,grain+.23*cells.r));
                half rimWash=(1-smoothstep(.02,.31+runup+.39*cells.b,abs(surf+.22*(lace-.5))));
                half whiteWater=rimWash*(.21+.79*smoothstep(.27,.64,grain+.14*cells.r));
                half foam = saturate(max(whiteWater,max(washEdge,max(contact, whitecap))));
                [branch] if (_DepartureWake.x > .001)
                {
                    // A pair of diverging bow fronts and an aerated screw wash.
                    float aft = 2.48 - hull.z;
                    float crest = abs(hull.x) - (.19 + .255*aft + .21*chop.x);
                    half wake = (1-smoothstep(.07,.58,abs(crest))) * smoothstep(.2,1.5,aft);
                    wake += .78 * (1-smoothstep(.24,1.1+.052*aft,abs(hull.x))) * smoothstep(4.8,6,aft);
                    wake *= 1-smoothstep(5,16,aft);
                    wake *= 1-smoothstep(_DepartureWake.y+3,_DepartureWake.y+5,aft);
                    foam = max(foam,saturate(wake*_DepartureWake.x*smoothstep(.2,.71,grain)));
                }
                foam *= 1 - smoothstep(27, 78 + 36 * _DetailParams.w, eyeDistance);
                color = lerp(color, streak.rgb*(.39+.61*sqrt(illumination)), streak.a);
                color = lerp(color, _FoamColor.rgb * sqrt(illumination), foam * _FoamColor.a);
                half3 haze = lerp(half3(0.38h, 0.61h, 0.72h), unity_FogColor.rgb, 0.28h);
                haze = lerp(haze,_BTS_SkyTint,cycle);
                color = lerp(color, haze, 0.68h * smoothstep(75, 720 - 515*gale, eyeDistance));
                half frost=0;
                [branch] if(_PelagicWeather.x>.001)
                {
                    float2 fracture=floe(xz*.21+.057*sin(xz.yx*1.7)+.06*grain);
                    float2 chip=floe(xz*1.49+.12*sin(xz.yx*4));
                    float fissure=fracture.x+.035*(grain-.45);
                    float scuff=exp2(-chip.x*33)*(1-smoothstep(17,68,eyeDistance));
                    float shelf=smoothstep(.02,.066,fissure);
                    float ragged=.44*(.5-grain)+.34*(.24-saturate(fracture.x))+.12*(.25-saturate(chip.x));
                    float edge=1-max(contacts.x,brokenIce(xz,ragged,_OceanTime,(int)_TwoVessels));
                    frost=_PelagicWeather.x*edge*lerp(shelf,.91,smoothstep(65,159,eyeDistance));
                    float crystal=saturate(.31+.39*grain+.24*fracture.y+.21*scuff+.28*exp2(-fissure*15));
                    float3 ice=lerp(float3(.125,.36,.47),float3(.93,1,1.07),crystal);
                    ice*=sqrt(illumination)*(.91+.19*cells.r);
                    // Displace slush from the entire thick plate, including its openings.
                    if(_BTS_Lead.z>0)frost*=smoothstep(_BTS_Lead.z-.32,_BTS_Lead.z+2.7,length(xz-_BTS_Lead.xy)+.87*sin(xz.x*1.44+xz.y*.37)+.74*sin(xz.y*1.51));
                    color=lerp(color,ice,frost);
                    color=lerp(color,_FoamColor.rgb*sqrt(illumination),.67*contacts.y*_PelagicWeather.x);
                }
                [branch] if (iceLip<2)
                {
                    float2 cell=floe(xz*.37+.063*broad.xy);
                    half fissure=exp2(-cell.x*38);
                    half crystal=saturate(.13+.34*cell.y+.34*grain-.35*fissure);
                    half3 cap=lerp(half3(.036,.21,.39),half3(.79,.95,1.08),crystal);
                    cap+=rime*(.21+.33*fine.b)+half3(.16,.18,.23)*smoothstep(.39,.79,grain)*smoothstep(.1,.88,cell.y);
                    color=lerp(color,cap*sqrt(illumination),plate);
                    frost=max(frost,plate);
                }
                // A short path of plankton backlit by the ascending shoal.
                // Break highlights along actual wave slopes and ice openings.
                [branch] if (_BTS_LanternWake.w>.001 && eyeDistance<58)
                {
                    float2 course=_BTS_LanternTail.xy-_BTS_LanternWake.xy;
                    float2 pos=xz-_BTS_LanternWake.xy;
                    float span=max(dot(course,course),.001);
                    float trail=saturate(dot(course,pos)/span);
                    float2 offset=pos-course*trail+.46*broad.xy+.21*chop.xy;
                    float radius=dot(offset,offset);
                    [branch] if (radius<13)
                    {
                        float flow=dot(course,pos)*rsqrt(span)+_BTS_LanternWake.z*.69;
                        half light=saturate(.51+.33*sin(flow*3.76+4*chop.x)+.23*sin(flow*7.91+5*fine.y));
                        half mote=smoothstep(.55,.83,grain+.24*light+.18*fine.b);
                        half energy=exp2(-radius*(.63+.74*trail))*(1-.51*trail);
                        half3 plankton=lerp(half3(.06,1.21,1.49),half3(.93,.39,1.64),.5+.48*sin(2.24*flow+broad.x));
                        color+=plankton*energy*(.13+.29*light+.83*mote*mote)*_BTS_LanternWake.w*
                            (1-frost)*(1-.72*foam)*(1-smoothstep(34,58,eyeDistance));
                    }
                }
                // The three surface reflections stay attached to their burners as
                // the floats turn. Stretch towards the eye and break on wavelets.
                [branch] if(_BTS_Regatta.w>0 && distance(xz,_BTS_Regatta.xy)<12 && eyeDistance<56)
                {
                    half glints=0;
                    [unroll] for(int k=0;k<3;k++)
                    {
                        float4 bulb=_BTS_RegattaLight[k];
                        float2 toEye=GetCameraPositionWS().xz-bulb.xy;
                        float2 along=toEye*rsqrt(max(.001,dot(toEye,toEye)));
                        float2 dp=xz-bulb.xy;
                        float reach=dot(dp,along);
                        float across=dot(dp,float2(-along.y,along.x))+.14*broad.x+.071*chop.y;
                        half wave=saturate(.49+.57*sin(reach*15+fine.x*6+k*2.0944+_OceanTime*2.3));
                        half fleck=exp2(-across*across*20-1.34*max(0,reach))*smoothstep(.02,.34,reach);
                        glints+=bulb.z*(.18*exp2(-dot(dp,dp)*3.9)+wave*fleck);
                    }
                    // At the turn, the outer two lights frame the figure made by
                    // the fin setting. Measure from the row itself, not world north.
                    float reveal=_BTS_RegattaLight[1].w;
                    [branch] if(reveal>0)
                    {
                        float2 axis=_BTS_RegattaLight[2].xy-_BTS_RegattaLight[0].xy;
                        float2 toMark=xz-_BTS_RegattaLight[1].xy;
                        axis*=rsqrt(max(.001,dot(axis,axis)));
                        float2 p=float2(dot(toMark,axis),dot(toMark,float2(-axis.y,axis.x)))-float2(0,1.64);
                        [branch] if(dot(p,p)<3.3)
                        {
                            p+=.051*broad.xy+.028*chop.xy;
                            float radius=length(p);
                            float2 v=abs(p);
                            float contourDistance;
                            if(_BTS_Regatta.z<1.5)
                                contourDistance=abs(max(radius-.97,.85-length(p-float2(.37,.13)))); // moon
                            else if(_BTS_Regatta.z<2.5)
                                contourDistance=min(abs(radius-1.13),abs(max(v.x,v.y)+2.45*min(v.x,v.y)-1.16)); // compass
                            else
                            {
                                float2 diag=abs(float2(p.x+p.y,p.x-p.y))*.707107;
                                float spoke=min(min(v.x,v.y),min(diag.x,diag.y));
                                contourDistance=min(abs(radius-.62),max(spoke,abs(radius-.97)-.17)); // sun
                            }
                            half glitter=saturate(.48+.51*chop.x+.27*fine.y+.26*sin(27*p.x+fine.r*2.3+_OceanTime*1.65));
                            glints+=reveal*glitter*(.62*exp2(-contourDistance*contourDistance*158)+.12*exp2(-contourDistance*contourDistance*21));
                        }
                    }
                    color+=half3(2.58,1.09,.19)*glints*(1-frost)*(1-.74*foam)*(1-smoothstep(38,56,eyeDistance));
                }
                // The reflection disagrees with the lantern. Break it up along the wave normals.
                [branch] if(_BTS_Phantom.w>0 && distance(xz,_BTS_Phantom.xy)<21)
                {
                    float2 reach=GetCameraPositionWS().xz-_BTS_Phantom.xy;
                    float2 along=reach/max(.01,length(reach));
                    float2 delta=xz-_BTS_Phantom.xy;
                    float advance=dot(delta,along);
                    float across=dot(delta,float2(-along.y,along.x))+.66*broad.r;
                    half ripple=saturate(.52+sin(advance*7+fine.r*6+_OceanTime*3)*.65);
                    half gleam=exp2(-across*across*1.16-.19*max(0,advance))*smoothstep(.56,2,advance);
                    color+=half3(3.06,1.77,.38)*ripple*gleam*(1-_BTS_Phantom.z)*_BTS_Phantom.w;
                }
                // The waves already carry the low, long-distance band of
                // clear haze above. Preserve the scene's outer fade here.
                if (_BTS_SurfaceVeil.x > 0)
                {
                    half farAir = saturate((eyeDistance - _BTS_SurfaceVeil.y) * _BTS_SurfaceVeil.z);
                    color = MarineHorizon(lerp(color, unity_FogColor.rgb, farAir), eyeDistance);
                }
                else color = MixFog(color, input.fogFactor);
                half clearShelf=saturate(shallow*1.18h)*(1.0h-.72h*_FoamParams.w);
                half alpha = lerp(1.0h, min(.29h,_SurfaceParams.x),clearShelf);
                color=lerp(color,color*half3(.68h,1.158h,1.094h),saturate(.72h*sunlight));
                alpha = lerp(alpha,1.0h,saturate(.88h*fresnel+foam+steel));
                alpha=max(alpha,frost);
                [branch] if (_RefractShelf>.5 && alpha<.998 && thickness>.026 && eyeDistance<74)
                {
                    // Reject foreground samples at hulls and pilings. The
                    // undisturbed ray still owns the contact foam and depth.
                    float2 slopeVS=mul((float3x3)UNITY_MATRIX_V,N-half3(0,1,0)).xy;
                    float2 offset=slopeVS*float2(.086,.153)*saturate(thickness*.31)
                        *(1-smoothstep(25,74,eyeDistance));
                    float2 bent=clamp(screenUV+offset,.001,.999);
                    float bentZ=LinearEyeDepth(SampleSceneDepth(bent),_ZBufferParams);
                    float coverage=smoothstep(.03,.26,bentZ-input.viewDepth);
                    coverage*=1-smoothstep(2,9,abs(bentZ-sceneZ));
                    half3 bed=SampleSceneColor(bent);
                    half3 through=bed*lerp(half3(1,.98,.91),half3(.27,.86,.97),saturate(.34*bottom));
                    half fraction=(1-alpha)*coverage;
                    color=(color*alpha+through*fraction)/max(.001,alpha+fraction);
                    alpha+=fraction;
                }
                return half4(color,alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
