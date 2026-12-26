Shader "BelowTheSurface/ReefIce"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float3 positionOS:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Raster { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; float fog:TEXCOORD2; };
            Raster vert(Input i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Raster o;
                o.world=TransformObjectToWorld(i.positionOS);
                o.pos=TransformWorldToHClip(o.world);
                o.uv=i.uv;
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(Raster i):SV_Target
            {
                float3 n=normalize(cross(ddy(i.world),ddx(i.world)));
                float3 v=GetWorldSpaceNormalizeViewDir(i.world);
                float edge=pow(1-saturate(abs(dot(n,v))),3);
                float t=i.uv.y;
                float stripe=t+.042*sin(12.566*i.uv.x+1.3)+.012*cos(50.265*i.uv.x);
                float facet=saturate(.42+.26*n.x+.58*n.z);
                // Long broken glints and a blue core under the snowy rim.
                float vein=frac(i.uv.x*6+.2*t+.04*sin(t*21));
                float glint=(1-smoothstep(.005,.062,abs(vein-.52)))*smoothstep(.52,.63,t)*(1-smoothstep(.74,.85,t));
                half3 c=lerp(half3(.018,.085,.41),half3(.13,.70,.94),facet);
                c=lerp(c,half3(.84,1,1),smoothstep(.7,1,t)*.92);
                float lip=1-smoothstep(.41,.435,stripe);
                float strokes=1-smoothstep(.008,.018,abs(stripe-.61));
                c=lerp(c,half3(.84,.98,1),saturate(lip+.22*strokes+.66*edge+.76*glint));
                return half4(MixFog(c,i.fog),1);
            }
            ENDHLSL
        }
    }
}
