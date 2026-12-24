#ifndef RADIO_ARCHIPELAGO_WEATHERING
#define RADIO_ARCHIPELAGO_WEATHERING

// All four stages share one seamless linear map: washes, grain, stone
// edge distance and small scattered flecks. Packed data is mip-filtered.
TEXTURE2D(_RA_WeatherMap);
SAMPLER(sampler_RA_WeatherMap);
TEXTURE2D(_RA_GardenShade);
SAMPLER(sampler_RA_GardenShade);
float4 _RA_GardenUV;
float4 _RA_WeatherParams; // enabled, island theme, local clock, reserved

half4 WeatherAt(float2 uv)
{
    return SAMPLE_TEXTURE2D(_RA_WeatherMap, sampler_RA_WeatherMap, uv);
}

// Reconstruct a surface gradient from the actual mesh and a height in
// metres. This also handles the mirrored FBX nodes without a tangent map.
half3 ReliefNormal(float3 world, half3 normal, float height)
{
    float3 dx = ddx(world);
    float3 dy = ddy(world);
    float3 xAxis = cross(dy, normal);
    float3 yAxis = cross(normal, dx);
    float area = dot(dx, xAxis);
    float3 slope = (ddx(height) * xAxis + ddy(height) * yAxis) * sign(area) / max(abs(area), .00001);
    slope *= min(1, .34 * rsqrt(max(dot(slope, slope), .0001)));
    return normalize(normal - slope);
}

float MeadowSurface(float3 world, inout half3 colour)
{
    float2 wind = mul(float2x2(.86, .51, -.51, .86), world.xz);
    half4 wash = WeatherAt(wind * .036);
    float2 drift = wind + (wash.rg - .5) * float2(.56, .42);
    half4 strokes = WeatherAt(drift * float2(.112, .20));
    half4 chips = WeatherAt(mul(float2x2(.66, -.75, .75, .66), drift) * .082);
    half field = smoothstep(.18h, .82h, wash.r * .72h + wash.g * .28h);
    half clumps = smoothstep(.30h, .7h, strokes.r * .75h + chips.g * .25h);
    half detail = strokes.g - .5h;
    half seed = saturate(chips.a + .5h * strokes.a);
    half theme = _RA_WeatherParams.y;
    float relief = .049 * clumps + .036 * detail + .011 * seed;
    if (theme < .5h)
    {
        half3 moss = colour * half3(.53h, .92h, 1.18h) + half3(.007h, .035h, .025h);
        half3 grass = colour * half3(1.13h, 1.26h, .84h) + half3(.068h, .091h, .012h);
        colour = lerp(moss, grass, field);
        colour *= .84h + .28h * clumps + .36h * detail;
        colour = lerp(colour, half3(.62h, .71h, .23h), .29h * seed);
    }
    else if (theme < 1.5h)
    {
        // Wind-cut ripples split and rejoin where the sand changes direction.
        float ripple = drift.y * 6.7 + wash.g * 6.2 + strokes.r * 3.8;
        float visible = 1 - smoothstep(.9, 3.0, fwidth(ripple));
        half fold = sin(ripple) * visible * smoothstep(.28h, .65h, wash.r);
        half3 rose = colour * half3(.97h, .77h, .83h) + half3(.002h, .013h, .028h);
        half3 sand = colour * half3(.96h, 1.08h, 1.18h) + half3(.065h, .073h, .036h);
        colour = lerp(rose, sand, field);
        colour *= .94h + .12h * clumps + .16h * detail + .042h * fold;
        colour = lerp(colour, half3(.98h, .76h, .46h), .32h * seed);
        relief = relief * .38 + .013 * fold;
    }
    else if (theme < 2.5h)
    {
        half3 heather = colour * half3(.65h, .92h, 1.17h) + half3(.015h, .026h, .067h);
        half3 bloom = colour * half3(1.21h, .91h, 1.13h) + half3(.067h, .032h, .053h);
        colour = lerp(heather, bloom, field);
        colour *= .87h + .23h * clumps + .32h * detail;
        colour = lerp(colour, half3(.54h, .75h, 1), .45h * seed);
    }
    else
    {
        half3 duff = colour * half3(1.11h, .62h, .58h) + half3(.034h, .013h, .009h);
        half3 straw = colour * half3(1.24h, 1.06h, .73h) + half3(.069h, .053h, .014h);
        colour = lerp(duff, straw, field);
        colour *= .84h + .26h * clumps + .35h * detail;
        half3 leaf = lerp(half3(.52h, .078h, .018h), half3(.95h, .55h, .06h), chips.r);
        colour = lerp(colour, leaf, .67h * seed);
    }
    float2 patchUV = world.xz * _RA_GardenUV.xy + _RA_GardenUV.zw;
    half2 roots = SAMPLE_TEXTURE2D(_RA_GardenShade, sampler_RA_GardenShade, patchUV).rg
                * step(.00001, _RA_GardenUV.x);
    if (theme > .5h && theme < 1.5h)
    {
        // Moist ground extends beneath a grove. Terrain grain and small
        // clusters of groundcover break up the outside edge of each patch.
        half cover = smoothstep(.055h, .69h, roots.g * (.75h + .48h * clumps + .51h * detail));
        half3 grass = lerp(half3(.053h, .119h, .036h), half3(.245h, .36h, .076h), field);
        grass *= .89h + .28h * clumps + detail * .29h;
        colour = lerp(colour, grass, cover * .86h);
    }
    colour *= 1 - half3(.53h, .44h, .37h) * roots.r;
    return relief;
}

