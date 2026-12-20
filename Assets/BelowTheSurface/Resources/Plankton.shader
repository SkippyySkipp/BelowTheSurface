Shader "BelowTheSurface/Plankton"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off
            Blend SrcAlpha One
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float _BTS_ViewerDepth;
            float4 _DiveSun;
            struct Input { float3 pos:POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR; };
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR; float depth:TEXCOORD1; };
            Output Vert(Input i)
            {
                Output o;
                float3 world = TransformObjectToWorld(i.pos);
                o.pos = TransformWorldToHClip(world);
                o.depth = -TransformWorldToView(world).z;
                o.uv = i.uv*2-1;
                o.tint = i.tint;
                float3 offset = world-GetCameraPositionWS();
                float d = length(offset);
                o.tint.a *= smoothstep(.36,1.4,d)*(1-smoothstep(5,10,d));
                o.tint.a *= saturate((_BTS_ViewerDepth-offset.y)*3);
                float shimmer = sin(dot(world,float3(1.8,.7,2.3))+_Time.y*1.2);
                o.tint.a *= (.52+.26*shimmer+.43*_DiveSun.w) * lerp(1,.58,saturate(_BTS_ViewerDepth*.018));
                o.tint.rgb = lerp(o.tint.rgb,half3(.10,.72,1),saturate(_BTS_ViewerDepth*.014));
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                half r = dot(i.uv,i.uv);
                half halo = saturate(1-r);
                half glow = .23h*halo*halo+.77h*(1-smoothstep(.02h,.29h,r));
                float z = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos)),_ZBufferParams);
                return half4(i.tint.rgb, i.tint.a*glow*saturate((z-i.depth)*6));
            }
            ENDHLSL
        }
    }
}
