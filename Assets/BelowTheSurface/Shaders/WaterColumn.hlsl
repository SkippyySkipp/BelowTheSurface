#ifndef BTS_WATER_COLUMN
#define BTS_WATER_COLUMN
#include "DiveBeams.hlsl"

// x: available sky light, y: optical density, z: eye depth, w: submerged
float4 _BTS_WaterColumn;
float4 _BTS_WaterTint;

float WaterTransmission(float distanceWS)
{
    float optical = max(.019, _BTS_WaterColumn.y) * distanceWS;
    return exp2(-optical * optical);
}

half3 WaterScatter(float3 toEye)
{
    half up = saturate(.5 - .8 * toEye.y);
    return unity_FogColor.rgb * lerp(half3(.15,.13,.24),half3(1.65,1.95,1.8),up*up);
}

// Pigment, reflected torch light and living light have distinct sources.
// Only natural light travels the extra depth between the eye and a lower reef.
half3 SubmergedSurface(float3 pointWS, half3 normalWS, half3 baseColor, half3 daylight, half3 emission)
{
    float3 ray = GetCameraPositionWS() - pointWS;
    float d = length(ray);
    half light = _BTS_WaterColumn.x * exp2(-.038 * max(0,ray.y));
    half3 tint = _BTS_WaterTint.rgb / max(.001, max(_BTS_WaterTint.r,max(_BTS_WaterTint.g,_BTS_WaterTint.b)));
    half3 ambient = lerp(half3(.29,.65,.78),half3(.9,.99,1),light);
    ambient *= .77 + .23*tint;
    half3 reflected = baseColor * DiveBeams(pointWS,normalWS);
    half3 lit = daylight * ambient * (.012 + .74*light);
    lit += reflected / (1 + .56 * reflected);
    half3 glow = max(0,emission) * (.27 + .44*light);
    lit += glow / (1 + 1.15*glow);
    return lerp(WaterScatter(ray/max(d,.001)),lit,WaterTransmission(d));
}
#endif
