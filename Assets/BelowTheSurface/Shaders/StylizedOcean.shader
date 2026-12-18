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

            void EvaluateWave(float4 wave, float speed, float2 xz, inout float height, inout float2 derivative)
            {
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
                EvaluateWave(_Wave0, _WaveSpeed0, positionWS.xz, height, derivative);
                EvaluateWave(_Wave1, _WaveSpeed1, positionWS.xz, height, derivative);
                EvaluateWave(_Wave2, _WaveSpeed2, positionWS.xz, height, derivative);
                EvaluateWave(_Wave3, _WaveSpeed3, positionWS.xz, height, derivative);
                // Distant grid cells undersample short waves. Fade their displacement
                // before it turns into flickering triangles along the horizon.
                float fade = 1 - smoothstep(15.0, 65.0, distance(positionWS.xz, GetCameraPositionWS().xz));
                height *= fade;
                derivative *= fade;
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
                half3 swell = SAMPLE_TEXTURE2D(_RippleSlopes, sampler_RippleSlopes, uv + t * float2(0.14, 0.04)).rgb;
                float2 crossUV = float2(uv.x - uv.y, uv.x + uv.y) * 1.83;
                half3 chop = SAMPLE_TEXTURE2D(_RippleSlopes, sampler_RippleSlopes, crossUV + t * float2(-0.07, 0.21)).rgb;
                half2 slope = 2 * swell.rg - 1;
                slope += half2(chop.r + chop.g - 1, chop.g - chop.r) * 0.88h;
                half detail = _DetailParams.x * (1 - smoothstep(18, 130, eyeDistance));
                half3 N = normalize(input.normalWS + half3(slope.x, 0, slope.y) * detail);
                half noise = swell.b * 0.62h + chop.b * 0.38h;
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
                half crestLight = saturate(input.crest * 1.5h + 0.35h);
                half scattering = (0.09h + 0.32h * crestLight) * (0.55h + 0.45h * ndv);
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
                half roughness = 1.0h - _SurfaceParams.y;
                half3 skyReflection = GlossyEnvironmentReflection(ray, roughness, 1.0h);
                half3 skyFloor = lerp(half3(0.28h, 0.47h, 0.62h), half3(0.06h, 0.25h, 0.48h), ray.y);
                skyReflection = max(skyReflection, skyFloor * 0.65h);
                half3 color = lerp(water, skyReflection, saturate(fresnel * _SurfaceParams.z));
                half3 H = SafeNormalize(sun.direction + viewDir);
                half glint = pow(saturate(dot(N, H)), lerp(48.0h, 620.0h, _SurfaceParams.y));
                color += sun.color * (glint * sunlight * 1.7h);

                // Break up the boat contact line and limit whitecaps to narrow wave peaks.
                half edge = saturate(1 - thickness / max(_FoamParams.x, 0.01));
                half foam = smoothstep(0.54h, 1.0h, edge + (noise - 0.5h) * 1.35h);
                half peak = smoothstep(_FoamParams.z, _FoamParams.z + 0.14h, input.crest + (noise - 0.5h) * 0.36h);
                foam = saturate(max(foam, peak * _FoamParams.y)) * (1 - smoothstep(35, 95, eyeDistance));
                half lace = smoothstep(0.38h, 0.58h, chop.b + swell.b * 0.18h);
                foam *= lerp(0.45h, 1.0h, lace);
                color = lerp(color, _FoamColor.rgb, foam * _FoamColor.a);
                color = lerp(color, unity_FogColor.rgb, 0.52h * smoothstep(45, 480, eyeDistance));
                color = MixFog(color, input.fogFactor);
                half alpha = lerp(_SurfaceParams.x, 1.0h, saturate(0.90h * (1 - shallow) + fresnel + foam));
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
