#ifndef BTS_POLAR_LIGHT
#define BTS_POLAR_LIGHT

float _BTS_NorthernReach;

// The water samples the broad folds. Fine rays are confined to the sky.
float3 PolarCurtain(float2 field, float height, float seconds, float ripple)
{
    float arc = field.y + .4*sin(2.4*field.x+seconds*.039) + .13*sin(5.4*field.x-seconds*.053);
    float edge = arc + .29*ripple;
    float ribbon = exp2(-abs(edge-1.73)*3.9) + .58*exp2(-abs(edge-.76)*6.8);
    float3 hue = lerp(float3(.018,.44,.33),float3(.252,.106,.53),smoothstep(.25,.81,height));
    return hue * ribbon * smoothstep(.05,.29,height);
}
#endif
