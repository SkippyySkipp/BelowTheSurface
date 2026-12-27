Shader "Haven/PloverLight"
{
    Properties { _Tint ("Glass tint",Color)=(1,.72,.21,1) }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha One
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            CBUFFER_END
            struct Varyings {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;float range:TEXCOORD1;};
            Varyings vert(float3 positionOS:POSITION,float2 uv:TEXCOORD0)
            {
                Varyings o;
                float3 world=TransformObjectToWorld(positionOS);
                o.positionCS=TransformWorldToHClip(world);
                o.uv=uv;
                o.range=length(world-_WorldSpaceCameraPos);
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float u=abs(2*i.uv.y-1);
                float shaft=.16*pow(saturate(1-u),1.7)+.71*exp(-73*u*u);
                float mote=sin(i.uv.x*113-_Time.y*1.8)*sin(i.uv.x*59+_Time.y*.55);
                float mist=1-smoothstep(10,68,i.range);
                return half4(_Tint.rgb,shaft*(.91+.19*mote)*mist*_Tint.w);
            }
            ENDHLSL
        }
    }
}
