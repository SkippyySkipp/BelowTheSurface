Shader "Haven/Offing"
{
    Properties
    {
        _Salt ("Environment", Float) = 0
        _Grade ("Key light", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Salt, _Grade;
            CBUFFER_END
            struct Sheet { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Sheet vert(float3 p:POSITION)
            {
                Sheet o;
                o.pos=TransformObjectToHClip(p);
                o.uv=p.xy+.5;
                return o;
            }
            float hash(float2 x)
            {
                float3 p=frac(x.xyx*float3(.1031,.1030,.0973));
                p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float value(float2 x)
            {
                float2 p=floor(x),f=frac(x);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(p),hash(p+float2(1,0)),f.x),
                    lerp(hash(p+float2(0,1)),hash(p+1),f.x),f.y);
            }
            float strata(float2 p)
            {
                float b=0,a=.52;
                for(int i=0;i<4;i++)
                {
                    b+=a*value(p);
                    p=mul(float2x2(1.871,.927,-.927,1.871),p);
                    a*=.5;
                }
                return b;
            }
            half4 frag(Sheet i):SV_Target
            {
                float t=_Time.y*.066;
                float2 uv=i.uv;
                float2 s=float2(uv.x*2.41,uv.y);
                float mist=strata(s*4.63+float2(t*.39,0));
                float grain=hash(floor(i.pos.xy))-.5;
                half3 c;
                if(_Salt<.5)
                {
                    float v=s.x-.33*s.y;
                    float beam=pow(saturate(value(float2(20*v,t))+.215*value(float2(107*v,t*2))-.084),4);
                    float glow=saturate((1-abs(uv.x-.36))*(uv.y+.34));
                    c=lerp(half3(.0014,.014,.034),half3(.034,.371,.431),glow*glow*(.52+mist*.43));
                    c+=half3(.13,.32,.272)*beam*glow*glow*.62;
                    for(int j=0;j<3;j++)
                    {
                        float x=uv.x*9+j*27;
                        float ridge=.113+.249*strata(float2(x,j+3.37))+.023*value(float2(x*13,5))+.087*(2-j);
                        c=lerp(half3(.002,.022,.046)*(2.38-.661*j),c,smoothstep(ridge-.016,ridge+.041,uv.y));
                    }
                    float2 cloud=s*72+float2(2*sin(t),-t*6);
                    float dust=pow(saturate(1-length(frac(cloud)-.5)*4.9),2)*smoothstep(.919,1,hash(floor(cloud)));
                    c+=dust*half3(.301,.517,.47);
                    c=lerp(c,c*half3(1.57,.643,.61)+half3(.111,.037,.012)*glow*glow,saturate(-_Grade));
                    c=lerp(c,c*half3(.983,.283,.661)+half3(.161,.034,.054)*glow*glow,saturate(_Grade));
                }
                else
                {
                    float2 moon=(s-float2(1.774,.816));
                    float d=length(moon);
                    float day=step(1.5,_Salt);
                    float haze=exp(-5*abs(uv.y-.376));
                    c=lerp(half3(.006,.047,.103),half3(.087,.414,.711),day);
                    c=lerp(c,lerp(half3(.522,.233,.131),half3(.836,.791,.652),day),haze*.928);
                    c+=lerp(half3(.735,.643,.477),half3(.961,.893,.722),day)*(exp(-d*8)*.351+1-smoothstep(.051,.057,d));
                    float cloud=strata(s*float2(2.21,11.61)+float2(.183*t,2.81));
                    c=lerp(c,lerp(half3(.048,.107,.116),half3(.85,.852,.819),day),
                        smoothstep(.487,.83,cloud)*smoothstep(.39,.66,uv.y));
                    for(int k=0;k<3;k++)
                    {
                        float ridge=.19+.066*(2-k)+.43*strata(float2(s.x*4+k*9.31,k+3.091));
                        half3 bank=lerp(half3(.009,.041,.074),half3(.08,.303,.37),day);
                        c=lerp(bank*(1.067-k*.209+.27*mist),c,smoothstep(ridge-.003,ridge+.006,uv.y));
                    }
                }
                return half4(max(c+.004*grain,.0001),1);
            }
            ENDHLSL
        }
    }
}
