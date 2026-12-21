Shader "BelowTheSurface/Dive mist"
{
    Properties { _Tint("Scatter", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            CBUFFER_END
            struct V { float4 clip : SV_POSITION; float3 local : TEXCOORD0; float3 p : TEXCOORD1; };
            V vert(float3 p : POSITION)
            {
                V o;
                o.local = p;
                o.p = TransformObjectToWorld(p);
                o.clip = TransformWorldToHClip(o.p);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 axis = TransformObjectToWorldDir(float3(0,0,1));
                float3 ray = GetWorldSpaceNormalizeViewDir(i.p);
                float3 radial = TransformObjectToWorldDir(float3(i.local.xy,0));
                float fade = smoothstep(.12,1,abs(dot(radial,ray))) * pow(saturate(1-i.local.z),2);
                fade *= smoothstep(.35,1.1,distance(_WorldSpaceCameraPos,i.p)) * (1-abs(dot(axis,ray))*.65);
                return half4(_Tint.rgb,.072*fade);
            }
            ENDHLSL
        }
    }
}
