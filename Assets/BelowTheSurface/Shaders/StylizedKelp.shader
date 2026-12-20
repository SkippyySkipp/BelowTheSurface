Shader "BelowTheSurface/StylizedKelp"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Baked kelp color", 2D) = "white" {}
        [NoScaleOffset] _LightVariation("Underwater light variation", 2D) = "gray" {}
        [Normal][NoScaleOffset] _BumpMap("Baked veins and ridges", 2D) = "bump" {}
        _NormalStrength("Relief strength", Range(0,2)) = 0.85
        _CurrentStrength("Current sway (m)", Range(0,0.8)) = 0.38
        _BladeLift("Blade lift (m)", Range(0,0.8)) = 0.48
        _DeepGlow("Deep frond glow", Color) = (0.12,0.92,0.88,1)
        _GlowStrength("Bioluminescence", Range(0,1)) = 0.48
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        ZWrite On
        Pass
        {
            Name "KelpForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);
            TEXTURE2D(_LightVariation);
            SAMPLER(sampler_LightVariation);

            CBUFFER_START(UnityPerMaterial)
                half _NormalStrength;
                float _CurrentStrength;
                float _BladeLift;
                half4 _DeepGlow;
                half _GlowStrength;
            CBUFFER_END
            float _KelpWaterLevel;
            float _KelpDrawRange;
            float _BTS_Underwater;
            float _BTS_ViewerDepth;
            float _BTS_DiveLight;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half fog : TEXCOORD4;
                half3 blade : TEXCOORD5;
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                float3 origin = TransformObjectToWorld(float3(0,0,0));
                float phase = dot(origin.xz, float2(.27,.19));
                float t = _Time.y;
                // Same world height and column seed align neighbouring eight-metre segments.
                float s = p.y * .26 + phase + t * .62;
                float swing = sin(s) + .27 * sin(s * 2.17 - t * .38);
                float bend = cos(p.y * .33 - phase + t * .49);
                // Three atlas quadrants are blades. The last holds stems and gas floats.
                // Keep the blade sockets pinned and let the tips trail the current.
                float leaf = 1 - step(.5, input.uv.x) * step(.5, input.uv.y);
                float tip = leaf * saturate((frac(input.uv.y * 2) - .02734) * 1.058);
                float flex = tip * tip;
                float pigment = .5 + .5 * sin(dot(origin.xz, float2(7.31,3.17)));
                float flutter = sin(p.y * 1.38 + phase + tip * 4.6 - t * 1.64);
                output.blade = half3(leaf, tip, pigment);
                // A gentle persistent bend varies the silhouettes of whole stipes.
                float2 arc = float2(sin(p.y * .12 + phase * 1.9), cos(p.y * .17 + phase * .73));
                p.xz += arc * .64 + _CurrentStrength * float2(swing, bend) * .72;
                p.xz += flex * _CurrentStrength * float2(.64 + .38 * flutter, .42 * swing);
                p.y += tip * (_BladeLift * (.6 + pigment * .4) + _CurrentStrength * flutter * .46);
                // Part close fronds gently around the swimmer without physics colliders.
                float3 away = p - GetCameraPositionWS();
                float push = tip * saturate(1 - dot(away, away) * .64);
                p += away * push * push * 1.5;
                output.positionWS = p;
                output.positionCS = TransformWorldToHClip(p);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.tangentWS = half4(TransformObjectToWorldDir(input.tangentOS.xyz),
                                         input.tangentOS.w * GetOddNegativeScale());
                output.uv = input.uv;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // The same direction-dependent water haze as UnderwaterLight.shader.
            // Match the sky colour so distant leaves dissolve without stippling.
            half3 UnderwaterBackground(float3 ray)
            {
                half light = exp2(-.032 * _BTS_ViewerDepth);
                half up = saturate(ray.y * .8h + .5h);
                half3 background = unity_FogColor.rgb * lerp(half3(.15,.13,.24), half3(1.65,1.95,1.8), up * up);
                float3 sun = normalize(float3(_MainLightPosition.x * .7, 1, _MainLightPosition.z * .7));
                float2 across = normalize(sun.xz + float2(.001, 0));
                float2 uv = float2(dot(ray.xz, float2(across.y, -across.x)), dot(ray.xz, across)) / (1.35 - ray.y);
                uv = uv * float2(.68,.038) + _Time.y * float2(.008,.004);
                half bands = SAMPLE_TEXTURE2D_LOD(_LightVariation, sampler_LightVariation, uv, 2).b;
                half glow = saturate(.5h + .5h * dot(ray, sun));
                half intensity = _BTS_DiveLight * light * up * glow * glow * (.34h + bands * .38h);
                return background + half3(.035,.24,.32) * intensity;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half face = IS_FRONT_VFACE(frontFace, 1.0h, -1.0h);
                half3 normal = normalize(input.normalWS) * face;
                half3 tangent = normalize(input.tangentWS.xyz);
                half3 bitangent = normalize(cross(normal, tangent)) * input.tangentWS.w;
                half3 detail = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _NormalStrength);
                normal = normalize(tangent * detail.x + bitangent * detail.y + normal * detail.z);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                float depth = max(0, _KelpWaterLevel - input.positionWS.y);
                half deep = smoothstep(2, 60, depth);
                half nearLight = exp2(-depth * .036);
                Light sun = GetMainLight();
                half diffuse = saturate(dot(normal, sun.direction) * .5h + .5h);
                half transmission = saturate(dot(-normal, sun.direction)) * .14h * nearLight;
                float3 toEye = GetCameraPositionWS() - input.positionWS;
                float distance = length(toEye);
                float range = _KelpDrawRange > 0 ? _KelpDrawRange : 37;
                float visibility = 1 - smoothstep(range * .64, range, distance);
                clip(visibility - .001);
                half3 eyeDir = toEye / max(.001, distance);
<<<<<<< Updated upstream
                half leaf = input.blade.x, tip = input.blade.y, pigment = input.blade.z;
                half3 tint = lerp(half3(.52h,1.05h,1.44h), half3(1.40h,1.13h,.72h), pigment);
                albedo *= lerp(half3(1,1,1), tint * (.71h + .63h * tip), leaf);
                // Keep the atlas veins and variation, but filter out the warm pigments
                // first. Light travelling down and back through water loses red fastest.
                half luminance = dot(albedo, half3(.2126h, .7152h, .0722h));
                half3 filtered = lerp(albedo, luminance.xxx, .42h);
                filtered *= lerp(half3(.79h, .94h, .91h), half3(.24h, .67h, .88h), deep);
                half3 ambient = lerp(half3(.26h, .33h, .39h), half3(.09h, .16h, .23h), deep);
                half3 direct = min(sun.color, 1.25h) * nearLight;
                half3 color = filtered * (ambient + direct * (.19h + .64h * diffuse + transmission));
                // Thin edges transmit light, with an occasional luminous midrib below the shelf.
                half across = abs(frac(input.uv.x * 2) - .5h);
                half margin = smoothstep(.33h,.47h,across);
                half rib = 1 - smoothstep(.008h,.044h,across);
                half glint = leaf * (margin + .38h * rib) * tip;
                color += glint * .38h * nearLight * half3(.15h,.23h,.05h) * (.4h + transmission);
                half pulse = .72h + .28h * sin(_Time.y * .9 - input.positionWS.y * .85 + pigment * 7);
                color += _DeepGlow.rgb * _GlowStrength * pulse * smoothstep(15, 75, depth) * .35h *
                         (glint * (.25h + .75h * pigment) + .4h * leaf * smoothstep(.78h,.98h,tip));
=======
                // Keep the atlas veins and variation, but filter out the warm pigments
                // first. Light travelling down and back through water loses red fastest.
                half luminance = dot(albedo, half3(.2126h, .7152h, .0722h));
                half3 pigment = lerp(albedo, luminance.xxx, .42h);
                pigment *= lerp(half3(.79h, .94h, .91h), half3(.24h, .67h, .88h), deep);
                half3 ambient = lerp(half3(.26h, .33h, .39h), half3(.09h, .16h, .23h), deep);
                half3 direct = min(sun.color, 1.25h) * nearLight;
                half3 color = pigment * (ambient + direct * (.19h + .64h * diffuse + transmission));
>>>>>>> Stashed changes
                // Filtered surface light travels through nearby blades. Restrict it
                // to shallow water and keep it soft enough to avoid visible grids.
                float2 q = input.positionWS.xz * .82;
                float wave = sin(dot(q, float2(.73, 1.27)) + _Time.y * .6 +
                                 sin(dot(q, float2(1.7, -.48)) - _Time.y * .32));
                half caustic = smoothstep(.78h, 1.0h, wave) * nearLight * nearLight;
<<<<<<< Updated upstream
                color += filtered * direct * caustic * .12h;
=======
                color += pigment * direct * caustic * .12h;
>>>>>>> Stashed changes
                if (_BTS_Underwater > .5)
                {
                    half3 haze = UnderwaterBackground(-eyeDir);
                    // Gradual water attenuation starts well before the forest draw cutoff.
                    half3 clarity = exp2(-distance * half3(.115h, .062h, .045h));
                    color = lerp(haze, MixFogColor(color, haze, input.fog), clarity * visibility);
                    return half4(color, 1);
                }
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}

