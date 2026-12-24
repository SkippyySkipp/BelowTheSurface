Shader "BelowTheSurface/SignalDrift"
{
    Properties { _Clock("Time",Float)=0 _Energy("Signal",Float)=0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Cull Off Blend One One
            CGPROGRAM
            #pragma vertex Drift
            #pragma fragment Scatter
            #include "UnityCG.cginc"
            float _Clock,_Energy;
            struct Card { float4 vertex:POSITION; float2 corner:TEXCOORD0; float2 seed:TEXCOORD1; };
            struct Ray { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 colour:TEXCOORD1; };
            Ray Drift(Card v)
            {
                Ray o;
                float3 p=v.vertex.xyz;
                float seed=v.seed.x;
                float size=v.seed.y;
                float energy=.68+.32*sin(seed+_Clock*1.62);
                if(seed>=0)
                {
                    p.x+=sin(seed+_Clock*.49)*.49;
                    p.y+=sin(seed*.96+_Clock*.7)*.28+.65*cos(_Clock*.21+seed);
                    p.z+=cos(seed+_Clock*.26)*.29;
                }
                float3 q=UnityObjectToViewPos(p);
                float range=-q.z;
                o.uv=v.corner;
                q.xy+=size*v.corner;
                o.pos=mul(UNITY_MATRIX_P,float4(q,1));
                float visible=smoothstep(.16,.9,range)*(1-smoothstep(11,32,range));
                o.colour=seed<0?float3(.018,.47,.53)*_Energy*(.64+.19*energy):
                    lerp(float3(.26,.6,.64),float3(.88,.59,.29),frac(seed))*energy*.44;
                o.colour*=visible;
                return o;
            }
            half4 Scatter(Ray i):SV_Target
            {
                float k=saturate(1-dot(i.uv,i.uv));
                return half4(i.colour*k*k*k,0);
            }
            ENDCG
        }
    }
}
