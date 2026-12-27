Shader "BelowTheSurface/Haven Glass"
{
 SubShader
 {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float _ShowBubbles;
   struct FromMesh { float4 position:POSITION; float3 normal:NORMAL; };
   struct Fragment { float4 position:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; float3 local:TEXCOORD2; half fog:TEXCOORD3; };
   Fragment vert(FromMesh v)
   {
    Fragment o;
    o.world=TransformObjectToWorld(v.position.xyz);
    o.position=TransformWorldToHClip(o.world);
    o.normal=TransformObjectToWorldNormal(v.normal);
    o.local=v.position.xyz;
    o.fog=ComputeFogFactor(o.position.z);
    return o;
   }
   half4 frag(Fragment i):SV_Target
   {
    float rim=pow(1-saturate(dot(i.normal,GetWorldSpaceNormalizeViewDir(i.world))),3);
    float u=i.local.x*32+i.local.z*8;
    float y=i.local.y+.5;
    half waterline=smoothstep(.966,.98,y+.006*sin(u*2+_Time.y*1.4));
    half glint=smoothstep(.95,1,sin(u*.78-y*6))*y;
    half3 rgb=lerp(half3(.018,.19,.29),half3(.12,.78,.72),y)+waterline*.44+glint*.22;
    // Only upgraded exhibits use bubbles. The dock lodge retains its original glass.
    float2 bubbles=float2(i.world.x*3+i.world.z*2.11,i.world.y*1.7-_Time.y*.43);
    bubbles.y+=sin(floor(bubbles.x)*27)*3;
    float2 d=frac(bubbles)-.5;
    float ring=abs(length(d)-.056);
    float bubble=step(0.5,_ShowBubbles)*(1-smoothstep(.006,.032,ring))*step(.56,sin(floor(bubbles.x)*76))*smoothstep(.16,.49,y)*(1-smoothstep(.83,1,y));
    rgb+=bubble*.44;
    return half4(MixFog(rgb,i.fog),.19+bubble*.19+.33*rim+.24*waterline+.12*glint);
   }
   ENDHLSL
  }
 }
}
