Shader "BelowTheSurface/Gale Fish Outline"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+20" }
        Pass
        {
            Cull Front
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL) : SV_POSITION
            {
                float4 clipPos = TransformObjectToHClip(positionOS);
                float3 normalWS = TransformObjectToWorldNormal(normalOS);
                float2 rim = TransformWorldToViewDir(normalWS).xy;
                // Keep a thin silhouette across fish sizes and screen resolutions.
                float pixels = clamp(_ScaledScreenParams.y / 540.0, 1.25, 3.0);
                clipPos.xy += rim * (2.0 * pixels * clipPos.w / _ScaledScreenParams.xy);
                return clipPos;
            }

            half4 Frag() : SV_Target
            {
                return half4(.055h, 1.0h, .22h, 1.0h);
            }
            ENDHLSL
        }
    }
}
