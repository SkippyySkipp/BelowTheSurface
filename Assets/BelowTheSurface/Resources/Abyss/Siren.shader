Shader "BelowTheSurface/Veil"
{
 Properties
 {
    _Paint("Pigment and veins",2D)="white"{}
    _Relief("Dermis",2D)="gray"{}
    _Write("Opaque",Float)=1
    _Opacity("Presence",Float)=1
    _Lit("Diver torch",Float)=0
 }
 SubShader
 {
    Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent"}
    Pass
    {
        Cull Off
        ZWrite [_Write]
        Blend SrcAlpha OneMinusSrcAlpha
        HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_fog
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../Shaders/WaterColumn.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Write,_Opacity,_Lit;
        CBUFFER_END
        TEXTURE2D(_Paint); SAMPLER(sampler_Paint);
        TEXTURE2D(_Relief); SAMPLER(sampler_Relief);
        struct I {float4 p:POSITION; float3 n:NORMAL; float4 t:TANGENT; float2 uv:TEXCOORD0;};
        struct V {float4 p:SV_POSITION; float3 n:TEXCOORD0; float4 t:TEXCOORD1; float2 uv:TEXCOORD2; float3 pos:TEXCOORD3; float fog:TEXCOORD4;};
        V vert(I v)
        {
            V o;
            o.pos=TransformObjectToWorld(v.p.xyz);
            o.p=TransformWorldToHClip(o.pos);
            o.n=TransformObjectToWorldNormal(v.n);
            o.t=float4(TransformObjectToWorldDir(v.t.xyz),v.t.w*GetOddNegativeScale());
            o.uv=v.uv;
            o.fog=ComputeFogFactor(o.p.z);
            return o;
        }
        half4 frag(V i):SV_Target
        {
            half4 dye=SAMPLE_TEXTURE2D(_Paint,sampler_Paint,i.uv);
            half4 map=SAMPLE_TEXTURE2D(_Relief,sampler_Relief,i.uv);
            float3 eye=GetWorldSpaceViewDir(i.pos);
            float dist=length(eye);
            eye=normalize(eye);
            half3 nm=map.xyz*2-1;
            half3 n=normalize(i.n*nm.z+i.t.xyz*nm.x+cross(i.n,i.t.xyz)*i.t.w*nm.y);
            // Two-sided filaments catch the same light from above as the skin.
            n*=dot(n,eye)<0 ? -1 : 1;
            half view=saturate(dot(n,eye));
            half edge=pow(1-view,2.6);
            half beam=_Lit*saturate(1-dist/14);
            half3 key=normalize(half3(.45,.78,.45));
            half3 back=normalize(half3(-.56,.67,-.47));
            half keyLight=saturate(dot(n,key)*.75+.25);
            half glint=pow(saturate(dot(n,normalize(eye+key))),52);
            half rim=pow(saturate(dot(n,normalize(eye+back))),32);
            half sheen=saturate(dot(n,back))*(.24+.76*edge);
            half pulse=.41+.073*sin(_Time.y*1.78+i.pos.z*2.6);
            half3 pearl=half3(.62,.97,.93);
            half3 cold=half3(.25,.7,.85);
            half3 color=dye.rgb*map.a*(half3(.19,.26,.34)+half3(.77,.9,.92)*keyLight+.48*beam*view);
            half a=1;
            if(_Write<.5)
            {
                // The alpha chart marks the raised lace and the denser scalloped edges.
                half fibre=saturate(dye.a);
                a=saturate(.095+.57*fibre+.25*edge+.08*glint);
                color+=pearl*(.25*fibre+.35*glint+.27*rim)+cold*(.28*edge+.29*sheen);
            }
            else
            {
                half wet=saturate(2.8*dot(dye.rgb,half3(.33,.33,.34)));
                color+=pearl*(.29*glint+.39*rim)*wet+half3(.13,.29,.32)*(sheen+.34*edge);
                if(_BTS_WaterColumn.w<.5)color+=cold*dye.a*pulse;
            }
            if(_BTS_WaterColumn.w>.5)
                return half4(SubmergedSurface(i.pos,n,dye.rgb*map.a,color,cold*dye.a*pulse*_Write),a*_Opacity);
            return half4(MixFog(color,i.fog),a*_Opacity);
        }
        ENDHLSL
    }
 }
}
