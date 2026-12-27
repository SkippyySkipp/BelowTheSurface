Shader "BelowTheSurface/NacreWeave"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _SilkA,_SilkB,_SilkC;
            float _Moon,_Scale;
            struct V {float4 clip:SV_POSITION;float2 uv:TEXCOORD0;};
            V Vert(float3 p:POSITION,float2 uv:TEXCOORD0)
            {
                V o;
                o.clip=TransformObjectToHClip(p);
                o.uv=uv;
                return o;
            }
            // Pattern indices follow the nine families of surface marks on Pelagic skin.
            float mark(float2 uv,float pattern)
            {
                float u=frac(uv.x),y=sin(uv.y*6.283185);
                float warp=u*6.283+y*.55;
                float bars=sin(warp*round(2+pattern*.63)+1.4*sin(y*3));
                float band=sin(y*11+sin(warp*2)+pattern);
                float spots=sin(u*50.26548+2*sin(y*5))*cos(y*12);
                float m=pattern<2?bars:pattern<3?band:pattern<4?spots:
                        pattern<5?sin(abs(y)*7-warp*4):pattern<6?min(bars,band):
                        pattern<7?abs(spots)*1.4:pattern<8?cos(y*5+warp*3):
                        pattern<9?.64*band+.6*spots:sin(y*22+bars*2);
                return smoothstep(.47,.71,m);
            }
            half4 Frag(V i):SV_Target
            {
                float2 p=i.uv;
                float2 v=p*float2(4,1.5)*_Scale;
                float a=mark(v,_SilkA.a);
                float b=mark(v*float2(1.5,1)+.135,_SilkB.a);
                float c=mark(v*float2(1,2)+float2(.5,.125),_SilkC.a);
                float2 thread=v*float2(66,44);
                float twill=.051*sin(thread.x*6.283)*cos(thread.y*6.283);
                float2 tile=frac(v*float2(18,11)+float2(.5*floor(v.y*11),0))-.5;
                float scales=smoothstep(.82,1,cos((tile.y+tile.x*tile.x)*6.283));
                half3 ink=lerp(_SilkA.rgb*.164,_SilkA.rgb*.52,.45*a+.22*scales);
                ink=lerp(ink,_SilkB.rgb*.67,.73*b);
                ink=lerp(ink,_SilkC.rgb,.88*c);
                float2 slope=float2(ddx(c+b),ddy(c+b));
                float shade=1-.48*length((p-.5)*1.61);
                float fold=.081*sin(p.x*119+.79*sin(p.y*6));
                half3 color=ink*(.91+fold+twill+.12*scales)*shade+.09*saturate(dot(slope,float2(.5,-1)));
                if(_Moon>0)
                {
                    // A second pane of water between the backcloth and swimming lanes.
                    half3 water=lerp(half3(.011,.052,.067),half3(.025,.134,.162),p.y);
                    half sun=sin(p.x*96+sin(p.y*4)+_Time.y*.24)*sin(p.x*56+_Time.y*.55);
                    color=water*(.72+.146*sun)+color*.164;
                }
                return half4(lerp(color,color*half3(.142,.29,.43),_Moon),1);
            }
            ENDHLSL
        }
    }
}
