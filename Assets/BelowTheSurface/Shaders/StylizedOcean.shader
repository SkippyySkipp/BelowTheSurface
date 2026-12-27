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

            TEXTURE2D(_RippleSlopes);
            SAMPLER(sampler_RippleSlopes);
            TEXTURE2D(_BreakerFoam);
            SAMPLER(sampler_BreakerFoam);
            float2 _DepartureWake; // speed weight and travelled metres, zero outside the film
            float4 _BTS_SurfaceLight; // day, dusk, storm, cycle active
            float3 _BTS_SkyTint;
            float _BTS_SnowCloud;
            float4 _PelagicWeather, _IceHulls[6], _IceTiming;
            TEXTURE2D(_IceCrossings);

            float brokenIce(float2 p, float ragged, float clock, int last)
            {
                float openWater=0;
                int cell=(int)floor(p.y*_IceTiming.x);
                int column=cell & (int)_IceTiming.y;
                [loop] for(int lane=0;lane<=last;lane++)
                {
                    float4 hull=_IceHulls[lane];
                    if(hull.y<=0 || p.y>hull.w+.44)continue;
                    // The bow splits the ice at the waterline. An anchored
                    // boat displaces just its own outline, never a full lane.
                    float bowDistance=hull.w-p.y;
                    float sternDistance=p.y-hull.z;
                    float taper=saturate(bowDistance/max(.1,(hull.w-hull.z)*.39));
                    float extent=(hull.y+.92)*sqrt(taper*(2-taper));
                    float side=extent-abs(p.x-hull.x);
                    float margin=min(side,min(bowDistance+.04,sternDistance+.54));
                    float cut=smoothstep(-.38,.31,margin+ragged);
                    openWater=max(openWater,cut);

                    if(sternDistance>.5 || sternDistance< -_IceTiming.w)continue;
                    float4 mark=LOAD_TEXTURE2D(_IceCrossings,int2(column,lane));
                    if(mark.y<=0 || mark.z!=cell)continue;
                    float age=(clock-mark.w)*_IceTiming.z;
                    if(age<0 || age>=1)continue;
                    // The margins crust first, then smaller islands meet
                    // across the middle. Water remains clear by the stern.
                    float healed=smoothstep(.09,1,age);
                    float width=(mark.y+.92)*(1-.83*healed);
                    float iceEdge=width-abs(p.x-mark.x)+ragged*(1+healed);
                    float opening=smoothstep(-.38,.31,iceEdge)*(1-healed*healed);
                    openWater=max(openWater,opening);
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
            half4 _BTS_WaterTint;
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
                else if (hull.w > .5 && hull.z > -2.62 && hull.z < 2.74 && hull.y > -.42 && hull.y < 2.8)
                {
                    float beam = .83 - .09 * max(0, -hull.z - 1.2)
                        - .26 * max(0, hull.z - 1.06) - .41 * max(0, hull.z - 2.08);
                    clip(abs(hull.x) - beam);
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
                half3 N = normalize(input.normalWS + half3(slope.x, 0, slope.y) * _DetailParams.x * (1+.36*_FoamParams.w));
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));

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
                    underside = lerp(unity_FogColor.rgb, underside, transmission);
                    // Fade distant surface fragments into the underwater light gradient.
                    half visibility = 0.96h * exp2(-eyeDistance * 0.042);
                    return half4(underside, visibility);
                }

                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 0.0001);
                float sceneZ = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float thickness = max(0.0, sceneZ - input.viewDepth);
                half shallow = exp2(-thickness * 0.32);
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
                half scattering = (0.065h + 0.48h * glow) * (0.56h + 0.44h * ndv);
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
                half3 color = lerp(water, skyReflection, saturate((0.055h + fresnel * 0.86h) * _SurfaceParams.z));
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
                half foam = saturate(max(contact, whitecap));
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
                    float edge=1-brokenIce(xz,ragged,_OceanTime,(int)_TwoVessels);
                    frost=_PelagicWeather.x*edge*lerp(shelf,.91,smoothstep(65,159,eyeDistance));
                    float crystal=saturate(.31+.39*grain+.24*fracture.y+.21*scuff+.28*exp2(-fissure*15));
                    float3 ice=lerp(float3(.125,.36,.47),float3(.93,1,1.07),crystal);
                    ice*=sqrt(illumination)*(.91+.19*cells.r);
                    color=lerp(color,ice,frost);
                }
                color = MixFog(color, input.fogFactor);
                color=lerp(color,haze,1-exp2(-eyeDistance*eyeDistance*.00145*_PelagicWeather.z*_PelagicWeather.z));
                half alpha = lerp(_SurfaceParams.x, 1.0h, saturate(0.90h * (1 - shallow) + fresnel + foam));
                return half4(color, max(alpha,frost));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
