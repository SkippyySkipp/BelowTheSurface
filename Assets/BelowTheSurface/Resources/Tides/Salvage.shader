Shader "BelowTheSurface/Tidal finds"
{
    Properties
    {
        _Tint("Signal", Color)=(1,1,1,1)
        _Pigment("Wreck patina", 2D)="white" {}
        [Normal] _Relief("Carved relief", 2D)="bump" {}
        _Surface("Metal / cavity / gloss", 2D)="white" {}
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
            #include "../../Shaders/WaterColumn.hlsl"
            TEXTURE2D(_Pigment); SAMPLER(sampler_Pigment);
            TEXTURE2D(_Relief); SAMPLER(sampler_Relief);
            TEXTURE2D(_Surface); SAMPLER(sampler_Surface);
            float4 _Find,_Tint;
            struct V {float4 pos:SV_POSITION;float3 world:TEXCOORD0;half3 n:TEXCOORD1;half4 tangent:TEXCOORD4;half4 dye:COLOR;float2 uv:TEXCOORD2;half fog:TEXCOORD3;};
            V Vert(float3 p:POSITION,float3 n:NORMAL,float4 tangent:TANGENT,half4 color:COLOR,float2 uv:TEXCOORD0)
            {
                V o;
                o.world=TransformObjectToWorld(p);
                float height=max(0,o.world.y-TransformObjectToWorld(float3(0,0,0)).y);
                o.world.x+=_Find.x*height*height*.13*sin(_Time.y*1.63+o.world.z*2.3);
                o.pos=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(n);
                o.fog=ComputeFogFactor(o.pos.z);
                o.tangent=half4(TransformObjectToWorldDir(tangent.xyz),tangent.w*GetOddNegativeScale());
                o.dye=color;
                o.uv=uv;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                clip(_Find.z-InterleavedGradientNoise(i.pos.xy,0));
                float3 n=normalize(i.n),eye=normalize(GetWorldSpaceViewDir(i.world));
                half3 key=normalize(half3(-.38,.94,-.28)+eye*.46);
                half3 relief=UnpackNormal(SAMPLE_TEXTURE2D(_Relief,sampler_Relief,i.uv));
                half3 bitangent=cross(n,i.tangent.xyz)*i.tangent.w;
                n=normalize(n+.42*(i.tangent.xyz*relief.x+bitangent*relief.y));
                half3 c=SAMPLE_TEXTURE2D(_Pigment,sampler_Pigment,i.uv).rgb*i.dye.rgb;
                half3 surface=SAMPLE_TEXTURE2D(_Surface,sampler_Surface,i.uv).rgb;
                half metal=saturate(surface.r*2.1);
                half glint=pow(saturate(dot(n,normalize(eye+key))),16+surface.b*52);
                // Lift deep teal and walnut in dim water without whitening the lightest paint.
                c=lerp(c,sqrt(max(c,0)),.29);
                half3 light=half3(.57,.68,.78)+.79*saturate(dot(n,key));
                if(_BTS_WaterColumn.w<.5)light+=.42*DiveBeams(i.world,n);
                half fresnel=pow(1-saturate(dot(n,eye)),3);
                half3 paint=c*min(light,1.61)*lerp(.4,1,surface.g);
                half sky=saturate(n.y*.65+.35);
                paint+=half3(.014,.041,.058)*sky*sky*i.dye.rgb;
                paint+=glint*(.065+.34*metal+.18*i.dye.a)*lerp(half3(1,1,1),c,.52*metal);
                paint+=half3(.065,.16,.19)*fresnel*(.4+metal+i.dye.a);
                // Only the enamel insets, living tips and mineral seams carry light.
                half pulse=.88+.14*sin(_Time.y*1.9+i.world.y*4);
                half3 glow=i.dye.a*pulse*(c+.31*_Tint.rgb+_Find.y*fresnel*.35);
                if(_BTS_WaterColumn.w>.5)
                    return half4(SubmergedSurface(i.world,n,c*surface.g,paint,glow),1);
                paint+=glow;
                return half4(MixFog(paint,i.fog),1);
            }
            ENDHLSL
        }
    }
}
