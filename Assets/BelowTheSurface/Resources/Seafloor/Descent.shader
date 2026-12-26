Shader "BelowTheSurface/Descent"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../Shaders/WaterColumn.hlsl"
            #include "../../Shaders/Echo.hlsl"
            float _WaveTime, _Range, _BTS_ViewerDepth, _BTS_DiveLight;
            struct Input
            {
                float3 vertex:POSITION;
                float3 normal:NORMAL;
                half4 tint:COLOR;
                float2 uv:TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 clip:SV_POSITION;
                float3 p:TEXCOORD0;
                half3 normal:TEXCOORD1;
                half4 paint:COLOR;
                half glow:TEXCOORD2;
            };
            Varyings Vertex(Input i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Varyings o;
                float3 p=TransformObjectToWorld(i.vertex);
                float a=_WaveTime*.67+p.x*.28+p.y*.78+p.z*.31;
                p.xz+=i.uv.x*float2(.42*sin(a)+.13*sin(a*2),.19*cos(a*.76));
                o.p=p;
                o.clip=TransformWorldToHClip(p);
                o.normal=TransformObjectToWorldNormal(i.normal);
                o.paint=i.tint;
                o.glow=i.uv.y*(.83+.17*cos(a*1.37));
                return o;
            }
            float hash(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.1030,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float noise(float2 p)
            {
                float2 cell=floor(p), t=frac(p);
                t=t*t*(3-2*t);
                return lerp(lerp(hash(cell),hash(cell+float2(1,0)),t.x),
                    lerp(hash(cell+float2(0,1)),hash(cell+1),t.x),t.y);
            }
            float4 _PelagicWeather;
            half4 Fragment(Varyings i):SV_Target
            {
                float3 v=GetCameraPositionWS()-i.p;
                float d=length(v);
                float3 eye=v/max(.001,d);
                float3 plane=normalize(cross(ddy(i.p),ddx(i.p)));
                float3 n=normalize(lerp(i.normal,plane*sign(dot(i.normal,plane)),.41));
                n=dot(n,eye)<0?-n:n;
                float2 grain=float2(i.p.x+i.p.z*.67,i.p.y+.24*i.p.z);
                float patch=noise(grain*.73);
                float vein=noise(grain*float2(.87,4.1)+patch);
                float fleck=noise(grain*15+vein);
                // Chipped ledges and mineral strata catch raking light at different scales.
                half seam=1-smoothstep(.012,.064,abs(vein-.45));
                half relief=patch*.36+vein*.32+fleck*.16-.12*seam;
                float3 dx=ddx(i.p), dy=ddy(i.p);
                float3 rx=cross(dy,n), ry=cross(n,dx);
                float det=dot(dx,rx);
                float3 slope=(rx*ddx(relief)+ry*ddy(relief))*sign(det)/max(abs(det),1e-7);
                n=normalize(n-slope*(.055/(1+.11*length(slope))));
                half3 pigment=i.paint.rgb*i.paint.rgb*(.63+.96*relief-.19*seam);
                half key=saturate(dot(n,normalize(float3(-.48,.76,.41))));
                half edge=pow(1-saturate(dot(n,eye)),3);
                half rime=saturate(.43+.41*n.y+.31*relief-.29*seam);
                pigment=lerp(pigment,half3(.39,.65,.84)*(.55+.59*rime)+pigment*.22,rime*_PelagicWeather.x);
                half3 col=pigment*(half3(.22,.36,.46)+half3(.54,.64,.66)*key);
                col*=.84+.28*_BTS_DiveLight;
                col+=half3(.018,.072,.092)*edge*(.5+relief);
                float rangeFade=1-smoothstep(.74*_Range,_Range,d);
                if(_BTS_WaterColumn.w>.5)
                {
                    half3 glow=i.glow*i.paint.rgb*half3(.78,1,1)*(.7+.35*relief+.43*edge);
                    half3 wet=SubmergedSurface(i.p,n,pigment,col,glow);
                    return half4(lerp(WaterScatter(eye),wet,rangeFade)+ShelfEcho(i.p,n,eye),1);
                }
                float haze=max(.025,unity_FogParams.x)*d;
                float fade=exp2(-haze*haze)*rangeFade;
                half3 water=unity_FogColor.rgb*lerp(half3(.15,.13,.24),half3(1.65,1.95,1.8),pow(saturate(.5-.8*eye.y),2));
                half3 emission=i.glow*i.paint.rgb*half3(.78,1,1)*(.7+.35*relief+.43*edge);
                // Emissive details read a little further than the non-luminous stone.
                return half4(lerp(water,col,fade)+emission*exp2(-.65*haze*haze)*rangeFade+ShelfEcho(i.p,n,eye),1);
            }
            ENDHLSL
        }
    }
}
