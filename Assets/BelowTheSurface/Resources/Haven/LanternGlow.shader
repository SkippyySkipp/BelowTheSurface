Shader "BelowTheSurface/Lantern Glow"
{
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../Shaders/MarineAir.hlsl"
            struct Varyings { float4 clip:SV_POSITION; half2 uv:TEXCOORD0; half fade:TEXCOORD1; };
            Varyings Vert(float3 p:POSITION,float3 extent:TEXCOORD0)
            {
                Varyings o;
                float3 eye=TransformWorldToView(TransformObjectToWorld(p));
                float d=-eye.z;
                eye.xy+=extent.xy*extent.z*.758;
                eye.z+=extent.z*.227;
                o.clip=mul(UNITY_MATRIX_P,float4(eye,1));
                o.uv=extent.xy;
                o.fade=smoothstep(.3,1.32,d)*(1-smoothstep(30,75,d))*MarineTransmission(d);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                half d=dot(i.uv,i.uv);
                half intensity=.44*exp2(-14*d)+.082*exp2(-5*d)+1.21*exp2(-76*d);
                return half4(half3(1,.278,.026)*intensity*i.fade*saturate(1-d),0);
            }
            ENDHLSL
        }
    }
}
