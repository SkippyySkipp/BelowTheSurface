Shader "BelowTheSurface/SunShafts"
{
    Properties { [HideInInspector] _AirMask ("Cabin stencil", Int) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-5" "RenderType"="Transparent" }
        Pass
        {
            Stencil { Ref 0 ReadMask [_AirMask] Comp Equal Pass Keep }
            Cull Off ZWrite Off ZTest Always
            Blend One One
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _DiveSun; // refracted direction and shaft intensity
            float _DiveTime;
            float _BTS_ViewerDepth;

            float4 Vert(uint id : SV_VertexID) : SV_POSITION
            {
                return GetFullScreenTriangleVertexPosition(id);
            }

            half4 Frag(float4 clipPos : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(clipPos);
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
                float3 rayVS = ComputeWorldSpacePosition(uv,.5,UNITY_MATRIX_I_P);
                float3 ray = normalize(mul((float3x3)UNITY_MATRIX_I_V,rayVS));
                float3 sun = _DiveSun.xyz;
                // Angle around the refracted sun stays constant along each shaft.
                float3 right = normalize(cross(sun,float3(0,0,1)));
                float2 axis = float2(dot(ray,right),dot(ray,cross(right,sun)));
                float facing = dot(ray,sun);
                float2 drift = GetCameraPositionWS().xz * .038;
                float a = atan2(axis.x,axis.y+.00001);
                float t = _DiveTime;
                float warp = .045*sin(7*a+t*.27+drift.y)+.022*sin(13*a-t*.19+drift.x);
                float b = a+warp;
                float broad = .5+.5*cos(17*b+t*.19+drift.x);
                float thin = .5+.5*sin(51*b-t*.31+drift.y);
                float pool = .5+.5*sin(9*a+t*.24+drift.y);
                float shafts = (.54*smoothstep(.45,1,broad)+.31*pow(thin,5)+.15*pool)*
                               (.32+.68*pool);
                // Leave a clear band around the diver. Stop the light at opaque geometry.
                float distance = min(sceneDepth/max(.01,-normalize(rayVS).z),_BTS_ViewerDepth/max(ray.y,.01));
                float path = 1-exp2(-.149*max(0,distance-.65));
                float up = smoothstep(-.63,.85,ray.y);
                float weight = (.24+.76*up)*smoothstep(-.95,.62,facing);
                float radiance = shafts * weight * smoothstep(.095,.57,length(axis));
                radiance += .46*pow(saturate(facing),19)+.064*up;
                return half4(half3(.24,.78,.94)*radiance*path*_DiveSun.w,0);
            }
            ENDHLSL
        }
    }
}
