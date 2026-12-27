Shader "BelowTheSurface/Reflected air"
{
    SubShader
    {
        Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Flow { float4 clip:SV_POSITION; float2 xy:TEXCOORD0; float3 world:TEXCOORD1; };
            Flow vert(float3 pos:POSITION)
            {
                Flow v;
                v.xy=pos.xy*2;
                v.world=TransformObjectToWorld(pos);
                v.clip=TransformWorldToHClip(v.world);
                return v;
            }
            half4 frag(Flow v):SV_Target
            {
                float t=_Time.y;
                float2 p=v.xy;
                float r=length(p);
                float skim=.52*sin(14*p.y+t*.83+sin(p.x*17+t))+.48*sin(13*p.x-t*.64+sin(7*p.y));
                float edge=1-r+skim*.011;
                clip(edge);
                float wave=sin(64*edge+5*skim-1.8*t)*.5+.5;
                float rim=1-smoothstep(0,.13,edge);
                float glass=1-abs(normalize(_WorldSpaceCameraPos-v.world).y);
                float glint=pow(wave,14)*(.13+.74*rim);
                return half4(lerp(half3(.042,.27,.31),half3(.49,.96,.92),.31*skim+.46*rim+glint),
                    saturate(.23+.45*glass+rim*.53+glint));
            }
            ENDHLSL
        }
    }
}
