Shader "BelowTheSurface/Rail Ice"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float _Rime;
            float4 _BTS_BoatWeather;
            struct Out
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 ice : TEXCOORD2;
                half fog : TEXCOORD3;
            };
            Out Vert(float3 pos : POSITION, float3 normal : NORMAL, float4 root : TEXCOORD0)
            {
                Out o;
                float growth=smoothstep(root.w,1,_Rime);
                float3 offset=pos-root.xyz;
                float3 local=root.xyz+offset*float3(sqrt(growth),growth,sqrt(growth));
                o.world=TransformObjectToWorld(local);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(normal);
                o.ice=float2(-offset.y,root.w);
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 Frag(Out i) : SV_Target
            {
                clip(i.world.y-_BTS_BoatWeather.w+.035);
                Light sun=GetMainLight();
                half3 n=normalize(i.normal);
                half3 v=GetWorldSpaceNormalizeViewDir(i.world);
                half edge=pow(1-saturate(dot(n,v)),3);
                half shine=pow(saturate(dot(reflect(-v,n),sun.direction)),36);
                half frost=1-smoothstep(.014,.118,i.ice.x);
                half rings=smoothstep(.87,1,sin(i.ice.x*148+i.ice.y*48));
                half facet=saturate(.5+.43*dot(n,normalize(half3(.48,.38,-.82)))+.19*dot(n,sun.direction));
                half3 ice=lerp(half3(.042,.21,.44),half3(.52,.88,1),facet);
                ice=lerp(ice,half3(.83,.95,1),saturate(.66*frost+.09*rings+.63*edge));
                half3 light=SampleSH(n)*.72+sun.color*(.32+.35*facet);
                ice*=clamp(light,.065,1.04);
                return half4(MixFog(ice+min(sun.color,1.5)*shine*.73,i.fog),1);
            }
            ENDHLSL
        }
    }
}
