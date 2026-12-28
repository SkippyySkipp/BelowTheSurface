Shader "Haven/PloverLight"
{
    Properties
    {
        _Tint ("Glass tint",Color)=(1,.72,.21,1)
        _SeaFoam ("Breaking crests",Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha One
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../Shaders/MarineAir.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            float _SeaFoam;
            CBUFFER_END
            struct Varyings {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;float range:TEXCOORD1;};
            Varyings vert(float3 positionOS:POSITION,float2 uv:TEXCOORD0)
            {
                Varyings o;
                float3 world=TransformObjectToWorld(positionOS);
                o.positionCS=TransformWorldToHClip(world);
                o.uv=uv;
                o.range=length(world-_WorldSpaceCameraPos);
                return o;
            }
            float Spindrift(float2 p)
            {
                float2 f=frac(p);
                f=f*f*(3-2*f);
                float2 k=floor(p);
                float4 h=dot(k,float2(1,137))+float4(0,1,137,138);
                h=frac(h*.1031);
                h=frac(h*(h+31.71)*(h+2.71));
                return lerp(lerp(h.x,h.y,f.x),lerp(h.z,h.w,f.x),f.y);
            }
            half4 frag(Varyings i):SV_Target
            {
                if(_SeaFoam>.5)
                {
                    float2 uv=i.uv;
                    float birth=Spindrift(float2(uv.x*14,_Time.y*.42));
                    float2 q=uv*float2(63,5.6)+float2(0,-_Time.y*.69);
                    float lace=Spindrift(q)+.66*Spindrift(q*3.73);
                    float d=abs(uv.y-(.47+.25*(birth-.5)+.068*sin(uv.x*131+_Time.y)));
                    float edge=saturate(1-3.37*d+.43*(lace-.87));
                    float mass=smoothstep(.14,.95,edge*(.13+birth)*lace);
                    float beads=smoothstep(.81,1.51,lace)*saturate(1-2*d);
                    return half4(_Tint.rgb,(mass+.57*beads)*_Tint.a*(1-smoothstep(27,74,i.range))*MarineTransmission(i.range));
                }
                float u=abs(2*i.uv.y-1);
                float shaft=.16*pow(saturate(1-u),1.7)+.71*exp(-73*u*u);
                float mote=sin(i.uv.x*113-_Time.y*1.8)*sin(i.uv.x*59+_Time.y*.55);
                float mist=1-smoothstep(10,68,i.range);
                return half4(_Tint.rgb,shaft*(.91+.19*mote)*mist*_Tint.w*MarineTransmission(i.range));
            }
            ENDHLSL
        }
    }
}
