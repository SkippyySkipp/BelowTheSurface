Shader "BelowTheSurface/Pelagic"
{
    Properties { _EchoGrade("Sonar",Float)=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../Shaders/DiveBeams.hlsl"
            #include "../Shaders/StormVeins.hlsl"
            #include "../Shaders/Echo.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _EchoGrade;
            CBUFFER_END
            float _PelagicPortrait;
            float4 _NacreView,_Silver;
            float4 _BTS_Tide,_BTS_Eddy;
            struct V
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float4 detail : TEXCOORD2;
                half3 tint : TEXCOORD3;
                half fog : TEXCOORD4;
                float3 local : TEXCOORD5;
            };
            V Vert(float3 p : POSITION, half3 normal : NORMAL, half4 tint : COLOR, float4 detail : TEXCOORD0)
            {
                V o;
                o.local=p;
                float3 pivot = TransformObjectToWorld(float3(0,0,0));
                float phase = _Time.y*8.3 + dot(pivot,float3(.47,.09,.34)) + p.z*13;
                float tail = saturate((.1-p.z)*2.9);
                // Pivot the tooth row and jaw together. A close approach opens the bite.
                if (detail.w < -1.5)
                {
                    float close = 1-smoothstep(1.2,4.5,distance(pivot,_WorldSpaceCameraPos));
                    float gape = lerp(.26,-.12,close) + .065*sin(phase*.63);
                    p.y += (1-_PelagicPortrait)*max(0,p.z-.085)*gape;
                }
                p.x += (1-_PelagicPortrait)*sin(phase)*(.065*tail*tail);
                p.y += (1-_PelagicPortrait)*abs(p.x)*sin(phase*.76)*.15;
                o.world = TransformObjectToWorld(p);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.detail = detail;
                o.tint = SRGBToLinear(tint.rgb);
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                float3 n = SafeNormalize(i.normal);
                float3 eye = GetWorldSpaceNormalizeViewDir(i.world);
                n *= dot(n,eye)<0 ? -1 : 1;
                float rim = pow(1-saturate(dot(n,eye)),3);
                half3 paint = i.tint;
                float u=i.detail.x, y=i.detail.y;
                float pattern=round(i.detail.w);
                if (pattern>0)
                {
                    float warp = u*6.283 + y*.55;
                    float bars = sin(warp*(2+pattern*.63)+1.4*sin(y*3));
                    float band = sin(y*11+sin(warp*2)+pattern);
                    float spots = sin(u*52+2*sin(y*5))*cos(y*12);
                    float mark = pattern<2 ? bars : pattern<3 ? band : pattern<4 ? spots :
                        pattern<5 ? sin(abs(y)*7-warp*4) : pattern<6 ? min(bars,band) :
                        pattern<7 ? abs(spots)*1.4 : pattern<8 ? cos(y*5+warp*3) :
                        pattern<9 ? .64*band+.6*spots : sin(y*22+bars*2);
                    float mask = smoothstep(.55,.74,mark)*(1-smoothstep(.73,.9,u));
                    // Give turquoise scales gold stripes instead of magenta.
                    half3 stripe = min(paint.g,paint.b) > paint.r*1.5 ? paint.gbr : paint.brg;
                    paint = lerp(paint,pattern<4 ? paint*.24 : stripe*.7+.12,mask);
                    float2 q=float2(u*26,y*6);
                    float row=frac(q.y)-.5;
                    float scale=frac(q.x+.5*floor(q.y)-row*row*1.7);
                    float clarity=1-smoothstep(.13,.47,max(fwidth(q.x),fwidth(q.y)));
                    paint*=1+clarity*(.18*sin(scale*6.283)+.12*cos(row*6.283));
                }
                else if (pattern==-1) paint*=.83+.17*cos(u*69+y*4);
                float shape = saturate(.52+dot(n,normalize(float3(-.32,.9,.31)))*.48);
                if (_PelagicPortrait>.5)
                    return half4(paint*(.49+.89*shape+.42*i.detail.z)+rim*.055,1);

                Light sun=GetMainLight();
                float3 light=SampleSH(n)+sun.color*(.13+.75*saturate(dot(n,sun.direction)));
                light+=DiverFill(i.world,n);
                InputData inputData=(InputData)0;
                inputData.positionWS=i.world;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp=GetAdditionalLight(lightIndex,i.world);
                    light+=lamp.color*lamp.distanceAttenuation*(.12+.88*saturate(dot(n,lamp.direction)));
                LIGHT_LOOP_END
                light/=1+.68*max(light.x,max(light.y,light.z));
                if(_NacreView.x>0)light=lerp(light,half3(1.02,.919,.784)*(.43+.761*shape),.86);
                float pulse=1+.19*sin(_Time.y*3+i.world.z);
                // Retain the pigment at the edge of a light organ, with a hot centre.
                float emission=i.detail.z*pulse*(1.18+.92*saturate(dot(n,eye)));
                half3 color=paint*(light+half3(.12,.20,.32)*shape+emission);
                color+=half3(.016,.045,.063)*rim;
                half bloom=_BTS_Eddy.z*saturate((1-distance(i.world,_BTS_Tide.xyz)*_BTS_Tide.w)*4);
                color+=half3(.08,.69,.58)*bloom*pulse*(.16*rim+.62*saturate(i.detail.z));
                // Preserve the protruding eyes and pupil highlights over the lit cheek.
                half cover = pattern==0 ? 1-smoothstep(.108,.128,i.local.z)*smoothstep(.001,.016,i.local.y) : 1;
                color=SpecimenColor(color,i.local);
                color=lerp(color,color*half3(.31,.095,.22),_PelagicWeather.w);
                float field=saturate((1-distance(i.world,_BTS_Tide.xyz)*_BTS_Tide.w)*5);
                color+=field*(.24+.64*rim)*(max(0,_BTS_Eddy.w)*half3(.71,.083,.01)
                    +max(0,-_BTS_Eddy.w)*half3(.49,.73,.94)*smoothstep(_BTS_Tide.y+.51,_BTS_Tide.y+1.8,i.world.y));
                color=WinterScales(i.local,color);
                color=StormVeins(i.local,cover,color);
                if(_Silver.x>0)
                {
                    float grain=.5+.5*sin(i.local.z*344+sin(i.local.y*116));
                    float glint=pow(saturate(dot(reflect(-eye,n),normalize(half3(.42,.75,.33)))),23);
                    if(_Silver.x==1)
                    {
                        half3 argent=lerp(half3(.128,.419,.481),half3(.679,.819,.836),grain*.41+shape*.57);
                        color=lerp(color,argent+glint*.77,pattern>0?.79:.16);
                        if(_Silver.y==1 && i.local.z<-.072)color+=half3(.83,.116,.016);
                    }
                    else
                    {
                        float fleck=sin(i.local.z*(57+_Silver.y*8)+1.36*sin(i.local.y*70));
                        color+=half3(.726,.43,.06)*smoothstep(.831,.97,fleck)*step(.5,pattern);
                    }
                }
                if(_NacreView.x>0)
                {
                    half3 aqua=lerp(half3(.019,.043,.073),half3(.071,.224,.253),shape*.55+rim);
                    color=lerp(color,aqua,_NacreView.y);
                    color=lerp(color,color*half3(.27,.493,.766)+.041*rim+paint*emission*.48,_NacreView.z);
                    color+=half3(.217,.173,.088)*rim*_NacreView.w;
                }
                return half4(MixFog(color,i.fog)+FishEcho(i.world,rim,_EchoGrade),1);
            }
            ENDHLSL
        }
    }
}
