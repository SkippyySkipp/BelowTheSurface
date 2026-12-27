Shader "BelowTheSurface/Shell dust"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 p:SV_POSITION; float2 uv:TEXCOORD0; float fade:TEXCOORD1; };
            V vert(float3 p:POSITION, float2 uv:TEXCOORD0)
            {
                V o;
                o.p = TransformObjectToHClip(p);
                o.uv = uv*2-1;
                o.fade = smoothstep(.08,.4,o.p.w)*(1-smoothstep(7,25,o.p.w));
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float d = length(i.uv);
                half grit=frac(72.48*sin(7.14*floor(i.uv.x*13)+91.34*floor(i.uv.y*13)));
                half veil=(1-smoothstep(.126,.937,d))*(.19+.51*grit);
                return half4(.76,.659,.491,veil*i.fade);
            }
            ENDHLSL
        }
    }
}
