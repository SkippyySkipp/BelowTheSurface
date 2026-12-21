Shader "BelowTheSurface/Marine fixtures"
{
    Properties { _Glow("Lens", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../Shaders/DiveBeams.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Glow;
            CBUFFER_END
            struct V { float4 clip : SV_POSITION; half4 paint : COLOR; float3 p : TEXCOORD0; half3 n : TEXCOORD1; half fog : TEXCOORD2; };
            V vert(float3 p : POSITION, half4 tint : COLOR, half3 n : NORMAL)
            {
                V o;
                o.p = TransformObjectToWorld(p);
                o.n = TransformObjectToWorldNormal(n);
                o.clip = TransformWorldToHClip(o.p);
                o.fog = ComputeFogFactor(o.clip.z);
                o.paint = tint;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                Light sun = GetMainLight();
                half3 v = GetWorldSpaceNormalizeViewDir(i.p);
                half3 lit = SampleSH(i.n)+sun.color*(.08+.8*saturate(dot(i.n,sun.direction)));
                lit += DiveBeams(i.p,i.n);
                half3 h = normalize(v+sun.direction);
                half gloss = pow(saturate(dot(h,i.n)),24);
                half3 color = i.paint.rgb*(lit+.036+gloss*sun.color) + _Glow.rgb*(1-i.paint.a);
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
    }
}
