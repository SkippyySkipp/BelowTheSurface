Shader "BelowTheSurface/Court Mist"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../Shaders/WaterColumn.hlsl"
            float4x4 _Court;
            struct Out
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 phase : TEXCOORD1;
            };
            Out Vert(uint id : SV_VertexID)
            {
                Out o;
                uint j=id%6;
                float2 q=float2(j==0 || j==3 || j==5 ? -1 : 1,j<2 || j==3 ? -1 : 1);
                float k=id/6;
                float3 seed=frac((k+1)*float3(.618034,.754878,.32571));
                float age=frac(seed.z+_Time.y*(.036+.033*seed.y));
                float phase=k*3.4+age*5;
                float a=k*2.4+.13*sin(phase);
                float2 dir=float2(cos(a),sin(a));
                float spark=step(76,k);
                float reach=lerp(21-6*age,24,seed.x)/max(abs(dir.x),abs(dir.y));
                float3 p=mul(_Court,float4(dir.x*reach,.5+age*(10+seed.x*7),dir.y*reach,1)).xyz;
                float d=distance(p,GetCameraPositionWS());
                float2 size=lerp(float2(5.4,3.4),float2(.085,.14),spark);
                float3 view=TransformWorldToView(p);
                view.xy+=q*size*(.62+.65*seed.y);
                o.clip=mul(UNITY_MATRIX_P,float4(view,1));
                o.uv=q;
                o.phase=float3(phase,spark,sin(age*PI)*smoothstep(3,8,d)*WaterTransmission(d*.63));
                return o;
            }
            half4 Frag(Out i) : SV_Target
            {
                float2 q=i.uv;
                q.y+=.13*sin(q.x*4+i.phase.x)+.043*cos(q.x*11-i.phase.x);
                float falloff=saturate(1-dot(q,q));
                float spark=i.phase.y;
                half3 color=lerp(half3(.011,.004,.035),half3(.65,.24,1.18),spark);
                return half4(color,i.phase.z*falloff*falloff*lerp(.46,.96,spark));
            }
            ENDHLSL
        }
    }
}
