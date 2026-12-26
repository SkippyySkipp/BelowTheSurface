Shader "BelowTheSurface/GuardianRelic"
{
    Properties
    {
        _Pigment("Pigment", 2D) = "white" {}
        _Relief("Tangent detail", 2D) = "bump" {}
        _Finish("Metal Roughness Occlusion Glow", 2D) = "white" {}
        _Life("Visibility", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../Shaders/WaterColumn.hlsl"
            TEXTURE2D(_Pigment); SAMPLER(sampler_Pigment);
            TEXTURE2D(_Relief); TEXTURE2D(_Finish);
            CBUFFER_START(UnityPerMaterial)
                float _Life;
            CBUFFER_END
            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 ws : TEXCOORD0;
                half3 n : TEXCOORD1;
                half4 tangent : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half fog : TEXCOORD4;
            };
            Varyings Vert(float3 p:POSITION, float3 n:NORMAL, float4 t:TANGENT, float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.ws = TransformObjectToWorld(p);
                o.clipPos = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(n);
                o.tangent = half4(TransformObjectToWorldDir(t.xyz), t.w);
                o.uv = uv;
                o.fog = ComputeFogFactor(o.clipPos.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 base = SAMPLE_TEXTURE2D(_Pigment,sampler_Pigment,i.uv).rgb;
                half4 f = SAMPLE_TEXTURE2D(_Finish,sampler_Pigment,i.uv);
                half3 bump = SAMPLE_TEXTURE2D(_Relief,sampler_Pigment,i.uv).xyz * 2 - 1;
                half3 side = cross(i.n,i.tangent.xyz)*i.tangent.w;
                half3 n = SafeNormalize(i.n*bump.z + i.tangent.xyz*bump.x + side*bump.y);
                float3 eye = SafeNormalize(GetCameraPositionWS()-i.ws);
                half3 lightDir = normalize(half3(-.4,.85,.2) + eye*.45);
                half highlight = pow(saturate(dot(n,SafeNormalize(lightDir+eye))),lerp(108,5,f.g));
                half3 spec = lerp(.075,base,f.r)*highlight*(1-f.g);
                half3 diffuse = base*(.33+.82*saturate(dot(n,lightDir)))*f.b;
                half rim = pow(1-saturate(dot(eye,n)),3);
                half3 glow = base*(.18+f.a*.84)*f.b + half3(.38,.8,.91)*rim*(.22+.07*sin(_Time.y*2.4));
                half3 lit = diffuse+spec;
                if (_BTS_WaterColumn.w>.5)
                    return half4(lerp(WaterScatter(eye), SubmergedSurface(i.ws,n,base*f.b,lit,glow), _Life),1);
                return half4(lerp(unity_FogColor.rgb,MixFog(lit+glow*.25,i.fog),_Life),1);
            }
            ENDHLSL
        }
    }
}
