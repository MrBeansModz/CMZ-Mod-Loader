// The water's surface, and the haze under it. Compiled form: WaterShader.cs. Compile with: tools\compile-shaders.sh
#include "Light.fx"
float4x4 ViewProjection;
float3 Eye, ToSun, SunColor, SunLight, TorchLight, FogColor;
float Edge;                     // blocks from the eye where the water has become fog
float FogScale;                 // less than 1 moves the fog farther away
float Time, Mirror;             // Mirror: 1 if there is a reflection picture, 0 if only the sky color
float3 SkyColor;
float4 Haze;                    // color and strength of one layer of haze

texture ReflectionTexture, RippleTexture;
sampler ReflectionSampler : register(s0) = sampler_state { Texture = <ReflectionTexture>; MinFilter = Linear; MagFilter = Linear; MipFilter = None; AddressU = Clamp; AddressV = Clamp; };
sampler RippleSampler : register(s1) = sampler_state { Texture = <RippleTexture>; MinFilter = Linear; MagFilter = Linear; MipFilter = Linear; AddressU = Wrap; AddressV = Wrap; };

struct Surface
{
    float4 Position : POSITION;
    float4 World : TEXCOORD0;           // and depth
    float4 Screen : TEXCOORD1;
    float3 Light : TEXCOORD2;
    float Sun : TEXCOORD3;
};

Surface SurfaceVertex(float4 place : POSITION0, float2 light : TEXCOORD0)
{
    Surface o;
    o.Position = mul(float4(place.xyz, 1), ViewProjection);
    o.World = place;
    o.Screen = o.Position;
    o.Light = saturate(SunLight * light.x + TorchLight * light.y);
    o.Sun = light.x;
    return o;
}

float3 Ripples(float2 p, float distance)
{
    float2 n = (tex2D(RippleSampler, p * 0.043 + Time * float2(0.011, 0.007)).xy - 0.5)
             + (tex2D(RippleSampler, p.yx * 0.097 + Time * float2(-0.016, 0.012)).xy - 0.5) * 0.7
             + (tex2D(RippleSampler, p * 0.31 + Time * float2(0.03, -0.035)).xy - 0.5) * 0.35;
    n *= 0.34 / (1 + distance * 0.02);
    return normalize(float3(n.x, 1, n.y));
}

float4 FromAbove(Surface i) : COLOR
{
    float3 toEye = Eye - i.World.xyz;
    float2 toEyeFlat = toEye.xz;
    float distance = length(toEye);
    toEye /= distance;
    float3 normal = Ripples(i.World.xz, distance);
    float facing = saturate(dot(toEye, normal));
    float shine = 0.02 + 0.98 * pow(1 - facing, 5);

    float2 at = 0.5 - 0.5 * i.Screen.xy / i.Screen.w;
    at += normal.xz * 0.22;
    float3 mirrored = lerp(SkyColor * i.Sun, tex2D(ReflectionSampler, at).rgb, Mirror);
    float3 ray = reflect(-toEye, normal);
    float3 glint = SunColor * pow(saturate(dot(ray, ToSun)), 260) * 1.6 * i.Sun;

    float path = i.World.w / max(toEye.y, 0.35);
    float murky = 1 - exp(-path * 0.24);
    float3 body = lerp(float3(0.10, 0.42, 0.42), float3(0.015, 0.12, 0.18), saturate(i.World.w / 9)) * i.Light;
    float foam = saturate(1 - i.World.w * 1.7) * 0.35;
    body = lerp(body, i.Light * 0.9, foam);
    murky = max(murky, 0.12 + foam * 0.5);

    float alpha = shine + (1 - shine) * murky;
    float3 color = mirrored * shine + body * murky * (1 - shine) + glint;

    // The same fog as on the blocks.
    float4 water = float4(lerp(color, FogColor * alpha, FogAt(distance * FogScale)), alpha);
    // At the end the water takes the color of the sky above it, so that the straight edge of the drawn world does not show.
    // The game draws land in a square around the player, so this follows the square too.
    float2 end = abs(toEyeFlat);
    float3 horizon = lerp(FogColor, tex2D(ReflectionSampler, 0.5 - 0.5 * i.Screen.xy / i.Screen.w).rgb, Mirror);
    return lerp(water, float4(horizon, 1), smoothstep(Edge * 0.72, Edge, max(end.x, end.y)));
}

float4 FromBelow(Surface i) : COLOR
{
    float3 toEye = Eye - i.World.xyz;
    float distance = length(toEye);
    toEye /= distance;
    float3 normal = Ripples(i.World.xz, distance);
    // Light from above only gets through close to straight up. Elsewhere the surface mirrors the dark water.
    float through = saturate((dot(-toEye, normal) - 0.62) * 5);
    float3 color = lerp(float3(0.03, 0.22, 0.28), float3(0.45, 0.85, 0.95), through) * i.Light;
    float alpha = lerp(0.92, 0.45, through);
    return float4(color * alpha, alpha);
}

float4 HazeVertex(float4 place : POSITION0, out float layer : TEXCOORD0) : POSITION
{
    layer = place.w;
    return mul(float4(place.xyz * place.w + Eye, 1), ViewProjection);
}

// The picture is rounded to whole steps of color after each of the many thin layers, always the same way, which would shift the
// tint. Up to half a step of noise, different for each layer and pixel, evens that out.
float4 HazePixel(float layer : TEXCOORD0, float2 pixel : VPOS) : COLOR
{
    float noise = frac(52.9829189 * frac(dot(pixel + layer * 7.31, float2(0.06711056, 0.00583715)))) - 0.5;
    return Haze + float4(noise.xxx / 255, 0);
}

technique Above { pass P { VertexShader = compile vs_3_0 SurfaceVertex(); PixelShader = compile ps_3_0 FromAbove(); } }
technique Below { pass P { VertexShader = compile vs_3_0 SurfaceVertex(); PixelShader = compile ps_3_0 FromBelow(); } }
technique Under { pass P { VertexShader = compile vs_3_0 HazeVertex(); PixelShader = compile ps_3_0 HazePixel(); } }
