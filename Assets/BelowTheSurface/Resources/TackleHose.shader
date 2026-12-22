Shader "BelowTheSurface/Inspection hose"
{
    Properties { _Tint ("Flow", Color) = (0.1,0.9,0.8,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END
            struct Input { float3 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half facing : TEXCOORD1;
                half fog : TEXCOORD2;
            };
            Varyings Vert(Input v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(world);
                o.facing = saturate(dot(TransformObjectToWorldNormal(v.normal), GetWorldSpaceNormalizeViewDir(world)));
                o.fog = ComputeFogFactor(o.pos.z);
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                // Keep the short gauge window clear and soften corrugations at distance.
                float along = i.uv.y;
                if (along < 0)
                {
                    float t = -along-1;
                    float spiral = i.uv.x*5 + t*1.6 + _Time.y*3.5;
                    half streak = smoothstep(.90,.998,cos(spiral*6.283185));
                    half fade = 1-smoothstep(.28,1,t);
                    return half4(MixFog(.52+_Tint.rgb*.72,i.fog), fade*(.035+.49*streak));
                }
                float rings = along * 11;
                half rib = step(.36,along) * smoothstep(.4,.8,cos(rings*6.283185))
                    * saturate(1-fwidth(rings));
                half rim = (1-i.facing)*(1-i.facing);
                half flow = pow(saturate(.5+.5*cos(along*5-_Time.y*10)),12);
                half glint = pow(abs(sin(i.uv.x*6.283185)),18);
                half3 pvc = half3(.036,.095,.13) + _Tint.rgb*(.11+.35*flow+.4*rim) + glint*.21;
                half3 col = lerp(pvc,half3(.018,.04,.055)+.12*glint,rib);
                half opacity = along < .26 ? .045+.56*rim+.13*glint :
                    .12+.62*rim+.56*rib+.18*glint+.13*flow;
                return half4(MixFog(col,i.fog),saturate(opacity));
            }
            ENDHLSL
        }
    }
}
