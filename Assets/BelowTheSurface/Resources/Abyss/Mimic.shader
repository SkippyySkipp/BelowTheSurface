Shader "BelowTheSurface/Belljaw"
{
    Properties
    {
        _Paint("Scale and enamel",2D)="white"{}
        [Normal] _NormalMap("Dermal relief",2D)="bump"{}
        _Surface("Occlusion / Roughness / Light organs",2D)="white"{}
        _Opacity("Presence",Float)=1
        _Gape("Strike",Float)=1
        _Clock("Swim clock",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../Shaders/WaterColumn.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Opacity,_Gape,_Clock;
            CBUFFER_END
            TEXTURE2D(_Paint); SAMPLER(sampler_Paint);
            TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
            TEXTURE2D(_Surface); SAMPLER(sampler_Surface);


            struct Input
            {
                float3 p:POSITION;
                float3 n:NORMAL;
                float4 t:TANGENT;
                float2 uv:TEXCOORD0;
                float2 rig:TEXCOORD1;
            };
            struct Vary
            {
                float4 clip:SV_POSITION;
                float3 world:TEXCOORD0;
                float3 n:TEXCOORD1;
                float4 t:TEXCOORD2;
                float2 uv:TEXCOORD3;
                float phase:TEXCOORD4;
            };
            float2 Turn(float2 v,float a)
            {
                float s,c;
                sincos(a,s,c);
                return float2(c*v.x-s*v.y,s*v.x+c*v.y);
            }
            Vary Vert(Input v)
            {
                Vary o;
                float3 p=v.p;
                // Second UV stores signed jaw hinge weight and independent fin /
                // lantern motion. Rotate the tooth bases and their frames together.
                float tick=_Clock*2.65;
                float close=1-saturate(_Gape+.045*sin(tick*1.72));
                float jaw=close*(v.rig.x>0?.215:.37)*v.rig.x;
                float2 hinge=float2(-.107,.245);
                p.yz=Turn(p.yz-hinge,jaw)+hinge;
                v.n.yz=Turn(v.n.yz,jaw);
                v.t.yz=Turn(v.t.yz,jaw);
                float trailing=smoothstep(.08,1.8,-p.z);
                float curl=trailing*.26*sin(tick+p.z*2.43);
                p.xz=Turn(p.xz,curl);
                v.n.xz=Turn(v.n.xz,curl);
                v.t.xz=Turn(v.t.xz,curl);
                float fin=max(0,v.rig.y);
                float lure=max(0,-v.rig.y);
                p.y+=fin*.68*cos(tick+p.z*2.1)+.027*lure*cos(tick);
                p.x+=lure*.068*sin(tick*.78)+.04*trailing*cos(tick);
                o.uv=v.uv;
                o.world=TransformObjectToWorld(p);
                o.n=TransformObjectToWorldNormal(v.n);
                o.t=float4(TransformObjectToWorldDir(v.t.xyz),v.t.w*GetOddNegativeScale());
                o.phase=p.z*3.7+tick;
                o.clip=TransformWorldToHClip(o.world);
                return o;
            }

            half4 Frag(Vary v):SV_Target
            {
                float3 toEye=GetWorldSpaceViewDir(v.world);
                float dist=length(toEye);
                float dither=frac(52.982*frac(dot(floor(v.clip.xy),float2(.06711,.005837))));
                clip(_Opacity*smoothstep(.17,.67,dist)-dither-.0001);
                float3 eye=toEye/max(.0001,dist);
                half3 paint=SAMPLE_TEXTURE2D(_Paint,sampler_Paint,v.uv).rgb;
                half3 m=SAMPLE_TEXTURE2D(_Surface,sampler_Surface,v.uv).rgb;
                half3 relief=UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap,sampler_NormalMap,v.uv));
                float3 n=normalize(v.n);
                float3 t=normalize(v.t.xyz-n*dot(n,v.t.xyz));
                n=normalize(n*relief.z+.86*(t*relief.x+cross(n,t)*v.t.w*relief.y));
                if(dot(n,eye)<0)n=-n;
                half facing=saturate(dot(n,eye));
                half rim=pow(1-facing,3);
                half3 key=normalize(half3(-.48,.81,.43));
                half3 back=normalize(half3(.67,.48,-.66));
                half diffuse=saturate(.28+.72*dot(n,key));
                half bounce=saturate(dot(n,back));
                half lamp=saturate(1-length(v.world-_BTS_DiverLight.xyz)*_BTS_DiverLight.w)
                          *saturate(_BTS_DiverLightColor.b);
                half wet=1-saturate(m.g);
                half sharpness=lerp(16,225,wet*wet);
                half glint=pow(saturate(dot(n,normalize(key+eye))),sharpness);
                half flank=pow(saturate(dot(n,normalize(back+eye))),sharpness*.61);
                half3 light=half3(.35,.445,.54)+diffuse*half3(1.06,1.22,1.24)+
                            bounce*half3(.13,.35,.42)+lamp*facing*.68;
                half3 col=paint*light*m.r;
                col+=half3(.53,.88,.97)*m.r*wet*wet*(glint*.76+flank*.53+lamp*pow(facing,sharpness)*.46);
                col+=half3(.063,.252,.305)*m.r*(.26+1.68*bounce)*rim;
                half3 glow=paint*m.b*(1.2+.14*sin(v.phase)+.17*_Gape);
                if(_BTS_WaterColumn.w>.5)
                {
                    // Only the organs and wet edges catch the lure at close range.
                    // The dark body remains under the same attenuation as the reef.
                    half nearLight=1-smoothstep(3,8,dist);
                    glow*=1+2.1*nearLight*(1-_BTS_WaterColumn.x);
                    glow+=half3(.021,.097,.154)*m.r*wet*(rim+.18)*nearLight;
                    half3 wetColor=SubmergedSurface(v.world,n,paint*m.r,col,glow);
                    half organ=saturate(5*paint.r*m.b)*nearLight*WaterTransmission(dist);
                    wetColor+=half3(.23,.043,.003)*organ;
                    return half4(wetColor,1);
                }
                col+=glow;
                return half4(lerp(unity_FogColor.rgb,col,exp2(-1.44*pow(dist*.061,2))),1);
            }
            ENDHLSL
        }
    }
}
