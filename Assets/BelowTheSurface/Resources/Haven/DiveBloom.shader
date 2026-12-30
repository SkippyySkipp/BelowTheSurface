Shader "BelowTheSurface/Dive bloom"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-15" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../Shaders/WaterColumn.hlsl"

            struct Vertex { float3 position:POSITION; half4 hue:COLOR; float4 uv:TEXCOORD0; };
            struct Pixel { float4 position:SV_POSITION; half4 hue:COLOR; float2 uv:TEXCOORD0; float3 meta:TEXCOORD1; };
            Pixel Vert(Vertex v)
            {
                Pixel o;
                float3 p=TransformObjectToWorld(v.position);
                float r=v.uv.z;
                float cloud=v.uv.w;
                float rise=frac(cloud+_Time.y*.17);
                if(cloud>0)
                {
                    p.y+=rise*5.36;
                    p.x+=rise*(sin(1.6*rise+3*cloud)+.23*sin(_Time.y));
                    p.z+=rise*.41*cos(5*cloud);
                    r*=.31+rise*1.17;
                }
                float d=distance(p,_WorldSpaceCameraPos);
                p+=UNITY_MATRIX_V[0].xyz*r*v.uv.x+UNITY_MATRIX_V[1].xyz*r*v.uv.y;
                o.position=TransformWorldToHClip(p);
                o.uv=v.uv.xy;
                o.hue=v.hue;
                o.meta=float3(cloud,rise,WaterTransmission(d)*smoothstep(.4,1.51,d));
                return o;
            }

            half4 Frag(Pixel i):SV_Target
            {
                half r2=dot(i.uv,i.uv);
                float fog=i.meta.z;
                if(i.meta.x>0)
                {
                    float t=i.meta.y;
                    half swirl=sin(i.uv.y*15+t*3+sin(i.uv.x*11+t*9))*.12+sin(i.uv.x*23+t*8)*.06;
                    float attenuation=smoothstep(.97,.12,r2+swirl)*sin(t*3.14159);
                    float a=attenuation*fog*.28;
                    return half4(i.hue.rgb*a,a);
                }
                float fall=saturate(1-r2);
                half core=exp2(-r2*144);
                half glow=(core*2.2+.42*exp2(-r2*11)+.093*fall*fall)*fall;
                return half4(i.hue.rgb*glow*fog,0);
            }
            ENDHLSL
        }
    }
}
