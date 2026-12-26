Shader "BelowTheSurface/Tidal Garden"
{
    Properties
    {
        _Spill ("Habitat glow", Color) = (.49,.007,.11,1)
        _Magma ("Magma", Float) = 0
        _Footprint ("Ground shadows", 2D) = "black" {}
        _Timber ("Tidefin trim", 2D) = "white" {}
        _Planks ("Board direction", Float) = 0
        _Brush ("Carved brush marks", 2D) = "gray" {}
        _Atlas ("Tidal glaze", 2D) = "white" {}
        _Relief ("Sculpted relief", 2D) = "bump" {}
        _Sway ("Current", Float) = 0
        _Colony ("Colony", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../Shaders/WaterColumn.hlsl"
            #include "../../Shaders/Echo.hlsl"
            TEXTURE2D(_Footprint);
            SAMPLER(sampler_Footprint);
            TEXTURE2D(_Timber);
            SAMPLER(sampler_Timber);
            TEXTURE2D(_Brush);
            SAMPLER(sampler_Brush);
            TEXTURE2D(_Atlas);
            SAMPLER(sampler_Atlas);
            TEXTURE2D(_Relief);
            SAMPLER(sampler_Relief);
            CBUFFER_START(UnityPerMaterial)
                float _Colony, _Sway, _Magma, _Planks;
                float _FadeDistance, _LowDetail;
                float4 _Spill;
            CBUFFER_END
            float4 _BTS_Tide,_BTS_Eddy;
            float _BTS_DiveLight, _BTS_Underwater, _BTS_ViewerDepth;
            // Difference between the two nearest basalt cell distances gives
            // a branching network. Warp the sampling plane to erode the margins.
            float Fault(float2 q)
            {
                float2 f = frac(q);
                float2 nearest = 8;
                [unroll] for (int y = -1; y <= 1; ++y)
                [unroll] for (int x = -1; x <= 1; ++x)
                {
                    float2 offset = float2(x,y);
                    float3 hash = frac((floor(q)+offset).xyx * float3(.1031,.103,.0973));
                    hash += dot(hash,hash.yzx+33.33);
                    float2 centre = .17 + .66*frac((hash.xx+hash.yz)*hash.zy);
                    float2 delta = offset + centre - f;
                    float d = dot(delta,delta);
                    nearest = float2(min(nearest.x,d), min(nearest.y,max(nearest.x,d)));
                }
                return sqrt(nearest.y) - sqrt(nearest.x);
            }
            struct Input
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 tint : COLOR;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half4 tint : COLOR;
                half3 normal : TEXCOORD2;
                half4 tangent : TEXCOORD3;
                float3 rest : TEXCOORD4;
                float2 timber : TEXCOORD5;
            };
            Varyings Vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS);
                // Anchor the strokes to the surface before the current bends it.
                o.rest = o.world;
                float3 local = v.positionOS;
                o.timber = _Planks>0 ? float2(local.x,local.y+local.z*.18) : float2(local.y,local.x+.63*local.z);
                if (_Sway > .5)
                {
                    float h = saturate(v.positionOS.y);
                    float phase = _Time.y * 1.35 + dot(o.world.xz,float2(.45,.64));
                    float regional=saturate((1-distance(o.world,_BTS_Tide.xyz)*_BTS_Tide.w)*4);
                    o.world.xz+=h*h*regional*_BTS_Eddy.xy*(.21+.064*sin(phase));
                    o.world.xz += h*h * float2(.083*sin(phase),.041*cos(phase*1.35));
                }
                if (_FadeDistance > 0)
                {
                    // Reveal around the planted pivot. Low runs without antialiasing,
                    // so avoid a screen-door pattern across distant silhouettes.
                    float3 root = TransformObjectToWorld(float3(0,0,0));
                    float d = distance(_WorldSpaceCameraPos,root);
                    float reveal = 1-smoothstep(_FadeDistance*.84,_FadeDistance,d);
                    o.world = lerp(root,o.world,reveal);
                }
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.tangent = half4(TransformObjectToWorldDir(v.tangent.xyz),v.tangent.w * GetOddNegativeScale());
                o.clip = TransformWorldToHClip(o.world);
                o.uv = v.uv;
                o.tint = v.tint;
                return o;
            }
            float4 _PelagicWeather;
            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = i.world;
                float3 n = normalize(cross(ddy(p),ddx(p)));
                if (dot(n,_WorldSpaceCameraPos-p)<0) n = -n;
                float dist = distance(_WorldSpaceCameraPos,p);
                float3 eye = normalize(_WorldSpaceCameraPos-p);
                float deep = smoothstep(30,95,_BTS_ViewerDepth)*_BTS_Underwater;
                float nearby = 1-smoothstep(10,34,dist);
                // Keep sharp silhouettes at the shelf walls. Blend shared normals over the bed.
                float3 smoothN = i.normal * (dot(i.normal,n)<0 ? -1 : 1);
                float weight = _Colony > .5 ? .46 : .94*smoothstep(.18,.66,abs(n.y));
                n = normalize(n + (smoothN-n)*weight*deep);
                half relief = 0;
                float t = _Time.y;
                float2 q = p.xz + p.y*.24;
                float ripple = sin(6*q.x+1.7*sin(q.y*1.6)+.7*sin(q.x*.6));
                float mottling = sin(q.x*.86+sin(q.y*1.1))+sin(q.y*1.14+sin(q.x*.5));
                float pool = sin(q.x*1.75+sin(q.y*2+t*.7))+sin(q.y*2.2+sin(q.x*2-t*.5));
                float sun = saturate(1+p.y/55);
                float light = lerp(1,_BTS_DiveLight,_BTS_Underwater);
                float caustic = pow(saturate(1-abs(pool)*.72),5)*sun;
                half3 albedo = i.tint.rgb*(.85+.082*ripple+.028*sin(q.y*29+7*ripple)+.12*mottling);
                half glow = 0;
                half2 bed = 0;
                half ground = _Colony > .5 ? 1 : i.tint.a;
                if (_Colony > .5)
                {
                    // Softly clear close-up leaves from the camera without a transparent pass.
                    if (dist < .64)
                    {
                        float grain = frac(52.982 * frac(dot(i.clip.xy,float2(.06711,.005837))));
                        clip(smoothstep(.23,.64,dist)-grain);
                    }
                    half3 paint = SAMPLE_TEXTURE2D(_Atlas,sampler_Atlas,i.uv).rgb;
                    half3 carved = SAMPLE_TEXTURE2D(_Relief,sampler_Relief,i.uv).xyz * 2 - 1;
                    half3 bitangent = cross(i.normal,i.tangent.xyz) * i.tangent.w;
                    float3 mapped = i.tangent.xyz*carved.x + bitangent*carved.y + i.normal*carved.z;
                    n = normalize(n + .55*mapped);
                    // Broken, light-edged knife strokes follow horizontal bedding planes
                    // on stone, the hull planks on wrecks, and long veins on leaves.
                    float3 rest = i.rest;
                    float2 grain = float2(rest.x+.73*rest.z,rest.y+.115*rest.x-.13*rest.z);
                    grain.y += .045*sin(rest.x*2.8+rest.z*3);
                    float2 surface = lerp(grain,rest.xz+.21*rest.y,smoothstep(.59,.94,abs(n.y)));
                    float2 leaf = float2(rest.y,rest.x*.67+rest.z);
                    half3 pigment = SAMPLE_TEXTURE2D(_Brush,sampler_Brush,lerp(surface*.41,leaf*.86,_Sway)).rgb-.5;
                    float variation = sin(rest.x*.62 + rest.z*1.8 + rest.y*.32);
                    half3 base = lerp(i.tint.rgb,paint,.62);
                    if (abs(_Planks) > .5)
                    {
                        // The same atlas row layout used by Tidefin's oak and cedar trim.
                        // Mirror the strip lengthwise, keeping the samples inside its bevels.
                        float2 planks = i.timber * float2(.19,1.67);
                        float2 strip = abs(frac(planks)*2-1);
                        float row = _Planks>0 ? 1 : 0;
                        float2 uv = (float2(18,12+row*192)+float2(2012,168)*strip)/2048;
                        half3 oak = SAMPLE_TEXTURE2D(_Timber,sampler_Timber,uv).rgb;
                        float wood = smoothstep(.024,.092,i.tint.r-i.tint.b)*saturate(1.4-i.tint.a*2);
                        base = lerp(base,oak*(.51+.45*paint.r),wood*.87);
                    }
                    float dry = smoothstep(.035,.32,pigment.r+.29*pigment.g);
                    float groove = smoothstep(.02,.31,-pigment.r-.31*pigment.g);
                    float ledge = smoothstep(.04,.85,n.y);
                    float3 facing = normalize(_WorldSpaceCameraPos-p);
                    float rim = pow(saturate(1-dot(n,facing)),4);
                    relief = .46*dry-.49*groove+.32*pigment.b;
                    float patina = .94+.19*mottling+.44*pigment.g;
                    albedo = base * patina * half3(1+.15*variation,1-.08*variation,1-.15*variation);
                    albedo *= lerp(half3(.66,.77,.88),half3(1.28,1.16,1.08),ledge);
                    albedo *= (1-.58*groove+.31*dry+.32*pigment.b);
                    half3 shell = half3(1,.73,.37);
                    albedo += (dry*.18+rim*.10+max(0,pigment.b)*.19)*lerp(sqrt(base),shell,.52);
                    glow = smoothstep(.36,.94,i.tint.a)*(1.6+.32*sin(t*1.55+p.x*.85+p.z));
                    albedo *= lerp(half3(.85,.84,1.2),half3(1.18,1.08,.97),sun);
                }
                else
                {
                    half3 shale = lerp(half3(.045,.035,.105),half3(.055,.15,.16),sun);
                    shale *= .79+.22*sin(p.y*4+mottling)+.16*mottling;
                    bed = SAMPLE_TEXTURE2D(_Footprint,sampler_Footprint,frac(p.xz/24)).rg;
                    bed *= ground*(1-_LowDetail*smoothstep(10,21,dist));
                    // Two scales of the same seamless print break up the sediment.
                    float2 flow = float2(.86*q.x+.52*q.y,-.52*q.x+.86*q.y);
                    float wall = 1-smoothstep(.12,.62,abs(n.y));
                    float2 face = float2(.76*p.x+.85*p.z,p.y+.07*mottling);
                    flow = lerp(flow,face,wall);
                    half3 wash = SAMPLE_TEXTURE2D(_Brush,sampler_Brush,flow*.063).rgb-.5;
                    float2 fine = lerp(q,face,wall)*.224 + .17*wash.g + .026*sin(flow.yx*1.54);
                    half3 brush = SAMPLE_TEXTURE2D(_Brush,sampler_Brush,fine).rgb-.5;
                    float strata = flow.y*8.7 + sin(flow.x*2.14) + mottling + 4*wash.g;
                    float lip = smoothstep(.52,.98,sin(strata)) * smoothstep(-.18,.13,brush.g);
                    float carve = smoothstep(.61,.98,sin(strata-.94)) * smoothstep(-.2,.24,brush.g);
                    float grit = brush.b+.36*wash.b;
                    float stroke = brush.r+.46*wash.r;
                    relief = .25*(lip-carve)+.38*stroke+.24*grit+.34*brush.g;
                    float shelf = ground*smoothstep(.31,.91,n.y+.11*mottling);
                    float deposit = smoothstep(-.13,.24,.63*wash.g+brush.g+.08*mottling);
                    half3 sand = lerp(albedo*half3(.61,.78,.88),albedo*half3(1.21,1.07,.91),deposit);
                    shale *= .96+.37*brush.g+.33*wash.g;
                    // Layered, cool rock below the shelf. Keep the sand, contact
                    // shadows and luminous deposits on the inhabited side.
                    float seam = sin(p.y*2.7 + .9*mottling + 2*wash.g);
                    half3 rock = (.58*shale + .28*i.tint.rgb) * (.93 + .18*seam + .25*wash.g);
                    shale = lerp(rock,shale,ground);
                    albedo = lerp(shale,sand,shelf);
                    albedo *= 1+.83*stroke+.52*grit+.18*lip-.21*carve;
                    float fleck = smoothstep(.12,.37,grit) + smoothstep(.18,.42,stroke)*.62;
                    albedo += (.26*fleck+.028*lip)*lerp(half3(.13,.22,.28),half3(1,.76,.43),ground);
                    albedo *= 1-.44*smoothstep(.12,.43,-grit);
                    albedo = max(albedo,0);
                }
                // Derive a small surface gradient from the existing carved brush texture.
                // Derivatives are taken before divergent light and material branches.
                float3 dx = ddx(p), dy = ddy(p);
                float3 rx = cross(dy,n), ry = cross(n,dx);
                float det = dot(dx,rx);
                float3 slope = (rx*ddx(relief)+ry*ddy(relief))*sign(det)/max(abs(det),1e-7);
                n = normalize(n - slope * (deep*nearby*.034 / (1+.075*length(slope))));
                if (_PelagicWeather.x>.001)
                {
                    // Broken blue glaze in recesses, white rime on upward-facing ledges.
                    float2 frostUV = p.xz + p.y * float2(.37,.81);
                    float brush = sin(frostUV.x*2.4+sin(frostUV.y*4.3))*.12 + relief*.32;
                    float coat = saturate(.62+.37*n.y+brush);
                    float crust = smoothstep(.57,.76,coat);
                    half3 frozen = lerp(albedo*half3(.26,.68,1.04)+half3(.04,.18,.25),
                        half3(.64,.86,.99)*(.87+brush*.61)+albedo*.19,crust);
                    albedo=lerp(albedo,frozen,_PelagicWeather.x*(.39+.53*coat));
                }
                float diffuse = .35+.65*saturate(dot(n,normalize(float3(.42,.8,.35))));
                // Local material fill is independent of sunlight and sky shafts.
                float pigmentLight = _BTS_WaterColumn.w>.5 ? max(.018,_BTS_WaterColumn.x) : light;
                half3 lit = albedo * diffuse * (.42+sun*.88+caustic*.83) * pigmentLight;
                lit *= lerp(half3(.44,.81,1),half3(.94,1,1),sun);
                // Retain some pigment in shadow and keep the luminous tips saturated.
                float abyss = smoothstep(70,90,_BTS_ViewerDepth);
                lit += (1-_Colony)*abyss*albedo*.112*pigmentLight;
                lit += _Colony * abyss * pigmentLight * albedo * (.22+.16*saturate(n.y));
                half3 beam = DiveBeams(p,n);
                half edge = pow(1-saturate(dot(n,eye)),3);
                half form = .24+.76*saturate(dot(n,normalize(float3(-.62,.7,.35))));
                // Keep a cool, short-range bounce on nearby relief without lifting distant black.
                lit += deep*nearby*(1-light)*albedo*half3(.055,.104,.17)*(form+.38*edge);
                half3 reflected = albedo*beam*(1+deep*.35*relief);
                lit += reflected/(1+.48*deep*reflected);
                half3 luminous = (albedo+lerp(.055,.012,abyss))*glow*lerp(2.4,1.67,abyss);
                luminous *= lerp(1,.6+.45*form+.57*edge+.47*relief,deep) * lerp(.39,1,light);
                lit += luminous/(1+.32*deep*luminous);
                lit += half3(.54,.94,1)*caustic*.16*light;
                lit *= 1 - bed.r * half3(.96,.83,.69);
                // Light the sediment with the colony footprint, keeping grain and contact shadows.
                half3 scatter = (.18+2.55*sqrt(max(albedo,0)))*(.56+.68*form+.56*relief);
                half3 poolColor = lerp(_Spill.rgb, _Spill.rgb*scatter + .23*albedo,deep);
                lit += bed.g * (1-.65*bed.r) * poolColor*(.91+.09*sin(t+p.z));
                if (_Magma > 0 && ground > 0)
                {
                    // Darkening crust forms over a hotter, drifting current below the cracks.
                    float2 warp = float2(sin(q.y*1.19+mottling), cos(q.x*1.51+q.y*.79));
                    float2 faultUV = q*.23 + .062*warp + .009*sin(q*10+ripple);
                    float vein = Fault(faultUV);
                    float heat = saturate(.64 + .21*sin(q.y*2-t*1.28) + .24*mottling + .09*ripple);
                    float fissure = 1-smoothstep(.006,.018+heat*.111,vein);
                    lit *= .59+.32*vein;
                    lit += ground * _Magma * heat * (.83+.36*relief+.22*form) * (half3(.39,.023,.004)*exp2(-vein*4) +
                        fissure*half3(2.1,.22+.23*heat,.012));
                }
                float visibility = exp2(-pow(dist*max(.019,unity_FogParams.x*lerp(.78,1,deep)),2));
                if(_BTS_WaterColumn.w>.5)visibility=WaterTransmission(dist);
                visibility *= 1-_LowDetail*smoothstep(26,39,dist);
                float3 ray = normalize(p-_WorldSpaceCameraPos);
                half up = saturate(ray.y*.8+.5);
                half3 background = unity_FogColor.rgb * lerp(half3(.15,.13,.24),half3(1.65,1.95,1.8),up*up);
                background += half3(.035,.24,.32)*light*exp2(-.032*_BTS_ViewerDepth)*up*.19;
                half3 fog = lerp(half3(.015,.18,.23),background,_BTS_Underwater);
                half bloom=_BTS_Eddy.z*saturate((1-distance(p,_BTS_Tide.xyz)*_BTS_Tide.w)*4);
                lit+=half3(.04,.52,.43)*bloom*(.12+.44*saturate(_Sway+_Colony))*(.85+.15*sin(t*1.7+q.x)*cos(q.y*3));
                return half4(lerp(fog,lit,visibility)+ShelfEcho(p,n,eye),1);
            }
            ENDHLSL
        }
    }
}
