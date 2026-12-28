Shader "BelowTheSurface/Nautilus"
{
    Properties
    {
        _BaseColor ("Pigment", Color) = (1,1,1,1)
        _BaseMap ("Fleet colours", 2D) = "white" {}
        [Normal] _BumpMap ("Fleet relief", 2D) = "bump" {}
        _Paint ("Hull finish", Float) = 0
        _Drive ("Machined housing", Float) = 0
        _Timber ("Planking", Float) = 0
        _Metal ("Polished metal", Float) = 0
        _Monitor ("Instrument glass", Float) = 0
        _Bulb ("Light diffuser", Float) = 0
        _Pane ("Observation glass", Float) = 0
        _Power ("Circuit power", Float) = 1
        _House ("Cabin lighting", Float) = 0
        _Wash ("Keel lights", Float) = 0
        _Grade ("Sleeve pressure bands", Float) = 0
        _Line ("Braided lift cable", Float) = 0
        _Weave ("Woven shell", Float) = 0
        _Glow ("Luminous", Float) = 0
        _Zip ("Gather", Float) = 0
        _Pack ("Deflation", Float) = 0
        _Water ("Waterline", Float) = 0
        _Loss ("Damage", Float) = 0
        _Write ("Depth", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Paint, _Timber, _Metal, _Pane, _Power, _House, _Monitor, _Bulb;
                float4 _BaseColor;
                float _Weave, _Glow, _Zip, _Pack, _Water, _Write, _Loss, _Wash;
                float _Grade, _Line, _Drive;
            CBUFFER_END
            float3 Fold(float3 p)
            {
                if (_Zip > 0)
                {
                    float edge = lerp(-1.31,1.04,smoothstep(.08,.98,_Zip));
                    float fold = max(0,edge-p.y);
                    float a = fold * 14.5;
                    p.y += fold + (.084-.017*fold)*sin(a);
                    p.z += .084-(.084-.017*fold)*cos(a);
                    p.x *= 1 - .085*saturate(fold*3);
                }
                if (_Pack > 0)
                {
                    // Flat pleats compress against the tether. The lock unfurls last.
                    float s = smoothstep(.05,1,_Pack);
                    float ripple = .023*sin(3*p.x+2*p.y)*cos(4*p.z);
                    p.z -= max(0,p.z-4.1)*.92*smoothstep(0,.36,_Pack);
                    float w = cos(16*atan2(p.x+.001,p.z+.001));
                    p.xz *= lerp(1,.25,s)+.055*w*s*(1-s);
                    p.y = lerp(p.y,p.y*.092 + ripple*saturate(7.4-p.y),s);
                }
                return p;
            }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            // Opaque cabin hardware masks sun shafts when the viewer is dry.
            // Transparent glass writes neither depth nor this stencil bit.
            Stencil { Ref 1 WriteMask [_Write] Comp Always Pass Replace }
            ZWrite [_Write]
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../Shaders/DiveBeams.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            float _BTS_DiveLight;
            struct Data { float4 clip : SV_POSITION; float3 pos : TEXCOORD0; float3 normal : TEXCOORD1; float2 tex : TEXCOORD2; float fog : TEXCOORD3;
                half3 pigment : COLOR; float4 tangent : TEXCOORD4; float3 local : TEXCOORD5;
            };
            Data Vert(float3 p : POSITION, float3 n : NORMAL, float2 uv : TEXCOORD0,
                half4 pigment : COLOR, float4 tangent : TANGENT)
            {
                Data v;
                v.local = p;
                v.pigment = pigment.rgb;
                v.tangent = float4(TransformObjectToWorldDir(tangent.xyz), tangent.w * GetOddNegativeScale());
                p = Fold(p);
                v.pos = TransformObjectToWorld(p);
                v.normal = TransformObjectToWorldNormal(n);
                v.clip = TransformWorldToHClip(v.pos);
                v.tex = uv;
                v.fog = ComputeFogFactor(v.clip.z);
                return v;
            }
            half4 Frag(Data v) : SV_Target
            {
                float3 eye = GetWorldSpaceNormalizeViewDir(v.pos);
                float3 n = normalize(v.normal);
                float3 base=_BaseColor.rgb;
                float polish=.18;
                if (_Paint>.5)
                {
                    half3 atlas=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,v.tex).rgb;
                    half3 relief=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,v.tex));
                    // The hull atlas stores sawn plank rows and small metal chips.
                    // Preserve the lacquer palette and use the chip as value variation.
                    float chip = lerp(.66,.515,_Metal);
                    float brush = clamp(1+4.0*(atlas.g-chip),.49,1.51);
                    base=v.pigment*lerp(brush.xxx,atlas,_Timber);
                    float3 T=v.tangent.xyz;
                    float3 B=cross(n,T)*v.tangent.w;
                    float2 localUV=(v.tex*2048-lerp(float2(1044,1540),float2(1812,1364),_Metal))/float2(216,136);
                    float2 thread=cos(localUV*float2(1128,935))*saturate(1-fwidth(localUV)*370);
                    // Restrained striations from the same painted blue oak used by
                    // the boat, under the clear coat on the fittings and housings.
                    float2 grainUV=float2(.19+.63*localUV.x,.387+.064*localUV.y);
                    float grain=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,saturate(grainUV)).g;
                    base*=1+(1-_Timber)*(.79*grain-.105)*(1-.65*_Weave);
                    float2 fiber=thread*.084*_Weave;
                    float2 bump=relief.xy*lerp(1.67,1.0,_Timber)+fiber;
                    n=normalize(n+T*bump.x+B*bump.y);
                    base*=1+_Weave*(.045*(thread.x+thread.y)+.032*sin(64*v.tex.x+sin(51*v.tex.y)));
                    // A narrow rolled edge and a dark joint between consecutive
                    // pressings. Avoid regular scratches on the instrument faces.
                    float2 uvEdge=min(localUV,1-localUV);
                    float edge=min(uvEdge.x,uvEdge.y);
                    float sidewall=smoothstep(0,.096,edge);
                    float lip=1-smoothstep(.005,.022,abs(edge-.038));
                    float visibility=saturate(1-14*max(fwidth(localUV.x),fwidth(localUV.y)));
                    base*=1+(1-_Timber)*visibility*(.13*lip-.34*(1-sidewall));
                    float brushing=sin(localUV.y*346+sin(53*localUV.x+29*localUV.y));
                    base*=1+.065*brushing*_Metal*visibility;
                    polish=lerp(.21,.8,_Metal)*(1-.62*_Weave)*saturate(brush);
                }
                if (_Drive>.5)
                {
                    // Follow the blade sweep and the turned profile on the hub.
                    // Filter out tool marks before rotation turns them into sparkle.
                    float2 uv=v.tex;
                    float groove=uv.x*61+.29*sin(uv.y*12.56637+uv.x*24);
                    float fade=1-smoothstep(.14,.45,fwidth(groove));
                    float cut=sin(groove*6.283185)*fade;
                    float3 along=v.tangent.xyz-dot(v.tangent.xyz,n)*n;
                    n=normalize(n+.041*cut*along);
                    base*=.94+.034*cut+.049*cos(uv.x*23+sin(uv.y*6.283185));
                    polish=lerp(.26,.57,_Metal)+.042*cut;
                }
                n *= dot(n,eye)<0 ? -1 : 1;
                float rim = pow(1-saturate(dot(n,eye)),3);
                float3 p=v.local;
                float radius=length(p);
                if (_Grade>0 && _Weave>.5)
                {
                    // One stripe per pressure rating on the packed sleeve.
                    float mark=(p.y+.036*(_Grade-1))/.072;
                    float band=1-smoothstep(.23,.31+fwidth(mark),abs(mark-round(mark)));
                    if (mark>-.5 && mark<_Grade-.5) base*=lerp(1,float3(.022,.155,.22),band);
                }
                if (_Line>.5)
                {
                    float winding=atan2(p.x,p.z)*5+v.pos.y*149;
                    float braid=.5+.5*sin(winding)*saturate(1-fwidth(winding)*.3);
                    base=float3(.06,.096,.119)*(.4+1.25*braid);
                    polish=.21+.43*braid;
                }
                bool room=_Line<.5 && _Grade<.5 && (radius<4.442 || (p.z>4.18 && p.z<7.23 && length(float2(p.x,max(0,p.y-.17)))<1.207));
                float house=max(0,_House);
                float3 lampTint=_House<0 ? float3(.72,.037,.012)*(.78+.39*sin(11*_Time.y)) : house*float3(1,.755,.48);
                Light sun=GetMainLight();
                float3 reflectDir=reflect(-eye,n);
                float up=saturate(n.y*.5+.5);
                float3 light=(float3(.091,.159,.186)+.28*up+max(SampleSH(n),0)*.37)*(.49+.64*_BTS_DiveLight);
                light+=sun.color*(.15+.81*saturate(dot(n,sun.direction)));
                float3 spec=sun.color*pow(saturate(dot(reflectDir,sun.direction)),34);
                if (room)
                {
                    float3 toLamp=float3(0,3.17,0)-p;
                    float ambient=.155+.153*up;
                    float ring=exp2(-2.4*abs(length(p.xz)-3.68)-2*abs(p.y-2.06));
                    float sill=exp2(-5*abs(p.y+1.06)-3*abs(length(p.xz)-4.07));
                    float falloff=1/(1+.118*dot(toLamp,toLamp));
                    float pool=falloff*(.66+1.57*up);
                    float r=length(p.xz);
                    float radial=atan2(p.x+.0001,p.z+.0001);
                    float sector=cos(radial*8);
                    float ceiling=exp2(-2.45*abs(p.y-2.45)-2.5*abs(r-3.63))*(1-sector);
                    float panels=exp2(-2*abs(r-4.34)-1.7*abs(p.y-.88))*(1-.6*sector);
                    light=float3(.031,.055,.076)+.067*light+lampTint*(ambient+pool+.96*ring+1.72*sill+ceiling+panels);
                    // Cool reflected light from the screen bezels and brass port surrounds.
                    float port=exp2(-2.3*abs(r-4.04)-1.62*abs(p.y));
                    light+=float3(.064,.19,.25)*port*(_BTS_DiveLight+.26);
                    spec*=.06;
                    spec+=lampTint*pow(saturate(reflectDir.y),15)*.51;
                    if (p.z>4.2) light+=float3(.15,.245,.25);
                }
                else
                {
                    float3 key=normalize(float3(.54,.83,-.34));
                    float side=saturate(dot(n,key));
                    light*=.49+side*.82;
                    float belly=exp2(-3.25*abs(p.y+2.055))+.53*exp2(-2.64*abs(p.y+3.29));
                    light+=_Wash*float3(.034,.76,1.07)*belly;
                    light+=float3(.61,.77,.79)*pow(side,4)*(.15+.58*_BTS_DiveLight);
                    spec+=float3(.41,.76,.98)*pow(saturate(dot(reflectDir,key)),22);
                }
                InputData inputData=(InputData)0;
                inputData.positionWS=v.pos;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(v.clip);
                uint count=GetAdditionalLightsCount();
                float3 direct=0;
                LIGHT_LOOP_BEGIN(count)
                    Light lamp=GetAdditionalLight(lightIndex,v.pos);
                    float3 energy=lamp.color*lamp.distanceAttenuation;
                    direct+=energy*(.09+.91*saturate(dot(n,lamp.direction)));
                    spec+=min(energy,2)*pow(saturate(dot(reflectDir,lamp.direction)),24);
                LIGHT_LOOP_END
                light+=direct/(1+.69*max(direct.r,max(direct.g,direct.b)));
                float emission=_Glow*_Power;
                if (_Bulb>.5)
                {
                    // A dark, recessed lens with only a catchlight until its circuit is on.
                    light*=.047+.16*saturate(emission);
                    if (_Bulb<1.5)
                    {
                        float rr=length(p.xy);
                        emission*=.66+.63*exp2(-rr*8)+.15*cos(rr*167);
                    }
                }
                float3 color=base*(light*saturate(_Power+.095)+emission);
                // Broad reflected sky or lamp band, plus a fine polished return on brass.
                float reflectY=reflectDir.y;
                float sheen=pow(saturate(.5+.5*reflectY),4);
                float stripe=exp2(-23*abs(reflectY-.39));
                float fill=room ? saturate(house+.15) : saturate(_BTS_DiveLight+.33);
                float facingBand=.52+.48*sin(7*reflectDir.x+reflectDir.z*3);
                color+=fill*polish*(float3(.125,.143,.17)+base*.51)*(.74*sheen+stripe*facingBand);
                float gold=_Metal*smoothstep(.12,.47,base.r-base.b);
                float glint=pow(saturate(1-abs(reflectY-.57)*6),2);
                color=lerp(color,color*float3(1.03,.81,.66)+float3(.91,.57,.241)*glint*fill,gold);
                if (_Monitor>.5)
                {
                    float rows=sin(539*p.y)*saturate(1-247*fwidth(p.y));
                    color=base*(1.12+.31*rows)+float3(.009,.115,.13)*(.21+.66*rim+.22*stripe);
                    if(p.z>-3)
                    {
                        // The radar phosphor falls off behind a slow rotating sweep.
                        float2 side=p.x>0 ? float2(-.1585,-.9874) : float2(.808,.5891);
                        float2 cell=float2(dot(p.xz,side)+.237,p.y-.242);
                        float turn=frac(atan2(cell.y,cell.x+.0001)*.159155-_Time.y*.148);
                        float ring=1-smoothstep(.248,.258,length(cell));
                        color+=float3(.016,.39,.317)*exp2(-turn*14)*ring;
                    }
                    else
                    {
                        float trail=frac(_Time.y*.73-dot(p.xz,float2(-.98,.2))*1.12+.5);
                        color+=float3(.01,.084,.112)*exp2(-trail*15);
                    }
                }
                color+=polish*(.18+base)*min(spec,1.4);
                color+=(.02+polish*.16)*float3(.48,.83,1)*rim;
                float alpha=_BaseColor.a;
                if (_Write < .5)
                {
                    if (_Pane>.5)
                    {
                        // A dry observer sees clear glass head-on. Only the bevel
                        // reflects cabin light. Preserve the crack overlay below.
                        float3 camera=TransformWorldToObject(_WorldSpaceCameraPos);
                        bool inside=length(camera)<4.5;
                        alpha=inside ? .001+.066*rim : .245+.52*rim;
                        color=float3(.067,.237,.292)+float3(.44,.65,.71)*pow(saturate(reflectDir.y),5);
                        color+=rim*.21;
                    }
                    else
                    {
                        alpha=saturate(alpha+.48*rim);
                        color+=.19*rim;
                    }
                    if (_Loss >= .25)
                    {
                        float3 pane=TransformWorldToObject(v.pos);
                        float arc=atan2(pane.x,pane.z)*2.546479;
                        float2 q=float2((arc-round(arc))*1.76,pane.y)-float2(.12,.18);
                        float r=length(q);
                        float phi=atan2(q.y,q.x+.0001);
                        float count=(_Loss<.5 ? 5 : _Loss<.75 ? 9 : 14);
                        float branch=abs(frac(phi*count*.15915+.06*sin(35*r)+.023*sin(123*r))-.5);
                        float radius=lerp(.11,1.58,_Loss);
                        float crack=(1-smoothstep(.008,.026,branch*r))*(1-smoothstep(radius*.77,radius,r));
                        float ring=abs(frac(r*5+.27*sin(phi*6)+.086*sin(phi*19))-.5);
                        crack=max(crack,(1-smoothstep(.006,.028,ring))*step(r,.58*radius)*.78);
                        color+=float3(.56,.94,1)*crack;
                        alpha=saturate(alpha+crack);
                    }
                    if (_Water > .5) color += .13*sin(26*v.pos.z+sin(11*v.pos.x)+3*_Time.y);
                }
                if (InCabinAir(v.pos)) return half4(color,alpha);
                return half4(MixFog(color,v.fog),alpha);
            }
            ENDHLSL
        }
        // Match the travel and zipper animation in the camera depth buffer.
        // The glass materials stay in the transparent queue so shafts behind
        // the windows remain visible while their frames occlude the ocean.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            ZWrite [_Write]
            Cull Off
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            float4 DepthVert(float3 p : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(Fold(p));
            }
            half4 DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
