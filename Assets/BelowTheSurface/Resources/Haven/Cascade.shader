Shader "BelowTheSurface/Haven Springs"
{
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
  Pass
  {
   ZWrite Off
   Cull Off
   Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct V {float4 clip:SV_POSITION;float2 uv:TEXCOORD0;half fog:TEXCOORD1;};
   V vert(float3 p:POSITION,float2 uv:TEXCOORD0)
   {
      V o;
      o.clip=TransformObjectToHClip(p);o.fog=ComputeFogFactor(o.clip.z);o.uv=uv;
      return o;
   }
   half4 frag(V i):SV_Target
   {
      float t=_Time.y;
      float v=i.uv.y;
      float u=i.uv.x+.024*sin(t*3+v*12)+.005*sin(t*9-v*25);
      float foam=smoothstep(.78,.96,v+.031*sin(u*36+t*5));
      float streak=.48+.23*cos(u*61+t*.79)+.19*sin(u*149-t*1.36)+.14*sin(u*377+v*15-t*13);
      float ripple=.5+.5*cos(62*v-26*t+4*sin(127*u));
      float alpha=smoothstep(0,.11,min(u,1-u))*(.352+streak*.701+.282*foam)*smoothstep(0,.064,1-v);
      half3 rgb=lerp(half3(.023,.255,.408),half3(.93,1.13,1.18),saturate(.07+streak*.67+foam*.61+ripple*.19));
      return half4(MixFog(rgb,i.fog),alpha);
   }
   ENDHLSL
  }
 }
}
