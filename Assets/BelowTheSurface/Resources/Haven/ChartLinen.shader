Shader "Haven/ChartLinen"
{
    Properties { _Drawing ("Survey",2D)="white"{} [Normal] _Tooth ("Paper grain",2D)="bump"{} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Drawing);SAMPLER(sampler_Drawing);
            TEXTURE2D(_Tooth);SAMPLER(sampler_Tooth);
            struct Varyings{float4 clip:SV_POSITION;float2 uv:TEXCOORD0;float3 n:TEXCOORD1;half fog:TEXCOORD2;};
            Varyings vert(float3 p:POSITION,float2 uv:TEXCOORD0,float3 normal:NORMAL)
            {
                Varyings o;
                o.clip=TransformObjectToHClip(p);
                o.uv=uv;o.n=TransformObjectToWorldNormal(normal);
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                half3 c=SAMPLE_TEXTURE2D(_Drawing,sampler_Drawing,i.uv).rgb;
                half3 relief=UnpackNormalScale(SAMPLE_TEXTURE2D(_Tooth,sampler_Tooth,i.uv*float2(11,5.5)),.41);
                half3 n=normalize(i.n+TransformObjectToWorldDir(half3(relief.xy,0),false));
                half q=.73+.31*dot(n,normalize(half3(.49,.76,-.32)));
                Light sun=GetMainLight();
                half fold=smoothstep(.0,.025,abs(i.uv.x-.5));
                half3 lit=c*(q+.24*sun.color*saturate(dot(n,sun.direction)))*(.76+.24*fold);
                return half4(MixFog(lit,i.fog),1);
            }
            ENDHLSL
        }
    }
}
