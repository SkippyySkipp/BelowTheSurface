Shader "BelowTheSurface/Rescue braid"
{
    Properties
    {
        _Core ("Sheath", Color) = (.6,.32,.1,1)
        _Trace ("Fleck", Color) = (.87,.55,.26,1)
        _Edge ("Binding", Color) = (.38,.2,.07,1)
        _Grade ("Construction", Float) = 0
    }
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
            CBUFFER_START(UnityPerMaterial)
                half4 _Core, _Trace, _Edge;
                half _Grade;
            CBUFFER_END
            struct Attributes { float3 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 view : TEXCOORD2;
                half fog : TEXCOORD3;
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.view = GetWorldSpaceViewDir(world);
                o.fog = ComputeFogFactor(o.pos.z);
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                // Two opposed lays cross over and under one another. Filter out
                // yarns, then the individual plies as they approach a pixel.
                float turn = i.uv.x;
                float axial = i.uv.y;
                float2 lays = float2(turn + axial, turn - axial);
                float footprint = max(fwidth(lays.x), fwidth(lays.y));
                float strand = lays.x*3;
                float tracer = smoothstep(.18,.26,cos(6.283185*lays.x));
                float edging = smoothstep(.52,.6,cos(6.283185*(lays.x+.33)));
                if (_Grade > .5)
                {
                    float2 braid = lays*4;
                    float2 ply = floor(braid);
                    bool right = frac((ply.x+ply.y)*.5) < .25;
                    strand = right ? braid.x : braid.y;
                    float lane = frac((right ? ply.x : ply.y+2)*.25);
                    tracer = step(.7,lane);
                    edging = step(.45,lane)-tracer;
                }
                float x = frac(strand)*2-1;
                float curve = sqrt(saturate(1-x*x));
                float yarn = cos(strand*6.283185*6 + .7*sin(6.283185*turn*4));
                float ridge = .30 + .8*curve - .15*x + .12*yarn*(1-smoothstep(.006,.033,footprint));
                half3 color = lerp(lerp(_Core.rgb,_Edge.rgb,edging),_Trace.rgb,tracer);
                float blur = smoothstep(.039,.14,footprint);
                half3 average = _Core.rgb*.5 + _Trace.rgb*.25 + _Edge.rgb*.25;
                color = lerp(color*ridge,average*.93,blur);
                float3 normal = normalize(i.normal);
                float facing = saturate(dot(normal, normalize(i.view)));
                float wrap = saturate(.58+.42*dot(normal,normalize(float3(.4,.7,.52))));
                color *= (.48+.63*wrap)*(.57+.43*facing);
                color += half3(.09,.103,.115)*pow(1-facing,3);
                if (_Grade > 2.5) color += _Trace.rgb*.54*lerp(tracer*ridge,.25,blur);
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
    }
}
