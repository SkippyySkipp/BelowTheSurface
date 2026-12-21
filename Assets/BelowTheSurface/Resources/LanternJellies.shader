Shader "BelowTheSurface/LanternJellies"
{
    Properties { _JellyTime("Wave clock", Float) = 0 _Haze("Extinction", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend One One
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _JellyTime, _Haze, _JellyRange;
            CBUFFER_END

            struct Input { float3 p:POSITION; float3 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 pos:SV_POSITION; float3 uv:TEXCOORD0; half3 light:TEXCOORD1; };
            Output Vert(Input i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Output o;
                float3 origin = TransformObjectToWorld(float3(0,0,0));
                float seed = dot(origin, float3(.92, .28, .61));
                float beat = _JellyTime * (1.82 + .22 * sin(seed)) + seed;
                float pulse = .5 + .5 * sin(beat);
                float drift = _JellyTime * .39 + seed;
                float3 p = i.p;
                p.xz *= 1 - .23 * pulse;
                p.y *= .86 + .28 * pulse;
                float3 right = UNITY_MATRIX_V[0].xyz;
                if (i.uv.z > 1.5)
                {
                    p += (right * i.uv.x + UNITY_MATRIX_V[1].xyz * i.uv.y) * .56;
                }
                else if (i.uv.z > .5)
                {
                    float t = i.uv.y;
                    float wave = beat - t * 6 + i.p.x * 8;
                    p.xz += t * float2(.13*sin(wave) + .15, .08*cos(wave + i.p.z * 8));
                    p += right * i.uv.x * (.013 - .009*t);
                }
                float3 centre = origin + float3(.62*sin(drift), .36*cos(drift*.78) - .06*cos(beat), .36*cos(drift));
                float d = distance(centre, GetCameraPositionWS());
                float fog = d * _Haze;
                float fade = smoothstep(.55, 1.9, d) * (1 - smoothstep(.61*_JellyRange, _JellyRange, d)) * exp(-.45 * fog * fog);
                half3 tint = lerp(half3(.08,.97,1), half3(.87,.33,1), .5 + .5*sin(seed*.57));
                o.light = tint * fade * (.52 + .45*pulse);
                o.pos = TransformWorldToHClip(centre + TransformObjectToWorldDir(p, false));
                o.uv = i.uv;
                return o;
            }

            half4 Frag(Output i):SV_Target
            {
                float2 uv = i.uv.xy;
                float luma;
                if (i.uv.z > 1.5)
                    luma = .3 * pow(saturate(1 - dot(uv, uv)), 4);
                else if (i.uv.z > .5)
                    luma = (.55 - .32 * uv.y) * (1 - abs(uv.x)) + .3 * smoothstep(.9, 1, uv.y);
                else
                {
                    float rib = pow(saturate(cos(uv.x * 50.26548)), 12);
                    float lip = smoothstep(.72, .9, uv.y);
                    luma = .11 + .35 * rib + .38 * lip + .17 * (1 - uv.y);
                }
                return half4(i.light * luma, 0);
            }
            ENDHLSL
        }
    }
}
