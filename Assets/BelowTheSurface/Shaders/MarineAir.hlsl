#ifndef BTS_MARINE_AIR
#define BTS_MARINE_AIR
// Custom scattering and additive passes do not use the built-in fog mix.
// The viewer publishes the same exponential-squared coefficient as the
// opaque pass. Zero in previews, below the surface and after scene exit.
float4 _BTS_WeatherAir;
half MarineTransmission(float depth)
{
    return exp2(-depth*depth*_BTS_WeatherAir.w);
}
half3 MarineHorizon(half3 color,float depth)
{
    return lerp(_BTS_WeatherAir.rgb,color,MarineTransmission(depth));
}
#endif
