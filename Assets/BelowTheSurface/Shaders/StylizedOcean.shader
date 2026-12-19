Shader "BelowTheSurface/StylizedOcean"
{
    Properties
    {
        [NoScaleOffset] _RippleSlopes ("Ripple Slopes and Foam", 2D) = "gray" {}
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
            // Let nearer wave crests occlude more distant parts of the same grid.
            ZWrite On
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

            TEXTURE2D(_RippleSlopes);
            SAMPLER(sampler_RippleSlopes);
            float _BTS_Underwater;
            float _BTS_ViewerDepth;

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

            void EvaluateWave(float4 wave, float speed, float2 xz, float2 spacing, inout float height, inout float2 derivative)
            {
                // Suppress displacement before a single triangle spans half a cycle.
                float phaseStep = length(spacing * wave.xy) * wave.w;
                wave.z *= 1 - smoothstep(1.25, 2.65, phaseStep);
                float phase = dot(wave.xy, xz) * wave.w + _OceanTime * speed;
                float sine = sin(phase);
                float cosine = cos(phase);
                height += wave.z * sine;
                derivative += wave.z * wave.w * wave.xy * cosine;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float height = 0;
                float2 derivative = 0;
                // Bend distant wave fronts while preserving the sampled surface near the diver.
                float offshore = smoothstep(24, 85, distance(positionWS.xz, GetCameraPositionWS().xz));
                float2 bend = sin(float2(dot(positionWS.xz, float2(0.032, 0.071)),
                                         dot(positionWS.xz, float2(-0.053, 0.019))) + _OceanTime * _WaveSpeed0 * 0.16);
                float2 sea = positionWS.xz + bend * (offshore * 2.6);
                EvaluateWave(_Wave0, _WaveSpeed0, sea, input.uv, height, derivative);
                EvaluateWave(_Wave1, _WaveSpeed1, sea, input.uv, height, derivative);
                EvaluateWave(_Wave2, _WaveSpeed2, sea, input.uv, height, derivative);
                EvaluateWave(_Wave3, _WaveSpeed3, sea, input.uv, height, derivative);
                if (_DetailParams.w > 0.5)
                {
                    float scale = offshore * (_Wave0.z + _Wave1.z) * (0.78 + 0.21 * bend.x);
                    EvaluateWave(float4(0.84, -0.54, scale, 0.153), _WaveSpeed0 * 0.66, sea, input.uv, height, derivative);
                    EvaluateWave(float4(0.982, 0.19, scale * 0.64, 0.098), _WaveSpeed1 * 0.39, sea, input.uv, height, derivative);
                }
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

            half4 Frag(Varyings input) : SV_Target
            {
                float3 toEye = GetCameraPositionWS() - input.positionWS;
                float eyeDistance = length(toEye);
                half3 viewDir = toEye / max(0.001, eyeDistance);

                // Two different wave trains share a tile of signed slopes (RG) and foam noise (B).
                // World-space UVs keep the detail fixed to the water as the grid follows the player.
                float2 uv = input.positionWS.xz * (_DetailParams.y * 0.22);
                float t = _OceanTime * _DetailParams.z;
                // A long, oblique current distorts both ripple layers and breaks up repeating tiles.
                float2 driftUV = float2(uv.x * 0.13 + uv.y * 0.08, uv.y * 0.13 - uv.x * 0.08);
                half3 drift = SAMPLE_TEXTURE2D(_RippleSlopes, sampler_RippleSlopes, driftUV + t * float2(0.035, -0.023)).rgb;
                half2 wind = drift.rg * 2 - 1;
                uv += wind * 0.055;
                float2 swellUV = float2(0.91 * uv.x + 0.42 * uv.y, 0.91 * uv.y - 0.42 * uv.x);
                half3 swell = SAMPLE_TEXTURE2D(_RippleSlopes, sampler_RippleSlopes, swellUV + t * float2(0.11, 0.025)).rgb;
                float2 crossUV = float2(uv.x * 1.74 - uv.y * 0.81, uv.x * 0.81 + uv.y * 1.74);
                half3 chop = SAMPLE_TEXTURE2D(_RippleSlopes, sampler_RippleSlopes, crossUV + t * float2(-0.07, 0.21)).rgb;
                half2 slope = 2 * swell.rg - 1;
                slope += half2(chop.r + chop.g - 1, chop.g - chop.r) * 0.88h;
                half detail = _DetailParams.x * (1 - smoothstep(28, 140, eyeDistance));
                half3 baseNormal = input.normalWS;
                half crest = input.crest;
                half noise = swell.b * 0.62h + chop.b * 0.38h;
                half weight = _DetailParams.x * (1 - smoothstep(90, 440, eyeDistance));
                baseNormal.xz += wind * weight;
                crest += (drift.b - 0.5h) * 0.18h;
                half3 N = normalize(baseNormal + half3(slope.x, 0, slope.y) * detail);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));

                // Seen from below, the bright patch of sky narrows to a refracted window.
                if (_BTS_Underwater > 0.5)
                {
                    half skyWindow = smoothstep(0.62h, 0.73h, dot(-N, viewDir));
                    half sunSpot = pow(saturate(dot(-viewDir, sun.direction)), 32.0h);
                    half transmission = exp2(-_BTS_ViewerDepth * 0.075);
                    half3 sky = _ShallowColor.rgb + sun.color * (0.35h + sunSpot * 1.8h);
                    half3 underside = lerp(_DeepColor.rgb, sky, 0.15h + 0.85h * skyWindow);
                    underside = lerp(unity_FogColor.rgb, underside, transmission);
                    // Fade distant surface fragments into the underwater light gradient.
                    half visibility = 0.96h * exp2(-eyeDistance * 0.042);
                    return half4(underside, visibility);
                }

                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 0.0001);
                float sceneZ = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float thickness = max(0.0, sceneZ - input.viewDepth);
                half shallow = exp2(-thickness * 0.32);
                half ndv = saturate(dot(N, viewDir));
                half fresnel = 0.02h + 0.98h * pow(1.0h - ndv, 5.0h);
                half crestLight = smoothstep(-0.34h, 0.52h, crest);
                half scattering = (0.055h + 0.42h * crestLight) * (0.52h + 0.48h * ndv);
                half3 water = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate(shallow + scattering));
                half sunlight = saturate(dot(N, sun.direction)) * sun.shadowAttenuation;
                water *= 0.56h + sunlight * 0.74h;
                // Sunlit swell crests transmit more turquoise light than the wave troughs.
                half backlight = saturate(dot(-viewDir.xz, sun.direction.xz));
                half rim = smoothstep(0.32h, 0.88h, crestLight) * backlight * sun.shadowAttenuation;
                water += _ShallowColor.rgb * sun.color * rim * (0.4h + 0.35h * noise);

                // Keep the reflection above the horizon even on the backs of steep ripples.
                half3 ray = reflect(-viewDir, N);
                ray.y = abs(ray.y);
                half roughness = saturate(1.0h - _SurfaceParams.y + 0.32h * smoothstep(24, 220, eyeDistance));
                half3 skyReflection = GlossyEnvironmentReflection(ray, roughness, 1.0h);
                half3 skyFloor = lerp(half3(0.28h, 0.47h, 0.62h), half3(0.06h, 0.25h, 0.48h), ray.y);
                skyReflection = max(skyReflection, skyFloor * 0.65h);
                half3 color = lerp(water, skyReflection, saturate((0.055h + fresnel * 0.86h) * _SurfaceParams.z));
                half3 H = SafeNormalize(sun.direction + viewDir);
                half glint = pow(saturate(dot(N, H)), lerp(48.0h, 620.0h, _SurfaceParams.y));
                color += sun.color * (glint * sunlight * 1.7h);

                // Break up the boat contact line and limit whitecaps to narrow wave peaks.
                half edge = saturate(1 - thickness / max(_FoamParams.x, 0.01));
                half contact = edge * smoothstep(0.34h, 0.95h, edge + (noise - 0.5h) * 1.1h);
                // Only the breaking face of a crest catches foam. Keep holes between streaks.
                half face = saturate(0.48h + 4.0h * dot(input.normalWS.xz, -_Wave0.xy));
                half peak = smoothstep(_FoamParams.z - 0.06h, _FoamParams.z + 0.12h, crest);
                half lace = smoothstep(0.46h, 0.68h, noise + 0.24h * (drift.b - 0.5h));
                half foam = saturate(max(contact, peak * face * lace * _FoamParams.y));
                foam *= 1 - smoothstep(32, 86 + 48 * _DetailParams.w, eyeDistance);
                color = lerp(color, _FoamColor.rgb, foam * _FoamColor.a);
                half3 haze = lerp(half3(0.38h, 0.61h, 0.72h), unity_FogColor.rgb, 0.28h);
                color = lerp(color, haze, 0.68h * smoothstep(75, 720, eyeDistance));
                color = MixFog(color, input.fogFactor);
                half alpha = lerp(_SurfaceParams.x, 1.0h, saturate(0.90h * (1 - shallow) + fresnel + foam));
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
