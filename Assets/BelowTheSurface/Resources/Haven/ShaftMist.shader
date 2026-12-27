Shader "BelowTheSurface/Chime Silt"
{
    SubShader
    {
        Tags { "Queue"="Transparent-12" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Frag { float4 clip:SV_POSITION; float2 radial:TEXCOORD0; float3 p:TEXCOORD1; };
            Frag vert(float3 p:POSITION)
            {
                Frag o;
                o.p=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.p);
                o.radial=p.xz;
                return o;
            }
            half4 frag(Frag i):SV_Target
            {
                float2 q=i.radial;
                float r=length(q);
                float d=_WorldSpaceCameraPos.y-i.p.y;
                float k=saturate(.62+.21*cos(19*r-_Time.y*.52+i.p.y*.136)+.07*sin(q.x*27+_Time.y*.78));
                float alpha=(1-smoothstep(.54,1,r))*smoothstep(9,41,d);
                half3 abyss=lerp(half3(.002,.009,.024),half3(.015,.091,.128),k*r);
                return half4(abyss,alpha);
            }
            ENDHLSL
        }
    }
}
