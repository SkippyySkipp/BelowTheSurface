Shader "BelowTheSurface/Tidal plume"
{
    Properties { _Tint("Colour",Color)=(1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha One
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../Shaders/DiveBeams.hlsl"
            float4 _Flow,_Tint;
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float fade:TEXCOORD1; };
            V Vert(float3 p:POSITION,float2 uv:TEXCOORD0)
            {
                V o;
                float t=_Flow.z;
                float seed=p.x*85+p.y*17;
                float3 v=float3(_Flow.x,.13,_Flow.y);
                float3 drift=p+v*t*.05;
                drift=frac(drift*.5+.5)*2-1;
                float3 world=TransformObjectToWorld(drift);
                world.y+=.29*sin(t+seed);
                float size=.031+.019*sin(seed);
                float3 vertex=TransformWorldToView(world);
                float2 dir=mul((float3x3)UNITY_MATRIX_V,v).xy;
                float2 x=normalize(dir+float2(.0001,.0001));
                vertex.xy+=size*(x*uv.x*(1+4*length(_Flow.xy))+float2(-x.y,x.x)*uv.y);
                o.pos=mul(UNITY_MATRIX_P,float4(vertex,1));
                o.uv=uv;
                o.fade=_Flow.w*saturate((1-length(drift))*5)*saturate(1+vertex.z/39)*
                    smoothstep(.5,2,-vertex.z)*(.45+.23*sin(t*2+seed));
                if (ExcludePlankton(world)) o.fade=0;
                return o;
            }
            half4 Frag(V i):SV_Target {return half4(_Tint.rgb,i.fade*pow(saturate(1-dot(i.uv,i.uv)),2));}
            ENDHLSL
        }
    }
}
