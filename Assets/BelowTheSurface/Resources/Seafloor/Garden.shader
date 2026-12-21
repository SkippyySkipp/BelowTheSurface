Shader "BelowTheSurface/Tidal Garden"
{
    Properties
    {
        _Footprint ("Ground shadows", 2D) = "black" {}
        _Atlas ("Tidal glaze", 2D) = "white" {}
        _Relief ("Sculpted relief", 2D) = "bump" {}
        _Sway ("Current", Float) = 0
        _Colony ("Colony", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Footprint);
            SAMPLER(sampler_Footprint);
            TEXTURE2D(_Atlas);
            SAMPLER(sampler_Atlas);
            TEXTURE2D(_Relief);
            SAMPLER(sampler_Relief);
            CBUFFER_START(UnityPerMaterial)
                float _Colony, _Sway;
            CBUFFER_END
            float _BTS_DiveLight, _BTS_Underwater, _BTS_ViewerDepth;
            struct Input
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 tint : COLOR;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half4 tint : COLOR;
                half3 normal : TEXCOORD2;
                half4 tangent : TEXCOORD3;
            };
            Varyings Vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS);
                if (_Sway > .5)
                {
                    float h = saturate(v.positionOS.y);
                    float phase = _Time.y * 1.35 + dot(o.world.xz,float2(.45,.64));
                    o.world.xz += h*h * float2(.083*sin(phase),.041*cos(phase*1.35));
                }
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.tangent = half4(TransformObjectToWorldDir(v.tangent.xyz),v.tangent.w * GetOddNegativeScale());
                o.clip = TransformWorldToHClip(o.world);
                o.uv = v.uv;
                o.tint = v.tint;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = i.world;
                float3 n = normalize(cross(ddy(p),ddx(p)));
                if (dot(n,_WorldSpaceCameraPos-p)<0) n = -n;
                float dist = distance(_WorldSpaceCameraPos,p);
                float t = _Time.y;
                float2 q = p.xz + p.y*.24;
                float ripple = sin(6*q.x+1.7*sin(q.y*1.6)+.7*sin(q.x*.6));
                float mottling = sin(q.x*.86+sin(q.y*1.1))+sin(q.y*1.14+sin(q.x*.5));
                float pool = sin(q.x*1.75+sin(q.y*2+t*.7))+sin(q.y*2.2+sin(q.x*2-t*.5));
                float sun = saturate(1+p.y/55);
                float light = lerp(1,_BTS_DiveLight,_BTS_Underwater);
                float caustic = pow(saturate(1-abs(pool)*.72),5)*sun;
                half3 albedo = i.tint.rgb*(.85+.082*ripple+.028*sin(q.y*29+7*ripple)+.12*mottling);
                half glow = 0;
                half2 bed = 0;
                if (_Colony > .5)
                {
                    // Softly clear close-up leaves from the camera without a transparent pass.
                    if (dist < 1.15)
                    {
                        float grain = frac(52.982 * frac(dot(i.clip.xy,float2(.06711,.005837))));
                        clip(smoothstep(.36,1.15,dist)-grain);
                    }
                    half3 paint = SAMPLE_TEXTURE2D(_Atlas,sampler_Atlas,i.uv).rgb;
                    half3 carved = SAMPLE_TEXTURE2D(_Relief,sampler_Relief,i.uv).xyz * 2 - 1;
                    half3 bitangent = cross(i.normal,i.tangent.xyz) * i.tangent.w;
                    float3 mapped = i.tangent.xyz*carved.x + bitangent*carved.y + i.normal*carved.z;
                    n = normalize(n + .55*mapped);
                    float variation = sin(p.x*.62 + p.z*1.8 + p.y*.32);
                    float band = smoothstep(.57,1,sin(p.y*23+2*mottling+carved.x));
                    // Fine mineral seams, leaf ribs and tiny contrasting polyp tips up close.
                    float3 detail = p*float3(47,81,51);
                    float furrow = sin(detail.y + 2.4*sin(detail.x*.19+detail.z*.21)+carved.x*2);
                    float specks = sin(detail.x+detail.y*.3)*cos(detail.z-detail.y*.4);
                    float close = 1-smoothstep(2,8,dist);
                    albedo = lerp(i.tint.rgb,paint,.6) * (.91+.14*mottling+.16*band);
                    albedo *= half3(1+.18*variation,1-.12*variation,1-.27*variation);
                    albedo *= 1 + close*(.055*furrow + .087*specks);
                    albedo += close * smoothstep(.92,.995,specks)*(_Sway*.22+.034)*half3(1,.74,.46);
                    albedo += .08*pow(saturate(1-dot(n,normalize(_WorldSpaceCameraPos-p))),4);
                    glow = smoothstep(.36,.94,i.tint.a)*(1.6+.32*sin(t*1.55+p.x*.85+p.z));
                    albedo *= lerp(half3(.85,.84,1.2),half3(1.18,1.08,.97),sun);
                }
                else
                {
                    half3 shale = lerp(half3(.045,.035,.105),half3(.055,.15,.16),sun);
                    shale *= .79+.22*sin(p.y*4+mottling)+.16*mottling;
                    bed = SAMPLE_TEXTURE2D(_Footprint,sampler_Footprint,frac(p.xz/24)).rg;
                    float grit = frac(52.982 * frac(dot(floor(q*110),float2(.06711,.005837))));
                    float dune = sin(18*q.y+1.4*sin(q.x*3+q.y*.71)+ripple*.65);
                    albedo *= .92+.105*grit+.049*dune;
                    albedo = lerp(shale,albedo,smoothstep(.3,.9,n.y+.09*mottling));
                }
                float diffuse = .35+.65*saturate(dot(n,normalize(float3(.42,.8,.35))));
                half3 lit = albedo * diffuse * (.42+sun*.88+caustic*.83) * light;
                lit *= lerp(half3(.44,.81,1),half3(.94,1,1),sun);
                lit += (albedo+.055)*glow*2.4;
                lit += half3(.54,.94,1)*caustic*.16*light;
                lit *= 1 - bed.r * half3(.96,.83,.69);
                lit += bed.g * half3(.49,.007,.11)*(.91+.09*sin(t+p.z));
                float visibility = exp2(-pow(dist*max(.037,unity_FogParams.x*.78),2));
                float3 ray = normalize(p-_WorldSpaceCameraPos);
                half up = saturate(ray.y*.8+.5);
                half3 background = unity_FogColor.rgb * lerp(half3(.15,.13,.24),half3(1.65,1.95,1.8),up*up);
                background += half3(.035,.24,.32)*light*exp2(-.032*_BTS_ViewerDepth)*up*.19;
                half3 fog = lerp(half3(.015,.18,.23),background,_BTS_Underwater);
                return half4(lerp(fog,lit,visibility),1);
            }
            ENDHLSL
        }
    }
}
