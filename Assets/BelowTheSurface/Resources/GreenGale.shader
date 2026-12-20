Shader "BelowTheSurface/GreenGale"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float _GaleStrength;
            float4 _BTS_SurfaceLight;
            struct Input { float3 pos:POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR; };
            struct Output { float4 pos:SV_POSITION; float depth:TEXCOORD0; float2 uv:TEXCOORD1; half4 tint:COLOR; };
            Output Vert(Input v)
            {
                Output o;
                float3 p = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(p);
                o.depth = -TransformWorldToView(p).z;
                o.uv = v.uv*2-1;
                o.tint = v.tint;
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                float z = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos)), _ZBufferParams);
                half fade = smoothstep(.35,1.8,i.depth) * saturate((z-i.depth)*5);
                half radius = dot(i.uv,i.uv);
                half streak = 1-smoothstep(.08h,.92h,radius);
                half3 color = i.tint.rgb * lerp(.32h,1.12h,_BTS_SurfaceLight.x);
                return half4(color,streak*fade*i.tint.a*_GaleStrength*.73h);
            }
            ENDHLSL
        }
    }
}
