// The light and the fog of CMZ Vanilla +. All its shaders for the world include this file, so that blocks, slabs, plants, water and far
// land fit together. Change it here, then compile all of them again (tools\compile-shaders.sh).
//
// It is made of well-known, published methods, with numbers chosen by eye:
//   light from the sky        hemisphere lighting: more from above than from the ground
//   sun                       Lambert
//   lamps                     Lambert, wrapped around the edge, because a lamp's direction is not known here
//   shine                     Blinn-Phong with Schlick's approximation of the Fresnel effect
//   mirrored sky on metal     a sky made of the fog's color and the light of the moment
//   blocks lit from inside    limb darkening, as on the disc of the sun, around a ball of light that gets thinner outward (Gauss)
//   fog                       exponential, light left falls off as exp(-0.8 x^2.5), x being the part of the way to where the land ends
// Directions point away from the surface and have length 1. "up" is how far the surface faces the sky, -1 to 1.

static const float FogEnd = 192;                // blocks; the game keeps 12 chunks of land around the player

// 0 = clear, 1 = nothing but fog. Reaches 1 exactly at FogEnd, where land may end.
float FogAt(float blocks)
{
    float x = saturate(blocks / FogEnd);
    return (1 - exp(-0.8 * x * x * sqrt(x))) / (1 - exp(-0.8));     // low numbers keep the far land clear
}

// How much sun a place gets, from how open it is to the sky (0 to 1). Gone after about four steps into the shade.
float SunReach(float open) { return smoothstep(0.74, 1, open); }

// How much light of the sky is there. It gets around corners much better than the sun.
float SkyReach(float open) { return open * (0.55 + 0.45 * open); }

// Lamps count for less by day, as the eye gets used to the brighter light.
float LampReach(float lamp, float sunny, float3 sunLight) { return lamp * (0.52 + 0.48 * lamp) * (1 - 0.8 * saturate(sunny * dot(sunLight, float3(0.3, 0.5, 0.2)) * 1.3)); }

float3 FromSky(float3 ambient, float up) { return ambient * (1.02 + 0.2 * up); }

float3 FromLamp(float3 torch, float facing) { return torch * (0.38 + 0.58 * saturate((facing + 0.45) / 1.45)); }

// Shine of one light. "gloss" 0 to 1: rough to polished.
float Shine(float3 normal, float3 toEye, float3 toLight, float gloss)
{
    float3 middle = normalize(toEye + toLight);
    float sharp = exp2(2.5 + 5 * gloss);
    float edge = 1 - saturate(dot(toEye, middle));
    float fresnel = 0.55 + 0.45 * edge * edge * edge * edge * edge;
    return pow(saturate(dot(normal, middle)), sharp) * fresnel * (0.35 + 0.65 * gloss) * saturate(dot(normal, toLight) * 6);
}

// What a piece of metal mirrors. "up" is the direction of the mirrored line of sight.
float3 MirroredSky(float up, float3 fogColor, float3 ambient, float3 sunLight)
{
    float3 light = ambient + sunLight * 0.55;
    float3 high = light * float3(0.86, 0.98, 1.16), horizon = light * 1.25 + fogColor * 0.2, ground = light * float3(0.42, 0.38, 0.33);
    float3 sky = up > 0 ? lerp(horizon, high, sqrt(up)) : lerp(horizon, ground, smoothstep(0, 0.3, -up));
    // Mostly without its color: the blue light of the night would turn gold green.
    return lerp(sky, dot(sky, float3(0.3, 0.5, 0.2)) * float3(1.08, 1, 0.9), 0.75);
}

// Lava and lanterns: brightest where one looks straight in.
float3 FromInside(float3 torch, float facing) { return torch * (1.1 - 0.5 * (1 - saturate(facing))); }

// The flame in the middle of such a block, by how close to the middle the line of sight passes. "at" is the spot on the side of the
// block, 0 to 1, and "toEye" is seen from that side.
float Flame(float2 at, float3 toEye)
{
    float3 middle = float3(0.5 - at, -0.5);
    float along = dot(middle, toEye);
    return exp((along * along - dot(middle, middle)) * 11);
}
