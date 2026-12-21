Shader "BelowTheSurface/Dive bubbles"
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
                float rim = smoothstep(.55,.94,d)*(1-smoothstep(.94,1,d));
                float fleck = 1-smoothstep(.09,.31,length(i.uv-float2(-.32,.43)));
                return half4(.51,.87,1, (.56*rim+.89*fleck)*i.fade);
            }
            ENDHLSL
        }
    }
}
