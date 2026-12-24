#ifndef RADIO_ARCHIPELAGO_WATER_RESPONSE
#define RADIO_ARCHIPELAGO_WATER_RESPONSE

// Positions are in stage world space. An inactive courier or a preview camera
// must leave the background's autonomous current undisturbed.
float4 _RA_CourierPosition;
float4 _RA_LandingPulse; // XYZ touchdown, W seconds since the last contact

// A smooth approach and a faster response to the actual contact. Neither
// changes the phase of a running particle, so a nearby jump cannot reset it.
float2 IslandWaterImpulse(float3 p)
{
    float3 relative = p - _RA_CourierPosition.xyz;
    float3 hit = p - _RA_LandingPulse.xyz;
    float approach = 1 - smoothstep(18., 425., dot(relative, relative));
    float beat = smoothstep(0., .065, _RA_LandingPulse.w)
               * (1 - smoothstep(.065, .40, _RA_LandingPulse.w));
    return saturate(_RA_CourierPosition.w) *
        float2(approach, beat * (1 - smoothstep(12., 230., dot(hit, hit))));
}

// The two ridges share horizontal coordinates but opposite vertical movement.
// The vertical cutoff keeps a landing high above a second pool from striking it.
float2 IslandLandingRipples(float3 p)
{
    float age = saturate(_RA_LandingPulse.w);
    float3 delta = p - _RA_LandingPulse.xyz;
    float fade = smoothstep(0., .041, age) * (1 - smoothstep(.21, .94, age))
               * (1 - smoothstep(2.5, 6.5, abs(delta.y))) * saturate(_RA_CourierPosition.w);
    float crest = length(delta.xz) - (.52 + age * (6.2 - 1.65 * age));
    float width = .18 + age * .28;
    float2 dist = abs(float2(crest, crest + .54 + .22 * age));
    float2 weight = saturate(1 - dist / width);
    return weight * weight * (3 - 2 * weight) * fade;
}

float IslandLandingHeight(float3 p)
{
    return dot(IslandLandingRipples(p), float2(.058, -.033));
}

// Use the same light direction for droplets and foam on every island. The
// painted crescent curls around the upstream edge of each translucent sphere.
half3 IslandBubbleTint(half2 uv, half phase)
{
    half depth = saturate(1 - dot(uv, uv));
    half highlight = saturate(1 - dot(uv + half2(.28h, -.36h),uv + half2(.28h, -.36h)) * 9);
    half light = saturate(.44h + uv.y*.32h - uv.x*.17h + depth*.29h);
    return lerp(half3(.09h,.45h,.58h),half3(.96h,.985h,1),light)
        + half3(.44h,.36h,.21h) * highlight * (1 - phase*.46h);
}
#endif
