Shader "BelowTheSurface/Siren Lustre"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../Shaders/WaterColumn.hlsl"
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 radial : TEXCOORD1;
            };
            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                o.world=TransformObjectToWorld(positionOS);
                o.clip=TransformWorldToHClip(o.world);
                o.radial=TransformObjectToWorldDir(positionOS);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 n=normalize(i.radial);
                float3 eye=GetCameraPositionWS()-i.world;
                float d=length(eye);
                float3 v=eye/max(.001,d);
                float rim=1-saturate(dot(n,v));
                float3 light=normalize(v+float3(.41,.72,.17));
                float shine=saturate(dot(n,light));
                float band=.5+.5*sin(12*rim+4*n.y+1.2*sin(7*n.x+n.z)+.65*sin(_Time.y));
                float3 body=lerp(float3(.39,.105,.51),float3(.98,.47,.74),band);
                body*=.57+.43*shine;
                body=lerp(body,float3(.24,1,1.3),smoothstep(.18,.82,rim));
                body+=float3(.94,.88,1)*(.49*pow(shine,12)+1.9*pow(shine,125)+.28*pow(rim,3));
                body*=1+.08*sin(_Time.y*2.2);
                float visibility=WaterTransmission(d*.83);
                return half4(lerp(WaterScatter(v),body,visibility),1);
            }
            ENDHLSL
        }
    }
}
