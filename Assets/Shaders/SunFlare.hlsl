// The sun straight into the lens: a glow around it, a soft band across the view and a few spots on the way to the other side.
// For the viewfinder and for the photo, so both look the same.
#ifndef DONT_MESS_SUN_FLARE
#define DONT_MESS_SUN_FLARE

float FlareSpot(float2 at, float2 place, float size)
{
    float away = length(at - place) / size;
    // Brighter at its edge, like the reflection of a lens.
    return smoothstep(1, 0.86, away) * (0.35 + 0.65 * away * away);
}

// at: from the middle of the photo, whose side is 1. sun: its place in xy, and in z how strong it is.
float3 SunFlare(float2 at, float4 sun)
{
    if (sun.z <= 0)
    {
        return 0;
    }

    float2 away = at - sun.xy;
    float distance = length(away);
    float3 light = float3(1, 0.86, 0.62) * (0.75 * exp(-distance * 9) + 0.30 * exp(-distance * 2.2));
    light += float3(1, 0.74, 0.48) * 0.40 * exp(-abs(away.y) * 16) * exp(-abs(away.x) * 1.3);
    light += float3(0.55, 0.85, 0.70) * 0.16 * FlareSpot(at, sun.xy * -0.35, 0.050);
    light += float3(1.00, 0.55, 0.35) * 0.14 * FlareSpot(at, sun.xy * -0.75, 0.095);
    light += float3(0.50, 0.65, 1.00) * 0.12 * FlareSpot(at, sun.xy * 0.45, 0.032);
    return light * sun.z;
}

#endif
