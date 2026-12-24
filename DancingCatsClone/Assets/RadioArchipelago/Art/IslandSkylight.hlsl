#ifndef RADIO_ARCHIPELAGO_SKYLIGHT
#define RADIO_ARCHIPELAGO_SKYLIGHT

TEXTURE2D(_RA_CloudSea);
SAMPLER(sampler_RA_CloudSea);
TEXTURE2D(_RA_WeatherMap);
SAMPLER(sampler_RA_WeatherMap);
float4 _RA_WeatherParams;

float2 StarSeed(float2 cell)
{
    float3 h = frac(cell.xyx * float3(.1031,.1030,.0973));
    h += dot(h,h.yzx + 33.33);
    return frac((h.xx + h.yz)*h.zy);
}

half Stars(float2 angular, float time)
{
    float2 grid = angular*float2(172,46);
    float2 seed = StarSeed(floor(grid));
    float2 offset = abs(frac(grid)-(.13+seed*.74));
    float radius = length(offset);
    float brightness = smoothstep(.71,1.,frac(seed.x*23.4));
    float core = 1-smoothstep(.0,.08,radius);
    float glint = saturate(1-min(offset.x,offset.y)*62.) * saturate(1-radius*4.3);
    return (core + glint*.70)*brightness*(.73+.27*sin(seed.y*88.+time*1.25));
}

float3 CelestialDirection(float theme, half night)
{
    float3 sunAxis = normalize(float3(.944, .278, .21));
    sunAxis = lerp(sunAxis, normalize(float3(.54,.288,-.793)), 1-step(.5,theme));
    return lerp(sunAxis,normalize(float3(.94,.215,-.225)),night);
}

