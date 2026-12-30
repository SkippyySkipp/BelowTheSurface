Shader "BelowTheSurface/Littoral"
{
    Properties { _Estuary ("Strata and grain",2D)="gray" {}
        _SlateNormal ("Carved slate",2D)="gray" {}
        _Brush ("Carved brush marks",2D)="gray" {}
        _SandNormal ("Rippled sand",2D)="gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        // Depth prepasses need the exact beach and moving plant vertices
        // sampled by the surface shader, including the approach fade.
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../Shaders/MarineAir.hlsl"
            #include "../../Shaders/WaterColumn.hlsl"
            #include "../../Shaders/SoundingLight.hlsl"
            TEXTURE2D(_Estuary);
            SAMPLER(sampler_Estuary);
            #include "../../Shaders/PassageRelief.hlsl"
            #include "../../Shaders/ShoreSand.hlsl"
            struct Vertex { float4 pos:POSITION; float3 normal:NORMAL; half4 color:COLOR; float2 mat:TEXCOORD0; float2 grain:TEXCOORD1; };
            struct Pixel
            {
                float4 pos:SV_POSITION;
                float3 w:TEXCOORD0;
                half3 n:TEXCOORD1;
                half4 color:COLOR;
                float2 mat:TEXCOORD2;
                half fog:TEXCOORD3;
                float2 uv:TEXCOORD4;
            };
            Pixel Vert(Vertex v)
            {
                Pixel o;
                o.w=TransformObjectToWorld(v.pos.xyz);
                if(v.mat.x>1.5 && v.mat.x<3.5)
                    o.w.x+=sin(_Time.y*1.34+o.w.z*.8+o.w.x*.46)*v.mat.y*v.mat.y*.061;
                if(v.mat.x>5.5 && v.mat.x<6.5)
                {
                    float phase=1.16*_Time.y+2.1*unity_ObjectToWorld[1][3]+.2*o.w.z;
                    o.w.y+=.26*sin(phase)+.05*sin(4*phase);
                    o.w.x+=.14*cos(phase*.68+.54*o.w.y);
                }
                if(v.mat.x>6.5 && v.mat.x<7.5)
                {
                    o.w.y+=frac(_Time.y*.34+v.mat.y)*1.91-.04;
                    o.w.x+=.067*sin(6*o.w.y);
                }
                o.pos=TransformWorldToHClip(o.w);
                o.n=TransformObjectToWorldNormal(v.normal);
                o.fog=ComputeFogFactor(o.pos.z);
                o.color=v.color;
                o.mat=v.mat;
                o.uv=v.grain;
                return o;
            }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            float Grain(float2 p)
            {
                float3 q=frac(p.xyx*.1031);
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float Field(float2 p)
            {
                float2 i=floor(p),u=frac(p);
                u=u*u*(3-2*u);
                return lerp(lerp(Grain(i),Grain(i+float2(1,0)),u.x),lerp(Grain(i+float2(0,1)),Grain(i+1),u.x),u.y);
            }
            half4 Frag(Pixel i):SV_Target
            {
                MarineCoverage(i.pos.xy,0);
                float3 p=i.w;
                float d=distance(_WorldSpaceCameraPos,p);
                float2 xy=p.xz+p.y*float2(.87,.34);
                float base=Field(xy*.76),chip=Field(xy*5.7),grain=Field(xy*43);
                half3 c=i.color.rgb;
                float3 n=SafeNormalize(i.n);
                // Cycles bake channels are independent and tile without a seam.
                float2 uv=i.mat.x<.5?xy:i.uv;
                float3 dry=SAMPLE_TEXTURE2D(_Estuary,sampler_Estuary,uv*.56).rgb;
                float3 cut=SAMPLE_TEXTURE2D(_Estuary,sampler_Estuary,uv*float2(.26,2.13)+.131*dry.r).rgb;
                float grainLine=sin(107*uv.y+dry.r*7+4*cut.x)*(1-smoothstep(.007,.037,fwidth(uv.y)));
                float fracture=smoothstep(.012,.061,dry.g+.022*cut.b);
                float h=chip*.007+grain*.0014+(dry.z-.5)*.006;
                c*=.73+.34*dry.x+.2*dry.z;
                if(i.mat.x>7.5 && i.mat.x<8.5)
                {
                    h+=.004*grainLine+.009*cut.r;
                    c*=.88+.24*cut.r+.08*grainLine;
                }
                c*=.87+.19*base+.10*grain;
                if(i.mat.x<.5)
                {
                    float ripple=sin(13*p.z+5*p.x+2.7*base+sin(p.x+chip*.25));
                    float dune=(.055*ripple+.16*base+.065*grain)*saturate(1-i.mat.y);
                    c*=.83+dune+.13*chip;
                    h+=dune*.112;
                    float seam=1-smoothstep(-.18,.45,p.y+base*.12);
                    if(_BTS_DiveMark.w>2.5)
                    {
                        // Blue silt at depth. The flanks share the colour of the
                        // streamed floor and the light falls off with the shelf.
                        c=lerp(c,half3(.059,.087,.107)*(.56+.55*dry.r+.37*chip),.96);
                    }
                    c*=lerp(1,half3(.56,.653,.67),seam);
                    float phase=dot(p.xz,float2(.43,.35))-_Time.y*1.27;
                    float trough=sin(phase+base*3.13)*.04+.044*chip+.031*grain;
                    float swash=1-smoothstep(.015,.066,abs(p.y-trough));
                    float flakes=smoothstep(.48,.67,grain*.42+chip*.61+.16*base);
                    c=lerp(c,half3(.91,.962,.894),swash*(.38+.6*flakes));
                    float caustic=sin(p.x*4.4+base*6+_Time.y*.61)+cos(p.z*4.73+base+_Time.y*.74);
                    c+=half3(.31,.39,.27)*smoothstep(.76,.96,1-abs(caustic))*saturate(-p.y*6)*(1-smoothstep(4,37,-p.y));
                }
                else if(i.mat.x<1.5)
                {
                    float layer=dot(p,float3(.28,1,-.14))+.12*base+.04*chip;
                    float band=sin(31*layer+i.mat.y)*.5+.5;
                    float vein=smoothstep(.94,.998,band);
                    h+=.009*band+.04*base+.039*dry.r+.007*fracture;
                    c*=.55+.27*fracture+.39*dry.x+.10*cut.x;
                    float gold=smoothstep(.57,.74,dry.r+.17*(cut.z-.5));
                    c=lerp(c,half3(.31,.173,.059),.25*gold*(1-fracture*.61));
                    c*=.81+.3*chip+.15*band+.14*vein;
                    float moss=smoothstep(.45,.85,n.y)*smoothstep(.25,.85,p.y)*smoothstep(.37,.80,base+.19*chip);
                    c=lerp(c,half3(.19,.252,.071)*(.7+.5*chip),moss);
                    c*=.54+.46*smoothstep(-.28,.39,p.y+.18*grain);
                }
                // Brass on the pressure bell is polished at the flanges
                // and pitted where silt settles. Protect the optical glass.
                bool bell=_BTS_DiveMark.w>7.5 && i.mat.x>3.5 && i.mat.x<4.5;
                float patina=smoothstep(.53,.72,.7*dry.r+.19*cut.x+.19*chip);
                if(bell)
                {
                    float wear=saturate(1.9*(c.r-c.b));
                    c=lerp(c,c*half3(.41,.92,.91)+half3(.006,.053,.042),patina*wear);
                    c*=.59+.46*chip+.29*dry.b;
                    h+=.006*dry.r+.0017*fracture;
                }
                float3 dx=ddx(p),dy=ddy(p);
                float3 a=cross(dy,n),b=cross(n,dx);
                float det=dot(dx,a);
                float3 grad=sign(det)*(ddx(h)*a+ddy(h)*b)/max(abs(det),1e-7);
                grad*=rsqrt(1+dot(grad,grad)*4.7);
                n=SafeNormalize(n-grad*.61*saturate(1-d/55));
                if(i.mat.x<1.5)n=PassageNormal(p,n,i.mat.x<.5,d);
                Light sun=GetMainLight(TransformWorldToShadowCoord(p));
                float leaf=step(1.5,i.mat.x)*step(i.mat.x,3.5);
                float key=dot(n,sun.direction);
                half3 light=SampleSH(n)*.87+sun.color*(saturate(.14+.86*key)+leaf*.23*saturate(-key))*sun.shadowAttenuation;
                if(i.mat.x>7.5 && i.mat.x<8.5)
                {
                    float vein=cut.r+.45*(cut.b-.5);
                    c*=.42+.96*vein+.22*chip;
                    float grainStain=smoothstep(.28,.57,cut.x+.17*dry.r-.11*dry.z);
                    half3 wash=lerp(half3(.31,.53,.57),half3(.75,.94,1),grainStain);
                    c*=lerp(1,wash,smoothstep(3,38,-p.y));
                }
                half deep=smoothstep(8,95,-i.w.y);
                half rim=1-saturate(dot(normalize(_WorldSpaceCameraPos-p),n));
                // The existing Saltglass at the mine throws warm, local light.
                if(_BTS_Landfall.w>0)
                {
                    float3 toLamp=_BTS_Landfall.xyz+float3(-26.47,-2.41,-.05)-p;
                    half pool=exp2(-dot(toLamp,toLamp)*.54);
                    light+=half3(2.47,1.01,.24)*pool*(.25+.92*saturate(dot(n,SafeNormalize(toLamp))));
                }
                light+=deep*(half3(.118,.28,.373)*(.51+.49*n.y)+half3(.05,.145,.225)*rim*rim);
                if(i.mat.x>1.5 && i.mat.x<2.5)
                {
                    light+=sun.color*(.092+.114*base+.053*grain);
                    c*=.63+.51*chip+.29*grain;
                }
                float sea=smoothstep(0,4,-p.y);
                float beams=saturate(.39+.61*dot(n,float3(.31,.68,-.66)));
                half fleck=smoothstep(.27,.05,abs(sin(p.x*2.71+base*5.6+_Time.y*.7)+cos(p.z*3.04+chip*1.9+_Time.y*.76)));
                light+=sea*((1-deep)*(.49+.49*beams+.45*fleck)*half3(.97,1,.97)+deep*(.24+.37*beams)*half3(.95,.82,.84));
                if(_BTS_DiveMark.w>.5)
                {
                    light*=lerp(half3(.75,.90,.92),half3(.37,.61,.79),deep);
                    light+=LandingLight(p,n)*1.75;
                    half3 beam=DiveBeams(p,n);
                    light+=beam/(1+.27*beam);
                    light*=.63+.57*beams;
                }
                c*=light*lerp(.27,1,i.color.a);
                float damp=(1-smoothstep(-.27,.76,p.y+.4*dry.r))*(i.mat.x<1.5);
                float3 H=SafeNormalize(sun.direction+normalize(_WorldSpaceCameraPos-p));
                float gloss=pow(saturate(dot(H,n)),lerp(17,58,damp));
                c+=sun.color*sun.shadowAttenuation*gloss*(.017+.086*damp)*i.color.a;
                if(bell)
                {
                    float3 eye=normalize(_WorldSpaceCameraPos-p);
                    float sheen=pow(saturate(dot(n,SafeNormalize(eye+float3(-.6,.73,-.34)))),27);
                    float glint=pow(saturate(dot(n,SafeNormalize(eye+float3(.71,.34,-.61)))),78);
                    c*=.59+.26*dry.r+.27*saturate(n.y);
                    c+=(half3(.82,.56,.25)*sheen+half3(.41,.75,.91)*glint)*(.72-.43*patina)*i.color.a;
                    c+=half3(.014,.056,.089)*rim*rim;
                }
                if(i.mat.x>8.5)
                {
                    float3 facets=normalize(cross(ddy(p),ddx(p)));
                    float edge=pow(1-saturate(dot(facets,normalize(_WorldSpaceCameraPos-p))),3);
                    c*=.66+.5*saturate(facets.y+.3*facets.x);
                    c+=i.color.rgb*(.08+.71*edge+.22*grain)*saturate(i.mat.y);
                }
                c+=i.color.rgb*step(4.5,i.mat.x)*step(i.mat.x,7.5)*(1.06+.61*rim+.13*sin(_Time.y*2+p.y));
                if(i.mat.x>5.5 && i.mat.x<6.5)c*=.53+.81*rim;
                // Use the camera's water column for these submerged props.
                half3 fogged=MixFog(c,i.fog);
                if(_WorldSpaceCameraPos.y<-.4)
                {
                    half trans=WaterTransmission(d);
                    fogged=lerp(WaterScatter(normalize(_WorldSpaceCameraPos-p)),c,trans);
                }
                if(i.mat.x<-.5 && p.y<-.08)
                {
                    half2 relief=SAMPLE_TEXTURE2D(_SandNormal,sampler_Estuary,p.xz/2.4).rg;
                    half3 bed=ShoreSand(p,normalize(i.n),relief);
                    fogged=lerp(fogged,bed,smoothstep(.08,1.4,-p.y));
                }
                return half4(MarineHorizon(fogged,d),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            Cull Off ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Depth
            half Depth(Pixel i):SV_Target
            {
                MarineCoverage(i.pos.xy,0);
                return i.pos.z;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Normals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
            void Normals(Pixel i,out half4 normal:SV_Target0
                #ifdef _WRITE_RENDERING_LAYERS
                ,out uint layers:SV_Target1
                #endif
            )
            {
                MarineCoverage(i.pos.xy,0);
                normal=half4(PackNormalWSToTexture(SafeNormalize(i.n)),0);
                #ifdef _WRITE_RENDERING_LAYERS
                layers=EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }
    }
}
