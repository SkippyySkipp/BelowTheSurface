#ifndef BTS_DIVE_BEAMS
#define BTS_DIVE_BEAMS
float _DiveCount;
float4 _DiveOrigin[7], _DiveAxis[7], _DiveTint[7];
half3 DiveBeams(float3 world, half3 normal)
{
    half3 light = 0;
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
