Shader "BelowTheSurface/PassageBeacon"
{
    Properties
    {
        _Signal ("Beacon", Color) = (1,.105,.048,1)
        _Visibility ("Approach visibility", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            ZTest LEqual
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Signal;
                half _Visibility;
            CBUFFER_END
            struct Beacon
            {
                float4 pos : SV_POSITION;
                half4 color : COLOR;
                half3 normal : TEXCOORD0;
                float3 view : TEXCOORD1;
                half fog : TEXCOORD2;
                float3 local : TEXCOORD3;
            };
            Beacon Vert(float3 p:POSITION, float3 n:NORMAL, half4 pigment:COLOR)
            {
                Beacon v;
                float3 w = TransformObjectToWorld(p);
                v.pos = TransformWorldToHClip(w);
                v.normal = TransformObjectToWorldNormal(n);
                v.view = GetCameraPositionWS() - w;
                v.color = pigment;
                v.local = p;
                v.fog = ComputeFogFactor(v.pos.z);
                return v;
            }

            // Local-space patches stay fixed to the paint as the buoy rides the waves.
            float hash21(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.1030,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float wash(float2 p)
            {
                float2 b=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash21(b),hash21(b+float2(1,0)),f.x),
                            lerp(hash21(b+float2(0,1)),hash21(b+1),f.x),f.y);
            }
            half4 Frag(Beacon i) : SV_Target
            {
                // Stable coverage keeps the glass and hull in the opaque depth pass.
                clip(_Visibility-InterleavedGradientNoise(i.pos.xy,0));
                float3 p=i.local;
                half3 n=normalize(i.normal);
                half3 view=normalize(i.view);
                half facing=saturate(dot(view,n));
                half rim=1-facing;
                half finish=i.color.a;
                // A narrow sky reflection follows the curved glass and lacquer as the camera moves.
                half azimuth=cross(view,n).y;
                half streak=saturate(1-abs(azimuth-.46+.046*n.y)*13);
                half strip=streak*streak*(.48+.52*facing);
                if(finish>.9)
                {
                    // Condenser inside the lamp and bright rims along its molded prisms.
                    half flash=pow(saturate(.5+.5*cos(_Time.y*4.2)),4);
                    half focus=pow(facing,5)*saturate(1-abs(p.y-2.56)*3.3);
                    half3 glass=_Signal.rgb*(.64+.71*facing+flash+focus);
                    glass+=half3(1,.65,.32)*focus*(.76+.8*flash);
                    glass+=half3(.52,.65,.74)*(pow(rim,4)*.77+.34*saturate(n.y));
                    glass+=half3(.86,.91,1)*strip*.68;
                    glass+=half3(1,.73,.34)*pow(facing,16)*.48;
                    return half4(MixFog(glass,i.fog),1);
                }

                Light sun=GetMainLight();
                half3 albedo=i.color.rgb;
                half metal=step(.54,finish);
                half rubber=step(.32,finish)*(1-metal);
                half paint=1-rubber-metal;
                float2 grain=float2(p.x+.67*p.z,p.y);
                float detail=1-smoothstep(5,20,length(i.view));
                float stroke=wash(grain*float2(9,32)+wash(grain*7)*2);
                float fleck=wash(grain*float2(41,108));
                float coat=wash(grain*float2(4,9));
                albedo*=.92+.12*coat+detail*(.095*(stroke-.5)+.07*(fleck-.5));
                if(finish>.12 && finish<.3)
                {
                    // The fleet's two-wave insignia is stencilled into the reflective tape.
                    float u=p.x/.25, v=(p.y-1.54)/.18;
                    float d=abs(abs(v-.24*sin(3.1*u))-.267);
                    float halfWidth=.147*saturate(1.4-abs(u)*1.4);
                    float aa=max(fwidth(v)*.64,.015);
                    float mark=(1-smoothstep(halfWidth-aa,halfWidth+aa,d))*saturate(1-abs(u*u*u*u*u*u));
                    albedo=lerp(albedo,half3(.75,.035,.015),mark*smoothstep(.25,.34,abs(p.z)));
                }
                // Small chips gather along the high points and at the waterline.
                float edges=max(1-smoothstep(0,.047,abs(p.y-.605)),1-smoothstep(0,.028,abs(p.y-2.25)));
                edges=max(edges,.67*(1-smoothstep(.1,.37,p.y)));
                float wear=smoothstep(.755,.83,stroke*.43+fleck*.44+.13*coat+.12*edges);
                albedo=lerp(albedo,half3(.61,.395,.243),detail*wear*paint*edges);
                half3 key=normalize(sun.direction+half3(-.24,.12,.17));
                half lighting=saturate(.54+.54*dot(n,key));
                half sunlit=saturate(dot(sun.color,half3(.38,.46,.16)));
                half sky=saturate(.47+.53*n.y);
                half3 tint=lerp(half3(.52,.61,.84),half3(1.14,1.01,.86),lighting);
                half3 color=albedo*(tint*(.41+.65*lighting)*(.37+.63*sunlit)+.19*sky);
                // Soft painted contact shadows around overlapping profiles.
                float shade=1-.31*exp2(-40*abs(p.y-.78))-.25*exp2(-55*abs(p.y-2.08))
                    -.19*exp2(-48*abs(p.y-.38))-.21*exp2(-60*abs(p.y-1.258))
                    -.18*exp2(-60*abs(p.y-1.813));
                color*=lerp(1,shade,paint);
                color+=half3(.024,.064,.086)*(1-sky)*saturate(1-p.y)*(.4+.6*sunlit);

                // Broad reflected sky and a narrower highlight on the wet clear coat.
                half3 reflection=reflect(-view,n);
                half sheen=pow(saturate(dot(reflection,normalize(half3(-.82,.4,-.46)))),12);
                half glint=pow(saturate(dot(reflection,key)),46);
                half soft=pow(saturate(dot(reflection,normalize(half3(.75,.23,-.6)))),30);
                half polish=(.38+.62*sunlit)*(1-.82*rubber);
                color+=polish*(.105*sheen+.05*soft+.19*glint)*(1+metal)*half3(1,.88,.74);
                color+=polish*half3(.22,.27,.34)*rim*rim*sky;
                half lacquer=(1-.76*metal)*(1-rubber);
                half brush=smoothstep(.24,.66,coat*.6+stroke*.4);
                half shoulder=smoothstep(.22,.64,n.y)*(1-smoothstep(.7,.98,n.y));
                color+=half3(1,.74,.56)*lacquer*(.45+.55*sunlit)*
                    (.16*strip*(.2+.8*brush)+.105*shoulder*(.3+.7*lighting));
                color+=half3(.045,.061,.077)*rubber*(.28+.72*sky*sky);
                color+=half3(.32,.39,.46)*metal*(.48*strip+.23*shoulder);
                if(finish>.12 && finish<.3) color+=albedo*(.13+.22*pow(facing,5));
                color+=_Signal.rgb*.13*saturate(1-abs(p.y-2.53)*3.5)*metal;
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
    }
}
