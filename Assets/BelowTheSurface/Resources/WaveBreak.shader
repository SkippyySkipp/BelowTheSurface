Shader "BelowTheSurface/Wave Break"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-5" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../Shaders/MarineAir.hlsl"

            float4 _BreakOrigin[32], _BreakFlow[32], _BreakEdges[32];
            float4 _BreakImpact[32];
            half4 _Tint;
            TEXTURE2D(_BreakerFoam);
            SAMPLER(sampler_BreakerFoam);
            float4 _BTS_SurfaceLight;
            float _BTS_Underwater;
            struct Output
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 tint : COLOR;
                half2 shape : TEXCOORD1;
                float2 foam : TEXCOORD2;
            };

            float3 Hash(float seed)
            {
                float3 p = frac(seed * float3(.1031,.11369,.13787));
                p += dot(p, p.yzx + 19.19);
                return frac((p.xxy + p.yzz) * p.zyx);
            }

            Output Vert(uint id : SV_VertexID)
            {
                Output o;
                // 16 x 5 overturning sheet, airborne spray, then the landing splash.
                uint eventIndex = id / 1248u;
                uint quad = (id / 6u) % 208u;
                uint v = id % 6u;
                float2 corner = float2(v == 1u || v >= 4u, v >= 2u && v != 4u);
                float4 origin = _BreakOrigin[eventIndex];
                float4 flow = _BreakFlow[eventIndex];
                float4 edges = _BreakEdges[eventIndex];
                float seed = edges.w;
                float3 rand = Hash(quad + seed);
                bool lip = quad < 80u;
                bool splash = quad >= 160u;
                bool mist = splash ? quad >= 196u : quad >= 144u;
                float across = lip ? (quad % 16u + corner.x) / 8 - 1 : rand.x * 2 - 1;
                float row = lip ? (quad / 16u + corner.y) * .2 : rand.y;
                float width = 1 - across * across;
                float tear = sin(across*8 + seed) + .55*sin(across*18 - seed);
                float delay = .085*abs(across) + .025*(1.6+tear) + row*.225;
                float age = max(0,origin.w-delay);
                float fade = smoothstep(0,.055,age) * (1-smoothstep(.38,.79,age));
                // The leading point (across = row = 0) matches OceanBreakers.FindImpact.
                float launch = (1.36 + flow.w*1.48 + tear*.24) * (.48 + .52*width);
                float forward = edges.z * (.89 + .15*width);
                if (!lip)
                {
                    launch += .24 + rand.z * (mist ? 1.4 : 2.05);
                    forward += rand.y*2.5 - .38;
                    across += (rand.x-.5)*age*.44;
                    fade *= 1-smoothstep(.95,1.16,origin.w);
                }
                float2 side = float2(-flow.y,flow.x);
                float advance = edges.z*delay + age*(forward + 1.18 - 1.65*age);
                float3 p = origin.xyz;
                p.xz += flow.xy*advance + side*(flow.z*across);
                // Lift briefly off the measured lip, then fall under gravity.
                p.y += (across < 0 ? edges.x : edges.y)*across*across + .025 + age*(launch-4.905*age);
                float3 velocity = float3(flow.x,0,flow.y)*(forward+1.18-3.3*age);
                velocity.y = launch-9.81*age;
                if (splash)
                {
                    float4 hit = _BreakImpact[eventIndex];
                    age = max(0,origin.w-hit.w-rand.y*.065);
                    fade = hit.w > 0 ? smoothstep(0,.03,age)*(1-smoothstep(.16,.41,age)) : 0;
                    float2 jet = flow.xy*(rand.z*3.2-.75) + side*(rand.x-.5)*3.8;
                    float lift = (.95+rand.y*2.1)*(.63+.45*flow.w);
                    p = hit.xyz;
                    p.xz += jet*age + side*(rand.x-.5)*flow.z*.76;
                    p.y += age*(lift-4.905*age);
                    velocity = float3(jet.x,lift-9.81*age,jet.y);
                }
                float3 view = TransformWorldToView(p);
                float size = mist ? .2 + age*.55 : .005+.013*rand.y;
                if (!lip)
                {
                    float2 local = (corner*2-1)*size;
                    float2 streak = mul((float3x3)UNITY_MATRIX_V,velocity).xy;
                    float2 along = streak*rsqrt(max(.001,dot(streak,streak)));
                    float2 acrossDrop = float2(-along.y,along.x);
                    view.xy += mist ? local*float2(1,.69) :
                        acrossDrop*local.x + along*local.y + streak*((corner.y-.5)*.012);
                }
                o.clip = mul(UNITY_MATRIX_P,float4(view,1));
                o.foam = lip ? float2(across*.92,row*.25)+seed : corner*.56+rand.zy;
                o.uv = lip ? float2(across,row) : corner*2-1;
                o.shape = half2(lip ? 1 : 0,mist ? 1 : 0);
                half opacity = lip ? .84 : (mist ? .31 : .84);
                half light = sqrt((.14+.86*_BTS_SurfaceLight.x)*(1-.46*_BTS_SurfaceLight.z));
                float distanceFade = smoothstep(.55,2,-view.z)*(1-smoothstep(24,46,-view.z))*MarineTransmission(view.z);
                o.tint = half4(_Tint.rgb * light * (.8+.3*row),_Tint.a * opacity * fade *
                    distanceFade * saturate(width*3) * (1-_BTS_Underwater));
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                float2 p = i.uv;
                half3 froth = SAMPLE_TEXTURE2D(_BreakerFoam,sampler_BreakerFoam,i.foam).rgb;
                half soft = saturate(1-dot(p,p));
                half spray = lerp(soft,soft*soft*smoothstep(.15,.79,froth.b),i.shape.y);
                half lip = smoothstep(.29,.82,.73*froth.b+.36*froth.r+.23*froth.g+.24*p.y);
                lip *= 1-smoothstep(.61,1,p.y);
                return half4(i.tint.rgb, i.tint.a * lerp(spray,lip,i.shape.x));
            }
            ENDHLSL
        }
    }
}
