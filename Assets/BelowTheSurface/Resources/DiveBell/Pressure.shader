Shader "BelowTheSurface/Nautilus"
{
    Properties
    {
        _BaseColor ("Pigment", Color) = (1,1,1,1)
        _Weave ("Woven shell", Float) = 0
        _Glow ("Luminous", Float) = 0
        _Zip ("Gather", Float) = 0
        _Pack ("Deflation", Float) = 0
        _Water ("Waterline", Float) = 0
        _Beam ("Shaft", Float) = 0
        _Loss ("Damage", Float) = 0
        _Monitor ("Video panel", Float) = 0
        _Video ("Feed", 2D) = "black" {}
        _Write ("Depth", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            ZWrite [_Write]
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Weave, _Glow, _Zip, _Pack, _Water, _Write, _Monitor, _Loss, _Beam;
            CBUFFER_END
            TEXTURE2D(_Video); SAMPLER(sampler_Video);
            struct Data { float4 clip : SV_POSITION; float3 pos : TEXCOORD0; float3 normal : TEXCOORD1; float2 tex : TEXCOORD2; float fog : TEXCOORD3; };
            Data Vert(float3 p : POSITION, float3 n : NORMAL, float2 uv : TEXCOORD0)
            {
                Data v;
                if (_Zip > 0)
                {
                    float edge = lerp(-1.31,1.04,smoothstep(.08,.98,_Zip));
                    float fold = max(0,edge-p.y);
                    float a = fold * 14.5;
                    p.y += fold + (.084-.017*fold)*sin(a);
                    p.z += .084-(.084-.017*fold)*cos(a);
                    p.x *= 1 - .085*saturate(fold*3);
                }
                if (_Pack > 0)
                {
                    // Flat pleats compress against the tether. The lock unfurls last.
                    float s = smoothstep(.05,1,_Pack);
                    float ripple = .023*sin(3*p.x+2*p.y)*cos(4*p.z);
                    p.z -= max(0,p.z-4.1)*.92*smoothstep(0,.36,_Pack);
                    float w = cos(16*atan2(p.x+.001,p.z+.001));
                    p.xz *= lerp(1,.25,s)+.055*w*s*(1-s);
                    p.y = lerp(p.y,p.y*.092 + ripple*saturate(7.4-p.y),s);
                }
                v.pos = TransformObjectToWorld(p);
                v.normal = TransformObjectToWorldNormal(n);
                v.clip = TransformWorldToHClip(v.pos);
                v.tex = uv;
                v.fog = ComputeFogFactor(v.clip.z);
                return v;
            }
            half4 Frag(Data v) : SV_Target
            {
                if (_Beam>.5)
                    return half4(.28,.7,1,.069*pow(saturate(1-v.tex.y),2));
                if (_Monitor>.5)
                {
                    float3 frame=SAMPLE_TEXTURE2D(_Video,sampler_Video,v.tex).rgb;
                    return half4(frame*(.94+.06*sin(v.tex.y*720)),1);
                }
                float3 eye = GetWorldSpaceNormalizeViewDir(v.pos);
                float3 n = normalize(v.normal);
                n *= dot(n,eye)<0 ? -1 : 1;
                float rim = pow(1-saturate(dot(n,eye)),3);
                float2 weave = cos(v.tex*590)*saturate(1-fwidth(v.tex)*96);
                float cloth = 1 + _Weave*(.038*(weave.x+weave.y)+.012*sin(23*v.tex.x+sin(41*v.tex.y)));
                Light sun = GetMainLight();
                float3 light = .27 + .32*saturate(n.y*.5+.5) + (.16+.4*sun.color)*saturate(dot(n,sun.direction));
                float3 color = _BaseColor.rgb*(light*cloth+_Glow);
                color += rim*float3(.043,.09,.105);
                float alpha = _BaseColor.a;
                if (_Write < .5)
                {
                    alpha = saturate(alpha+.48*rim);
                    if (_Water < .5 && length(TransformWorldToObject(_WorldSpaceCameraPos)) > 4.6)
                    {
                        alpha = max(.94,alpha);
                        color += float3(.025,.096,.14)*pow(saturate(reflect(-eye,n).y),3);
                    }
                    color += .19*rim;
                    if (_Loss >= .25)
                    {
                        float3 pane=TransformWorldToObject(v.pos);
                        float arc=atan2(pane.x,pane.z)*2.546479;
                        float2 q=float2((arc-round(arc))*1.76,pane.y)-float2(.12,.18);
                        float r=length(q);
                        float phi=atan2(q.y,q.x+.0001);
                        float count=(_Loss<.5 ? 5 : _Loss<.75 ? 9 : 14);
                        float branch=abs(frac(phi*count*.15915+.06*sin(35*r)+.023*sin(123*r))-.5);
                        float radius=lerp(.11,1.58,_Loss);
                        float crack=(1-smoothstep(.008,.026,branch*r))*(1-smoothstep(radius*.77,radius,r));
                        float ring=abs(frac(r*5+.27*sin(phi*6)+.086*sin(phi*19))-.5);
                        crack=max(crack,(1-smoothstep(.006,.028,ring))*step(r,.58*radius)*.78);
                        color+=float3(.56,.94,1)*crack;
                        alpha=saturate(alpha+crack);
                    }
                    if (_Water > .5) color += .13*sin(26*v.pos.z+sin(11*v.pos.x)+3*_Time.y);
                }
                return half4(MixFog(color,v.fog),alpha);
            }
            ENDHLSL
        }
    }
}
