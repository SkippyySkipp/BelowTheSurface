Shader "BelowTheSurface/Cetaceans"
{
    Properties {
        _Skin("Pigment",2D)="white"{}
        _Finish("Scars Roughness Occlusion",2D)="white"{}
        _Normal("Tangent normal",2D)="bump"{}
        _Pose("Length Beat Jaw Stroke",Vector)=(14,0,0,1)
        _Flukes("Fluke chips",Float)=0
        _Bend("Bank Arch Scars Visibility",Vector)=(0,0,0,1)
    }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        Pass {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../Shaders/WaterColumn.hlsl"
            TEXTURE2D(_Skin); SAMPLER(sampler_Skin);
            TEXTURE2D(_Normal); TEXTURE2D(_Finish);
            CBUFFER_START(UnityPerMaterial)
                float4 _Pose, _Bend;
                float _Flukes;
            CBUFFER_END
            struct Out {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 normal:TEXCOORD1;
                half4 tangent:TEXCOORD2;
                float2 uv:TEXCOORD3;
                half fog:TEXCOORD4;
                float2 fluke:TEXCOORD5;
            };
            // Dorso-ventral travelling stroke with a stiff skull and flexible peduncle.
            float2 spine(float u)
            {
                float tail=smoothstep(.33,1.08,u);
                float wave=sin(_Pose.y-5*u)*tail*tail*.098*_Pose.w;
                float arch=_Bend.y*(u-.46)*(u-.46);
                return float2(_Bend.x*(u-.42)*(u-.42),wave-arch);
            }
            Out Vert(float3 p:POSITION,float3 n:NORMAL,float4 t:TANGENT,float2 uv:TEXCOORD0,float2 weights:TEXCOORD1)
            {
                float2 flank=p.xz;
                float s=.5-p.z/_Pose.x;
                float2 delta=spine(s);
                float2 slope=(delta-spine(s+.01))*100;
                p.z-=dot(slope,p.xy);
                p.xy+=delta*_Pose.x;
                p.y+=_Pose.x*(weights.y*(.021*sin(_Pose.y*.57+p.x*.31)-.04*_Bend.x*sign(p.x))-.043*weights.x*_Pose.z);
                n.z-=dot(slope,n.xy);
                t.z-=dot(slope,t.xy);
                Out o;
                o.fluke=flank;
                o.world=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                o.tangent=half4(TransformObjectToWorldDir(t.xyz),t.w);
                o.uv=uv;
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(Out i):SV_Target
            {
                float3 v=SafeNormalize(GetCameraPositionWS()-i.world);
                half3 skin=SAMPLE_TEXTURE2D(_Skin,sampler_Skin,i.uv).rgb;
                half3 finish=SAMPLE_TEXTURE2D(_Finish,sampler_Skin,i.uv).rgb;
                half3 bump=SAMPLE_TEXTURE2D(_Normal,sampler_Skin,i.uv).xyz*2-1;
                half3 n=SafeNormalize(i.normal*bump.z+i.tangent.xyz*bump.x+cross(i.normal,i.tangent.xyz)*i.tangent.w*bump.y);
                skin=lerp(skin,half3(.57,.66,.7),finish.r*_Bend.z)*finish.b;
                if(_Flukes>0 && i.fluke.y < -5.9)
                {
                    float2 st=i.fluke;
                    float d=_Flukes!=2 ? length((st-float2(-1.24,-6.91))*float2(1.24,1))-.27 : 8;
                    if(_Flukes==1)d=min(d,length((st-float2(-1.93,-7.05))*float2(1.35,1))-.196);
                    if(_Flukes>=2)d=min(d,length((st-float2(1.73,-7.025))*float2(1.21,1))-.32);
                    d+=.009*sin(91*st.y+st.x*43)+.012*cos(st.x*56);
                    clip(d);
                    skin=lerp(skin,half3(.795,.847,.792),1-smoothstep(.012,.093,d));
                }
                Light sun=GetMainLight();
                float3 l=sun.direction;
                // Broad painted values and a second, tighter reflection on wet skin.
                half key=dot(l,n);
                half sunlit=.16+.32*saturate(key)+.34*smoothstep(-.22,.24,key)
                    +.18*smoothstep(.54,.94,key);
                half3 fill=max(SampleSH(n),half3(.064,.084,.108));
                half3 tint=lerp(half3(.58,.78,1),half3(1.04,1,.94),sunlit);
                half edge=1-saturate(dot(n,v));
                half sheen=edge*edge*edge;
                half spec=saturate(dot(n,SafeNormalize(v+l)));
                half wet=1-finish.g;
                half glint=pow(spec,lerp(16,112,wet))*wet;
                half3 sky=half3(.43,.84,1)*(.4*fill+.22*sun.color)*saturate(.65+n.y);
                half3 lit=skin*(fill+sunlit*tint*sun.color)+sky*sheen+
                    sun.color*(.29*glint+.038*pow(spec,10))*smoothstep(-.18,.19,key);
                if(_BTS_WaterColumn.w>.5)
                    return half4(lerp(WaterScatter(v),SubmergedSurface(i.world,n,skin,lit,0),_Bend.w),1);
                return half4(lerp(unity_FogColor.rgb,MixFog(lit,i.fog),_Bend.w),1);
            }
            ENDHLSL
        }
    }
}