float StoneSurface(float3 world, half3 normal, bool large, inout half3 colour)
{
    // Both cliff faces and smaller broken boulders retain continuous stone
    // veins as the mesh turns around a headland.
    float3 p = world * (large ? float3(.021, .034, .021) : float3(.070, .091, .070));
    half3 weight = normal * normal;
    weight *= weight;
    weight /= max(dot(weight, half3(1,1,1)), .001h);
    half4 rock = WeatherAt(p.zy) * weight.x + WeatherAt(p.xz) * weight.y + WeatherAt(p.xy) * weight.z;
    float2 plane = float2(.73 * world.x - .68 * world.z, world.y + .09 * world.x + .042 * world.z);
    half4 grain = WeatherAt(plane * float2(.063, .23) + rock.rg * .058);
    half seam = (1 - smoothstep(.012h, .113h, rock.b)) * smoothstep(.21h, .48h, rock.g);
    half strata = smoothstep(.28h, .73h, grain.r * .76h + rock.g * .24h);
    half light = saturate(.62h * rock.r + .38h * strata);
    half3 shadowTone = colour * half3(.72h, .78h, .87h) + half3(.015h, .022h, .036h);
    half3 chalk = colour * half3(1.08h, 1.05h, 1) + half3(.085h, .069h, .056h);
    colour = lerp(shadowTone, chalk, light);
    colour *= .86h + .25h * strata + .20h * (grain.g - .5h) - .34h * seam;
    colour += grain.a * .026h;
    return (large ? .079 : .033) * (strata - seam + .51 * (grain.g - .5));
}

float IslandSurfaceDetail(float3 world, half3 normal, half kind, half protectedSurface, inout half3 colour)
{
    float relief = 0;
    float2 face = float2(.73 * world.x - .68 * world.z, world.y + .14 * world.z + .08 * world.x);
    if (kind < 1.5h) relief = MeadowSurface(world, colour);
    else if (kind < 2.5h) relief = StoneSurface(world, normal, protectedSurface > .5h, colour);
    else if (kind < 3.5h)
    {
        half4 rings = WeatherAt(face * float2(.27, .036));
        half bark = smoothstep(.28h, .73h, rings.g * .42h + rings.r * .58h);
        colour *= .76h + .46h * bark;
        colour += half3(.038h, .019h, .010h) * (.5h + bark);
        relief = .019 * bark;
    }
    else if (kind < 4.5h)
    {
        half4 stucco = WeatherAt(lerp(face, world.xz, abs(normal.y)) * .17);
        colour *= .90h + stucco.r * .19h + (stucco.g - .5h) * .13h;
        relief = .006 * stucco.g;
    }
    else
    {
        half4 canopy = WeatherAt(world.xz * .092 + world.y * float2(.075, .019));
        colour *= lerp(half3(.76h, .92h, .98h), half3(1.37h, 1.32h, 1.04h), canopy.r);
        colour += half3(.026h, .033h, .012h) * canopy.g;
    }
    return relief;
}
#endif
