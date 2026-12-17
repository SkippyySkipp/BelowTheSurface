Shader "BelowTheSurface/HullMask"
{
    SubShader
    {
        // Seal the cockpit after opaque geometry, just before the ocean (Transparent-10).
        Tags { "Queue"="Transparent-20" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Back
            ColorMask 0
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(float3 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
