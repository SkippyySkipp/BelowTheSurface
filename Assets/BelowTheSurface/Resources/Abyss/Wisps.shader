Shader "BelowTheSurface/Abyss Wisps"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off
            Blend SrcAlpha One
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Spill;
            float _Magma, _DriftClock, _WispRange;
            struct Output
            {
                float4 position : SV_POSITION;
                float2 local : TEXCOORD0;
                half4 color : COLOR;
                half mist : TEXCOORD1;
            };
            Output Vert(float3 phaseData : POSITION, float2 corner : TEXCOORD0)
            {
                Output o;
                float3 anchor = TransformObjectToWorld(float3(0,0,0));
                float seed = dot(anchor.xz,float2(.53,1.27))+phaseData.x*317;
                float clock = _DriftClock * (.06 + phaseData.y*.055 + _Magma*.085);
                float age = frac(phaseData.z+clock+seed);
                float angle = seed + age*1.8;
                float mist = step(.85, phaseData.x);
                float radius = lerp(.67+phaseData.y*3.72,1.68*phaseData.y,mist);
                float3 centre = float3(radius*cos(angle),.15+age*(5.6+_Magma*3),radius*sin(angle));
                centre.x += .38*sin(age*6+seed);
                float3 world = TransformObjectToWorld(centre);
                float d = distance(world,_WorldSpaceCameraPos);
                float3 view = TransformWorldToView(world);
                float size = lerp(.095+.125*phaseData.y,1.37+age*1.74,mist);
                view.xy += corner * size;
                o.position = mul(UNITY_MATRIX_P,float4(view,1));
                o.local = corner;
                o.mist = mist;
                float pulse = sin(age*3.14159);
                float fade = smoothstep(.8,2,d)*(1-smoothstep(.52*_WispRange,_WispRange,d));
                float flicker = .76+.24*sin(_DriftClock*2.4+seed);
                o.color = half4(_Spill.rgb*2.7,fade*pulse*pulse*flicker);
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                half d = dot(i.local,i.local);
                half halo = saturate(1-d);
                half glint = .19*halo*halo + 1-smoothstep(.001,.026,d);
                return half4(i.color.rgb,i.color.a*lerp(glint,.042*halo*halo,i.mist));
            }
            ENDHLSL
        }
    }
}
