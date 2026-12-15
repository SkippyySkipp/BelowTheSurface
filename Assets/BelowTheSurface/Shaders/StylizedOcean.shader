Shader "BelowTheSurface/StylizedOcean"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.03, 0.48, 0.66, 1)
        _DeepColor ("Deep Color", Color) = (0.008, 0.12, 0.28, 1)
        _FoamColor ("Foam Color", Color) = (0.75, 0.95, 1, 1)
        _SurfaceParams ("Opacity Smoothness Reflection WaterLevel", Vector) = (0.72, 0.78, 0.7, 0)
        _FoamParams ("Foam Distance Strength Threshold", Vector) = (0.65, 0.5, 0.32, 0)
        _DetailParams ("Detail Strength Scale Speed", Vector) = (0.1, 0.42, 0.32, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-10"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "OceanForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                float4 _SurfaceParams;
                float4 _FoamParams;
                float4 _DetailParams;
                float4 _Wave0;
                float4 _Wave1;
                float4 _Wave2;
                float4 _Wave3;
                float _WaveSpeed0;
                float _WaveSpeed1;
                float _WaveSpeed2;
                float _WaveSpeed3;
                float _OceanTime;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                half crest : TEXCOORD4;
                float viewDepth : TEXCOORD5;
            };

            void EvaluateWave(float4 wave, float speed, float2 xz, inout float height, inout float2 derivative, inout float crest)
            {
                float phase = dot(wave.xy, xz) * wave.w + _OceanTime * speed;
                float sine = sin(phase);
                float cosine = cos(phase);
                height += wave.z * sine;
                derivative += wave.z * wave.w * wave.xy * cosine;
                crest += saturate(sine * 0.5 + 0.5) * abs(wave.z);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float height = 0;
                float2 derivative = 0;
                float crest = 0;
                EvaluateWave(_Wave0, _WaveSpeed0, positionWS.xz, height, derivative, crest);
                EvaluateWave(_Wave1, _WaveSpeed1, positionWS.xz, height, derivative, crest);
                EvaluateWave(_Wave2, _WaveSpeed2, positionWS.xz, height, derivative, crest);
                EvaluateWave(_Wave3, _WaveSpeed3, positionWS.xz, height, derivative, crest);
                positionWS.y += height;

                output.positionWS = positionWS;
                output.normalWS = normalize(half3(-derivative.x, 1, -derivative.y));
                output.positionCS = TransformWorldToHClip(positionWS);
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.viewDepth = -TransformWorldToView(positionWS).z;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                output.crest = height;
                return output;
            }

            half4 Frag(Varyings input, half facing : VFACE) : SV_Target
            {
                half distanceFade = saturate(1.0h - distance(input.positionWS, GetCameraPositionWS()) / 180.0h);
                float2 detailUV = input.positionWS.xz * _DetailParams.y;
                float detailTime = _OceanTime * _DetailParams.z;
                half2 detailSlope = half2(
                    sin(detailUV.x * 1.35 + detailUV.y * 0.55 + detailTime),
                    cos(detailUV.y * 1.18 - detailUV.x * 0.42 - detailTime * 0.83));
                half3 normalWS = normalize(input.normalWS + half3(detailSlope.x, 0, detailSlope.y) * _DetailParams.x * distanceFade);
                normalWS *= facing >= 0 ? 1 : -1;
                half3 viewDirection = SafeNormalize(GetCameraPositionWS() - input.positionWS);
                half fresnel = pow(1.0h - saturate(dot(normalWS, viewDirection)), 4.0h);

                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 0.0001);
                float rawSceneDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float waterDepth = max(0.0, sceneEyeDepth - input.viewDepth);
                half depthBlend = saturate(waterDepth * 0.07h + fresnel * 0.18h);
                half3 waterColor = lerp(_ShallowColor.rgb, _DeepColor.rgb, depthBlend);

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half diffuse = saturate(dot(normalWS, mainLight.direction)) * 0.25h + 0.75h;
                half3 halfDirection = SafeNormalize(mainLight.direction + viewDirection);
                half specular = pow(saturate(dot(normalWS, halfDirection)), lerp(24.0h, 180.0h, _SurfaceParams.y));

                half3 reflectionDirection = reflect(-viewDirection, normalWS);
                half3 reflection = GlossyEnvironmentReflection(reflectionDirection, 1.0h - _SurfaceParams.y, 1.0h);
                half reflectionAmount = saturate(fresnel * _SurfaceParams.z);

                half intersectionFoam = 1.0h - saturate((sceneEyeDepth - input.viewDepth) / max(_FoamParams.x, 0.01));
                half crestFoam = saturate((input.crest - _FoamParams.z) * 4.0h) * _FoamParams.y;
                half foam = saturate(max(intersectionFoam, crestFoam));

                half3 color = waterColor * diffuse;
                color = lerp(color, reflection, reflectionAmount);
                color += mainLight.color * specular * 0.5h;
                color = lerp(color, _FoamColor.rgb, foam * _FoamColor.a);
                color = MixFog(color, input.fogFactor);
                half alpha = saturate(_SurfaceParams.x + fresnel * 0.18h + foam * 0.2h);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