half3 IslandSky(float3 d, half night)
{
    float time = _RA_WeatherParams.z;
    float theme = _RA_WeatherParams.y;
    half sunset = step(2.5,theme)*(1-step(4.5,theme));
    half lagoon = step(.5,theme)*(1-step(1.5,theme));
    float angle = atan2(d.z,d.x)*.159154943+.5;
    float elevation = asin(clamp(d.y,-.9999,.9999));
    float2 uv = float2(angle,(elevation+1.)/1.57);
    float2 drift = float2(time*.00074,0);
    float2 offset = float2(theme*.191,0);
    // The azimuth is periodic. Explicit mip levels keep the wrap invisible.
    half4 farBank = SAMPLE_TEXTURE2D_LOD(_RA_CloudSea,sampler_RA_CloudSea,uv+drift+offset,.15);
    half4 lowBank = SAMPLE_TEXTURE2D_LOD(_RA_CloudSea,sampler_RA_CloudSea,uv+2.6*drift+offset*.67,.12);
    half2 cirrus = SAMPLE_TEXTURE2D_LOD(_RA_WeatherMap,sampler_RA_WeatherMap,
        uv*float2(4,3.8)+drift*4+offset,.45).rg;
    half3 zenith = lerp(half3(.042,.326,.70),half3(.015,.392,.715),lagoon);
    zenith = lerp(zenith,half3(.136,.365,.60),sunset);
    zenith = lerp(zenith,half3(.038,.041,.218),night);
    half3 horizon = lerp(half3(.73,.918,.975),half3(1,.70,.38),sunset);
    horizon = lerp(horizon,half3(.85,.55,.79),night);
    half3 below = lerp(half3(.123,.52,.76),half3(.36,.57,.72),sunset);
    below = lerp(below,half3(.130,.118,.414),night);
    if (theme > 9.5)
    {
        zenith=half3(.103,.070,.41);
        horizon=half3(1,.51,.36);
        below=half3(.35,.175,.44);
    }
    else if (theme > 8.5)
    {
        zenith=half3(.013,.27,.87);
        horizon=half3(.68,.90,1);
        below=half3(.08,.51,.80);
    }
    else if (theme > 7.5)
    {
        zenith=half3(.018,.062,.27);
        horizon=half3(.54,.56,.88);
        below=half3(.18,.31,.63);
        night=.88;
    }
    else if (theme > 6.5)
    {
        zenith=half3(.006,.009,.067);
        horizon=half3(.133,.095,.35);
        below=half3(.034,.059,.183);
        night=1;
    }
    else if (theme > 4.5)
    {
        zenith=half3(.033,.32,.94);
        horizon=half3(.61,.91,1);
        below=half3(.095,.65,.78);
    }
    else if (theme > 3.5)
    {
        zenith=half3(.39,.21,.65);
        horizon=half3(1,.55,.44);
        below=half3(.67,.38,.59);
    }
    half3 sky = lerp(horizon, d.y>0 ? zenith : below, 1-exp2(-abs(d.y)*5.7));
    half wisps = smoothstep(.53,.86,cirrus.x*.72+cirrus.y*.28)*smoothstep(.055,.4,d.y);
    sky += wisps*half3(.17,.18,.18)*(1-night*.72);
    float3 axis = CelestialDirection(theme,night);
    float distanceToSun = length(axis-d);
    half3 aureole = lerp(half3(1,.735,.343),half3(.45,.38,.96),night);
    sky += aureole*(.43*exp2(-distanceToSun*4.3)+.58*exp2(-distanceToSun*13));
    half3 cloudShade = lerp(half3(.33,.605,.83),half3(.638,.438,.455),sunset);
    half3 cloudLight = lerp(half3(1,.99,.96),half3(1.23,.876,.573),sunset);
    cloudShade = lerp(cloudShade,half3(.222,.198,.52),night);
    cloudLight = lerp(cloudLight,half3(1.02,.779,1.08),night);
    if (theme > 9.5)
    {
        cloudShade=half3(.45,.235,.48);
        cloudLight=half3(1.21,.69,.52);
    }
    else if (theme > 6.5 && theme < 7.5)
    {
        cloudShade=half3(.046,.072,.178);
        cloudLight=half3(.38,.30,.62);
    }
    half opacity = farBank.r;
    half highlighted = farBank.g;
    half3 farColor = cloudShade*opacity+(cloudLight-cloudShade)*highlighted;
    float shine = exp2(-distanceToSun*3.1);
    sky = sky*(1-opacity*.82) + farColor*.82 + aureole*(shine*opacity*.3);
    half3 closeColor = cloudShade*lowBank.b+(cloudLight-cloudShade)*lowBank.a;
    sky = sky*(1-lowBank.b*.88)+closeColor*.88;
    float diskRadius = lerp(.048,.080,night);
    float disk = 1-smoothstep(diskRadius-.002,diskRadius+.001,distanceToSun);
    if (night>.5)
    {
        float eraser = length(d-normalize(axis+float3(0,.026,-.036)));
        disk *= smoothstep(.072,.075,eraser);
        sky += half3(.88,.903,1.)*Stars(uv,time)*smoothstep(.015,.235,d.y)*(1-opacity);
        if (theme > 6.5)
        {
            sky += half3(1.35,1.21,.79)*Stars(uv*.5,time+.24)*smoothstep(-.05,.17,d.y)*(1-opacity);
            if (theme < 7.5) disk=0;
        }
        half veil = sin(angle*37.699+cirrus.x*2.35+time*.088)*.047+.28;
        sky += half3(.021,.126,.135)*exp2(-17*abs(d.y-veil))*(.5+cirrus.y);
    }
    else
    {
        // Narrow breaks in the distant cloud cover cast a fan of warm shafts.
        float2 delta = float2(dot(d,float3(-axis.z,0,axis.x)),d.y-axis.y);
        float fan = atan2(delta.x, -delta.y);
        half beam = SAMPLE_TEXTURE2D_LOD(_RA_WeatherMap,sampler_RA_WeatherMap,
            float2(fan*.54+time*.004,.731),1.2).r;
        sky += aureole*shine*.33*smoothstep(.34,.75,beam)*(1-smoothstep(-.02,.15,delta.y));
    }
    sky = lerp(sky,half3(1.3,1.26,1.095),disk*(1-opacity*.62));
    return sky;
}
#endif
