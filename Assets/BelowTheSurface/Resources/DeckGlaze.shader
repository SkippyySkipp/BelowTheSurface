Shader "BelowTheSurface/Deck glaze"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            // Port tackle uses a mirrored transform. The opaque part already owns depth.
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../Shaders/BoatWeather.hlsl"
            float4x4 _WorldToBoat;
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half fog : TEXCOORD2;
            };
            Varyings Vert(float3 p : POSITION, half3 n : NORMAL)
            {
                Varyings o;
                o.world=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 p=mul(_WorldToBoat,float4(i.world,1)).xyz;
                half3 n=normalize(i.normal);
                half up=normalize(mul((float3x3)_WorldToBoat,n)).y;
                Light sun=GetMainLight();
                half3 tint=SampleSH(n)+half3(.06,.08,.11)+sun.color*(.08+.75*saturate(dot(n,sun.direction)));
                half4 glaze=DeckCoating(p,i.world,n,up,1,tint);
                return half4(MixFog(glaze.rgb,i.fog),glaze.a);
            }
            ENDHLSL
        }
    }
}
