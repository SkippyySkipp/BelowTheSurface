Shader "BelowTheSurface/Blow"
{
    Properties { _Jet("Elapsed Plume Wind Fade",Vector)=(0,1,0,1) }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent"}
        Pass {
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Jet;
            CBUFFER_END
            struct Out { float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half2 fade:TEXCOORD1; };
            Out Vert(float3 seed:POSITION,float2 uv:TEXCOORD0)
            {
                Out o;
                float plume=_Jet.y, mist=step(.32,seed.y)*plume;
                float age=_Jet.x-seed.z*(plume*.77+.12);
                float life=lerp(.42,1.08,seed.x)+mist*.9;
                float t=saturate(age/life);
                float a=seed.x*119.47;
                float2 circle=float2(sin(a),cos(a));
                float spread=lerp(.45+seed.z*1.1,.22+seed.y*2.52,plume);
                float3 p=0;
                p.xz+=circle*spread*lerp(sqrt(t),t,plume);
                // Two angled jets break into drift and a spray of sharp flecks.
                p.x+=_Jet.z*t*t+plume*sign(seed.x-.5)*(.09+.48*t);
                p.z+=plume*mist*.24*sin(seed.x*87+t*9)*t;
                p.y+=lerp(4*t*(1-t)*(.32+seed.x*(.68+plume*2.8)),(1-exp(-t*3.1))*(2+seed.x*3.6),mist);
                float size=lerp(.019+seed.y*.052,.088+t*.96,mist)*(1-t*t);
                float2 extent=float2(1,lerp(.63+.3*seed.z,1,mist))*size;
                p+=mul((float3x3)UNITY_MATRIX_I_V,float3(uv*extent,0));
                p=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(p);
                o.uv=uv;
                o.fade=half2(step(0,age)*(1-t)*lerp(.84,.24,mist)*_Jet.w,ComputeFogFactor(o.pos.z));
                return o;
            }
            half4 Frag(Out i):SV_Target {
                float mask=saturate(1-dot(i.uv,i.uv));
                half3 tint=half3(.78,.92,1)*(.16+.62*GetMainLight().color+SampleSH(half3(0,1,0))*.35);
                return half4(MixFog(tint,i.fade.y),lerp(smoothstep(0,.76,mask),mask*mask,_Jet.y)*i.fade.x);
            }
            ENDHLSL
        }
    }
}
