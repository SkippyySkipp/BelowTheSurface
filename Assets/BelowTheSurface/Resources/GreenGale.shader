Shader "BelowTheSurface/GreenGale"
{
    Properties { _Rain ("Rain", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Rain, _GaleStrength, _GaleTime;
            struct Input { float3 pos:POSITION; float2 uv:TEXCOORD0; };
            struct Output { float4 pos:SV_POSITION; float3 ray:TEXCOORD0; float2 uv:TEXCOORD1; };
            Output Vert(Input v)
            {
                Output o;
                float3 p = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(p);
                o.ray = p - GetCameraPositionWS();
                o.uv = v.uv;
                return o;
            }
            float GaleHash(float2 p)
            {
                float3 v = frac(p.xyx * float3(.1031,.1030,.0973));
                v += dot(v, v.yzx + 33.33);
                return frac((v.x + v.y) * v.z);
            }
            float GaleNoise(float2 p)
            {
                float2 a = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(GaleHash(a),GaleHash(a+float2(1,0)),f.x),
                            lerp(GaleHash(a+float2(0,1)),GaleHash(a+1),f.x), f.y);
            }
            half4 Frag(Output i):SV_Target
            {
                if (_Rain > .5)
                {
                    float2 falloff = saturate(1-abs(i.uv*2-1));
                    return half4(.28,1,.44,falloff.x*falloff.y*_GaleStrength*.88);
                }
                float3 dir = normalize(i.ray);
                float2 p = dir.xz * 3 / max(.14,dir.y+.26) + _GaleTime*float2(.048,.021);
                float density = .56*GaleNoise(p) + .27*GaleNoise(p*2.13+17) +
                    .12*GaleNoise(p*4.6-_GaleTime*.045) + .05*GaleNoise(p*10);
                half3 cloud = lerp(half3(.012,.056,.058),half3(.11,.56,.26),smoothstep(.24,.82,density));
                cloud += half3(.13,.30,.09)*smoothstep(.65,.86,density);
                return half4(cloud, _GaleStrength * smoothstep(-.07,.08,dir.y));
            }
            ENDHLSL
        }
    }
}
