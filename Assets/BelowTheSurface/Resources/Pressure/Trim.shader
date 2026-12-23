Shader "BelowTheSurface/PressureTrim"
{
 Properties { _Light("Charge",Color)=(0,1,1,1) _Phase("Cycle",Float)=1 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline"}
 Pass {
 Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Light;
 float _Phase;
 CBUFFER_END
 struct V {float4 clip:SV_POSITION;float3 n:TEXCOORD0;float2 uv:TEXCOORD1;float4 c:COLOR;float fog:TEXCOORD2;};
 V Vert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0,float4 c:COLOR){
 V o;o.clip=TransformObjectToHClip(p);o.n=TransformObjectToWorldNormal(n);o.uv=uv;o.c=c;o.fog=ComputeFogFactor(o.clip.z);return o;}
 half4 Frag(V i):SV_Target{
 float a=i.uv.x*6.283185, y=i.uv.y;
 float polish=.4+.65*saturate(dot(normalize(i.n),float3(.47,.8,.35)))+.073*sin(79*y+sin(13*a));
 float wave=sin(7*a+4*y+_Time.y*3+sin(a*3+_Time.y));
 float bubbles=smoothstep(.89,1,sin(18*a)*sin(12*y-4*_Time.y));
 float arc=1-smoothstep(.03,.22,abs(y-.5-.24*sin(a*11+floor(_Time.y*7))-.09*sin(31*a)));
 float energy=_Phase==38 ? arc : fmod(_Phase,2)<1 ? bubbles : smoothstep(.26,.96,wave);
 half3 col=polish*i.c.rgb+_Light.rgb*i.c.a*(.37+energy*.92);
 return half4(MixFog(col,i.fog),1);}
 ENDHLSL
 }
 }
}
