Shader "BelowTheSurface/Marine Lacquer"
{
    Properties
    {
        [MainTexture] _BaseMap ("Carved timber and paint atlas", 2D) = "white" {}
        [Normal] _BumpMap ("Surface relief", 2D) = "bump" {}
        _BumpScale ("Relief", Range(0,1)) = 0.8
        _BaseColor ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _Fleet ("Fleet surface", Float) = 0
        _Paint ("Enamel", Color) = (.12,.56,.56,1)
        _Brightwork ("Brightwork", Color) = (1,.69,.32,1)
        [HDR] _Signal ("Lens colour", Color) = (.12,.94,1,1)
        _Power ("Deck lamps", Float) = 1
        [HideInInspector] _PassageHaze ("Distant shipping", Float) = 0
        _Astral ("Astral finish", Float) = 0
        [HideInInspector] _Reactor ("Orbital core", Vector) = (0,0,0,0)
        [HideInInspector] _Dynamo ("Dynamo face and load", Vector) = (0,0,0,0)
        [HideInInspector] _Inlay ("Pigment and relief", 2D) = "gray" {}
        [HideInInspector] _Register ("Scale, elevation, vessel, cell", Vector) = (0,0,0,0)
        [HideInInspector] _HullInk ("Hull", Color) = (1,1,1,1)
        [HideInInspector] _StripeInk ("Stripe", Color) = (1,1,1,1)
        [HideInInspector] _FoilInk ("Inlay", Color) = (1,1,1,1)
        _Cutoff ("Alpha cutoff", Float) = 0.5
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _ZWrite ("Depth", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "DiveBeams.hlsl"
            #include "BoatWeather.hlsl"
            #include "MarineAir.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            float4 _BTS_SurfaceLight, _BTS_SkyTint;
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _BumpScale, _Fleet, _Power, _Astral;
            half _PassageHaze;
            half4 _Paint, _Brightwork, _Signal;
            float4 _Dynamo, _Reactor, _Register;
            half4 _HullInk, _StripeInk, _FoilInk;
            CBUFFER_END
            #include "FleetInlay.hlsl"
            #include "SaltglassLamp.hlsl"
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half4 tangent : TEXCOORD3;
                half2 aoFog : TEXCOORD4;
                float4 shadow : TEXCOORD5;
                float3 local : TEXCOORD6;
            };
            Varyings Vert(float3 p : POSITION, half3 n : NORMAL, half4 t : TANGENT, float2 uv : TEXCOORD0, half4 c : COLOR)
            {
                Varyings o;
                // Use the axes of the painted needles and steel rotor in flotilla.py.
                // Keep the glass bezels, red calibration ticks and safety cage fixed.
                float x=p.x-_Dynamo.x;
                if (_Fleet==1 && x>.041 && x<.125 && p.y<.86 && p.z<-1.1 && p.z>-1.92)
                {
                    float2 tile=floor((uv*2048-float2(1024,1344))/float2(256,176));
                    int chip=(int)(tile.x+tile.y*4);
                    bool large=p.y>.60;
                    float2 hub=large ? float2(.777,-1.516) : float2(.449,-1.811);
                    float2 d=p.yz-hub;
                    bool needle=chip==5 && x>.106 && abs(dot(d,float2(.756,.654)))<.008 &&
                        dot(d,d)<.011;
                    float2 fan=float2(.456,-1.278);
                    bool rotor=chip==1 && x<.061 && distance(p.yz,fan)<.131;
                    if (needle || rotor)
                    {
                        float age=max(0,_Time.y-_Dynamo.w);
                        float load=lerp(_Dynamo.y,_Dynamo.z,1-exp2(-12*age)*cos(14*age));
                        float angle=rotor ? _Time.y*(_Dynamo.z>0 ? 5 : 0)
                            : load*((large ? 1.83 : 1.37)+.018*sin(_Time.y*11));
                        float s,c;
                        sincos(angle,s,c);
                        float2x2 turn=float2x2(c,-s,s,c);
                        if (rotor) hub=fan;
                        p.yz=hub+mul(turn,p.yz-hub);
                        n.yz=mul(turn,n.yz);
                        t.yz=mul(turn,t.yz);
                    }
                }
                VertexPositionInputs pos=GetVertexPositionInputs(p);
                o.clip=pos.positionCS;
                o.world=pos.positionWS;
                o.uv=uv;
                o.local=p;
                o.normal=TransformObjectToWorldNormal(n);
                o.tangent=half4(TransformObjectToWorldDir(t.xyz),t.w*GetOddNegativeScale());
                o.aoFog=half2(c.r,ComputeFogFactor(o.clip.z));
                o.shadow=GetShadowCoord(pos);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                MarineCoverage(i.clip.xy,_PassageHaze);
                if (_Fleet>1.5)
                {
                    half facing=saturate(dot(normalize(i.normal),GetWorldSpaceNormalizeViewDir(i.world)));
                    half rim=pow(1-facing,2);
                    // The octagonal burner occupies a separate part of the glass
                    // UV sheet. A cold lens still reflects the storm when switched off.
                    if(i.uv.x<.49 && i.uv.y>.815)
                    {
                        half burn,heat;
                        half3 lens=SaltglassLamp(saturate((i.uv.x-.125)*4),frac(8*(i.uv.y-.83)/.12),facing,heat,burn);
                        half3 cold=half3(.029,.024,.019)+_BTS_SkyTint.rgb*(.032+.23*rim+.082*heat);
                        half3 glassColor=lerp(cold,lens,saturate(_Power));
                        return half4(MixFog(glassColor,i.aoFog.y),1);
                    }
                    // Separate UV chips for coloured running lights and switched cabin glass.
                    half accent = step(.736,i.uv.x);
                    half3 honey = lerp(half3(1,.294,.041),_Signal.rgb,_Astral);
                    // Map each inset pane back to its own trim tile. Bright centres,
                    // darker bevels and a sliver of reflected sky give the lenses depth.
                    half2 tile = (i.uv*2048-lerp(float2(1044,1716),float2(1556,1540),accent))
                        /float2(216,136) - .5;
                    half lens = saturate(1-4*dot(tile,tile));
                    half fleck = saturate(1-abs(tile.y-.18+tile.x*.42)*14);
                    half glow = saturate(.74*lens+.26*facing*facing);
                    half3 tint = lerp(honey,_Signal.rgb,accent);
                    half3 hot = lerp(half3(1,.76,.24),half3(1,.88,1),max(accent,_Astral));
                    half strength = lerp(2.42*_Power,.68+.79*_Power,accent);
                    half ao = .57+.43*i.aoFog.x;
                    if (_Reactor.w>0) hot=lerp(tint,hot,.39);
                    half3 litGlass = lerp(tint,hot,glow*glow*.46) * strength
                        *(.41+1.02*glow)*(1-.61*rim)*ao;
                    litGlass += (.017+.08*rim+.18*fleck*lens)*half3(.55,.78,1);
                    if (_Astral>.5)
                    {
                        // A slow current flows through the suspended crystal and its conduits.
                        float3 p=i.local*7;
                        float phase=_Time.y*.77;
                        half strand=sin(p.y*2+p.z+phase+1.7*sin(p.z*1.6+p.x-phase));
                        half core=pow(saturate(1-abs(strand)),5);
                        litGlass+=(_Signal.rgb+(_Reactor.w>0?.07:.26))*(.33*rim+core*1.04)*max(_Power,accent);
                        if (_Reactor.w>0)
                        {
                            // Swirling bands are fixed to the moving hull. The faceted
                            // shell shines at grazing angles and pulses at its centre.
                            float3 q=(i.local-_Reactor.xyz)/_Reactor.w;
                            if (dot(q,q)<1.06)
                            {
                                float a=q.y*8+1.8*sin(4*q.z+phase)+1.2*sin(q.x*5-phase);
                                half swirl=pow(saturate(.5+.5*sin(a+phase)),3);
                                half spark=pow(saturate(dot(-normalize(i.normal),half3(.8,-.57,-.18))),12);
                                litGlass=(_Signal.rgb+.016)*(.48+1.1*swirl+core*1.85+rim*2)
                                    +hot*(.73*pow(facing,5)+.23*swirl)+spark;
                            }
                        }
                    }
                    return half4(MixFog(litGlass,i.aoFog.y),1);
                }
                // Match ArtSource/Tidefin's trim sheet. Timber, rope and canvas use the long strips.
                float2 chip=floor((i.uv*2048-float2(1024,1344))/float2(256,176));
                int code=any(chip<0) ? -1 : (int)(chip.x+chip.y*4);
                half glass=code==13, white=code==12, gold=code==3;
                half metal=(code>=0 && code<=3);
                half enamel=(code==14 || code==6 || code==5 || code==15 || code==12);
                half3 col=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
                half3 norm=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),_BumpScale);
                half3 n=normalize(i.normal);
                half3 t=normalize(i.tangent.xyz);
                half3 b=cross(n,t)*i.tangent.w;
                n=normalize(n*norm.z+(t*norm.x+b*norm.y)*(code<0?.93h:.13h)*(1-glass));
                half3 eye=GetWorldSpaceNormalizeViewDir(i.world);
                half3 r=reflect(-eye,n);
                half edge=pow(1-saturate(dot(n,eye)),3);
                if (white) col=half3(.906,.944,.994)*(.93+.124*col.g);
                if (code==4) col=col*half3(1.04,1.18,1.54);
                if (code==6) col=col*half3(.62,1.83,1.86);
                if (code==14) col=half3(.006,.021,.051);
                if (code==5) col=col*half3(1.37,.78,.69);
                if (gold) col=half3(.986,.453,.098)*(.84+.30*col.g);
                if (glass) col=half3(.004,.018,.038);
                if (code<0) col*=half3(.95,.975,1.055);

                if (_Fleet>.5)
                {
                    // Keep the relief of the shared 2K sheet beneath the lacquer.
                    if (code==6 || code==14 || gold)
                    {
                        float2 grainUV=float2(frac(dot(i.local.xz,float2(.34,.21))),
                            .386+.069*frac(i.local.y*1.72));
                        half grain=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,grainUV).g;
                        if (gold) col=_Brightwork.rgb*(.91+.25*grain);
                        else
                        {
                            half3 midnight=lerp(half3(.018,.038,.067),half3(.017,.009,.031),_Astral);
                            col=(code==6 ? _Paint.rgb : midnight)*(.79+.74*grain);
                            col=lerp(col,_Brightwork.rgb,.26*smoothstep(.46,.72,grain));
                        }
                    }
                    if (code<0 && i.uv.y<.469) col*=half3(.74,.81,.94);
                    if (_Reactor.w>0 && code<0 && i.uv.y>.28 && i.uv.y<.47)
                    {
                        half value=dot(col,half3(.32,.49,.19));
                        col=value*(half3(.49,.48,.76)+.69*_Signal.rgb);
                    }
                    if (_Astral>.5 && code==6)
                    {
                        float3 p=i.local*3;
                        float v=sin(dot(p,float3(.27,1.35,.83))+sin(p.z*2.7+p.y));
                        float vein=pow(saturate(1-abs(v)),9);
                        col+=_Signal.rgb*(.081+.41*vein);
                        if (i.local.y>1.45 && i.local.z>-.87)
                        {
                            // Pearlescent cloth, with lighter threads along the windward folds.
                            half billow=.5+.5*sin(5*p.y+sin(p.x+2.1*p.z)+p.z*2);
                            col+=_Signal.rgb*(.25+.5*billow+.82*vein);
                            if (_Reactor.w>1.1)
                            {
                                // Warped filaments across the span, with a darker indigo trailing edge.
                                float drift=_Time.y*.38;
                                float bend=sin(p.z*.42+.87*sin(p.y*.79+drift));
                                float band=p.y*.84+p.z*.51+bend*1.9+.47*sin(p.z+p.x+drift);
                                half nebula=pow(saturate(1-abs(sin(band))),3);
                                half clouds=.5+.5*sin(.33*p.z+p.y*.54+1.18*bend-drift);
                                col=col*(.21+.52*clouds)+half3(.13,.048,.64)*(.16+.6*clouds)
                                    +half3(.91,.21,1.65)*nebula*(.31+clouds);
                                // Distance-filtered pinpoints beyond the modeled stars.
                                float2 cell=p.zy*1.13;
                                float2 seed=frac(floor(cell)*float2(.31831,.36788));
                                seed+=dot(seed,seed.yx+19.19);
                                float2 offset=frac((seed.x+seed.y)*seed)-.5;
                                float2 delta=frac(cell)-.5-.69*offset;
                                half stars=saturate(1-dot(delta,delta)*106)*saturate(1-2*length(fwidth(cell)));
                                col+=half3(2.1,1.7,3)*stars;
                            }
                        }
                    }
                }
                if(_Register.x>0 && PaintedPanel(i.uv,code,i.local))
                {
                    Engrave(i.local,i.normal,col,n,metal);
                    enamel=1;gold=0;
                    r=reflect(-eye,n);
                    edge=pow(1-saturate(dot(n,eye)),3);
                }
                Light sun=GetMainLight(i.shadow);
                half ao=lerp(.21,1,saturate(i.aoFog.x));
                half ndl=saturate(dot(n,sun.direction));
                half sunVisibility=sun.shadowAttenuation*sun.distanceAttenuation;
                half3 ambient=SampleSH(n)+half3(.045,.055,.079);
                half3 diffuse=ambient+sun.color*((.82*ndl+.06)*sunVisibility);
                half3 lamps=DiverFill(i.world,n);
                InputData inputData=(InputData)0;
                inputData.positionWS=i.world;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light light=GetAdditionalLight(lightIndex,i.world);
                    lamps+=light.color*light.distanceAttenuation*(.12+.88*saturate(dot(n,light.direction)));
                LIGHT_LOOP_END
                diffuse+=lamps/(1+.44*lamps);
                half3 lit=col*diffuse*ao*(1-.42*metal);
                // A stylized sea/sky reflection stays legible without a reflection probe at sea.
                half horizon=smoothstep(-.068,.058,r.y);
                half3 sky=lerp(half3(.022,.153,.19),half3(.012,.041,.076),saturate(-r.y*2));
                sky=lerp(sky,lerp(half3(.81,.941,1),half3(.063,.353,.71),saturate(r.y*1.2)),horizon);
                half ribbon=pow(saturate(1-abs(r.y-.27+.08*r.x-.16*r.z)*3.8),3);
                sky+=ribbon*half3(.67,.73,.79);
                half daylight=saturate(dot(ambient+sun.color*sunVisibility,half3(.32,.47,.21)));
                half3 horizonTint=lerp(half3(1,1,1),.19+.96*_BTS_SkyTint.rgb,_BTS_SurfaceLight.w*.75);
                sky*=(.06+.94*daylight)*horizonTint;
                half shine=metal*.69+enamel*.085+glass*.24+(code<0?.037:.02);
                half3 specTint=lerp(half3(1,1,1),col*1.54,metal);
                half highlight=pow(saturate(dot(r,sun.direction)),lerp(40,195,metal+glass));
                lit+=sky*specTint*(shine+edge*.38)*ao;
                lit+=sun.color*highlight*shine*specTint*sunVisibility*ao*2.5;
                if (glass)
                {
                    half sheen=saturate(1-abs(dot(r,half3(.61,.45,.62))-.367)*8);
                    lit=lerp(lit,half3(.005,.04,.078)*daylight,.44)+half3(.004,.019,.026);
                    lit+=half3(.16,.23,.28)*sheen*sheen*daylight*ao*horizonTint;
                    // A warm interior appears through the smoked glazing after sunset.
                    half cabin=(1-_BTS_SurfaceLight.x)*_BTS_SurfaceLight.w;
                    lit+=half3(.15,.063,.014)*cabin*(.43+.57*ao)*saturate(1-abs(n.y)*2);
                }
                if (gold)
                {
                    half glint=pow(saturate(1-abs(r.y-.57)*8),2);
                    lit=lit*half3(1.03,.91,.72)+half3(.89,.58,.26)*glint*daylight*ao;
                }
                if (code==8) lit+=half3(1.72,.739,.19);
                if (_Fleet>.5)
                {
                    half3 warm=lerp(half3(.8,.227,.04),_Signal.rgb,_Astral);
                    float3 p=float3(abs(i.local.x),i.local.yz);
                    float3 d=p-float3(1.32,1.6,clamp(p.z,-5.14,-2.83));
                    half spill=exp2(-2.82*dot(d,d));
                    lit+=ao*((.24+col)*warm*spill*_Power+col*half3(.044,.061,.109)*(1-daylight));
                    if (_Dynamo.z>0 && i.local.x<-.68 && p.z<-1.02 && p.z>-2.06)
                    {
                        // Warm instrument lighting and blue return light from the second breaker.
                        float3 dial=i.local-float3(_Dynamo.x+.13,.763,-1.516);
                        half panel=exp2(-12*dot(dial,dial));
                        lit+=panel*(.045+.64*col)*lerp(half3(.94,.63,.24),half3(.4,.83,1),1-_Power);
                    }
                    // Reflected water along the flanks and a fine cool rim on rolled edges.
                    lit+=ao*daylight*(half3(.036,.079,.12)*edge+
                        half3(.017,.042,.051)*saturate(.85-p.y)*(1-abs(n.y)));
                    if (_Astral>.5 && p.y>1.45 && p.z>-.87 && code==6)
                        lit+=col*(.47+.58*edge);
                    if (_Astral>.5 && p.z<-3.2 && p.y>2.1)
                        lit+=_Signal.rgb*ao*(.085+.5*edge);
                    if (_Reactor.w>0)
                    {
                        // Light the inside of the orbital cradle, the aft trim and the
                        // boards below it without adding a shadow-casting point light.
                        float3 toCore=_Reactor.xyz-i.local;
                        float dist2=dot(toCore,toCore);
                        half facingCore=saturate(dot(normalize(i.normal),TransformObjectToWorldDir(toCore)));
                        half bounce=exp2(-.052*dist2)*(.16+.68*facingCore+.27*edge);
                        lit+=(_Signal.rgb+.018)*bounce*(.41+.65*ao);
                    }

                }
                if (_BTS_BoatWeather.x+_BTS_BoatWeather.y>0)
                {
                    // All working decks are at .06, with raised steps up to .41 on the skiffs.
                    // Use the boat's own up axis so waves cannot sweep snow across the planks.
                    half up=TransformWorldToObjectNormal(normalize(i.normal)).y;
                    half clearHeight=_Fleet>.5 ? .28 : .42;
                    half ledge=smoothstep(clearHeight,clearHeight+.105,i.local.y);
                    // The two narrow hemp strips also cover the anchor line and the bow coil.
                    if (i.uv.y>.566 && i.uv.y<.654)
                    {
                        ledge=1;
                        up=saturate(up+.14);
                    }
                    half3 lightTint=(diffuse+half3(.035,.052,.072))*(.48+.52*ao);
                    half4 coat=DeckCoating(i.local,i.world,n,up,ledge,lightTint);
                    lit=lerp(lit,coat.rgb,coat.a);
                }
                // Gentle roll-off protects ivory panels in clear noon sun.
                lit/=1+.23*max(0,lit-.562);
                return half4(MixFog(lit,i.aoFog.y),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        // Both surface families use the same URP depth passes. Apply the
        // visibility test before URP writes a depth or an occlusion normal.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment HullDepth
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            #include "MarineAir.hlsl"
            half _PassageHaze;
            half HullDepth(Varyings i):SV_Target
            {
                MarineCoverage(i.positionCS.xy,_PassageHaze);
                return DepthOnlyFragment(i);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment HullNormal
            #pragma shader_feature_local _NORMALMAP
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile _ _WRITE_SMOOTHNESS
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            #include "MarineAir.hlsl"
            half _PassageHaze;
            void HullNormal(Varyings i,out half4 normal:SV_Target0
                #ifdef _WRITE_RENDERING_LAYERS
                ,out uint layers:SV_Target1
                #endif
            )
            {
                MarineCoverage(i.positionCS.xy,_PassageHaze);
                #ifdef _WRITE_RENDERING_LAYERS
                    DepthNormalsFragment(i,normal,layers);
                #else
                    DepthNormalsFragment(i,normal);
                #endif
            }
            ENDHLSL
        }
    }
}
