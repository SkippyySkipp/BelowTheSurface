Shader "BelowTheSurface/Mantle"
{
    Properties
    {
        _MainTex ("Paint", 2D) = "white" {}
        _Mode ("Motion", Float) = 0
        _Life ("Reveal", Float) = 1
        _Crest ("Crest pigment", Color) = (1,1,1,1)
        _Pattern ("Crest pattern", Float) = 0
        _Beat ("Pulse", Float) = 0
        _Glass ("Mesoglea", Float) = 0
        _Write ("Depth", Float) = 1
        _Side ("Sides", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+25" }
        Pass
        {
            Cull [_Side]
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_Write]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../Shaders/MarineAir.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../Shaders/WaterColumn.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float _Mode,_Life,_Beat,_Glass,_Pattern;
            float4 _Crest;
            CBUFFER_END
            struct Input { float4 pos:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; };
            struct Var { float4 pos:SV_POSITION; float3 ws:TEXCOORD0; float3 n:TEXCOORD1; float2 uv:TEXCOORD2; };
            Var vert(Input v)
            {
                Var o;
                o.ws=TransformObjectToWorld(v.pos.xyz);
                o.n=TransformObjectToWorldNormal(v.normal);
                o.pos=TransformWorldToHClip(o.ws);
                o.uv=v.uv;
                return o;
            }
            half4 frag(Var i, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                float3 n=normalize(i.n)*IS_FRONT_VFACE(face,1,-1);
                float3 ray=GetCameraPositionWS()-i.ws;
                float dist=length(ray);
                float rim=pow(1-saturate(dot(n,normalize(ray))),3);
                float index=floor(i.uv.x*4)+floor(i.uv.y*4)*4;
                float3 paint=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
                float3 sun=normalize(float3(.42,.9,.1));
                float light=saturate(.48+.52*dot(n,sun));
                float2 p=i.ws.xz+i.ws.y*.43;
                float net=sin(dot(p,float2(1.7,1.2))+_Time.y*.64)+cos(dot(p,float2(-1,1.6))-_Time.y*.71);
                float caustics=pow(saturate(1-abs(net)),6)*saturate(n.y)*.25;
                float3 result=paint*(.36+light*.78+caustics)*float3(.88,.98,1.08);
                float pulse=.5+.5*sin(_Beat+i.uv.y*16);
                float glow=_Mode<.5 ? 0 : _Mode<1.5 ? .24+.46*step(10,index) : step(12,index)*.81;
                float3 emission=paint*glow*(.62+.38*pulse);
                if(_BTS_WaterColumn.w<.5)result+=paint*DiveBeams(i.ws,n)+emission;
                if(_Pattern>.5)
                {
                    float2 q=i.uv*float2(75+_Pattern*3,120);
                    float vein=sin(q.y+2.3*sin(q.x+sin(q.y*.73)))+.45*cos(q.x*2);
                    float spots=smoothstep(.65,1.12,vein)*smoothstep(-.1,.6,cos(q.x*.45+_Pattern));
                    result*=.65+.58*_Crest.rgb;
                    result+=_Crest.rgb*(.13+rim*.27+glow*.4)*spots*(.58+.42*pulse);
                }
                if(i.uv.x<0)
                {
                    float edge=saturate(-i.uv.x-1);
                    float vein=pow(saturate(.5+.5*cos(52*i.uv.y+5*edge)),7);
                    float pulseBand=pow(saturate(.5+.5*sin(9*i.uv.y-_Beat)),3);
                    float ribs=pow(edge,6)+.34*vein+.23*pow(1-edge,4);
                    result=lerp(float3(.015,.04,.061),_Crest.rgb,.09+.29*i.uv.y)*(.5+.8*light);
                    result+=_Crest.rgb*ribs*(.17+.58*pulseBand+.24*rim);
                }
                float silver=pow(saturate(dot(n,normalize(normalize(ray)+sun))),27);
                result+=float3(.22,.48,.59)*silver*(_Mode==0?.27:.49);
                result+=float3(.16,.62,.82)*rim*(_Mode==1?.65:.24);
                float alpha=.23+.46*rim+.16*pulse;
                float reveal=smoothstep(0,1,_Life)*smoothstep(.18,1.32,dist);
                if (_Glass<.5)
                {
                    float noise=frac(52.982*frac(dot(floor(i.pos.xy),float2(.06711056,.00583715))));
                    clip(reveal-noise-.00001);
                    alpha=1;
                }
                else alpha*=reveal;
                // Use actual water density. A distant silhouette resolves before the photophores.
                float optical=dist*min(unity_FogParams.x*.74,lerp(.081,.056,saturate(glow)));
                if (_Mode==2)
                {
                    float wave=.5+.5*sin(i.ws.y*3.5+_Beat);
                    result+=float3(.028,.092,.126)*light*light*(.73+.27*wave);
                    if(_BTS_WaterColumn.w<.5)result+=paint*glow*.39;
                    else emission+=paint*glow*.39;
                    optical=dist*lerp(.072,.043,saturate(glow));
                }
                if(_BTS_WaterColumn.w>.5)
                    result=SubmergedSurface(i.ws,n,paint,result,emission);
                else result=lerp(unity_FogColor.rgb,result,min(exp2(-optical*optical),MarineTransmission(dist)));
                return half4(result,alpha);
            }
            ENDHLSL
        }
    }
}
