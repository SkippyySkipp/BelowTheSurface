#ifndef BTS_DIVE_BEAMS
#define BTS_DIVE_BEAMS
float _DiveCount;
float4 _DiveOrigin[7], _DiveAxis[7], _DiveTint[7];
float4 _BTS_DiverLight;
half3 _BTS_DiverLightColor;

float4x4 _BTS_ToCabin, _BTS_ToOtherCabin;
float4 _BTS_Air, _BTS_OtherAir;
// Single active Pelican, rendered in its interpolated art frame. The dimensions
// are published from PelicanView.cs, following the imported shell and bow glass.
float4x4 _BTS_ToPelican;
float4 _BTS_PelicanAir, _BTS_PelicanTail;
bool InPelicanAir(float3 world)
{
    if(_BTS_PelicanAir.x<=0)return false;
    float3 p=mul(_BTS_ToPelican,float4(world,1)).xyz;
    float4 shape=_BTS_PelicanAir,tail=_BTS_PelicanTail;
    if(p.z>=shape.y)
    {
        float3 bow=p-float3(0,0,shape.y);
        return dot(bow,bow)<shape.z*shape.z;
    }
    if(p.z<tail.x)return false;
    float radius=lerp(tail.z,shape.w,saturate((p.z-tail.x)/(tail.y-tail.x)));
    radius=lerp(radius,shape.z,saturate((p.z-tail.w)/(shape.y-tail.w)));
    return dot(p.xy,p.xy)<radius*radius;
}

bool DryVolume(float3 p,float4 layoutAir)
{
    return p.z < layoutAir.z ? dot(p,p) < 20.07 :
        abs(p.x)<1.14 && p.z<layoutAir.w && p.y>layoutAir.y && p.y<1.3;
}

bool InCabinAir(float3 world)
{
    return _BTS_Air.x!=0 && DryVolume(mul(_BTS_ToCabin,float4(world,1)).xyz,_BTS_Air);
}

bool ExcludePlankton(float3 world)
{
    if(InPelicanAir(world))return true;
    if (_BTS_Air.w==0) return false;
    if (DryVolume(mul(_BTS_ToCabin,float4(world,1)).xyz,_BTS_Air)) return true;
    return _BTS_OtherAir.w!=0 && DryVolume(mul(_BTS_ToOtherCabin,float4(world,1)).xyz,_BTS_OtherAir);
}

// World-space falloff, applied to surface pigment before fog and emission.
half3 DiverFill(float3 world, half3 normal)
{
    float3 toDiver = _BTS_DiverLight.xyz - world;
    float d2 = max(.0001, dot(toDiver, toDiver));
    float invDist = rsqrt(d2);
    half strength = 1 - smoothstep(.15, 1, d2 * invDist * _BTS_DiverLight.w);
    half facing = saturate(dot(toDiver * invDist, normal));
    return _BTS_DiverLightColor * strength * (.42h + .58h * facing);
}

half3 DiveBeams(float3 world, half3 normal)
{
    half3 light = DiverFill(world, normal);
    [loop] for (int j = 0; j < min((int)_DiveCount,7); ++j)
    {
        float3 toPoint = world - _DiveOrigin[j].xyz;
        float inverse = rsqrt(max(.001, dot(toPoint, toPoint)));
        float3 ray = toPoint * inverse;
        float range = _DiveOrigin[j].w / inverse;
        float edge = _DiveAxis[j].w;
        half cone = smoothstep(edge, lerp(edge, 1, .75), dot(ray, _DiveAxis[j].xyz));
        half falloff = (1-smoothstep(.45, 1, range)) / (.45 + range * range);
        light += _DiveTint[j].rgb * cone * falloff * (.27 + .73*saturate(dot(-ray, normal)));
    }
    return min(light, 2.3);
}
#endif
