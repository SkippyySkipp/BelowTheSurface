Shader "Haven/Slack water"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Lake, _Chart, _Gale;
            float4 _ReefA, _ReefB, _ReefC;
            float Bank(float2 uv,float4 rock)
            {
                return length(uv-rock.xy)-rock.z;
            }
            struct Surface {float4 position:SV_POSITION;float3 world:TEXCOORD0;float2 uv:TEXCOORD1;};
            Surface vert(float3 p:POSITION)
            {
                Surface o;
                o.uv=p.xy*2;
                o.world=TransformObjectToWorld(p);
                o.position=TransformWorldToHClip(o.world);
                return o;
            }
            half4 frag(Surface i):SV_Target
            {
                float2 p=i.uv*(_Lake>.5?3.86:13);
                float time=_Time.y*.63;
                float2 swell=0;
                float amplitude=.12;
                for(int j=0;j<5;j++)
                {
                    p=mul(float2x2(1.62,1.06,-1.06,1.62),p);
                    float wave=p.x+time+sin(p.y*.86-time*.77);
                    swell+=float2(cos(wave),sin(p.y+time*.68))*amplitude;
                    amplitude*=.66;
                    time*=1.36;
                }
                float3 normal=normalize(float3(swell.x,1,swell.y));
                float3 eye=GetWorldSpaceNormalizeViewDir(i.world);
                float3 ray=reflect(-eye,normal);
                half facing=pow(1-saturate(dot(normal,eye)),3);
                half streak=pow(saturate(dot(ray,normalize(float3(-.89,.33,.46)))),144);
                float2 edge=i.uv*float2(1.16,.83);
                half coast=1-smoothstep(.56,.997,length(edge));
                half3 deep=lerp(half3(.011,.091,.143),half3(.033,.245,.279),saturate(.5+1.7*swell.y));
                if(_Lake>.5)
                {
                    float r=length(i.uv);
                    coast=1-smoothstep(.928,.991,r);
                    deep=lerp(half3(.006,.107,.133),half3(.096,.548,.441),saturate(r*r+.92*swell.y));
                    half foam=smoothstep(.768,.89,r+swell.x*.145);
                    deep+=half3(.41,.586,.55)*foam*saturate(.37+swell.x*2);
                }
                // Seen almost straight down from the airship, the open ocean
                // must mask the sky. The ridge pools still show the submerged lip.
                if(_Chart>.5 && _Lake<.5)
                {
                    float2 surface=i.uv*(_Chart>1.5?46:24.5);
                    float d=_Chart>1.5?min(Bank(surface,_ReefA),min(Bank(surface,_ReefB),Bank(surface,_ReefC))):(_ReefA.z>.1?Bank(surface,_ReefA):length(surface)-5.18);
                    float wash=d+.23*sin(surface.x*2+_Time.y*1.3)+swell.x*.52;
                    float sand=1-smoothstep(.36,2.63,wash);
                    half3 water=lerp(half3(.009,.094,.141),half3(.036,.281,.297),saturate(swell.x+.64*swell.y+.41));
                    water=lerp(water,half3(.085,.389,.368),sand*.79);
                    half surf=pow(saturate(1-abs(wash-.397)),4)*saturate(.491+2.79*swell.y);
                    water+=half3(.37,.57,.574)*surf;
                    if(_Chart>1.5)
                    {
                        half wall=saturate(1-smoothstep(-1.63,1.46,surface.y-_Gale+sin(surface.x*1.51)*.218+.417*swell.y));
                        water=lerp(water,half3(.01,.033,.065)+half3(.39,.516,.574)*pow(saturate(.39+1.5*swell.x),2),wall);
                    }
                    return half4(water+half3(.128,.293,.35)*facing+half3(1,.754,.414)*streak,
                        _Chart>1.5?1:1-smoothstep(.736,.994,length(i.uv)));
                }
                return half4(deep+half3(.16,.406,.524)*facing+half3(1,.754,.414)*streak,(.77+.2*facing)*coast);
            }
            ENDHLSL
        }
    }
}
