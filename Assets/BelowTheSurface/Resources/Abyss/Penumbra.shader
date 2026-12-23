Shader "BelowTheSurface/Penumbra"
{
    Properties
    {
        _Opacity("Visibility",Float)=1
        _Clock("Tide",Float)=0
        _Opening("Response",Float)=1
        _Mist("Falloff",Float)=.052
        _Suit("Suit",Float)=0
        _Hunter("Living skin",Float)=0
        _Gape("Mandible",Float)=0
        _Wreck("Sunken wood",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+20" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../Shaders/WaterColumn.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Opacity,_Clock,_Opening,_Mist,_Suit,_Wreck,_Hunter,_Gape;
            CBUFFER_END

            struct Vary { float4 clip:SV_POSITION; float3 world:TEXCOORD0; float3 n:TEXCOORD1;
                float4 pigment:COLOR; float3 local:TEXCOORD2; float4 board:TEXCOORD3; };
            Vary Vert(float3 p:POSITION,float3 n:NORMAL,float4 c:COLOR,float3 flex:TEXCOORD0,float4 board:TEXCOORD1)
            {
                Vary v;
                if (_Suit<.5)
                {
                    float t=_Clock*1.38+p.z*.86+p.y*.24;
                    if(_Hunter>.5)
                    {
                        float tail=1-smoothstep(-1,.28,p.z);
                        p.x+=tail*.16*sin(_Clock*2.84+p.z*3.5);
                        p.y+=tail*.085*cos(_Clock*2+p.z*4);
                        p.y+=flex.z*(.014*sin(_Clock*4)+_Gape*.087);
                    }
                    p.y+=flex.x*sin(t+abs(p.x)*.58);
                    p.x+=flex.y*sin(t*.7);
                }
                v.local=p;
                v.board=board;
                v.world=TransformObjectToWorld(p);
                v.clip=TransformWorldToHClip(v.world);
                v.n=TransformObjectToWorldNormal(n);
                v.pigment=_Suit>.5 ? float4(.093,.195,.239,0) : c;
                return v;
            }

            float speckle(float2 p)
            {
                float3 t=frac(p.xyx*float3(.1031,.1030,.0973));
                t+=dot(t,t.yzx+33.33);
                return frac((t.x+t.y)*t.z);
            }
            float flecks(float2 p)
            {
                float2 q=floor(p),t=frac(p);
                t=t*t*(3-2*t);
                return lerp(lerp(speckle(q),speckle(q+float2(1,0)),t.x),
                            lerp(speckle(q+float2(0,1)),speckle(q+1),t.x),t.y);
            }
            half4 Frag(Vary v):SV_Target
            {
                float3 toEye=GetCameraPositionWS()-v.world;
                float dist=length(toEye);
                float noise=frac(52.982*frac(dot(floor(v.clip.xy),float2(.06711,.005837))));
                clip(_Opacity*smoothstep(.24,1.12,dist)-noise-.0001);
                float3 n=normalize(v.n);
                if(_Wreck>.5)
                {
                    float3 plane=normalize(cross(ddy(v.world),ddx(v.world)));
                    n=normalize(n*.22+plane*sign(dot(plane,toEye))*.78);
                }
                float rim=pow(saturate(1-abs(dot(n,normalize(toEye)))),2);
                float3 p=v.local;
                float wave=_Wreck>.5 ? 0 : sin(p.y*12+sin(p.x*3+p.z*4)+sin(p.z*10)*.42);
                float shade=.53+.78*saturate(n.y*.72+n.x*.23+.45)+.042*floor(2*wave);
                float lamp=saturate(1-length(v.world-_BTS_DiverLight.xyz)*_BTS_DiverLight.w);
                shade+=saturate(_BTS_DiverLightColor.b)*lamp;
                float shine=v.pigment.a;
                float pulse=.88+.12*sin(_Clock*1.8+p.z*1.65);
                if(shine>2) shine=1.8*smoothstep(.12,.75,sin(_Clock*.41+p.x*3.02+p.z*6.8));
                float3 surface=v.pigment.rgb*(shade+max(0,shine)*_Opening*pulse);
                if(_Hunter>.5)
                {
                    float2 coord=float2(p.x*6+p.y*3.4,p.z*7+p.y*4);
                    float veins=flecks(coord*2.1+wave*.24);
                    float scales=abs(frac(coord.y+sin(coord.x*6)*.21)-.5);
                    float ridge=(1-smoothstep(.015,.13,scales))*.23;
                    surface*=.73+veins*.58+ridge;
                    float sheen=pow(saturate(dot(n,normalize(float3(-.52,.76,.33)))),4);
                    surface+=float3(.076,.144,.178)*(ridge+veins*.37+sheen*.72);
                    surface+=v.pigment.rgb*max(0,shine)*.34;
                }
                if(shine<-.5)
                {
                    float2 uv=p.xy/float2(2.67,2.74);
                    float d=length(uv);
                    float a=atan2(uv.y,uv.x);
                    float filaments=.49+.22*sin(73*a+6*d)+.18*sin(149*a-4*d)+.11*sin(225*a+8*d);
                    float pupil=length(uv*float2(3.7+.6*sin(_Clock*.65),1.69));
                    float3 gold=lerp(float3(.22,.059,.011),float3(1.32,.69,.13),filaments);
                    gold*=.8+.34*cos(d*4)+.18*sin(34*d+filaments);
                    gold*=1-smoothstep(.81,1,d);
                    surface=lerp(gold,surface,smoothstep(.96,1.06,d));
                    surface=lerp(float3(.002,.004,.006),surface,smoothstep(.95,1,pupil));
                    surface+=float3(.065,.145,.155)*smoothstep(.04,.81,uv.y);
                }
                if(_Wreck>.5)
                {
                    // Project on the dominant face to avoid stretched streaks on end walls.
                    float3 axis=abs(n);
                    float2 reef=axis.y>max(axis.x,axis.z) ? p.xz : (axis.x>axis.z ? p.zy : p.xy);
                    float patchiness=flecks(reef*2.5);
                    float damage=flecks(reef*17.0);
                    float grit=flecks(reef*49.0);
                    float wet=patchiness*.62+damage*.23+grit*.15;
                    float moss=smoothstep(.51,.78,wet+.09*n.y)*saturate(1-shine);
                    float3 substrate=surface;
                    if(v.board.z>.75 && v.board.z<1.25)
                    {
                        float seed=v.board.w;
                        float2 uv=v.board.xy;
                        float2 knot=float2(frac(uv.x*.56+seed*.161)-.5,uv.y*2.1+.18*sin(seed*4));
                        float distK=length(knot);
                        float warp=.058*knot.y/(distK+.04);
                        float strand=(uv.y+warp)*167+seed+flecks(uv*float2(4,23)+seed)*4;
                        float rings=sin(strand)+.42*sin(2.9*strand);
                        float lines=1-smoothstep(.6,3.0,fwidth(strand));
                        float split=1-smoothstep(.008,.032,distK);
                        float edge=smoothstep(.072,.10,abs(v.board.z-1));
                        substrate*=.72+.11*lines*rings+.23*(damage-.5)-.5*split;
                        substrate+=float3(.18,.105,.04)*edge*wet*shade;
                        substrate*=1-.49*smoothstep(.64,.82,wet);
                    }
                    else
                    {
                        substrate*=.37+.57*wet+.25*grit;
                        if(v.board.z>1.5)
                        {
                            float lip=smoothstep(.21,.275,abs(v.board.x));
                            substrate+=float3(.04,.092,.092)*lip*grit;
                        }
                    }
                    substrate=lerp(substrate,float3(.024,.135,.084)*shade,.47*moss);
                    substrate+=float3(.08,.076,.038)*smoothstep(.76,.89,grit)*moss;
                    surface=lerp(substrate,surface*.72,saturate(v.pigment.a*3.0));
                }
                surface+=rim*float3(.094,.204,.25)*(1-.82*_Wreck);
                surface+=float3(.014,.046,.064)*saturate(.64+n.y*.64)*saturate(1-shine);
                if(_Hunter>.5 && shine<0)
                    surface=lerp(surface,v.pigment.rgb*(.38+.37*shade),saturate(-shine*5));
                if(_BTS_WaterColumn.w>.5)
                {
                    half3 glow=v.pigment.rgb*saturate(shine)*_Opening*pulse;
                    return half4(SubmergedSurface(v.world,n,v.pigment.rgb,surface,glow),1);
                }
                float fade=exp2(-1.44*pow(dist*_Mist,2));
                return half4(lerp(unity_FogColor.rgb,surface,fade),1);
            }
            ENDHLSL
        }
    }
}
