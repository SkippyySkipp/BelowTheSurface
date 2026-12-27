Shader "BelowTheSurface/Lost Fleet"
{
 SubShader
 {
  Tags { "Queue"="Transparent-4" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Mesh {float4 positionOS:POSITION;float3 normal:NORMAL;};
   struct Pixel {float4 clip:SV_POSITION;float3 p:TEXCOORD0;half3 n:TEXCOORD1;float fog:TEXCOORD2;};
   Pixel vert(Mesh v)
   {
    Pixel o;
    o.p=TransformObjectToWorld(v.positionOS.xyz);
    o.clip=TransformWorldToHClip(o.p);
    o.n=TransformObjectToWorldNormal(v.normal);
    o.fog=ComputeFogFactor(o.clip.z);
    return o;
   }
   half4 frag(Pixel i):SV_Target
   {
    float3 dir=GetWorldSpaceNormalizeViewDir(i.p);
    half rim=pow(1-saturate(dot(i.n,dir)),2);
    half shimmer=.5+.5*sin(i.p.y*5.4+sin(i.p.x*1.6+i.p.z*1.1)-_Time.y*2.2);
    half3 rgb=lerp(half3(.018,.22,.28),half3(.2,1,.82),rim+.14*shimmer)+saturate(i.n.y)*.14;
    float distanceToEye=distance(_WorldSpaceCameraPos,i.p);
    return half4(MixFog(rgb,i.fog),(.13+rim*.57+.12*shimmer)*smoothstep(1,6,distanceToEye)*(1-smoothstep(83,142,distanceToEye)));
   }
   ENDHLSL
  }
 }
}
