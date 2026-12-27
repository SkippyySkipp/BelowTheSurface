Shader "BelowTheSurface/Saltglass"
{
    Properties
    {
        [MainTexture] _BaseMap ("Fleet timbers",2D)="white"{}
        [Normal] _BumpMap ("Fleet relief",2D)="bump"{}
        [Normal] _PetrelRose ("Hatch chasing",2D)="bump"{}
        _PetrelRoseWear ("Hatch AO, roughness, metal",2D)="white"{}
        [Normal] _PetrelTwill ("Twill normal",2D)="bump"{}
        _PetrelYarn ("Cloth AO, roughness, warp",2D)="white"{}
        [Normal] _PetrelRelief ("Cast detail",2D)="bump"{}
        _PetrelSurface ("Cast AO, roughness, metal",2D)="white"{}
        _Garden ("Island pigments",2D)="white"{}
        [Normal] _Relief ("Island relief",2D)="bump"{}
        [HideInInspector] _Cull ("Cull",Float)=2
        [HideInInspector] _ZWrite ("Depth",Float)=1
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Pass
        {
            Tags {"LightMode"="UniversalForwardOnly"}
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
            #include "../../Shaders/DiveBeams.hlsl"
            #include "../../Shaders/Petrel.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_Garden); SAMPLER(sampler_Garden);
            TEXTURE2D(_Relief); SAMPLER(sampler_Relief);
            float _Habitat;
            float4 _BTS_Phantom, _BTS_SurfaceLight, _CoralCentre, _Residence, _ShoreRight;
            float _Offshore; // 0 lodge, 1 islet, 2 stranded timber, 3 lighthouse
            float2 Shore(float2 v)
            {
                float2 r=_ShoreRight.xz;
                return dot(r,r)<.5 ? v : float2(dot(v,r),dot(v,float2(-r.y,r.x)));
            }

            struct Varyings
            {
                float4 clip:SV_POSITION;
                float3 world:TEXCOORD0;
                float3 local:TEXCOORD1;
                float2 uv:TEXCOORD2;
                half3 n:TEXCOORD3;
                half4 t:TEXCOORD4;
                half4 surface:TEXCOORD5;
                half fog:TEXCOORD6;
                float4 shadow:TEXCOORD7;
            };
            Varyings Vert(float3 p:POSITION,half3 n:NORMAL,half4 t:TANGENT,float2 uv:TEXCOORD0,
                float2 finish:TEXCOORD1,float2 light:TEXCOORD2,half4 color:COLOR)
            {
                if(_Petrel.w==56)
                {
                    // The two near and far shingle banks meet a level water
                    // plane. Taper the wet margins around the playable cells.
                    float coast=smoothstep(1.18,2.19,abs(p.z));
                    float meander=.113*sin(p.x*2.73+p.z)+.063*sin(p.x*5.52-p.z*.73);
                    p.y-=coast*(.318+meander);
                    p.z+=coast*meander;
                }
                VertexPositionInputs pos=GetVertexPositionInputs(p);
                Varyings o;
                if(_Petrel.w==10 || _Petrel.w==11)
                {
                    float3 rel=pos.positionWS-TransformObjectToWorld(float3(0,0,0));
                    float wet=saturate(rel.y*.72);
                    pos.positionWS.z+=wet*wet*(.08*sin(_Time.y*1.04+rel.y+rel.x*2)+.038*sin(_Time.y*1.44-rel.y));
                    pos.positionCS=TransformWorldToHClip(pos.positionWS);
                }
                if(_Petrel.w==1 && (finish.x==6 || finish.x==8))
                {
                    float3 frond=pos.positionWS-_Petrel.xyz;
                    float flow=smoothstep(-.35,2.4,frond.y)*smoothstep(3,4.64,-frond.z);
                    pos.positionWS.x+=flow*.129*sin(_Time.y*.71+frond.y+frond.z*1.23);
                    pos.positionCS=TransformWorldToHClip(pos.positionWS);
                }
                o.clip=pos.positionCS;
                o.world=pos.positionWS;
                o.local=pos.positionWS-TransformObjectToWorld(float3(0,0,0));
                o.local.xz=Shore(o.local.xz);
                o.uv=uv;
                o.n=TransformObjectToWorldNormal(n);
                o.t=half4(TransformObjectToWorldDir(t.xyz),t.w*GetOddNegativeScale());
                o.surface=half4(finish,light.x,color.r);
                o.fog=ComputeFogFactor(o.clip.z);
                o.shadow=GetShadowCoord(pos);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                int id=(int)round(i.surface.x);
                half tint=i.surface.y;
                half bounce=i.surface.z;
                half ao=saturate((i.surface.w-.34)*1.516);
                ao=.24+.76*ao*ao;
                float3 p=i.local;
                float2 uv=i.uv;
                half3 view=GetWorldSpaceNormalizeViewDir(i.world);
                half3 face=normalize(i.n);
                if(id==22)
                {
                    // Amber gallery panes reflect the shore. The inside face stays clear.
                    float2 outward=Shore(face.xz);
                    half side=abs(outward.x)>.7;
                    float exterior=side ? outward.x*sign(p.x) : outward.y*sign(p.z);
                    clip(exterior-.5);
                    float h=p.y-_Residence.y;
                    if(h>4.11)h-=_Residence.w;
                    half shade=pow(saturate(1-abs(h-1.64)*.68),1.54);
                    float u=side?p.z:p.x;
                    half lit=.13+.61*(.5+.5*sin(u*1.91+3.7*floor((p.y-_Residence.y)/4.11)));
                    float glimmer=pow(saturate(sin(u*6.2+h*3.73)),28);
                    half3 glass=lerp(half3(.026,.049,.064),half3(1.242,.468,.058),shade*lit);
                    return half4(MixFog(glass+glimmer*half3(.143,.14,.094),i.fog),1);
                }
                if(id==23)
                {
                    float caustic=pow(.5+.5*sin(7*p.z+cos(4.71*p.x+_Time.y*.63)),4);
                    return half4(MixFog(half3(.112,.228,.197)+caustic*half3(.047,.134,.158),i.fog),1);
                }
                if(id==21)
                {
                    float u=dot(i.local.xz,float2(1.83,2.04));
                    float glow=sin(u*2.7+p.y*.63+sin(u*1.94+_Time.y*.69));
                    float level=p.y-_Residence.y;
                    if(_Residence.w>0 && abs(p.x)>8 && level>_Residence.w)level-=_Residence.w;
                    half3 shade=p.x< -5.5?half3(.056,.198,.476):p.x>6.5?half3(.022,.426,.376):half3(.011,.336,.54);
                    if(_Habitat>.5)shade=_Habitat<1.5?half3(.035,.62,.62):_Habitat<2.5?half3(.08,.19,.64):_Habitat<3.5?half3(.47,.165,.108):half3(.041,.055,.271);
                    half3 color=lerp(half3(.007,.046,.105),shade,saturate(level*.191));
                    if(_Habitat>2.5 && _Habitat<3.5)
                        color+=half3(.64,.135,.018)*pow(saturate(glow),12)*saturate(1-level*.24);
                    if(_Habitat>3.5)color+=half3(.08,.6,.81)*pow(saturate(glow),26)*pow(saturate(sin(11*u-level*6)),6);
                    color+=half3(.036,.091,.101)*pow(saturate(.5+.5*glow),6);
                    return half4(MixFog(color,i.fog),1);
                }
                if(id==15)
                {
                    // Scale the wick along each pane so the brass frame stays legible.
                    half y=saturate((uv.x*2048-1044)/216);
                    half x=frac(8*(uv.y*2048-1716)/136);
                    half glow=sin(3.14159*y)*(.65+.35*saturate(dot(view,face)));
                    half burner=saturate(1-abs(y-.43)*2.29-abs(x-.5)*1.05);
                    half3 lens=lerp(half3(1.27,.226,.006),half3(3.94,1.38,.171),glow*glow);
                    lens+=half3(4.71,3.25,1.94)*burner*burner;
                    if(_Petrel.w>8.5)
                        lens=half3(.024,.68,1.28)+half3(.36,1.12,1.31)*(glow+.64*burner);
                    // Frosted storm glass around the market telegraph.
                    if(_Petrel.w==3 && _Petrel.y==-2)
                        lens=half3(.18,.058,.012)+half3(.64,.361,.121)*glow+half3(.38,.274,.094)*burner;
                    if(_Offshore==3 && p.y>4)
                    {
                        // A rotating highlight crosses the panes once per turn.
                        float phase=_Time.y*.93+i.world.x*.003;
                        half flash=pow(saturate(dot(face.xz,float2(cos(phase),sin(phase)))),12);
                        lens=lens*.55+half3(3.4,2.21,.74)*flash;
                        if(_BTS_Phantom.w>0 && distance(_BTS_Phantom.xy,i.world.xz)<2.25)
                            lens=lerp(half3(.026,.049,.069),half3(5.1,3.7,1.04)+burner*2,_BTS_Phantom.z);
                    }
                    return half4(MixFog(lens,i.fog),1);
                }
                bool foliage=id==6 || id==8;
                bool mineral=id==4 || id==5;
                bool canvas=id==10 || id==14;
                bool metal=id==7 || id==9 || id==11;
                bool slate=id==13;
                bool upholstery=id>=16;
                bool landscape=foliage || mineral || slate || id==14 || id==16 || id==19;
                half3 base,detail;
                if(landscape)
                {
                    base=SAMPLE_TEXTURE2D(_Garden,sampler_Garden,uv).rgb;
                    detail=UnpackNormalScale(SAMPLE_TEXTURE2D(_Relief,sampler_Relief,uv),.69);
                }
                else
                {
                    base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
                    detail=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv),.51);
                }
                half value=dot(base,half3(.27,.57,.16));
                half variance=.795+.41*tint;
                if(upholstery)
                {
                    // Brushed cloth, cream linen and saffron throw pillows.
                    half3 dye=id==16 ? half3(.017,.117,.147) : id==19 ? half3(.036,.225,.241) :
                        id==17 ? half3(.863,.706,.45) : half3(.964,.331,.039);
                    float2 thread=uv*float2(1160,1480);
                    half2 weave=sin(thread)*saturate(1-fwidth(thread)*.32);
                    base=dye*(.889+.172*value+.044*(weave.x+weave.y));
                    detail=normalize(lerp(half3(0,0,1),detail,.18));
                    variance=.947+.106*tint;
                }
                else if(slate)
                {
                    base=lerp(half3(.032,.061,.103),half3(.104,.145,.161),tint)*(.46+1.28*value);
                }
                else if(canvas)
                {
                    base=(id==14 ? half3(.068,.179,.398) : half3(.874,.708,.501))*(.52+.74*value);
                }
                else if(foliage)
                {
                    base=lerp(half3(.012,.054,.026),half3(.156,.282,.043),tint)*(.48+value*3.45);
                }
                else if(mineral) base=lerp(base,value.xxx,.62)*half3(.65,.74,.89);
                else if(metal)
                {
                    base=(id==7 ? half3(.914,.482,.116) : id==9 ? half3(.467,.209,.073) :
                        half3(.075,.064,.061))*(.75+.46*value);
                }
                else if(id==12)
                {
                    float phase=uv.x*864-uv.y*478;
                    half braid=1-.268*pow(saturate(.5+.5*sin(phase)),4)*saturate(1-fwidth(phase)*.17);
                    base=half3(.49,.327,.186)*(.37+value)*braid;
                }
                else
                {
                    // Desaturate the fleet varnish toward silvered oak on the raised grain.
                    base=lerp(base,value.xxx,.5)*half3(.584,.686,.79);
                    // Grain splits and lighter, abraded edges run along each board.
                    float ridge=frac(uv.y*10.66667);
                    half wear=smoothstep(.326,.448,abs(ridge-.5));
                    half3 grain=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,
                        float2(.057+frac(uv.x*1.97+tint)*.87,.015+.06*frac(uv.y*36.7))).rgb;
                    base*=.55+.79*grain.r+.43*wear;
                    if(id==1 && p.y>.25) base*=.71;
                    if(id==3) base*=1.33;
                }
                if(_Offshore==2)
                {
                    // Salt bleaches canvas, oxidation collects near the waterline.
                    half wet=1-smoothstep(.05,1.21,p.y+value*.17+detail.y*.11);
                    if(metal)base=lerp(base,half3(.044,.17,.149),.16+.59*wet);
                    else if(canvas)base*=half3(.86,.79,.71)*(.89+.21*tint);
                    else base=lerp(base,base*.42+half3(.004,.028,.026),wet);
                }
                if(_Offshore==3 && id==9)base*=half3(1.39,.36,.26);
                base*=variance;
                half3 n=normalize(detail.x*i.t.xyz+detail.y*cross(face,i.t.xyz)*i.t.w+detail.z*face);
                half3 reflected=reflect(-view,n);
                half fresnel=pow(1-saturate(dot(n,view)),4);
                Light sun=GetMainLight(i.shadow);
                half shade=sun.distanceAttenuation*sun.shadowAttenuation;
                // The open front is lit by sky, the back by the tank. Respect the
                // eaves even on quality tiers without directional shadows.
                half inside=smoothstep(-7.8,-4.63,p.z)*(1-smoothstep(5.55,6.36,abs(p.x)))*
                    (1-smoothstep(2.92,4.81,p.y));
                if(_Residence.x>0)
                {
                    inside=smoothstep(-8.4,-4.43,p.z)*(1-smoothstep(_Residence.x-.45,_Residence.x+.1,abs(p.x)))*
                        (1-smoothstep(_Residence.y+3.49+_Residence.w,_Residence.y+4.32+_Residence.w,p.y));
                    if(slate)base*=half3(.73,1.63,3.37);
                    if(id==14)base*=half3(.77,1.27,1.42);
                    if(id==1 && p.y<_Residence.y+.14)base*=1.361;
                }
                if(_Offshore>.5)inside=0;
                half sky=1-inside*.68;
                half daylight=saturate(_BTS_SurfaceLight.x);
                half3 ambient=(SampleSH(n)+half3(.018,.024,.044))*sky;
                half3 direct=sun.color*shade*(.04+.86*saturate(dot(n,sun.direction)))*sky;
                half3 lamps=DiverFill(i.world,n);
                InputData inputData=(InputData)0;
                inputData.positionWS=i.world;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light light=GetAdditionalLight(lightIndex,i.world);
                    lamps+=light.color*light.distanceAttenuation*(.12+.88*saturate(dot(n,light.direction)));
                LIGHT_LOOP_END
                half3 lit=base*(ambient+direct+lamps/(1+.64*lamps))*ao;
                if(_Residence.x>0)
                {
                    float2 d=float2(p.x,p.z-(_Residence.x*.245-.04));
                    half lanternLight=1/(1+.118*dot(d,d));
                    half varnish=saturate(dot(n,half3(0,1,0)));
                    half warm=inside*(.29+.296*varnish+lanternLight*1.27);
                    lit+=base*half3(1.113,.71,.402)*warm*(.5+.5*ao);
                    if(id==0 || id==1 || id==3)
                    {
                        float plankY=p.y-_Residence.y;
                        if(_Residence.w>0 && plankY>4.025)plankY-=_Residence.w;
                        float shift=abs(d.x+Shore(reflected.xz).x*3.07+detail.y*.36);
                        half falloff=1/(1+shift*shift*2.39+.096*d.y*d.y);
                        if(abs(plankY)<.091)lit+=half3(.671,.29,.087)*(.092+fresnel*.59)*varnish*falloff*ao;
                        lit+=base*half3(.34,.23,.139)*saturate(1-abs(p.z+6.34)*.32);
                    }
                }
                if(_Residence.x==0 && id==2 && p.z>6.8) lit*=.33;
                float3 reef=abs(p-_CoralCentre.xyz);
                if(_Residence.x==0 && reef.x<.414 && reef.y<.429 && reef.z<.86)
                {
                    half ray=pow(saturate(.5+.5*sin(14*p.x+4*p.y+sin(8*p.z+_Time.y*.53))),3);
                    lit+=half3(.009,.327,.545)*(.32+ray*.72)*saturate(p.y-.26);
                    lit+=base*half3(.12,1.28,1.62);
                }
                lit+=base*(.46+.54*ao)*half3(3.25,1.23,.238)*bounce;
                if(foliage)lit+=base*(.051+.394*saturate(-dot(sun.direction,n))*daylight);
                half spark=pow(saturate(dot(reflected,sun.direction)),metal ? 83 : 39);
                half sheen=metal ? .44 : (canvas || foliage || upholstery ? .013 : .057);
                if(upholstery)
                {
                    lit+=base*pow(fresnel,.55)*.47;
                    fresnel*=.29;
                }
                half3 skySpec=lerp(half3(.114,.117,.153),half3(.59,.763,1),saturate(reflected.y+.23));
                lit+=skySpec*(.04+.81*daylight)*ao*sky*(sheen+fresnel*.19)*(metal ? base*1.44 : 1);
                lit+=sun.color*shade*spark*sheen*sky*2.32;
                if(id==7)lit+=base*(.136+.992*pow(saturate(1-abs(reflected.y-.36)*2.1),3))*(.31+.69*daylight);
                if(id==11)lit*=.64;
                if(_Offshore==0 && p.y<.26 && p.y>0 && n.y>.64 && abs(p.x)<7.51)
                {
                    // Broadened lamp reflections in the finish on the planks.
                    float2 slope=Shore(reflected.xz)/max(.045,reflected.y);
                    float2 arch=p.xz+slope*(2.11-p.y);
                    float2 wheel=p.xz+slope*(3.16-p.y);
                    float2 mooring=p.xz+slope*(1.08-p.y);
                    float2 d=(abs(arch)-float2(2.21,7.25))*float2(.91,.18);
                    float2 b=(wheel+float2(0,.58))*float2(.67,.19);
                    float2 m=(abs(mooring)-float2(1.71,11.77))*float2(1.26,.229);
                    half stripe=1/(1+dot(d,d)*5)+1.1/(1+dot(b,b)*5)+.82/(1+dot(m,m)*5);
                    half grainGloss=saturate(.31+value*1.29+detail.y);
                    lit+=half3(1,.399,.105)*stripe*(.087+fresnel*1.69)*ao*grainGloss;
                    // The high wheel lantern throws a long, broken highlight down the approach.
                    float axis=p.x+Shore(view.xz).x*min(11,abs(p.z+.58))*.46+detail.y*.72;
                    half path=saturate((-p.z-5)*.37)/(1+axis*axis*4.4);
                    lit+=half3(.67,.225,.048)*grainGloss*path*fresnel*ao;
                }
                if(_Petrel.w>0)lit=PetrelFinish(i.world,base,lit,n,view,ao,bounce,id);
                return half4(MixFog(lit,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
