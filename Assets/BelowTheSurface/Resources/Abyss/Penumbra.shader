Shader "BelowTheSurface/Penumbra"
{
    Properties
    {
        _Opacity("Visibility",Float)=1
        _Clock("Tide",Float)=0
        _Opening("Response",Float)=1
        _Mist("Falloff",Float)=.052
        _Suit("Suit",Float)=0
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
            CBUFFER_START(UnityPerMaterial)
                float _Opacity,_Clock,_Opening,_Mist,_Suit;
            CBUFFER_END
            float4 _BTS_DiverLight, _BTS_DiverLightColor;
            struct Vary { float4 clip:SV_POSITION; float3 world:TEXCOORD0; float3 n:TEXCOORD1;
                float4 pigment:COLOR; float3 local:TEXCOORD2; };
            Vary Vert(float3 p:POSITION,float3 n:NORMAL,float4 c:COLOR,float2 flex:TEXCOORD0)
            {
                Vary v;
                if (_Suit<.5)
                {
                    float t=_Clock*1.38+p.z*.86+p.y*.24;
                    p.y+=flex.x*sin(t+abs(p.x)*.58);
                    p.x+=flex.y*sin(t*.7);
                }
                v.local=p;
                v.world=TransformObjectToWorld(p);
                v.clip=TransformWorldToHClip(v.world);
                v.n=TransformObjectToWorldNormal(n);
                v.pigment=_Suit>.5 ? float4(.093,.195,.239,0) : c;
                return v;
            }

            half4 Frag(Vary v):SV_Target
            {
                float3 toEye=GetCameraPositionWS()-v.world;
                float dist=length(toEye);
                float noise=frac(52.982*frac(dot(floor(v.clip.xy),float2(.06711,.005837))));
                clip(_Opacity*smoothstep(.24,1.12,dist)-noise-.0001);
                float3 n=normalize(v.n);
                float rim=pow(saturate(1-abs(dot(n,normalize(toEye)))),2);
                float3 p=v.local;
                float wave=sin(p.y*12+sin(p.x*3+p.z*4)+sin(p.z*10)*.42);
                float shade=.53+.78*saturate(n.y*.72+n.x*.23+.45)+.042*floor(2*wave);
                float lamp=saturate(1-length(v.world-_BTS_DiverLight.xyz)*_BTS_DiverLight.w);
                shade+=saturate(_BTS_DiverLightColor.b)*lamp;
                float shine=v.pigment.a;
                float pulse=.88+.12*sin(_Clock*1.8+p.z*1.65);
                if(shine>2) shine=1.8*smoothstep(.12,.75,sin(_Clock*.41+p.x*3.02+p.z*6.8));
                float3 surface=v.pigment.rgb*(shade+max(0,shine)*_Opening*pulse);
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
                surface+=rim*float3(.094,.204,.25);
                surface+=float3(.014,.046,.064)*saturate(.64+n.y*.64)*saturate(1-shine);
                float fade=exp2(-1.44*pow(dist*_Mist,2));
                return half4(lerp(unity_FogColor.rgb,surface,fade),1);
            }
            ENDHLSL
        }
    }
}
