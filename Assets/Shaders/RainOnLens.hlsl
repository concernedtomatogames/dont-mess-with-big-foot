// Drops of rain on the lens. For the viewfinder and for the photo, so both look the same. They don't bend what is behind them,
// because that needs a copy of the screen.
#ifndef DONT_MESS_RAIN_ON_LENS
#define DONT_MESS_RAIN_ON_LENS

// The light of the sky, and in w how wet the lens is. RainView.cs sets it for every shader.
float4 _RainOnLens;

float3 LensRandom(float2 cell)
{
    float3 p = frac(cell.xyx * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return frac((p.xxy + p.yzz) * p.zyx);
}

// At most one in each cell. It appears, stays for some seconds and dries. x is how much it covers, and y goes from -1 at its
// bottom to 1 at its top.
float2 LensDrop(float2 at, float size, float seed, float share)
{
    float2 place = at / size;
    float2 cell = floor(place);
    float3 random = LensRandom(cell + seed);
    float clock = _Time.y * lerp(0.10, 0.22, random.x) + random.y * 19;
    float life = frac(clock);
    // Somewhere else each time.
    random = LensRandom(cell + seed + floor(clock) * 5.17);
    float radius = lerp(0.08, 0.22, random.x * random.x) * smoothstep(0, 0.05, life) * (1 - smoothstep(0.7, 1, life));
    float2 away = (place - cell - 0.5 - (random.xy - 0.5) * 0.5) / max(radius, 0.001);
    // A little taller than wide.
    away.y *= 0.86;
    return float2((1 - smoothstep(0.82, 1, length(away))) * step(random.z, share), away.y);
}

// One that runs down in its column, with a thin tail.
float2 LensRunner(float2 at, float size, float seed, float share)
{
    const float tall = 9;
    float2 place = at / size;
    float column = floor(place.x);
    float3 random = LensRandom(float2(column, seed));
    place.y += _Time.y * lerp(0.7, 1.6, random.x) + random.y * 31;
    float row = floor(place.y / tall);
    random = LensRandom(float2(column + seed, row));
    float2 away = float2(place.x - column - lerp(0.3, 0.7, random.x), place.y - row * tall - 1);
    float2 head = away / float2(0.20, 0.25);
    float covers = 1 - smoothstep(0.82, 1, length(head));
    float along = saturate(away.y / (tall - 2));
    float tail = (1 - smoothstep(0.05, 0.09, abs(away.x))) * step(0, away.y) * (1 - along) * 0.5;
    return float2(max(covers, tail) * step(random.z, share), covers > tail ? head.y : 0);
}

// at: from the middle of the photo, whose side is 1. The color in rgb, and in a how much it covers.
float4 RainOnLens(float2 at)
{
    float wet = _RainOnLens.w;
    if (wet <= 0)
    {
        return 0;
    }

    float2 drop = LensDrop(at, 0.16, 3, wet * 0.5);
    float2 small = LensDrop(at + 0.37, 0.07, 17, wet * 0.4);
    float2 runner = LensRunner(at, 0.11, 7, wet * 0.35);
    drop = small.x > drop.x ? small : drop;
    drop = runner.x > drop.x ? runner : drop;
    // A drop shows the world upside down: the sky at its bottom, and the forest at its top.
    return float4(_RainOnLens.rgb * lerp(1.3, 0.3, saturate(0.5 + 0.5 * drop.y)), drop.x * 0.6);
}

#endif
