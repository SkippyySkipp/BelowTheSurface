Shader "BelowTheSurface/Signal"
{
 Properties {
  _MainTex ("Pigment",2D)="white"{}
  _Detail ("Normal XY, AO, Roughness",2D)="white"{}
  _Tint ("Tint",Color)=(1,1,1,1)
  _Metal ("Metal",Float)=0
  _Glow ("Light",Float)=0
  _Mist ("Mist",Color)=(0,0,0,1)
  _Fog ("Density",Float)=0
  _Clock ("Time",Float)=0
  _Skin ("Skin",Float)=0
  _Emitter ("Radiance",Vector)=(0,0,0,0)
  _Star ("Distant light",Float)=0
  _Wing ("Wing deformation",Float)=0
  _Depth ("Submerged",Float)=0
 }
 SubShader {
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #include "UnityCG.cginc"
   sampler2D _MainTex,_Detail;
   float4 _Tint,_Mist,_Emitter;
   float _Star;
   float _Wing,_Skin,_Clock,_Depth,_Metal,_Glow,_Fog;
   struct Out { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; float2 uv:TEXCOORD2; };
   Out vert(appdata_base v) {
    Out o;
    if(_Wing>.5){
     float span=abs(v.vertex.x);
     // Delayed tips and a trailing edge that follows the leading edge.
     float flex=max(0,span-.79);
     float beat=_Clock*1.31-flex*.39+v.vertex.z*.21;
     float amp=.086*flex*flex;
     v.vertex.y+=sin(beat)*amp;
     v.normal.x-=sign(v.vertex.x)*(.172*flex*sin(beat)-.39*amp*cos(beat))*v.normal.y;
     v.normal.z-=.21*amp*cos(beat)*v.normal.y;
     float tail=max(0,-v.vertex.z-2.2);
     v.vertex.x+=.022*tail*tail*sin(_Clock*1.29-tail*.61);
    }
    o.pos=UnityObjectToClipPos(v.vertex);
    o.normal=UnityObjectToWorldNormal(v.normal);
    o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
    o.uv=v.texcoord.xy;
    return o;
   }
   float4 frag(Out i):SV_Target {
    float4 map=tex2D(_Detail,i.uv);
    float3 n=normalize(i.normal);
    float3 x=ddx(i.world), y=ddy(i.world);
    float2 u=ddx(i.uv), v=ddy(i.uv);
    float3 a=cross(y,n),b=cross(n,x);
    float3 t=a*u.x+b*v.x, s=a*u.y+b*v.y;
    n=normalize(n+lerp(.25,.06,_Skin)*(t*(map.x*2-1)+s*(map.y*2-1))*rsqrt(max(1e-16,max(dot(t,t),dot(s,s)))));
    float3 eye=_WorldSpaceCameraPos-i.world;
    float3 view=normalize(eye), light=normalize(float3(-.52,.83,-.47));
    float3 paint=tex2D(_MainTex,i.uv).rgb*_Tint.rgb;
    paint=lerp(paint,_Tint.rgb*.84,_Skin*.86);
    float3 sheen=lerp(float3(.055,.055,.055),paint,_Metal);
    float spec=pow(saturate(dot(n,normalize(light+view))),lerp(150,6,map.a*map.a));
    float rim=pow(1-saturate(dot(n,view)),4);
    float3 rgb=paint*(float3(.21,.26,.34)+float3(1.2,1.03,.81)*saturate(dot(light,n)))*map.b;
    if(abs(i.world.y-4001)<.009) {
      float2 d=i.world.xz-float2(.31,.24);
      rgb*=1-.74*exp(-dot(d*d,float2(5,17)));
    }
    rgb+=sheen*(spec*1.7+rim*.7)*(1-map.a)+paint*_Glow;
    float range=length(eye);
    float2 p=i.world.xz+i.world.y*float2(.42,.24);
    float band=sin(p.x*3.7+_Clock+sin(p.y*3.4))+sin(p.y*3-_Clock*.67+cos(p.x*2));
    float lace=pow(saturate(1-abs(band)*1.8),3);
    rgb*=lerp(float3(1,.98,.95),float3(.28,.63,.72)+lace*.24*saturate(n.y+.32),_Depth);
    float3 delta=i.world-_Emitter.xyz;
    float radius2=max(.001,dot(delta,delta));
    float edge=saturate(.24-dot(n,delta*rsqrt(radius2)));
    rgb+=float3(.029,.42,.46)*_Emitter.w*edge/(1+radius2);
    if(_Star>.5) {
      float3 axis=normalize(i.normal);
      float strata=sin(16*axis.y+3*axis.x+sin(axis.z*6+_Clock*.17));
      float sunrise=saturate(dot(axis,normalize(float3(-.54,.71,-.37)))+.21);
      rgb=lerp(float3(.034,.128,.2),float3(1,.66,.27),sunrise)*(.87+.13*strata);
      rgb+=float3(.32,.77,.88)*rim;
    }
    float3 mist=_Mist.rgb*(1+_Depth*view.y*-.68);
    return float4(lerp(mist,rgb,exp(-range*_Fog*lerp(1,.16,_Star))),1);
   }
   ENDCG
  }
 }
}




