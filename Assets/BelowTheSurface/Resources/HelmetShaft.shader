Shader "BelowTheSurface/Helmet Shaft"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-4" "RenderType"="Transparent" }
        Pass
        {
            Cull Back ZWrite Off ZTest Always
            Blend One One
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Source, _Cone, _BeamColor;
            CBUFFER_END
            float _BTS_Underwater, _BTS_ViewerDepth;

            struct ExitPoint
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
            };

            ExitPoint Vert(float3 position : POSITION)
            {
                ExitPoint o;
                o.world = TransformObjectToWorld(position);
                o.clipPos = TransformWorldToHClip(o.world);
                return o;
            }

            half4 Frag(ExitPoint i) : SV_Target
            {
                clip(_BTS_Underwater - .5);
                float2 uv = GetNormalizedScreenSpaceUV(i.clipPos);
                float3 eye = GetCameraPositionWS();
                float3 delta = i.world - eye;
                float3 ray = normalize(delta);
                float3 origin = eye - _Source.xyz;
                float scene = LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
                float pathEnd = min(length(delta), scene / max(.01,-TransformWorldToViewDir(ray).z));
                if (ray.y > 0) pathEnd = min(pathEnd, _BTS_ViewerDepth / ray.y);

                // Leave clear water at the visor. Sample suspended sediment in
                // world space so the light sweeps through it as the diver turns.
                float stride = max(0, pathEnd-.34)/12;
                float haze = .35 + unity_FogParams.x*2;
                float3 current = eye + _Time.y*float3(.04,-.02,.07);
                float sum = 0;
                [unroll] for (int k=0; k<12; k++)
                {
                    float d = .34 + stride*(k+.5);
                    float3 p = origin + ray*d;
                    float z = dot(p,_Cone.xyz);
                    float3 radial = p - z*_Cone.xyz;
                    float r2 = dot(radial,radial)*_Cone.w*_Cone.w / max(.001,z*z);
                    float cone = saturate(1-r2);
                    float3 water = current + ray*d;
                    float density = .86 + .24*sin(dot(water,float3(6,9,-7))) +
                        .19*sin(dot(water,float3(-13,7,15)));
                    sum += density * cone*cone * smoothstep(.2,.95,z) * exp2(-d*haze);
                }
                float strength = .024 * (1-exp2(-sum*stride*1.18));
                return half4(_BeamColor.rgb * strength, 0);
            }
            ENDHLSL
        }
    }
}
