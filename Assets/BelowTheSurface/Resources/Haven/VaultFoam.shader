Shader "BelowTheSurface/Pearl stream"
{
    SubShader
    {
        Tags {"Queue"="Transparent+1" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            half _Silt;
            struct Drop { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; half fog:TEXCOORD1; };
            Drop vert(float3 p:POSITION,float2 uv:TEXCOORD0)
            {
                Drop o;
                o.clip=TransformObjectToHClip(p);
                o.uv=2*uv-1;
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 frag(Drop i):SV_Target
            {
                float d=length(i.uv);
                if(_Silt>.5)return half4(MixFog(half3(.46,.38,.23),i.fog),.41*(1-smoothstep(.02,1,d)));
                float sun=1-smoothstep(.06,.35,length(i.uv-float2(-.36,.43)));
                float rim=smoothstep(.55,.89,d);
                float alpha=(.081+.48*rim+sun)*(1-smoothstep(.83,1,d));
                return half4(MixFog(half3(.48,.81,.87)+sun,i.fog),alpha);
            }
            ENDHLSL
        }
    }
}
