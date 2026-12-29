#ifndef BTS_MARINE_AIR
#define BTS_MARINE_AIR
// The weather bank and the local clear-air floor are separate so the
// artist-authored sea and mountain layers keep their own distant haze.
// Both are zero in previews, below the surface and after scene exit.
float4 _BTS_WeatherAir;
float4 _BTS_SurfaceVeil; // clear coefficient, sea start, sea inverse span
half MarineTransmission(float depth)
{
    return exp2(-depth*depth*max(_BTS_WeatherAir.w,_BTS_SurfaceVeil.x));
}
half3 MarineHorizon(half3 color,float depth)
{
    return lerp(_BTS_WeatherAir.rgb,color,exp2(-depth*depth*_BTS_WeatherAir.w));
}

// The actual background can be a dark headland, not the color of the sky.
// Keep the same coverage for hulls, lamps and all camera depth passes.
float4 _BTS_Landfall; // approach anchor xyz, outer radius (zero on permanent models)
void MarineCoverage(float2 pixel,half fade)
{
    if(_BTS_Landfall.w>0)
        fade=smoothstep(_BTS_Landfall.w-26,_BTS_Landfall.w,distance(_WorldSpaceCameraPos,_BTS_Landfall.xyz));
    if(fade>0)clip(InterleavedGradientNoise(pixel,0)-fade);
}
#endif
