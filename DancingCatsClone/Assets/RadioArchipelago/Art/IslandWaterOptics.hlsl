#ifndef RADIO_ARCHIPELAGO_WATER_OPTICS
#define RADIO_ARCHIPELAGO_WATER_OPTICS
#include "IslandWaveMotion.hlsl"
#include "IslandWaterResponse.hlsl"

float4 _RA_WeatherParams;

float IslandWaterClock()
{
    return _RA_WeatherParams.x > .5 ? _RA_WeatherParams.z : _Time.y;
}

// The curtain and free strands use the same time of flight from the lip
// (initial speed 4.8 m/s, effective acceleration 6.7 m/s²).
float IslandFallPhase(float metres, float travel)
{
    return 9.6 * metres / (4.8 + sqrt(23.04 + 13.4 * max(0, metres))) - travel;
}

// Back and front share their displacement, even on the curved, thick lip.
// Reconstruct the source surface before evaluating waves on the submerged rim.
float IslandWaterMotion(inout float3 world, inout float3 normal, float2 flowUV, float2 direction,
    float bank, float depth, float lake, float clock, float travel)
{
    float3 source = world + normal * depth;
    float3 waves = IslandWaveSurface(source.xz, direction, clock, bank);
    float push = waves.x + IslandLandingHeight(source);
    if (lake < .9999)
    {
        float phase = IslandFallPhase(flowUV.y, travel);
        float u = flowUV.x;
        float folds = sin(u * 27.1 + .72 * sin(.85 * phase + u * 6.8));
        float surge = sin(phase * 2.45 + u * 10.1);
        float run = .098 * folds + .060 * surge + .036 * sin(phase * 4.1 - u * 16.3);
        float2 reaction = IslandWaterImpulse(source);
        push = lerp(run * (1 + .17 * reaction.x + .21 * reaction.y), push, lake);
    }
    world += normal * push;
    normal = normalize(normal - float3(waves.y, 0, waves.z) * lake);
    return push;
}

// Linear, mipmapped wave slopes in RGB with their matching height in alpha.
half4 IslandRipple(float2 uv)
{
    return SAMPLE_TEXTURE2D(_RippleNormal, sampler_RippleNormal, uv);
}

half3 IslandPool(float3 positionWS, float2 worldXZ, float2 direction, float clock, float travel,
    half3 tint, half3 facing, half3 view, Light sun, half foamStrength, half bank, half height)
{
    float2 side = float2(direction.y, -direction.x);
    float2 metres = float2(dot(worldXZ, side), dot(worldXZ, direction));
    float2 current = metres - float2(0, travel);
    // Stagger the velocities: bright surface bubbles overtake deeper swirls.
    half4 swell = IslandRipple(float2(metres.x * .043, (metres.y - .54 * travel) * .032));
    float2 drift = current + (swell.xy - .5) * .64;
    half4 ripple = IslandRipple(drift * float2(.112, .087));
    half4 crossWave = IslandRipple(mul(float2x2(.8, -.6, .6, .8), metres) * .146
                                + clock * float2(.078, -.114));
    half2 slopes = (swell.xy - .5h) * .30h + (ripple.xy - .5h) * .64h
                 + (crossWave.xy - .5h) * .36h;
    half3 normal = normalize(facing + slopes.x * half3(side.x, 0, side.y)
                                     + slopes.y * half3(direction.x, 0, direction.y));
    half shallow = 1 - smoothstep(.08h, 2.5h, bank);
    half crest = smoothstep(.008h, .146h, height);
    half shelf = saturate(.24h + .76h * (swell.a - .32h) + .36h * shallow
                          + .21h * crest + .13h * (ripple.a - .5h));
    half3 deep = tint * half3(.28h, .46h, .75h) + half3(.003h, .021h, .056h);
    half3 clear = tint * half3(.86h, 1, .87h) + half3(.033h, .38h, .32h);
    half3 water = lerp(deep, clear, shelf);
    half fold = abs(ripple.a - crossWave.a + .25h * (swell.r - .5h));
    half contrast = saturate((abs(ripple.g - .5h) + abs(crossWave.r - .5h)) * 3);
    half caustic = (1 - smoothstep(.015h, .10h, fold)) * contrast * shelf;
    water += half3(.060h, .17h, .12h) * caustic;

    // Intermittent white caps, shoreline froth and longer travelling bubbles.
    half4 eddy = IslandRipple(float2(drift.x * .32, (drift.y - .14 * travel) * .102));
    half white = smoothstep(.62h, .84h, ripple.a * .56h + eddy.a * .44h);
    half backwash = (1 - smoothstep(.06h, .46h, bank + (swell.a - .5h) * .49h))
                    * smoothstep(.34h, .72h, eddy.a);
    half foam = saturate(.75h * white + .71h * backwash
        + crest * smoothstep(.48h, .78h, ripple.a) * (.27h + .51h * eddy.a));
    half3 sky = lerp(half3(.09h, .38h, .58h), half3(.75h, .96h, 1),
        smoothstep(.06h, .94h, reflect(-view, normal).y));
    half grazing = 1 - saturate(dot(normal, view));
    water = lerp(water, sky, .06h + .53h * grazing * grazing);
    water = lerp(water, half3(.83h, .98h, 1), foam * (.54h + .46h * foamStrength));

    half specular = saturate(dot(normal, SafeNormalize(view + sun.direction)));
    half sparks = smoothstep(.59h, .83h, ripple.a) * smoothstep(.60h, .82h, crossWave.g);
    half3 daylight = lerp(half3(.88h, .96h, 1), saturate(sun.color), .45h);
    half lit = (.80h + .25h * saturate(dot(normal, sun.direction))) * (.78h + .22h * sun.shadowAttenuation);
    // Break the two advancing crests into short points of light without
    // disturbing the centre of the musical landing pad.
    half2 rings = IslandLandingRipples(positionWS);
    half ridges = dot(rings,half2(.48h,.21h));
    half glints = smoothstep(.49h,.83h, ripple.g*.65h + eddy.r*.35h);
    water *= lit;
    water = lerp(water,half3(.78h,.99h,1), ridges * (.62h+.38h*glints));
    water += daylight * (.74h * pow(specular, 69) + .48h * sparks
        + .19h * crest * saturate(3 * (crossWave.a - .37h))) * sun.shadowAttenuation;
    return water + half3(.28h,.17h,.056h) * glints * ridges;
}

