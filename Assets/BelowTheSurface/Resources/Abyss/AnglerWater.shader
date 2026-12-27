Shader "BelowTheSurface/Angler water"
{
    Properties
    {
        _Perception("Panic, motion, interference",Vector)=(0,0,0,0)
        _Veil("Darkness",Float)=0
        _Dread("Peripheral darkness",Float)=0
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Perception;
                float _Veil,_Flare,_Impact,_Blackout,_Dread;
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
                alpha=max(alpha,_Dread*(.08+.75*edge));
                float ring=smoothstep(.58,1.24,r);
                float2 uv=GetNormalizedScreenSpaceUV(i.clip);
                float fear=smoothstep(.19,.97,_Perception.x)*edge;
                alpha=max(alpha,fear*.49);
                alpha=max(alpha,_Perception.z*(.33+.54*edge));
                float3 tint=float3(.0008,.002,.005)*alpha+float3(.009,.028,.037)*_Impact*ring;
                if(fear*_Perception.y>.001 && _Blackout<.01)
                {
                    float swell=sin(r*21-_Time.y*2.3)+.38*sin(uv.y*37+_Time.y*4);
                    float2 offset=(uv-.5)*swell*.022*fear;
                    float mixIn=.41*fear*(1-alpha);
                    tint+=SampleSceneColor(saturate(uv+offset))*mixIn;
                    alpha+=mixIn;
                }
                if(_Perception.z>.8 && _Perception.y>.5)
                {
                    float wave=abs(r-9*(1-_Perception.z));
                    tint+=float3(.043,.23,.32)*(1-smoothstep(.01,.14,wave));
                }
                // Edge-only luminous double refraction, behind the unmodified instruments.
                if(_Perception.w>.001 && _Blackout<.01)
                {
                    float strength=_Perception.w*smoothstep(.57,1.09,r);
                    float2 ghost=uv-.019*strength*float2(sin(uv.y*14+_Time.y*2.7),cos(uv.x*17-_Time.y*2));
                    float flare=pow(saturate(.5+.5*sin(33*r-_Time.y*4.5+uv.y*7)),6);
                    float wash=strength*.33*(1-alpha);
                    tint+=wash*(SampleSceneColor(saturate(ghost))*float3(.39,.87,1.235)+float3(.03,.27,.29)*flare);
                    alpha+=wash;
                }
                return half4(tint,alpha);
            }
            ENDHLSL
        }
    }
}
