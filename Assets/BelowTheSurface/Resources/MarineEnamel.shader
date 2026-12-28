Shader "BelowTheSurface/MarineEnamel"
{
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../Shaders/MarineAir.hlsl"
            #include "../Shaders/WaterColumn.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float4 _Flight; // angle, wrist, tuck, tail
            float4 _PelagicWeather;
            float _BTS_Underwater;
            float3 _BTS_SkyTint;
            float _Reveal;
            struct V {float4 p:POSITION;float3 n:NORMAL;float4 c:COLOR;float4 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct F {float4 p:SV_POSITION;float3 n:TEXCOORD0;float3 ws:TEXCOORD1;float3 skin:TEXCOORD2;float4 attr:TEXCOORD3;float4 c:COLOR;};
            float2 spin(float2 q,float a){float s,c;sincos(a,s,c);return float2(c*q.x-s*q.y,s*q.x+c*q.y);}
            F Vert(V i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                F o;
                float3 p=i.p.xyz,n=i.n;
                o.skin=p;o.attr=i.uv;
                float side=i.uv.z;
                if(i.uv.w==1 && abs(side)>.5)
                {
                    float wrist=smoothstep(.33,.59,abs(p.x));
                    p.xy=float2(side*.43,.13)+spin(p.xy-float2(side*.43,.13),side*wrist*_Flight.y);
                    n.xy=spin(n.xy,side*wrist*_Flight.y);
                    p.xz=float2(side*.11,.08)+spin(p.xz-float2(side*.11,.08),-side*_Flight.z);
                    n.xz=spin(n.xz,-side*_Flight.z);
                    p.xy=float2(side*.09,.02)+spin(p.xy-float2(side*.09,.02),side*_Flight.x);
                    n.xy=spin(n.xy,side*_Flight.x);
                }
                if(i.uv.w==2)p.y+=_Flight.w*i.uv.x;
                if(i.uv.w==4)p.xz+=.038*max(0,p.y)*float2(sin(_Time.y+p.y),cos(.8*_Time.y+.65*p.z));
                o.ws=TransformObjectToWorld(p);
                o.p=TransformWorldToHClip(o.ws);o.n=TransformObjectToWorldNormal(n);o.c=i.c;
                return o;
            }
            float hash31(float3 p){p=frac(p*.1031);p+=dot(p,p.yzx+33.33);return frac((p.x+p.y)*p.z);}
            float grain(float3 p)
            {
                float3 b=floor(p),u=frac(p);u=u*u*(3-2*u);
                return lerp(lerp(lerp(hash31(b),hash31(b+float3(1,0,0)),u.x),
                    lerp(hash31(b+float3(0,1,0)),hash31(b+float3(1,1,0)),u.x),u.y),
                    lerp(lerp(hash31(b+float3(0,0,1)),hash31(b+float3(1,0,1)),u.x),
                    lerp(hash31(b+float3(0,1,1)),hash31(b+1),u.x),u.y),u.z);
            }
            half4 Frag(F i, bool front:SV_IsFrontFace):SV_Target
            {
                if(_Reveal>0)clip(_Reveal-frac(52.982*frac(dot(floor(i.p.xy),float2(.06711,.005837)))));
                float3 p=i.skin;
                bool feather=i.attr.w==1 || i.attr.w==2;
                float fine=grain(p*(feather?132:33));
                float stain=grain(p*4+.32*fine);
                float bands=.5+.5*sin(62*i.attr.x+stain*4);
                float rachis=1-smoothstep(.01,.09,abs(i.attr.y));
                float fibres=sin(i.attr.x*193-abs(i.attr.y)*9);
                float height=feather?.05*fine+.16*rachis+.03*fibres:.44*stain+.22*fine+.12*bands;
                float3 n=normalize(i.n)*(front?1:-1);
                float3 dx=ddx(i.ws),dy=ddy(i.ws),a=cross(dy,n),b=cross(n,dx);
                float det=dot(dx,a);
                n=normalize(n-sign(det)*(ddx(height)*a+ddy(height)*b)*((feather?.003:.029)/max(.000001,abs(det))));
                float3 v=normalize(_WorldSpaceCameraPos-i.ws);
                Light l=GetMainLight();
                float3 paint=i.c.rgb*i.c.rgb;
                paint*=feather?(1+.12*rachis+.085*fibres):(.61+.54*stain+.22*fine+.08*bands);
                float3 lit=paint*(.25+max(0,dot(n,l.direction))*.82*l.color)+paint*float3(.12,.18,.21)*(.5+n.y*.5);
                lit+=float3(.36,.48,.52)*pow(saturate(dot(n,normalize(l.direction+v))),25)*(.28+.49*stain);
                float3 glow=paint*i.c.a*(1.15+.28*sin(_Time.y*1.82+p.y*3));
                if(_BTS_WaterColumn.w>.5)
                    return half4(SubmergedSurface(i.ws,n,paint,lit,glow),1);
                lit+=glow;
                float d=distance(i.ws,_WorldSpaceCameraPos);
                float fog=_BTS_Underwater>.5?min(.185,unity_FogParams.x*.83):.004+.039*_PelagicWeather.z;
                float3 mist=_BTS_Underwater>.5?unity_FogColor.rgb:_BTS_SkyTint;
                return half4(lerp(mist,lit,exp2(-max(fog*fog,_BTS_WeatherAir.w)*d*d)),1);
            }
            ENDHLSL
        }
    }
}
