Shader "BelowTheSurface/Shoal"
{
    Properties
    {
        _EchoGrade("Sonar",Float)=0
        _BaseMap("Species palette",2D)="white"{}
        _EmissionColor("Biofluorescence",Color)=(0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../Shaders/DiveBeams.hlsl"
            #include "../Shaders/StormVeins.hlsl"
            #include "../Shaders/Echo.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _EmissionColor;
                float _EchoGrade;
            CBUFFER_END
            float _BTS_DiveLight, _BTS_Underwater;
            struct Attributes
            {
                float3 p : POSITION;
                half3 n : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float3 local : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half fog : TEXCOORD4;
            };
            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.world = TransformObjectToWorld(v.p);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.n);
                o.local = v.p;
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 base = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                // The Twilight palette reserves bright turquoise for photophores and lures.
                half markings = smoothstep(.12,.42,min(base.g,base.b)-base.r);
                float3 p = i.local;
                half3 n = normalize(i.normal);
                half3 view = GetWorldSpaceNormalizeViewDir(i.world);
                half rim = pow(1-saturate(dot(view,n)),3);
                half pigment = smoothstep(.035,.27,max(base.r,max(base.g,base.b))-min(base.r,min(base.g,base.b)));

                // Curved staggered rows in the fish's rest frame. Fade before they alias.
                float2 q = float2(p.z,p.y+2*p.z*p.z*p.y)*float2(60,96);
                float aa = max(fwidth(q.x),fwidth(q.y));
                float row = frac(q.y)-.5;
                float arc = frac(q.x+.5*floor(q.y)-1.36*row*row);
                float scales = .14*sin(6.283*arc)+.15*cos(row*6.283)-.16*smoothstep(.68,.98,arc);
                half fin = 1-smoothstep(.009,.046,abs(p.x));
                float rays = .13*sin(p.y*425/(1+abs(p.z)*6));
                half detail = pigment*(1-smoothstep(.14,.53,aa));
                base *= 1 + detail*lerp(scales,rays,fin);
                base *= lerp(1.14,.77,smoothstep(-.066,.09,p.y));
                half3 sheen = half3(.33,.74,1)*rim*(.18+.23*pigment);

                Light sun = GetMainLight();
                float3 light = SampleSH(n) + sun.color*(.13+.74*saturate(dot(n,sun.direction)));
                light += DiverFill(i.world, n);
                InputData inputData = (InputData)0;
                inputData.positionWS = i.world;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.clip);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp = GetAdditionalLight(lightIndex,i.world);
                    float power = lamp.distanceAttenuation;
                    float facing = saturate(dot(n,lamp.direction));
                    light += lamp.color*power*(.18+.82*facing);
                LIGHT_LOOP_END
                // Compress the incident light before applying the palette, keeping hue at close range.
                float peak = max(light.r,max(light.g,light.b));
                light *= 1 / (1 + .71*peak);
                half flank = saturate(dot(n,view));
                half rounded = smoothstep(.0,.88,flank);
                light *= lerp(1,.48+.58*rounded,saturate(peak*.5));
                sheen += half3(.12,.22,.27)*pigment*pow(saturate(dot(n,normalize(view+half3(0,.53,0)))),12);
                float proximity = 1-smoothstep(2,16,distance(i.world,_WorldSpaceCameraPos));
                half dark = _BTS_Underwater*(1-saturate(_BTS_DiveLight));
                half wrap = saturate(.5+.5*dot(n,half3(-.48,.78,.37)));
                light += dark*proximity*(.035+.23*wrap)*half3(.53,.77,1);
                half3 bio = _EmissionColor.rgb*markings*(.82+.52*wrap+.5*rim);
                half3 color = base*(light+bio) + sheen*(.06*proximity+min(.58,peak*.31)+bio*.44);
                color=SpecimenColor(color,i.local);
                color=lerp(color,color*half3(.31,.095,.22),_PelagicWeather.w);
                color=WinterScales(i.local,color);
                color=StormVeins(i.local,1,color);
                return half4(MixFog(color,i.fog)+FishEcho(i.world,rim,_EchoGrade),1);
            }
            ENDHLSL
        }
    }
}
