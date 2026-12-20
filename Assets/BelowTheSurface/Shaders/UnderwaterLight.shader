Shader "BelowTheSurface/UnderwaterLight"
{
    Properties
    {
        [NoScaleOffset] _Ripples ("Light Variation", 2D) = "gray" {}
        _ShaftStrength ("Light Shaft Strength", Range(0, 1)) = 0.38
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Ripples);
            SAMPLER(sampler_Ripples);
            float _BTS_ViewerDepth;
            float _BTS_DiveLight;
            CBUFFER_START(UnityPerMaterial)
                half _ShaftStrength;
            CBUFFER_END

            struct SkyVertex { float4 clip : SV_POSITION; float3 ray : TEXCOORD0; };
            SkyVertex Vert(float3 pos : POSITION)
            {
                SkyVertex o;
                o.clip = TransformObjectToHClip(pos);
                o.ray = pos;
                return o;
            }

            half4 Frag(SkyVertex input) : SV_Target
            {
                float3 ray = normalize(input.ray);
                half light = exp2(-0.032 * _BTS_ViewerDepth);
                half up = saturate(ray.y * 0.8h + 0.5h);
                half3 background = unity_FogColor.rgb * lerp(half3(.15,.13,.24), half3(1.65,1.95,1.8), up * up);

                // Project slowly drifting bands toward the refracted direction of sunlight.
                float3 sun = normalize(float3(_MainLightPosition.x * 0.7, 1, _MainLightPosition.z * 0.7));
                float2 across = normalize(sun.xz + float2(.001, 0));
                float2 uv = float2(dot(ray.xz, float2(across.y,-across.x)), dot(ray.xz,across)) / (1.35 - ray.y);
                uv = uv * float2(.68,.038) + _Time.y * float2(.008,.004);
                half bands = SAMPLE_TEXTURE2D_LOD(_Ripples, sampler_Ripples, uv, 2).b;
                half glow = saturate(0.5h + 0.5h * dot(ray, sun));
                half intensity = _BTS_DiveLight * light * up * glow * glow * (0.34h + bands * _ShaftStrength);
                return half4(background + half3(.035,.24,.32) * intensity, 1);
            }
            ENDHLSL
        }
    }
}