// U runs across each curtain, V is metres from the source along its full
// curved centreline. Broad moving surges are broken up by faster thin threads.
half4 IslandCurtain(float3 positionWS, float2 uv, float travel, half3 tint, half3 aerated, half foamStrength,
    half3 facing, half3 view, Light sun)
{
    float phase = IslandFallPhase(uv.y, travel);
    half4 body = IslandRipple(float2(uv.x * .58, phase * .055));
    float u = uv.x + (body.g - .5) * .035;
    half4 thread = IslandRipple(float2(u * 2.26, phase * .046 + .27));
    half4 spray = IslandRipple(float2(u * .77 + .42, phase * .149));
    half4 surge = IslandRipple(float2(u * .235 - .27, phase * .124));
    half streaks = smoothstep(.39h, .76h, thread.a * .65h + body.a * .35h);
    half packets = smoothstep(.34h, .75h, surge.a * .65h + spray.a * .35h);
    half filaments = smoothstep(.42h, .82h, abs(thread.r - .5h) * 2 + body.a * .39h);
    half edge = saturate(1 - min(uv.x, 1 - uv.x) * 12);
    half2 proximity = IslandWaterImpulse(positionWS);
    half plume = dot(proximity,half2(.42h,.58h));
    half roll = smoothstep(-.8, 1.6, uv.y);
    half fold = abs(thread.a - body.a + (surge.r-.5h)*.32h);
    half lace = (1 - smoothstep(.018h,.074h,fold)) * smoothstep(.3h,.61h,thread.g);
    half froth = saturate(.025h + streaks * (.38h + .53h * packets) + .28h * packets
                 + .25h * filaments + edge * (.24h + .31h * spray.a)
                 + roll*lace*(.31h+.38h*plume)) * foamStrength;
    half3 clear = tint * (.59h + .68h * body.a) + half3(.005h, .13h, .21h);
    half3 water = lerp(clear, aerated, froth);
    half3 swirl = normalize(facing + half3(thread.r - .5h, spray.g - .5h, thread.g - .5h) * .5h);
    half rim = 1 - saturate(dot(swirl, view));
    half gloss = saturate(dot(swirl, SafeNormalize(view + sun.direction)));
    half shimmer = smoothstep(.62h,.88h,body.g*.59h+spray.a*.41h) * filaments;
    water += aerated * (.11h * rim * rim + .28h * pow(gloss, 24) + .15h * packets * filaments)
          + half3(1,.84h,.52h) * shimmer * (.22h + .52h*plume);
    return half4(water, .955h + .045h * froth);
}
#endif
