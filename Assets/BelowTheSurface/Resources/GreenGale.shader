Shader "BelowTheSurface/GreenGale"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float _GaleStrength;
            // Local to the rain and snow materials. Deck spray also uses this
            // shader but has no shelter assigned.
            float4 _HarborShelter, _HarborAxis;
            // Matches the closed nave, transverse wings and two sail awnings
            // in ArtSource/Haven/roof.py and veranda.py. Clip each fragment of windblown
            // streaks at the eaves, including while looking in from the pier.
            void Shelter(float3 p)
            {
                float x=abs(p.x);
                if (_HarborShelter.w>1.5)
                {
                    float tier=_HarborShelter.w;
                    float3 limits=tier<2.5 ? float3(15.66,17.8,5.1) :
                        tier<3.5 ? float3(18.64,20.72,5.65) : float3(21.55,24.13,10.68);
                    if(p.z>=-7.78 && p.z<=limits.y+.18 && x<limits.x+.12 && p.y>-.1)
                        clip(p.y-limits.z-(x<limits.x*.38?3.78:0));
                    return;
                }
                if (p.z>7.98 || p.z< -9.34 || x>7.26 || p.y<-.24) return;
                float roof=-1;
                if (p.z>=-6.02)
                    roof=5.72-abs(p.z-2.98)*(p.z<2.98 ? .266 : .282);
                if (p.z>=-7.4 && x<=3.79)
                    roof=max(roof,3.49+2.68*pow(saturate(1-x/3.79),1.55));
                if (p.z< -5.8 && x>=3.08 && x<=6.81)
                {
                    float v=saturate((-p.z-5.86)/3.4);
                    float width=p.x<0 ? 3.62 : 3.62-.93*v;
                    float u=saturate((x-3.12)/width);
                    float edge=p.x<0 ? 2.34+1.84*pow(u,1.8) : 2.23+.57*u;
                    if(x<3.17+width)roof=max(roof,lerp(3.34,edge,v)+.08-u*(1-u)*v*.96-v*(1-v)*.91);
                }
                clip(p.y-roof);
            }
            float4 _BTS_SurfaceLight;
            struct Input { float3 pos:POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR; };
            struct Output { float4 pos:SV_POSITION; float depth:TEXCOORD0; float2 uv:TEXCOORD1; half4 tint:COLOR; float3 relative:TEXCOORD2; };
            Output Vert(Input v)
            {
                Output o;
                float3 p = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(p);
                o.relative=p-_HarborShelter.xyz;
                float2 right=_HarborAxis.xy;
                if(dot(right,right)>.5)
                    o.relative.xz=float2(dot(o.relative.xz,right),dot(o.relative.xz,float2(-right.y,right.x)));
                o.depth = -TransformWorldToView(p).z;
                o.uv = v.uv*2-1;
                o.tint = v.tint;
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                if (_HarborShelter.w>.5) Shelter(i.relative);
                float z = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos)), _ZBufferParams);
                half fade = smoothstep(.35,1.8,i.depth) * saturate((z-i.depth)*5);
                half radius = dot(i.uv,i.uv);
                half streak = 1-smoothstep(.08h,.92h,radius);
                half3 color = i.tint.rgb * lerp(.32h,1.12h,_BTS_SurfaceLight.x);
                return half4(color,streak*fade*i.tint.a*_GaleStrength*.73h);
            }
            ENDHLSL
        }
    }
}
