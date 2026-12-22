Shader "BelowTheSurface/Angler water"
{
    Properties
    {
        _Veil("Darkness",Float)=0
        _Flare("Glow",Float)=0
        _Impact("Impact",Float)=0
        _Blackout("Blackout",Float)=0
        [Enum(UnityEngine.Rendering.CompareFunction)] _Depth("Depth test",Float)=4
        [Enum(UnityEngine.Rendering.BlendMode)] _Dest("Destination",Float)=1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+400" }
        Pass
        {
            Cull Off ZWrite Off ZTest [_Depth]
            Blend One [_Dest]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Veil,_Flare,_Impact,_Blackout;
            CBUFFER_END
            struct Varyings { float4 clip: SV_POSITION; float2 p: TEXCOORD0; };
            Varyings Vert(float3 vertex:POSITION)
            {
                Varyings o;
                o.p=vertex.xy*2;
                o.clip=_Flare>0 ? TransformObjectToHClip(vertex) : float4(o.p,UNITY_NEAR_CLIP_VALUE,1);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float r=length(i.p);
                if(_Flare>0)
                {
                    float spread=(exp(-5*r)+.63*exp(-13*r))*saturate(1-r);
                    return half4(float3(.045,.75,1)*spread*_Flare,0);
                }
                float edge=smoothstep(.18,1.19,r);
                float alpha=saturate(_Veil*(.72+.31*edge)+_Impact*.10);
                // A dark pressure wave contracts to a tunnel and clears without a white flash.
                alpha=max(alpha,saturate(_Blackout*(.99+.56*edge)));
                float ring=smoothstep(.58,1.24,r);
                return half4(float3(.0008,.002,.005)*alpha+float3(.009,.028,.037)*_Impact*ring,alpha);
            }
            ENDHLSL
        }
    }
}
