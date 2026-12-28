Shader "BelowTheSurface/BreachSpray"
{
    SubShader
    {
        Tags { "Queue"="Transparent+12" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../Shaders/MarineAir.hlsl"
            float4 _BTS_SurfaceLight, _PelagicWeather;
            struct Particle { float3 p:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V {float4 clip:SV_POSITION;float2 uv:TEXCOORD0;float fade:TEXCOORD1;};
            V Vert(Particle p)
            {
                UNITY_SETUP_INSTANCE_ID(p);
                V o;
                float3 center=TransformObjectToWorld(float3(0,0,0));
                float3 view=TransformWorldToView(center);
                float3 normal=normalize(GetCameraPositionWS()-center);
                float3 upright=TransformObjectToWorldDir(float3(0,1,0));
                float3 axis=cross(upright,normal);
                float3 side=dot(axis,axis)>.0001?normalize(axis):float3(1,0,0);
                float3 rise=cross(normal,side);
                float2 width=float2(length(TransformObjectToWorldDir(float3(1,0,0),false)),
                                    length(TransformObjectToWorldDir(float3(0,1,0),false)));
                o.clip=TransformWorldToHClip(center+side*p.p.x*width.x+rise*p.p.y*width.y);
                o.uv=p.p.xy;
                o.fade=exp2(-view.z*view.z*(max(.000044,_BTS_WeatherAir.w)));
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float2 p=i.uv;
                float2 spray=p*float2(1.2+.29*p.y,1);
                float veil=1-smoothstep(.01,1,dot(spray,spray));
                float glint=1-smoothstep(.0,.29,dot(p+.15,p+.15));
                half3 c=lerp(half3(.54,.83,.94),1,glint);
                c*=lerp(.33,1.3,_BTS_SurfaceLight.x);
                return half4(c,i.fade*(veil*.59+glint*.4));
            }
            ENDHLSL
        }
    }
}
