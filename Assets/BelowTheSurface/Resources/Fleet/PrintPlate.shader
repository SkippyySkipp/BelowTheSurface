Shader "BelowTheSurface/Shipwright proof"
{
    Properties
    {
        _BaseMap ("Surface",2D) = "white" {}
        _BumpMap ("Relief",2D) = "bump" {}
        _Inlay ("Inlay",2D) = "gray" {}
        _HullInk ("Hull",Color) = (1,1,1,1)
        _StripeInk ("Stripe",Color) = (1,1,1,1)
        _FoilInk ("Foil",Color) = (1,1,1,1)
    }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            float4 _Register,_AxisX,_AxisY,_AxisZ,_Pivot;
            half _Fleet,_Pane,_Mirror;
            float _BootTop;
            #include "../../Shaders/ShipwrightBay.hlsl"
            half4 _HullInk,_StripeInk,_FoilInk;
            #include "../../Shaders/FleetInlay.hlsl"
            struct V
            {
                float4 clip:SV_POSITION;
                float3 p:TEXCOORD0;
                half3 n:TEXCOORD1;
                float2 uv:TEXCOORD2;
                half ao:TEXCOORD3;
                half4 t:TEXCOORD4;
                float3 coast:TEXCOORD5;
            };
            V vert(float3 pos:POSITION,half3 normal:NORMAL,half4 tang:TANGENT,float2 uv:TEXCOORD0,half4 tint:COLOR)
            {
                V i;
                float3 posed=pos;
                if(_Seaway.x>0)
                {
                    posed.xy=BayRotate(pos.xy,_Seaway.w);
                    posed.yz=BayRotate(posed.yz,.38*_Seaway.w);
                    if(_Mirror>.5)posed.y=-posed.y-2*_BootTop;
                }
                float3 v=posed-_Pivot.xyz;
                float z=dot(v,_AxisZ.xyz)*_Pivot.w;
                #if UNITY_REVERSED_Z
                z=.5+z;
                #else
                z=lerp(UNITY_NEAR_CLIP_VALUE,1,.5-z);
                #endif
                i.clip=float4(dot(v,_AxisX.xyz)*_AxisX.w,dot(v,_AxisY.xyz)*_AxisY.w,z,1);
                i.coast=float3(i.clip.xy,(posed.y+_BootTop)*_AxisY.w*(_Mirror>.5?-1:1));
                if(_Mirror>.5)i.clip.x+=.0062*sin(_Seaway.y*2+i.clip.y*97)*saturate(3*i.coast.z);
                #if UNITY_UV_STARTS_AT_TOP
                i.clip.y=-i.clip.y;
                #endif
                i.p=pos;i.n=normal;i.uv=uv;i.ao=tint.r;i.t=tang;
                return i;
            }
            half4 frag(V i):SV_Target
            {
                float2 chip=floor((i.uv*2048-float2(1024,1344))/float2(256,176));
                int code=any(chip<0)?-1:(int)(chip.x+chip.y*4);
                half3 col=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                half3 n=normalize(i.n);
                half3 bump=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv));
                n=normalize(n+.52*(i.t.xyz*bump.x+cross(n,i.t.xyz)*bump.y*i.t.w));
                half metal=code>=0 && code<4;
                if(_Pane>.5)col=half3(.36,.72,.84);
                else if(_Register.x>0 && PaintedPanel(i.uv,code,i.p))
                    Engrave(i.p,i.n,col,n,metal);
                else if(code==3)col=half3(.89,.47,.17);
                else if(code==13)col=half3(.035,.11,.14);
                half3 l=normalize(_AxisZ.xyz+.75*_AxisY.xyz-.43*_AxisX.xyz);
                half rim=1-saturate(dot(n,_AxisZ.xyz));
                half gloss=pow(saturate(dot(n,normalize(l+_AxisZ.xyz))),40);
                half3 lit=col*(.45+.86*saturate(dot(l,n)))*lerp(.39,1,i.ao);
                lit+=gloss*(.07+.57*metal)+rim*rim*half3(.09,.17,.23);
                if(_Seaway.x>0)
                {
                    float2 xy=i.coast.xy;
                    float t=_Seaway.y;
                    bool night=_Seaway.x==2;
                    bool storm=_Seaway.x==3;
                    // The inlay stays in boat space as the normal pitches.
                    n.xy=BayRotate(n.xy,_Seaway.w);
                    n.yz=BayRotate(n.yz,.38*_Seaway.w);
                    float surge=.014*sin(9*xy.x+t*1.74)+.007*cos(29*xy.x-t*1.36);
                    float swell=surge*(storm?2.18:1);
                    // Limit crests in metres, independent of turntable magnification.
                    if(_Fleet>.5)swell*=min(1,1.57*_AxisY.w);
                    float lip=i.coast.z-swell;
                    clip(lip);
                    half3 direct=night?half3(.309,.392,.673):storm?half3(.33,.379,.419):half3(.96,.796,.54);
                    half3 fill=night?half3(.092,.153,.234):storm?half3(.228,.339,.42):half3(.36,.528,.653);
                    half3 sun=normalize(.51*_AxisZ.xyz+.61*_AxisY.xyz-.75*_AxisX.xyz);
                    half facing=saturate(dot(sun,n));
                    half shine=pow(saturate(dot(n,normalize(sun+_AxisZ.xyz))),lerp(22,64,metal));
                    half cavity=lerp(.38,1,i.ao);
                    lit=col*(direct*facing+fill*(.78+.45*n.y))*cavity;
                    lit+=shine*direct*(.148+.928*metal)+rim*rim*fill*.48;
                    lit+=half3(.032,.109,.106)*saturate(-n.y)*exp2(-lip*2);
                    if(night)
                    {
                        half spill=pow(saturate(1-abs(xy.x+.23)*1.73),2)*exp2(-abs(lip-.37)*2.8);
                        lit+=spill*half3(1.24,.527,.136)*(col+.16+metal*.35)*cavity;
                    }
                    if(_Pane>.5)lit=night?half3(1.6,.784,.177):lerp(lit,half3(.241,.59,.698),.38);
                    lit+=half3(.228,.353,.362)*(1-smoothstep(.004,.019,lip))*(night?.4:.88);
                    if(_Mirror>.5)
                    {
                        half shimmer=.5+.5*sin(xy.y*184+xy.x*8+t*1.93+2*sin(t-xy.y*38+xy.x*7));
                        float opacity=exp2(-lip*(storm?6.1:3.86))*(.43+.48*shimmer);
                        lit=lerp(BayBackdrop(xy),lit*half3(.41,.641,.72),opacity);
                    }
                }
                return half4(lit,1);
            }
            ENDHLSL
        }
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment printInk
            #include "UnityCG.cginc"
            sampler2D _Inlay;
            half4 _HullInk,_StripeInk,_FoilInk;
            half4 printInk(v2f_img i):SV_Target
            {
                half4 v=tex2D(_Inlay,i.uv);
                half3 col=lerp(lerp(_HullInk.rgb,_StripeInk.rgb,v.r),_FoilInk.rgb,v.g);
                return half4(col*(1+.78*(v.a-v.b)),1);
            }
            ENDHLSL
        }
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex screenVert
            #pragma fragment skyAndSea
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../Shaders/ShipwrightBay.hlsl"
            struct BayPixel { float4 clip:SV_POSITION; float2 at:TEXCOORD0; };
            BayPixel screenVert(uint vertex:SV_VertexID)
            {
                BayPixel o;
                o.clip=GetFullScreenTriangleVertexPosition(vertex);
                o.at=o.clip.xy;
                #if UNITY_UV_STARTS_AT_TOP
                o.clip.y=-o.clip.y;
                #endif
                return o;
            }
            half4 skyAndSea(BayPixel i):SV_Target {return half4(BayBackdrop(i.at),1);}
            ENDHLSL
        }
    }
}
