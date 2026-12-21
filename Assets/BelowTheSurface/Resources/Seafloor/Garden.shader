Shader "BelowTheSurface/Tidal Garden"
{
    Properties
    {
        _Atlas ("Tidal glaze", 2D) = "white" {}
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
            TEXTURE2D(_Atlas);
            SAMPLER(sampler_Atlas);
            CBUFFER_START(UnityPerMaterial)
                float _Colony;
            CBUFFER_END
            float _BTS_DiveLight, _BTS_Underwater, _BTS_ViewerDepth;
            struct Input
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 tint : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half3 tint : COLOR;
            };
            Varyings Vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS);
                if (_Colony > .5 && v.uv.x > .25)
                    o.world.x += .048 * saturate(v.positionOS.y) * sin(_Time.y*1.35 + o.world.z*.6);
                o.clip = TransformWorldToHClip(o.world);
                o.uv = v.uv;
                o.tint = v.tint.rgb;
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
                float sun = saturate(1+p.y/64);
                float light = lerp(1,_BTS_DiveLight,_BTS_Underwater);
                float caustic = pow(saturate(1-abs(pool)*.72),5)*sun;
                half3 albedo = i.tint*(.83+.07*ripple+.028*sin(q.y*29+7*ripple)+.12*mottling);
                half glow = 0;
                if (_Colony > .5)
                {
                    half4 paint = SAMPLE_TEXTURE2D(_Atlas,sampler_Atlas,i.uv);
                    albedo = paint.rgb;
                    glow = paint.a * (1.2+.35*sin(t*1.6+p.x*.83+p.z*.57));
                    if (i.uv.x > .5) albedo += half3(.01,.055,.13)*i.uv.y;
                    if (i.uv.x < .25) albedo *= lerp(half3(.22,.44,.82),half3(1,1,1),sun);
                }
                else
                {
                    half3 shale = lerp(half3(.045,.035,.105),half3(.055,.15,.16),sun);
                    shale *= .79+.22*sin(p.y*4+mottling)+.16*mottling;
                    albedo = lerp(shale,albedo,smoothstep(.3,.9,n.y+.09*mottling));
                }
                float diffuse = .54+.46*saturate(dot(n,normalize(float3(.42,.8,.35))));
                half3 lit = albedo * diffuse * (.46+sun*.64+caustic*.78) * light;
                lit *= lerp(half3(.44,.81,1),half3(.94,1,1),sun);
                lit += albedo*glow*1.9;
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
