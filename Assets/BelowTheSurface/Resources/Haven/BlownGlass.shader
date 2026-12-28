Shader "BelowTheSurface/Loft glass"
{
    Properties
    {
        _ErrorMM("Scale error", Range(0,4)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+2" }
        Pass
        {
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../Shaders/MarineAir.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _ErrorMM;
            CBUFFER_END
            struct Input { float4 pos:POSITION; float3 n:NORMAL; };
            struct Varyings
            {
                float4 pos:SV_POSITION;
                float3 local:TEXCOORD0;
                float3 n:TEXCOORD1;
                float3 eye:TEXCOORD2;
            };
            Varyings vert(Input v)
            {
                Varyings o;
                float3 world=TransformObjectToWorld(v.pos.xyz);
                o.pos=TransformWorldToHClip(world);
                o.local=v.pos.xyz;
                o.n=TransformObjectToWorldNormal(v.n);
                o.eye=GetWorldSpaceViewDir(world);
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                // The wall thickness varies along the turn. An uneven gather
                // produces a local ripple that rotates with the piece.
                float3 n=normalize(i.n);
                float3 v=normalize(i.eye);
                float fault=saturate(.25*_ErrorMM);
                float a=dot(i.local,float3(22,29,8));
                float b=dot(i.local,float3(-9,51,14));
                float2 wrinkle=float2(sin(a)+.45*cos(b),cos(a-b)-.24*sin(a+b));
                float3 bump=TransformObjectToWorldDir(float3(wrinkle.x,wrinkle.y,0),false);
                n=normalize(n+.084*fault*bump);
                float cosine=saturate(dot(n,v));
                float3 ray=refract(-v,n,1.0/1.515);
                float2 bend=mul((float3x3)UNITY_MATRIX_V,ray+v).xy;
                float2 uv=GetNormalizedScreenSpaceUV(i.pos);
                float2 offset=(bend*(.011+.062*fault)+.009*fault*wrinkle)*float2(_ScaledScreenParams.y/_ScaledScreenParams.x,1);
                half3 transmitted=SampleSceneColor(saturate(uv+offset));
                half rim=pow(1-cosine,4);
                float3 r=reflect(-v,n);
                half window=pow(saturate(dot(r,normalize(float3(-.64,.57,-.52)))),44);
                half key=pow(saturate(dot(r,normalize(float3(.49,.53,-.66)))),134);
                half3 environment=lerp(half3(.063,.19,.234),half3(.75,.936,.978),smoothstep(-.56,.85,r.y));
                half3 col=lerp(transmitted*half3(.886,.973,.98),environment,.061+.54*rim);
                col+=window*half3(.5,.68,.71)+key*half3(1,.824,.463);
                return half4(col,.89*MarineTransmission(length(i.eye)));
            }
            ENDHLSL
        }
    }
}
