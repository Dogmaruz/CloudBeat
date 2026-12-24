#ifndef RADIO_ARCHIPELAGO_WAVE_MOTION
#define RADIO_ARCHIPELAGO_WAVE_MOTION

// Shared with floating details. Metres and seconds in world space, so
// adjacent stream chunks share both height and slope at their boundaries.
// The sharper face at the crest and broad trough keep the glints moving.
float3 IslandWaveSurface(float2 worldXZ, float2 direction, float clock, float bankMetres)
{
    float2 side = float2(direction.y, -direction.x);
    float3 downstream = float3(1.44, 2.13, 2.87);
    float3 crossStream = float3(.37, -1.26, 2.16);
    float3 phase = dot(worldXZ, direction) * downstream + dot(worldXZ, side) * crossStream
                 - clock * float3(2.94, 3.81, 5.57);
    float3 s, c;
    sincos(phase, s, c);
    float3 amplitude = float3(.082, .045, .023) * lerp(.24, 1, smoothstep(.02, 1.28, bankMetres));
    float height = dot(amplitude, s + .22 * (s * s - .5));
    float3 slope = amplitude * c * (1 + .44 * s);
    float2 gradient = direction * dot(downstream, slope) + side * dot(crossStream, slope);
    return float3(height, gradient);
}

float IslandWaveHeight(float2 worldXZ, float2 direction, float clock, float bankMetres)
{
    return IslandWaveSurface(worldXZ, direction, clock, bankMetres).x;
}
#endif
