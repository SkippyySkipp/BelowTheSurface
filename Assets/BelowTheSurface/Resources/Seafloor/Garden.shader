Shader "BelowTheSurface/Tidal Garden"
{
    Properties
    {
        _Spill ("Habitat glow", Color) = (.49,.007,.11,1)
        _Magma ("Magma", Float) = 0
        _Footprint ("Ground shadows", 2D) = "black" {}
        _Timber ("Tidefin trim", 2D) = "white" {}
        _Planks ("Board direction", Float) = 0
        _SandNormal ("Rippled sand", 2D) = "gray" {}
        _Brush ("Carved brush marks", 2D) = "gray" {}
        _Atlas ("Tidal glaze", 2D) = "white" {}
        _Relief ("Sculpted relief", 2D) = "bump" {}
        _Sway ("Current", Float) = 0
        _Colony ("Colony", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../Shaders/WaterColumn.hlsl"
            #include "../../Shaders/Echo.hlsl"
            #include "../../Shaders/SoundingLight.hlsl"
            TEXTURE2D(_Footprint);
            SAMPLER(sampler_Footprint);
            TEXTURE2D(_Timber);
            SAMPLER(sampler_Timber);
            #include "../../Shaders/ShoreSand.hlsl"
            TEXTURE2D(_SandNormal);
            TEXTURE2D(_Atlas);
            SAMPLER(sampler_Atlas);
            TEXTURE2D(_Relief);
            SAMPLER(sampler_Relief);
            CBUFFER_START(UnityPerMaterial)
                float _Colony, _Sway, _Magma, _Planks;
                float _FadeDistance, _LowDetail;
                float4 _BTS_BellRoof, _BTS_WarmVent;
                float4 _Spill, _BTS_RockTint, _BTS_GannetCut, _BTS_MorrowCut, _Petrel, _BTS_Mangrove;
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
                float2 finish : TEXCOORD1;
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
                half foothold : TEXCOORD6;
            };
            Varyings Vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS);
                // Anchor the strokes to the surface before the current bends it.
                o.rest = o.world;
                float3 local = v.positionOS;
                o.foothold = 1-smoothstep(-.035,lerp(.39,.19,_Sway),local.y);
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
                // In the close crags and vaults UV1 carries (2, exposure)
                // on stone only. Retain the original timber projection on
                // wrecks. Other colonies have no mineral mask.
                if (_Colony>.5 && _Planks==0) o.timber=v.finish;
                if (_BTS_RockTint.a > .5)
                {
                    // Imported ledges have the same strata coordinates as the
                    // streamed bed. Red is baked cavity light on these meshes.
                    float occlusion = smoothstep(.34,1,v.tint.r);
                    o.tint = half4(_BTS_RockTint.rgb*(.68+.32*occlusion),0);
                    // The Soundings mesh has no leaf UVs. Carry its material
                    // and connected-piece variation through those channels.
                    if (_Petrel.w==2) o.uv=v.finish;
                    if (v.finish.x==6 || v.finish.x==8)
                    {
                        float3 frond = o.world-_Petrel.xyz;
                        float flow = smoothstep(-.35,2.4,frond.y)*smoothstep(3,4.64,-frond.z);
                        if (_Petrel.w==1)
                        {
                            // A single phase for the whole clump prevents
                            // stalks and their floats from pulling apart.
                            float phase=.71*_Time.y+frond.y+frond.z*1.23;
                            o.world.xz+=flow*float2(.137*sin(phase),.065*cos(phase*.89));
                            o.clip=TransformWorldToHClip(o.world);
                            o.uv=saturate((frac(4*v.uv)-.018)/.964);
                        }
                        o.tint = half4(lerp(half3(.016,.108,.082),half3(.061,.295,.176),
                            .57*v.finish.y+.43*occlusion),-1);
                    }
                }
                return o;
            }
            // All cameras see the same swaying fronds, advancing tile edges
            // and close leaf cutout in colour, normal and depth textures.
            void GardenCoverage(float2 pixel,float dist)
            {
                if (_Colony>.5 && dist<.64)
                {
                    float grain=frac(52.982*frac(dot(pixel,float2(.06711,.005837))));
                    clip(smoothstep(.23,.64,dist)-grain);
                }
            }
            struct GardenDepth
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            GardenDepth GardenProjection(Input input)
            {
                Varyings surface=Vert(input);
                GardenDepth o;
                UNITY_TRANSFER_INSTANCE_ID(input,o);
                o.clip=surface.clip;
                o.world=surface.world;
                o.normal=surface.normal;
                return o;
            }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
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
                bool rockShell = _Colony>.5 && _Planks==0 && i.timber.x>1.95;
                float weight = _Colony > .5 ? .46 : .94*smoothstep(.18,.66,abs(n.y));
                // Keep sculpted normals where shallow-water light used to
                // expose each triangle of a fine bank or imported rounded stone.
                float ledge = _Colony>.5 ? 0 : 1-saturate(i.tint.a);
                float bedWeight = _Colony>.5 ? deep : max(deep,.94);
                if (rockShell) ledge=.97;
                // The bed's shared vertex normals agree across tile edges.
                // Mixing a different face normal into each triangle before
                // selecting a projection made the sand split at every diagonal.
                float sediment = _Colony>.5 ? 0 : (_BTS_RockTint.a>1.5 ? 1 : saturate(i.tint.a));
                n = normalize(lerp(n,smoothN,max(sediment,max(weight*bedWeight,.84*ledge))));
                half relief = 0;
                float t = _Time.y;
                float2 q = p.xz + p.y*.24;
                float ripple = sin(6*q.x+1.7*sin(q.y*1.6)+.7*sin(q.x*.6));
                float mottling = sin(q.x*.86+sin(q.y*1.1))+sin(q.y*1.14+sin(q.x*.5));
                float pool = sin(q.x*1.75+sin(q.y*2+t*.7))+sin(q.y*2.2+sin(q.x*2-t*.5));
                float sun = saturate(1+p.y/55);
                float light = lerp(1,_BTS_DiveLight,_BTS_Underwater);
                float caustic = pow(saturate(1-abs(pool)*.72),5)*sun;
                if(i.tint.a<-.5 && _BTS_RockTint.w<.5)caustic=0;
                if(_BTS_Mangrove.y>.5)caustic*=1-smoothstep(-.91,-.03,p.y-_BTS_Mangrove.x);
                half3 albedo = i.tint.rgb*(.85+.082*ripple+.028*sin(q.y*29+7*ripple)+.12*mottling);
                half glow = 0;
                half2 bed = 0;
                half ground = _Colony > .5 ? 1 : saturate(i.tint.a);
                if (_Colony > .5)
                {
                    GardenCoverage(i.clip.xy,dist);
                    half3 paint = SAMPLE_TEXTURE2D(_Atlas,sampler_Atlas,i.uv).rgb;
                    half3 carved = SAMPLE_TEXTURE2D(_Relief,sampler_Relief,i.uv).xyz * 2 - 1;
                    half3 bitangent = cross(i.normal,i.tangent.xyz) * i.tangent.w;
                    float3 mapped = i.tangent.xyz*carved.x + bitangent*carved.y + i.normal*carved.z;
                    bool detail=rockShell && i.timber.x>2.5;
                    if (!detail) n = normalize(n + .55*mapped);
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
                    if (rockShell)
                    {
                        // Anchor the cut on the same inclined beds as the reef.
                        // Dust settles on flat stone, with cool pockets and
                        // olive growth wherever two eroded shelves meet.
                        half exposure=saturate(i.timber.y);
                        half pocket=1-exposure;
                        float dip=rest.y*1.71+dot(rest.xz,float2(.26,.13))+
                            .13*mottling+.24*pigment.g;
                        float edge=abs(frac(dip)-.5);
                        float width=clamp(fwidth(dip),.008,.22);
                        half close=1-smoothstep(6,14,dist);
                        half strata=close*(1-smoothstep(.054,.21,width))*
                            smoothstep(-.24,.14,pigment.r+.41*pigment.b+.071*mottling);
                        half crack=strata*(1-smoothstep(.013,.039+width,edge));
                        half crest=strata*(1-smoothstep(.009,.024+width,abs(edge-.062)));
                        half film=ledge*smoothstep(.03,.34,pigment.g+.18*mottling+.31*pocket);
                        half damp=saturate(.5+.31*sin(dip*2.41)+.23*variation+.37*groove);
                        if (detail) albedo=i.tint.rgb*(.94+.32*pigment.g+.21*ledge);
                        half3 mineral=albedo*lerp(half3(1.07,1,.86),half3(.58,.75,.83),damp);
                        mineral=lerp(mineral,mineral*half3(.44,.88,.52),.76*film);
                        albedo=lerp(albedo,mineral,.57+.35*close)*(.95-.48*crack+.19*crest-.44*pocket);
                        // Stain the buried edge where the sand rolls onto
                        // the rock. The little flared cups have their own UVs.
                        half dust=smoothstep(.22,.95,i.foothold+.13*mottling+.25*pigment.b);
                        albedo=lerp(albedo,half3(.31,.284,.18)*(.91+.14*mottling+pigment.g),.41*dust);
                        if (i.timber.x>3.5)
                        {
                            half flute=.5+.5*cos(56.55*i.uv.x);
                            half lip=smoothstep(.4,.61,i.uv.y)*(1-smoothstep(.66,.92,i.uv.y));
                            albedo=i.tint.rgb*(.6+.57*lip+.11*flute+.19*pigment.r);
                            relief+=.14*flute+.28*lip;
                        }
                        else relief+=.26*crest-.33*crack+.14*pigment.g;
                        caustic*=.36+.64*exposure;
                    }
                    glow = smoothstep(.36,.94,i.tint.a)*(1.6+.32*sin(t*1.55+p.x*.85+p.z));
                    albedo *= lerp(half3(.85,.84,1.2),half3(1.18,1.08,.97),sun);
                    // A broken, cool seam at the planted base joins the object
                    // to the contact shadow in the underlying sediment.
                    half rootShade=saturate(i.foothold*(1+.16*mottling+.35*pigment.r));
                    albedo*=lerp(half3(1,1,1),half3(.53,.64,.71),rootShade);
                    caustic*=1-.57*rootShade;
                }
                else
                {
                    half3 shale = lerp(half3(.045,.035,.105),half3(.055,.15,.16),sun);
                    shale *= .79+.22*sin(p.y*4+mottling)+.16*mottling;
                    float2 footprintUV=p.xz/24;
                    bed = SAMPLE_TEXTURE2D_GRAD(_Footprint,sampler_Footprint,frac(footprintUV),
                        ddx(footprintUV),ddy(footprintUV)).rg;
                    bed *= ground*(1-_LowDetail*smoothstep(10,21,dist));
                    // Two scales of the same seamless print break up the sediment.
                    float2 flow = float2(.86*q.x+.52*q.y,-.52*q.x+.86*q.y);
                    float wall = 1-smoothstep(.16,.79,abs(n.y));
                    float2 face = float2(.76*p.x+.85*p.z,p.y+.07*mottling);
                    // Interpolate pigments, never metre coordinates. Blending
                    // two projections' UVs stretches a single stroke across a
                    // rounded rock and shimmers kilometres from the origin.
                    half3 wash = SAMPLE_TEXTURE2D(_Brush,sampler_Brush,flow*.063).rgb-.5;
                    float2 fine = q*.224 + .17*wash.g + .026*sin(flow.yx*1.54);
                    half3 brush = SAMPLE_TEXTURE2D(_Brush,sampler_Brush,fine).rgb-.5;
                    float strata = flow.y*8.7 + sin(flow.x*2.14);
                    if (wall>.001)
                    {
                        // Project independently onto the two vertical planes.
                        // A single diagonal projection collapsed to a stripe
                        // on banks parallel to its axis.
                        float2 u=float2(p.x,face.y),v=float2(-p.z,face.y);
                        half3 alongX=SAMPLE_TEXTURE2D(_Brush,sampler_Brush,u*.063).rgb-.5;
                        half3 alongZ=SAMPLE_TEXTURE2D(_Brush,sampler_Brush,v*.063).rgb-.5;
                        float2 px=u*.224+.17*alongX.g+.026*sin(u.yx*1.54);
                        float2 pz=v*.224+.17*alongZ.g+.026*sin(v.yx*1.54);
                        float blend=n.x*n.x/max(.001,dot(n.xz,n.xz));
                        wash=lerp(wash,lerp(alongX,alongZ,blend),wall);
                        brush=lerp(brush,lerp(SAMPLE_TEXTURE2D(_Brush,sampler_Brush,px).rgb,
                            SAMPLE_TEXTURE2D(_Brush,sampler_Brush,pz).rgb,blend)-.5,wall);
                    }
                    strata += mottling + 4*wash.g;
                    float band = face.y*8.7+sin(face.x*2.14)+mottling+4*wash.g;
                    float lip = smoothstep(.52,.98,lerp(sin(strata),sin(band),wall)) * smoothstep(-.18,.13,brush.g);
                    float carve = smoothstep(.61,.98,lerp(sin(strata-.94),sin(band-.94),wall)) * smoothstep(-.2,.24,brush.g);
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
                    // Bedform crests on the sandy side of the tideline. The
                    // derivative filter fades fine grooves before they shimmer.
                    float crossSea=dot(p.xz,float2(.43,.902));
                    float longSea=dot(p.xz,float2(.902,-.43));
                    float dune=14.6*crossSea+1.45*sin(longSea*1.46+.7*sin(crossSea))+
                               .43*sin(longSea*3.3+crossSea*1.4)+1.8*wash.g;
                    float coastal=shelf*(1-smoothstep(14,44,-p.y));
                    float rippled=coastal*(1-smoothstep(.65,2.65,fwidth(dune)));
                    float crest=sin(dune)+.28*sin(2*dune-.45);
                    sand=lerp(sand,half3(.86,.649,.374)*(.95+.15*deposit+.08*mottling),coastal*.70);
                    sand*=1+(.165*crest+.037*sin(dune*2.9))*rippled;
                    float lace=sin(.39*dune+t*.62+1.7*sin(.91*longSea+t*.6))+.61*sin(4.19*longSea+.31*dune-t*.45);
                    float filament=exp2(-23*lace*lace);
                    sand*=lerp(1,half3(.86,.757,.67)*(.81+.43*filament+.17*sin(.64*dune)),rippled);
                    n=normalize(n-float3(.43,0,.902)*rippled*.16*(cos(dune)+.56*cos(2*dune-.45)));
                    albedo = lerp(shale,sand,shelf);
                    albedo *= 1+.83*stroke+.52*grit+.18*lip-.21*carve;
                    float fleck = smoothstep(.12,.37,grit) + smoothstep(.18,.42,stroke)*.62;
                    albedo += (.26*fleck+.028*lip)*lerp(half3(.13,.22,.28),half3(1,.76,.43),ground);
                    albedo *= 1-.44*smoothstep(.12,.43,-grit);
                    albedo = max(albedo,0);
                    if (ledge>.001)
                    {
                        // Layers follow the same inclined plane through the
                        // boulders, the rock eyebrow and the eroded banks.
                        float dip = p.y*1.71 + dot(p.xz,float2(.26,.13)) + .13*mottling + .24*wash.g;
                        // In the splash zone the exposed runs are short, with
                        // irregular shoulders and mineral stains on the joints.
                        bool cove=_BTS_RockTint.a>1.5;
                        if(cove)
                        {
                            float stain=brush.g+.46*wash.r+.18*mottling;
                            dip+=.41*sin(.87*p.z+.69*p.x+.43*p.y)+.52*wash.b+.19*sin(1.7*p.y+stain*5);
                            float erosion=smoothstep(-.28,.38,stain+.147*sin(4.1*p.y+2.7*p.x));
                            half3 slate=lerp(half3(.33,.51,.62),half3(.86,.93,.95),erosion);
                            half3 growth=half3(.267,.63,.49);
                            albedo*=lerp(slate,growth,smoothstep(.065,.62,stain-grit*.4)*saturate(.24+n.y));
                            relief+=.147*(erosion+grit);
                        }
                        float seamEdge = abs(frac(dip)-.5);
                        float footprint=clamp(fwidth(dip),.013,.23);
                        float clear = (1-smoothstep(.082,.26,footprint))*smoothstep(-.13,.17,grit+wash.g+.061*mottling);
                        if(cove)clear*=.56*smoothstep(-.18,.19,stroke+.33*wash.r+.093*mottling);
                        half pocket = clear*(1-smoothstep(.017,.055+footprint,seamEdge));
                        half rim = clear*(1-smoothstep(.008,.029+footprint,abs(seamEdge-.066)));
                        half kelp = smoothstep(.05,.51,wash.r+.61*brush.g+.061*mottling)
                                  * smoothstep(.02,.84,n.y)*(.45+.53*sun);
                        half3 mineral = lerp(albedo*half3(.65,.78,.88),albedo*half3(1.16,1.07,.93),
                            smoothstep(-.77,.75,sin(dip*1.28+wash.r)));
                        float strataTone=sin(dip*2.24+sin(.66*p.x+.38*p.z)+1.39*brush.g);
                        half film=smoothstep(.05,.42,wash.r+.24*mottling-.26*grit)*smoothstep(.13,.79,n.y);
                        mineral = lerp(mineral,mineral*half3(.39,.82,.53),saturate(kelp+.73*film));
                        albedo = lerp(albedo,mineral*(.95-.53*pocket+.16*rim+.105*strataTone),ledge);
                        relief += (.29*rim-.56*pocket+.14*strataTone)*ledge;
                    }
                    if (_Petrel.w==2 && _BTS_RockTint.w>.5)
                    {
                        float3 vent=p-_Petrel.xyz;
                        half ledges=1-step(.4,abs(i.uv.x-5));
                        half gills=1-step(.4,abs(i.uv.x-14));
                        float growth=vent.y*45-vent.x*5.4+vent.z*4+2.8*wash.r+
                                     1.6*sin(dot(vent.xz,float2(16.9,9.7)))+4.3*stroke;
                        half fineLine=nearby*(1-smoothstep(.41,1.67,fwidth(growth)));
                        half rim=fineLine*smoothstep(.28,.97,sin(growth))*
                                 smoothstep(-.13,.27,stroke+.35*grit+.23*n.y);
                        half oxide=smoothstep(.26,1.75,vent.y+.24*wash.g+
                                   .37*stroke+.16*n.y);
                        half3 copper=albedo*half3(1.68,.87,.45)+half3(.082,.043,.009);
                        half3 crust=albedo*half3(1.55,1.39,1.03)+half3(.15,.117,.086);
                        half3 mineral=lerp(albedo*half3(.68,.83,.92),copper,oxide);
                        albedo=lerp(mineral,crust,saturate(.56*rim+.62*ledges+.24*oxide*n.y));
                        albedo*=1+.118*rim-.17*nearby*smoothstep(.32,.91,-sin(growth));
                        half3 frill=lerp(half3(.41,.038,.019),half3(.91,.227,.061),i.uv.y);
                        albedo=lerp(albedo,frill*(.92+.44*brush.g),gills);
                        relief+=nearby*(.17*rim+.074*fineLine*sin(growth)+.14*grit);
                    }
                    if (i.tint.a<-.5)
                    {
                        bool bark=i.tint.r>i.tint.g;
                        float crease=sin(dot(p.xz,float2(39,24))+.88*sin(p.y*4.25)+wash.g*6);
                        float vein=sin(p.y*16.2+sin(p.x*18)+brush.r*7);
                        float detail=bark?crease:vein;
                        albedo = i.tint.rgb*(.89+.51*brush.g+.14*mottling+.105*detail);
                        relief+=.13*detail;
                        if (_Petrel.w==1 && _BTS_RockTint.w>.5)
                        {
                            // The first coordinate follows the blade. The
                            // second wraps a closed, cupped cross section.
                            float blade=abs(cos(i.uv.y*6.283185));
                            half rim=smoothstep(.74,.98,blade);
                            half midrib=1-smoothstep(.03,.19,blade);
                            half root=smoothstep(.05,1.95,p.y-_Petrel.y);
                            float veinWave=sin(119*i.uv.x-4.3*blade+.54*brush.g);
                            half filaments=smoothstep(.51,1,veinWave)*(1-rim)*nearby;
                            half3 stem=half3(.43,.72,.69);
                            half3 tip=half3(1.46,1.16,.74);
                            albedo*=lerp(stem,tip,root);
                            albedo*=1+.23*midrib+.16*rim+.088*filaments;
                            albedo+=root*half3(.035,.058,.018)*(.63*midrib+rim);
                            relief+=.19*midrib+.12*filaments-.09*rim;
                        }
                    }
                }
                if (_BTS_Mangrove.y>.5)
                {
                    float h=p.y-_BTS_Mangrove.x+.04*mottling+.035*ripple;
                    float wet=1-smoothstep(.08,.24,h);
                    half moss=smoothstep(.3,1.35,mottling+.43*ripple)*smoothstep(-.09,.39,h);
                    if(i.tint.a>=0)albedo=lerp(albedo,albedo*half3(.46,.81,.39),moss);
                    albedo*=lerp(half3(1,1,1),half3(.41,.54,.58),wet);
                }
                // Derive a small surface gradient from the existing carved brush texture.
                // Derivatives are taken before divergent light and material branches.
                float3 dx = ddx(p), dy = ddy(p);
                float3 rx = cross(dy,n), ry = cross(n,dx);
                float det = dot(dx,rx);
                float3 slope = (rx*ddx(relief)+ry*ddy(relief))*sign(det)/max(abs(det),1e-7);
                n = normalize(n - slope * (max(deep,ledge*.83)*nearby*.034 / (1+.075*length(slope))));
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
                // Sun streaks fade beneath the two mine arms and the karst
                // passage. The diver's own beam still illuminates the interior.
                float shelter = 0;
                if (_BTS_GannetCut.w>.5)
                {
                    float3 c = p-_BTS_GannetCut.xyz;
                    float run = min(max(abs(c.x)-2.28,abs(c.z+5.18)-7.4),
                                    max(abs(c.z)-2.28,abs(c.x-.53)-13.12));
                    shelter = (1-smoothstep(-.66,.96,run))*(1-smoothstep(3.52,4.41,c.y));
                }
                if (_BTS_MorrowCut.w>.5)
                {
                    float3 c = abs(p-_BTS_MorrowCut.xyz);
                    float recess = 1-smoothstep(-.94,.77,max(c.x-2.21,c.z-5.08));
                    shelter = max(shelter,recess*(1-smoothstep(3.13,4.33,c.y)));
                }
                half3 localBounce=0;
                if (_BTS_BellRoof.w>.5)
                {
                    float3 c=p-_BTS_BellRoof.xyz;
                    float rim=dot(c.xz,c.xz);
                    float cover=(1-smoothstep(11,23,rim))*(1-smoothstep(2.93,4.44,c.y));
                    // Eroded pockets on either side of the lantern collect
                    // darker sand, linking the scattered toe stones to the bed.
                    float2 lip=float2((abs(c.x)-2.57)*.74,c.z+4.42);
                    float roots=(1-smoothstep(.06,1.61,dot(lip,lip)+.104*mottling))*
                        (1-smoothstep(.035,.43,c.y))*smoothstep(1.21,1.82,abs(c.x));
                    shelter=max(shelter,max(.73*cover,.52*roots));
                    float3 wick=float3(-.97,1.89,-3.63)-c;
                    float lamp=dot(wick,wick);
                    localBounce=half3(1,.52,.16)*(1-smoothstep(3,12,lamp))*
                        (.46+.73*saturate(dot(n,wick)*rsqrt(lamp+.016)))/(1+.83*lamp);
                }
                if (_BTS_WarmVent.w>.5)
                {
                    float3 c=p-_BTS_WarmVent.xyz;
                    float along=dot(c.xz,c.xz);
                    float foot=(1-smoothstep(.47,3.31,along+.19*mottling))*(1-smoothstep(.07,.73,c.y));
                    shelter=max(shelter,.62*foot);
                    float glowDistance=along+(c.y-1.86)*(c.y-1.86);
                    localBounce+=half3(1,.47,.08)*(1-smoothstep(.1,4.5,glowDistance))*
                        (.74+.38*saturate(n.y))/(1+2.74*glowDistance);
                }
                caustic *= 1-shelter;
                half3 lit = albedo * diffuse * (.42+sun*.88+caustic*.83) * pigmentLight;
                lit *= lerp(half3(1,1,1),half3(.22,.33,.41),shelter);
                lit+=albedo*localBounce;
                if (_BTS_RockTint.a>.5 && (_Petrel.w==8 || _Petrel.w==9))
                {
                    float3 lamp = p-_Petrel.xyz;
                    half3 spill = _Petrel.w==9 ? half3(.14,.87,1) : half3(1,.48,.13);
                    lit += albedo * spill * 1.52 / (1+dot(lamp,lamp)*2.18);
                }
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
                // Keep the pressure tier independent of the charted habitat.
                // The cool jelly basin and the warmer vent bed cross old bands.
                float hot=ground*_Magma;
                if(_BTS_DiveMark.w>.5)
                {
                    float2 delta=p.xz-_BTS_DiveMark.xz;
                    float proximity=1-smoothstep(23,48,length(delta));
                    float fault=smoothstep(1.85,3.36,abs(delta.x+sin(.78*delta.y)));
                    hot=lerp(hot,abs(_BTS_DiveMark.w-6)<.5?.69*fault:0,proximity);
                    if(_BTS_DiveMark.w>6.5)
                    {
                        float silt=.043+.012*mottling+.081*albedo.b+.017*relief;
                        lit=lerp(lit,half3(.34,.66,.87)*silt,ground*.88*proximity);
                    }
                    if(abs(_BTS_DiveMark.w-5)<.5)
                        lit=lerp(lit,(.034+.27*albedo.b+.011*mottling)*half3(.29,.62,.84),.81*proximity);
                }
                if (hot > 0)
                {
                    // Darkening crust forms over a hotter, drifting current below the cracks.
                    float2 warp = float2(sin(q.y*1.19+mottling), cos(q.x*1.51+q.y*.79));
                    float2 faultUV = q*.23 + .062*warp + .009*sin(q*10+ripple);
                    float vein = Fault(faultUV);
                    float heat = saturate(.64 + .21*sin(q.y*2-t*1.28) + .24*mottling + .09*ripple);
                    float fissure = 1-smoothstep(.006,.018+heat*.111,vein);
                    lit *= .59+.32*vein;
                    lit += hot * heat * (.83+.36*relief+.22*form) * (half3(.39,.023,.004)*exp2(-vein*4) +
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
                if(_BTS_DiveMark.w>.5)lit+=LandingLight(p,n)*(.13+.79*albedo)*max(.12,.59+.33*relief+.16*mottling);
                half3 result=lerp(fog,lit,visibility);
                if(_Colony<.5 && _BTS_RockTint.a<.5 && i.uv.x>0)
                {
                    half2 grain=SAMPLE_TEXTURE2D(_SandNormal,sampler_Brush,p.xz/2.4).rg;
                    half3 beach=ShoreSand(p,normalize(i.normal),grain);
                    beach*=1-bed.r*half3(.85,.74,.63);
                    result=lerp(result,beach,smoothstep(0,1,i.uv.x));
                }
                return half4(result+ShelfEcho(p,n,eye),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GardenProjection
            #pragma fragment BedDepth
            #pragma multi_compile_instancing
            half BedDepth(GardenDepth i) : SV_Target
            {
                GardenCoverage(i.clip.xy,distance(i.world,_WorldSpaceCameraPos));
                return i.clip.z;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GardenProjection
            #pragma fragment BedNormals
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
            void BedNormals(GardenDepth i,out half4 normal:SV_Target0
                #ifdef _WRITE_RENDERING_LAYERS
                ,out uint layers:SV_Target1
                #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(i);
                GardenCoverage(i.clip.xy,distance(i.world,_WorldSpaceCameraPos));
                normal=half4(PackNormalWSToTexture(normalize(i.normal)),0);
                #ifdef _WRITE_RENDERING_LAYERS
                layers=EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }
    }
}
