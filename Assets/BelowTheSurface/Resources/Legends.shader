Shader "BelowTheSurface/Legends"
{
    Properties
    {
        _Swim ("Turn, pitch, drive, stroke", Vector) = (0,0,0,0)
        _Species ("Shape", Float) = 0
        _Beat ("Clock", Float) = 0
        _Phase ("Intent", Float) = 0
        _Gape ("Review jaw", Float) = -1
        _Strike ("Strike", Float) = 0
        _Lunge ("Lunge", Float) = 0
        _Life ("Reveal", Float) = 1
        _Preview ("Studio", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+25" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../Shaders/WaterColumn.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Swim;
            float _Species, _Beat, _Life, _Phase, _Preview,_Strike,_Gape,_Lunge;
            CBUFFER_END
            struct Input { float4 position:POSITION; float3 normal:NORMAL; half4 color:COLOR; float2 uv:TEXCOORD0; float4 pivot:TEXCOORD1; float4 data:TEXCOORD2; };
            struct Varying { float4 position:SV_POSITION; float3 ws:TEXCOORD0; float3 n:TEXCOORD1; half4 color:COLOR; float3 skin:TEXCOORD2; float kind:TEXCOORD3; float along:TEXCOORD4; };
            // Hinge and palate are rigid. The intervening cheek strips carry
            // continuously graded angles. +X rotation opens toward the seabed.
            float2 bend(float2 v,float a)
            {
                float s,c; sincos(a,s,c);
                return float2(c*v.x-s*v.y,s*v.x+c*v.y);
            }
            Varying vert(Input v)
            {
                Varying o;
                float3 p=v.position.xyz,n=v.normal;
                o.skin=p;
                float t=_Beat;
                float head=v.data.x;
                float breath=.5-.5*cos(t*1.47+head*1.91);
                float rest=smoothstep(.23,.95,breath)*(_Species==2?.39:(_Species==4?.085:.165));
                float bite=_Gape<0?lerp(rest,1,_Strike):_Gape;
                // Long fangs recline inside the palate before the lips meet.
                if(v.data.y==3 || v.data.y==9) {
                    p.y=lerp(v.data.w,p.y,lerp(.27,1,smoothstep(.01,.21,bite)));
                }
                if(v.data.y==9) {
                    float fold=1.12*(1-smoothstep(.08,.75,bite));
                    p.yz=v.data.wz+bend(p.yz-v.data.wz,fold);
                    n.yz=bend(n.yz,fold);
                }
                float hinge=v.pivot.w*bite;
                // The underside of the shark's throat stretches between the
                // moving chin and stationary gills. Keep the rear skin in place.
                if(_Species==0 && v.data.y==1 && hinge>0) {
                    float chin=smoothstep(0,2.14,p.z-v.pivot.z);
                    hinge*=lerp(1.0,chin,smoothstep(.02,.62,v.pivot.y-p.y));
                }
                if(abs(hinge)>.00001) {
                    p.yz=v.pivot.yz+bend(p.yz-v.pivot.yz,hinge);
                    n.yz=bend(n.yz,hinge);
                    if(_Species==0) {
                        float upper=saturate(-v.pivot.w*5.72958)*smoothstep(0,1.65,v.position.z-v.pivot.z);
                        p.z+=upper*.29*sin(PI*.75*bite);
                        p.y-=upper*.095*bite;
                    }
                }
                if(_Species==2 && v.data.y==6 && v.data.z>.5) p.z+=.65*smoothstep(.38,.85,bite);
                // Gaze rotates about the neck, with a slower wave passing aft.
                // Read the rest position for weights so opening a jaw doesn't
                // detach the teeth or change the head's blend region.
                float3 restPos=v.position.xyz;
                float turn=_Swim.x, pitch=_Swim.y, drive=_Swim.z;
                float swim=_Swim.w;
                float flow=swim+_Beat*.17;
                float breathing=sin(1.23*t+p.z*.3);
                if(_Species==0 || _Species==5) {
                    bool shark=_Species==0;
                    float lengthM=shark?17.2:25.8;
                    float along=saturate(-restPos.z/lengthM);
                    float neck=shark?3.4:4.2;
                    float gaze=smoothstep(-neck*1.65,-neck*.62,restPos.z);
                    float nod=-gaze*(clamp(pitch*.51,-.46,.43)+.033*sin(flow*1.39));
                    float look=-gaze*.57*turn;
                    p.yz=float2(0,-neck)+bend(p.yz-float2(0,-neck),nod);
                    p.xz=float2(0,-neck)+bend(p.xz-float2(0,-neck),look);
                    n.yz=bend(n.yz,nod);
                    n.xz=bend(n.xz,look);

                    // Arc length is conserved on a turn. Each cross section
                    // follows the tangent rather than sweeping like a stiff rod.
                    float arc=turn*along*(shark?2.7:2.35);
                    float halfArc=.5*arc;
                    float wave=flow*(shark?2.14:1.53)-along*5.3;
                    float amp=(shark?1.5:2.13)*along*along*(1+.44*drive);
                    float flex=-5.3*amp*cos(wave)/lengthM;
                    float2 spine=bend(float2(0,p.z),halfArc)*(1-halfArc*halfArc/6);
                    p.xz=spine+bend(float2(p.x,0),arc+flex);
                    p.x+=amp*sin(wave);
                    n.xz=bend(n.xz,arc+flex);
                    float fin=smoothstep(2.5,shark?6:10,abs(restPos.x));
                    p.y+=.13*breathing+fin*.41*sin(flow*1.51+restPos.z*.16);
                    float bank=-.29*turn*(1-.55*along)+.025*sin(flow*1.72);
                    // Roll about the local backbone even at full tail deflection.
                    float2 axis=float2(spine.x+amp*sin(wave),0);
                    p.xy=axis+bend(p.xy-axis,bank);
                    n.xy=bend(n.xy,bank);
                } else if(_Species==1) {
                    float r=length(restPos.xy);
                    float arm=smoothstep(1.65,7,r);
                    float pulse=sin(flow*1.58-restPos.z*.19);
                    float sweep=flow*1.56+restPos.z*.46+restPos.x*.27-r*.43;
                    float roll=.15*arm*sin(sweep)-turn*.37;
                    p.xy=bend(p.xy,roll);n.xy=bend(n.xy,roll);
                    float mantle=smoothstep(2,7,-restPos.z);
                    p.xy*=1+mantle*.085*pulse-arm*(.136*bite+.055*sin(sweep));
                    p.z+=arm*(1.04*cos(sweep)+bite*.62)+.24*pulse;
                    float aim=clamp(pitch*.36,-.35,.35)*(1-mantle);
                    p.yz=bend(p.yz,-aim);n.yz=bend(n.yz,-aim);
                    float swing=turn*(mantle*1.13-.5);
                    p.xz=bend(p.xz,swing);n.xz=bend(n.xz,swing);
                } else if(_Species==2 && head>0) {
                    float neck=smoothstep(-4.7,-1.26,restPos.z);
                    float phase=flow*1.31+head*2.41;
                    float side=(head-3.5)*2.54;
                    float high=fmod(head,2)>.5?.42:3.36;
                    float scan=.21*sin(phase*.64)+.09*cos(phase*1.41);
                    float gaze=neck*(-.68*turn+scan*(1-.76*bite)+side*(.024+.039*bite));
                    float nod=neck*(clamp(-.56*pitch,-.44,.51)+.154*cos(phase));
                    p.xz=float2(side,-2)+bend(p.xz-float2(side,-2),gaze);
                    n.xz=bend(n.xz,gaze);
                    p.yz=float2(high,-1.7)+bend(p.yz-float2(high,-1.7),nod);
                    n.yz=bend(n.yz,nod);
                    p.y+=neck*.45*sin(phase);
                    p.z+=neck*(.51*cos(phase)+.39*bite);
                    p.x+=neck*.44*sin(phase*.84);
                } else if(_Species==3) {
                    float aft=smoothstep(1,14,-restPos.z);
                    float wave=flow*1.27+restPos.x*.41+restPos.z*.34;
                    float gaze=turn*(1.37*aft-.59);
                    float nod=(1-aft)*clamp(-pitch*.49,-.42,.42);
                    p.yz=float2(0,-2)+bend(p.yz-float2(0,-2),nod);
                    n.yz=bend(n.yz,nod);
                    p.xz=float2(0,-2)+bend(p.xz-float2(0,-2),gaze);
                    n.xz=bend(n.xz,gaze);
                    p.y+=aft*.88*sin(wave)+.17*breathing;
                    p.x+=aft*1.32*cos(wave*.83);
                    p.z+=aft*1.08*sin(flow*.95+restPos.x*.47);
                } else if(_Species==4 || _Species==6) {
                    bool monk=_Species==4;
                    float wing=(!monk && head==3)?smoothstep(3.7,14,abs(restPos.x)):0;
                    float frond=(!monk && abs(head)==1)?1:0;
                    float veil=frond*(1-smoothstep(-1,2.74,restPos.y));
                    float nod=clamp(-pitch*.52,-.51,.49)+.075*sin(flow*.94);
                    float glance=-turn*.64+.065*cos(flow*1.39);
                    float mask=monk?(head==1?1:smoothstep(3.1,4.4,restPos.y)):
                        (head==2?1:frond*(1-.71*veil));
                    float2 pivot=monk?float2(4.35,-1.05):float2(2.5,-1.48);
                    p.yz=pivot+bend(p.yz-pivot,nod*mask);
                    n.yz=bend(n.yz,nod*mask);
                    p.xz=float2(0,pivot.y)+bend(p.xz-float2(0,pivot.y),glance*mask);
                    n.xz=bend(n.xz,glance*mask);
                    p.x+=veil*(head*1.48*bite+.38*sin(1.81*flow+p.y+.63*restPos.x));
                    float drift=(1-mask)*smoothstep(1,6,-restPos.y);
                    p.xz=bend(p.xz,drift*(.19*sin(flow*.92+p.y*.39)+.74*turn));
                    p.z+=wing*2.2*sin(flow*1.21+.23*p.y-.14*abs(p.x));
                    p.y+=.32*sin(flow*1.09)+wing*1.35*cos(flow*1.21-.19*abs(p.x));
                    float reach=smoothstep(2.6,5,abs(restPos.x))*(1-wing)*(1-mask);
                    p.z+=reach*(.52*sin(1.32*flow+.53*p.y+.19*p.x)+.93*bite);
                    p.y+=reach*.43*cos(1.12*flow+.28*p.x);
                } else if(_Species==7) {
                    float u=saturate(length(p.xz)/3.6);
                    float curl=.48*sin(.94*t+u*3.24)+.23*p.y;
                    p.xz=bend(p.xz,curl);n.xz=bend(n.xz,curl);
                    p.xz*=.065+.915*bite+.68*u*u*(1-bite);
                    p.y+=.17*sin(t*3+length(p.xz)*4)+.4*(1-bite);
                } else if(_Species==8) {
                    p.xz+=smoothstep(-2.6,2.8,p.y)*.32*float2(sin(t*.84+p.z+.8*p.y),cos(t+p.x));
                }
                if(v.data.y==10) {
                    p.xz+=v.uv.y*.53*float2(sin(1.31*t-p.y*1.43),cos(1.12*t-p.y));
                }
                o.along=v.uv.y;
                p.xz+=v.uv.x*float2(sin(1.56*t+p.y+p.x),cos(1.22*t+p.z));
                if(_Species<7)p.z+=_Lunge*smoothstep(-10,0,p.z);
                o.ws=TransformObjectToWorld(p);
                o.position=TransformWorldToHClip(o.ws);
                o.n=TransformObjectToWorldNormal(n);
                o.color=v.color;
                o.kind=v.data.y;
                return o;
            }
            float grain(float3 p)
            {
                p=frac(p*.1031); p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float noise3(float3 p)
            {
                float3 a=floor(p),b=frac(p);
                b=b*b*(3-2*b);
                float3 x=float3(1,0,0),y=x.zxy,z=x.yzx;
                return lerp(lerp(lerp(grain(a),grain(a+x),b.x),lerp(grain(a+y),grain(a+x+y),b.x),b.y),
                            lerp(lerp(grain(a+z),grain(a+x+z),b.x),lerp(grain(a+y+z),grain(a+x+y+z),b.x),b.y),b.z);
            }
            half4 frag(Varying i, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                if(_Preview<.5 && InCabinAir(i.ws))discard;
                float3 ray=GetCameraPositionWS()-i.ws;
                float dist=length(ray);
                float reveal=(_Species>=10?1.0:_Life)*smoothstep(.22,1.24,dist);
                float threshold=frac(52.982*frac(dot(floor(i.position.xy),float2(.06711056,.00583715))));
                clip(reveal-threshold-.00001);
                float3 n=normalize(i.n)*IS_FRONT_VFACE(face,1,-1);
                float3 v=normalize(ray);
                float3 key=normalize(float3(-.43,.81,.51));
                float3 p=_Species==10?i.ws:i.skin;
                if(i.kind==10){
                    p.y-=_Beat*1.46;
                    clip((1-i.along)*(.24+.85*noise3(p*2.13))-threshold);
                }
                n*=dot(n,v)<0?-1:1;
                float m=noise3(p*1.74);
                float fine=noise3(p*9+2.9*m);
                float large=noise3(p*.65+fine*.28);
                float height=.23*m+.18*large+.09*fine;
                float stipple=smoothstep(.64,.85,fine)*smoothstep(.31,.8,m);
                float3 paint=i.color.rgb;
                float gloss=.32;
                if(i.kind>1.5 && i.kind<2.5) {
                    float2 st=float2(p.x*.78+p.z*1.03,p.y+.31*p.z+.23*p.x)*3.5;
                    st.x+=.5*floor(st.y);
                    float2 cell=frac(st)-.5;
                    float scales=smoothstep(.49,.55,length(float2(cell.x,cell.y*.71-.22)));
                    height+=scales*.23;
                    paint*=1-.37*scales;
                }
                if(i.kind>.5 && i.kind<2.5) {
                    float mottling=lerp(.51,1.36,large)+.25*(m-.5);
                    if(_Species==0)mottling=lerp(.84,1.17,large);
                    paint*=mottling;
                    paint+=float3(.048,.06,.058)*stipple*.62;
                }
                if(i.kind>2.5 && i.kind<4.5) {height*=.18;gloss=.88;}
                if(i.kind>5.5 && i.kind<6.5) {paint*=.6+.46*m;gloss=.48;}
                if(i.kind>7.5 && i.kind<8.5) {paint*=.4+.65*fine+.46*m; height*=1.51;gloss=.13;}
                float3 dp1=ddx(i.ws),dp2=ddy(i.ws),r1=cross(dp2,n),r2=cross(n,dp1);
                float det=dot(dp1,r1);
                float3 bump=ddx(height)*r1+ddy(height)*r2;
                n=normalize(n-sign(det)*bump*(.034/max(.00001,abs(det))));
                float lines=fine*1.4-.7;
                float glow=i.color.a;
                float rim=pow(1-saturate(dot(n,v)),3);
                float light=saturate(.54+.46*dot(n,key));
                float2 net=i.ws.xz+i.ws.y*.35;
                float water=sin(dot(net,float2(1.7,1.2))+_Beat*.64)+cos(dot(net,float2(-1,1.6))-_Beat*.71);
                float shine=pow(saturate(1-abs(water)),5)*saturate(n.y);
                float3 color=paint*(.26+light*light*1.31+shine*.36);
                bool submerged = _Preview<.5 && _BTS_WaterColumn.w>.5;
                if(_Preview<.5 && !submerged)color+=paint*DiveBeams(i.ws,n);
                color+=float3(.16,.43,.52)*pow(saturate(dot(n,normalize(v+key))),24)*(gloss+.11*lines);
                color+=float3(.07,.33,.43)*rim*.56;
                float flare=1.17+.25*sin(_Beat*2.3+p.y*1.6);
                if(_Species<8 && (_Phase==1 || _Phase==2)) {
                    float red=_Phase==2?1.18+.17*sin(_Beat*5):.48;
                    color+=float3(.38,.025,.012)*red*(.035+rim*.63);
                    paint=lerp(paint,float3(1,.046,.012),.86);
                }
                if(submerged)
                {
                    float3 response=SubmergedSurface(i.ws,n,i.color.rgb,color,paint*glow*flare);
                    if(_Species>=10)response=lerp(WaterScatter(v),response,_Life);
                    return half4(response,1);
                }
                color+=paint*glow*flare;
                float optical=dist*min(unity_FogParams.x*.69,lerp(.076,.044,saturate(glow)));
                if(_Preview<.5)color=lerp(unity_FogColor.rgb,color,exp2(-optical*optical)*(_Species>=10?_Life:1.0));
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
