Shader "BelowTheSurface/TradeSky"
{
    Properties { _Banks ("Cumulus relief", 2D) = "black" {} }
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
            TEXTURE2D(_Banks); SAMPLER(sampler_Banks);
            float4 _SkyClock; // seconds, daylight, twilight, storm
            float3 _ToSun;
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
                sky += float3(.55,.8,1) * (.21*pow(m,85)+1.65*smoothstep(.99964,.99974,m))*(1-day);
                float2 plane = d.xz / (.24+h);
                float2 star = d.xz/(1+h)*176;
                float seed = Hash(floor(star));
                float sparkle = saturate(1-length(frac(star)-.5)*4);
                sky += step(.981,seed)*sparkle*(.62+.3*sin(t*1.8+seed*737))*(1-day)*(1-dusk)*(1-storm)*smoothstep(.04,.32,h);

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
                float3 shade = lerp(float3(.014,.026,.08),float3(.28,.51,.81),day);
                float3 crest = lerp(float3(.11,.21,.37),float3(1.045,1.02,.92),day);
                shade = lerp(shade,float3(.23,.135,.30),dusk);
                crest = lerp(crest,float3(1.38,.55,.24),dusk);
                shade = lerp(shade,float3(.013,.047,.072)*(.4+.6*day),storm);
                crest = lerp(crest,float3(.17,.39,.39)*(.38+.62*day),storm);
                float3 farColor = lerp(shade,crest,farBank.r*.76+.22);
                sky = lerp(sky,farColor,farBank.a*.70);
                float3 cloud = lerp(shade,crest,bank.r);
                cloud += bank.b*(.08+.55*pow(s,4))*sunlight*day*(1-storm);
                cloud = lerp(cloud,_Horizon,.21*(1-bank.g));
                sky = lerp(sky,cloud,bank.a);
                return half4(lerp(_Horizon,sky*(1-.52*storm),smoothstep(-.008,.075,d.y)),1);
            }
            ENDHLSL
        }
    }
}
