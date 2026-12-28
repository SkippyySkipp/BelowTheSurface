Shader "BelowTheSurface/Haven Glass"
{
 Properties
 {
  [PerRendererData] _StudyMoon ("Night study",Float)=0
 }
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
   float _ShowBubbles, _DryGlass, _StudyMoon;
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
    if(_DryGlass>2.5)
    {
     // Curved gauge lenses. Keep the optical centre clear of strong glare.
     half3 n=normalize(i.normal);
     half3 v=GetWorldSpaceNormalizeViewDir(i.world);
     half3 ray=reflect(-v,n);
     half r=length(i.local.xy)/.148;
     half border=smoothstep(.896,.997,r);
     half sky=smoothstep(.32,.91,ray.y);
     half strip=smoothstep(.66,.72,ray.y)*(1-smoothstep(.734,.79,ray.y));
     half glint=pow(saturate(dot(ray,normalize(half3(.416,.76,-.5)))),120);
     half3 glass=lerp(half3(.031,.095,.12),half3(.51,.798,.912),sky);
     glass+=half3(1,.853,.531)*(.47*glint+.25*strip)+.17*border;
     half opacity=.032+.075*sky+.1*strip+.196*glint+.23*border;
     return half4(MixFog(glass,i.fog),opacity);
    }
    if(_DryGlass>1.5)
    {
     half3 n=normalize(i.normal);
     half3 v=GetWorldSpaceNormalizeViewDir(i.world);
     half edge=pow(1-saturate(abs(dot(n,v))),3);
     half3 ray=reflect(-v,n);
     half pane=pow(saturate(dot(ray,normalize(half3(.35,.59,-.72)))),48);
     half wave=saturate(.46+.43*sin(8*ray.y+1.21*sin(4*ray.x+_Time.y*.24)));
     half3 glass=lerp(half3(.019,.136,.198),half3(.41,.756,.86),edge*wave)+pane*half3(.79,.676,.48);
     half band=smoothstep(.79,.835,ray.y)*(1-smoothstep(.88,.92,ray.y));
     half flash=band*smoothstep(.13,.69,ray.x);
     glass+=.21*wave*edge+half3(.53,.76,.82)*flash;
     return half4(MixFog(glass,i.fog),.087+.49*edge+.36*pane+.24*flash);
    }
    if(_DryGlass>.5)
    {
     half3 ray=reflect(-GetWorldSpaceNormalizeViewDir(i.world),normalize(i.normal));
     half pane=pow(saturate(dot(ray,normalize(half3(.41,.47,-.81)))),41);
     half edge=1-smoothstep(0,.015,min(i.local.y-1.049,1.731-i.local.y));
     half3 shade=half3(.16,.34,.39)+pane*half3(.78,.67,.43)+.43*rim;
     return half4(MixFog(shade,i.fog),.061+.33*rim+.12*edge+.24*pane);
    }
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
    // Only the occupied exhibit's pane receives this renderer property.
    if(_StudyMoon>.5)
    {
     float ripple=sin(u*.54+_Time.y*.56+sin(y*5))*cos(u*.31-_Time.y*.24);
     half shaft=pow(saturate(.46+.54*ripple),4)*smoothstep(.12,1,y);
     half3 night=lerp(half3(.008,.014,.068),half3(.036,.146,.354),y);
     night+=half3(.23,.52,.88)*(.36*shaft+.31*glint+.46*waterline)+bubble*.44;
     return half4(MixFog(night,i.fog),.34+.14*bubble+.28*rim+.18*waterline+.083*shaft);
    }
    return half4(MixFog(rgb,i.fog),.19+bubble*.19+.33*rim+.24*waterline+.12*glint);
   }
   ENDHLSL
  }
 }
}
