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
            half _Fleet,_Pane;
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
            };
            V vert(float3 pos:POSITION,half3 normal:NORMAL,half4 tang:TANGENT,float2 uv:TEXCOORD0,half4 tint:COLOR)
            {
                V i;
                float3 v=pos-_Pivot.xyz;
                float z=dot(v,_AxisZ.xyz)*_Pivot.w;
                #if UNITY_REVERSED_Z
                z=.5+z;
                #else
                z=lerp(UNITY_NEAR_CLIP_VALUE,1,.5-z);
                #endif
                i.clip=float4(dot(v,_AxisX.xyz)*_AxisX.w,dot(v,_AxisY.xyz)*_AxisY.w,z,1);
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
    }
}
