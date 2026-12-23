Shader "BelowTheSurface/Abyssal angler"
{
    Properties
    {
        _Reveal("Reveal",Range(0,1))=1
        _Mirage("Lunar apparition",Float)=-1
        _Threat("Gape",Range(0,1))=0
        _Pulse("Bioluminescence",Float)=1
        _Bulb("Lantern position",Vector)=(0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../Shaders/WaterColumn.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Threat, _Pulse, _Reveal, _Mirage;
                float4 _Bulb;
            CBUFFER_END
            struct Attributes
            {
                float4 vertex: POSITION;
                float3 normal: NORMAL;
                float4 color: COLOR;
                float2 tissue: TEXCOORD0;
                float3 anchor: TEXCOORD1;
            };
            struct Surface
            {
                float4 clip: SV_POSITION;
                half3 colour: COLOR;
                float3 world: TEXCOORD0;
                half3 normal: TEXCOORD1;
                float2 tissue: TEXCOORD2;
                float3 anchor: TEXCOORD3;
            };
            Surface Vert(Attributes v)
            {
                Surface o;
                o.world=TransformObjectToWorld(v.vertex.xyz);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.colour=v.color.rgb*v.color.rgb;
                o.tissue=v.tissue;
                o.anchor=v.anchor;
                return o;
            }
            float Hash(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.1030,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float Noise(float2 p)
            {
                float2 f=frac(p), c=floor(p);
                f=f*f*(3-2*f);
                return lerp(lerp(Hash(c),Hash(c+float2(1,0)),f.x),
                            lerp(Hash(c+float2(0,1)),Hash(c+1),f.x),f.y);
            }
            half4 Frag(Surface i):SV_Target
            {
                float3 V=GetWorldSpaceViewDir(i.world);
                float depth=length(V);
                V/=max(.001,depth);
                float3 N=normalize(i.normal);
                if(dot(N,V)<0) N=-N;
                float3 D=_Bulb.xyz-i.world;
                float3 L=normalize(D);
                float rim=pow(1-saturate(dot(N,V)),3);
                float spec=pow(saturate(dot(N,normalize(L+V))),26);
                float lit=saturate(dot(L,N))/(.58+dot(D,D));
                float3 cyan=_Mirage>=0 ? float3(1,.014,.037) : float3(.09,.82,1);
                float3 c=i.colour;
                float power=i.tissue.y;
                float kind=i.tissue.x;
                if(kind<.5)
                {
                    // Use the rest pose for grain, striations and the tiny luminous pores.
                    float2 uv=float2(abs(i.anchor.x)-i.anchor.z*.71,i.anchor.y+.29*i.anchor.z);
                    float n=Noise(uv*6);
                    float folds=Noise(float2(uv.x*14,uv.y*43)+n*3);
                    float pores=Noise(uv*87);
                    float stripe=pow(saturate(1-abs(folds-.57)*6),3);
                    float surface=.15+.48*n+.37*folds+.22*pores;
                    c*=surface*(.39+lit*3.2+max(0,N.y)*.34);
                    c+=cyan*(rim*.088+lit*(spec*.48+stripe*.10)+.016*pow(pores,8));
                    c+=cyan*smoothstep(.84,.99,pores)*smoothstep(.55,.79,n)*.62*_Pulse;
                    float3 eye=float3(abs(i.anchor.x),i.anchor.yz)-float3(.8,.74,-.29);
                    c+=float3(1,.129,.012)*saturate(1-length(eye)*3.8)*(.17+.36*_Threat);
                    float channel=abs(abs(i.anchor.x)-1.3);
                    c+=cyan*.038*_Threat*(1-smoothstep(0,.8,channel+abs(i.anchor.y)+abs(i.anchor.z+1.62)));
                }
                else if(kind<1.5)
                {
                    float tissue=Noise(i.anchor.xy*19);
                    float recess=saturate(-i.anchor.z*.71);
                    float ridges=sin(recess*46+tissue*3);
                    c*=.18+tissue*.51+_Threat*.37;
                    c+=float3(.22,.003,.046)*_Threat*pow(saturate(1-abs(recess-.48)*2),2)
                        *(.5+tissue)*(.7+.3*ridges);
                }
                else if(kind<2.5)
                {
                    float root=smoothstep(.08,.64,abs(i.anchor.y));
                    float facet=saturate(dot(N,normalize(float3(-.68,.56,.35))));
                    c*=power*(.13+.44*lit+.32*_Threat+.5*facet+.18*rim)*(1-.79*root);
                    c+=float3(.072,.005,.014)*root;
                    c+=cyan*(.2*spec+.057*rim+.05*power);
                }
                else if(kind<3.5)
                    c*=power*(.69+_Threat*2.87)*(.8+.3*sin(i.anchor.z*4+_Time.y*3));
                else if(kind<4.5)
                {
                    float v=saturate(dot(N,V));
                    float fleck=Noise(i.anchor.xy*110);
                    c*=power*(.16+v*v*(1.2+_Threat*3.9+fleck*2)+spec*2);
                    c.g+=.31*pow(v,5)*fleck;
                }
                else
                    c=(c+float3(.34,.24,.14)*(1-rim))*power*_Pulse*6;
                if(_Mirage>=0)
                {
                    // Dissolve from the tail towards the eyes in ragged currents.
                    float2 skin=float2(i.anchor.x+.6*i.anchor.z,i.anchor.y-.17*i.anchor.z);
                    float erosion=.39*Noise(skin*6)+.23*Noise(skin*29)+.18*Hash(floor(i.clip.xy))+
                        .18*saturate(-i.anchor.z*.36);
                    clip(_Mirage-erosion);
                    float heat=dot(c,float3(.4,.45,.15));
                    c=lerp(c,heat*float3(1.6,.058,.089),kind>1.5 && kind<2.5 ? .18 : .81);
                    c+=float3(.78,.008,.021)*rim*rim*(.19+.7*_Threat);
                }
                float arrival=kind>4.5 ? 1 : kind>3.5 ? saturate(_Reveal*2) : _Reveal;
                c=lerp(c*.014,c,arrival);
                if(_BTS_WaterColumn.w>.5)
                {
                    half3 glow=kind>2.5 ? c : cyan*lit*power*.39*arrival;
                    return half4(SubmergedSurface(i.world,N,i.colour*arrival,c,glow),1);
                }
                float haze=1-exp2(-max(.00462,unity_FogParams.x*unity_FogParams.x)*depth*depth);
                return half4(lerp(c,unity_FogColor.rgb*.34,haze),1);
            }
            ENDHLSL
        }
    }
}
