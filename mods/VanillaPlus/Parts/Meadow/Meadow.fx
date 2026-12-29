// Plants, with the same light and fog as the blocks (see Light.fx of Realistic Blocks), so that they
// fit the ground under them. The compiled form is in MeadowShader.cs. Compile with: tools\compile-shaders.sh
#include "Light.fx"

float4x4 View, Projection;
float3 Corner;                  // of the chunk
float3 Eye, Feet;               // the camera, and where the player stands
float3 SunLight, AmbientSun, TorchLight, FogColor, ToSun;
float3 Waves;                   // how far the three waves of the wind have come
float Wind;                     // blocks
float2 Reach;                   // where plants begin to get fewer, and where the last ones end
float Pull;                     // 1: a little closer to the eye than they are, see MeadowRenderer.cs

texture Sheet;
// MeadowRenderer.cs sets how this is read. The game and its other mods do not use this slot.
sampler SheetSampler : register(s9) = sampler_state { Texture = <Sheet>; };

struct Vertex
{
    float3 Place : POSITION0;
    float4 Tint : COLOR0;
    float2 Uv : TEXCOORD0;
    float4 Light : COLOR1;
};

struct Pixel
{
    float4 Position : POSITION;
    float4 Uv : TEXCOORD0;      // picture, how much of the plant is left, glow
    float4 Light : TEXCOORD1;   // and the fog's color
    float3 Tint : TEXCOORD2;
};

Pixel PlantVertex(Vertex v)
{
    Pixel o;
    float3 at = v.Place + Corner;
    float sky = v.Light.r, sun = SunReach(sky);

    // Plants of a low rank go first. Each one dissolves over a stretch of the way.
    float far = saturate((distance(at.xz, Eye.xz) - Reach.x) / (Reach.y - Reach.x)) * 1.2;
    float left = (v.Tint.a + 0.2 - far) * 5;

    // Gusts are long waves that run over the land. The short wave makes neighbors tremble differently.
    float gust = sin(dot(at.xz, float2(0.31, 0.17)) - Waves.x) * 0.5 + sin(dot(at.xz, float2(-0.13, 0.41)) - Waves.y) * 0.3 + 0.35;
    float shiver = sin(dot(at, float3(2.7, 1.3, 3.1)) - Waves.z);
    float bend = v.Light.b;
    float2 move = (float2(0.86, 0.42) * gust + float2(-0.3, 0.5) * shiver * 0.25) * (Wind * (0.15 + 0.85 * sky));

    // Away from the player's feet.
    float2 aside = at.xz - Feet.xz;
    float near = length(aside);
    move += aside / max(near, 0.05) * saturate(1 - near / 1.1) * saturate(2 - abs(at.y - Feet.y)) * 0.3;
    at.xz += move * bend;
    at.y -= dot(move, move) * bend;

    float4 seen = mul(float4(at, 1), View);
    o.Position = mul(seen, Projection);
    float closer = o.Position.w - (0.015 * o.Position.w + 0.13) * saturate(o.Position.w * 0.5 - 1);
    o.Position.z += Pull * Projection._m32 * (o.Position.w / max(closer, 0.01) - 1);
    // Well below nothing, so that no picture is torn: all of it is invisible long before one corner leaves.
    if (left < -2) o.Position = float4(3, 3, 0.5, 1);

    // A plant has leaves in all directions, so a high and a low sun light it more evenly than the flat ground.
    float3 look = at - Eye;
    float facing = saturate(ToSun.y * 0.55 + 0.42);
    float behind = saturate(dot(normalize(look), ToSun));
    behind *= behind * behind;
    float lamp = LampReach(v.Light.g, sun, SunLight);
    float3 light = FromSky(AmbientSun, 0.6) * SkyReach(sky) + SunLight * (sun * (facing + behind * 0.45 * v.Light.b)) + FromLamp(TorchLight, 0.6) * lamp;
    float glow = v.Light.a;
    light = max(light, glow * 1.15);

    o.Uv = float4(v.Uv, left, glow);
    o.Light = float4(light, FogAt(length(seen.xyz)));
    o.Tint = v.Tint.rgb * (255.0 / 128);
    return o;
}

// The pictures lie side by side on one sheet. Smaller copies are only read far enough inside, or grass gets the edge of its neighbor.
float4 Picture(float2 uv)
{
    float2 size = float2(2048, 1024);
    float2 dx = ddx(uv) * size, dy = ddy(uv) * size;
    float level = clamp(0.5 * log2(max(max(dot(dx, dx), dot(dy, dy)), 0.0001)) - 0.4, 0, 5);          // thin leaves would vanish in smaller ones
    float2 inset = exp2(ceil(level)) * 0.5 / size, tile = floor(uv * float2(8, 4)) / float2(8, 4);
    return tex2Dlod(SheetSampler, float4(clamp(uv, tile + inset, tile + float2(0.125, 0.25) - inset), 0, level));
}

// The picture is drawn without see-through pixels, so its edge is simply where half of a pixel is covered.
float4 Leaf(Pixel i, float2 screen)
{
    float4 color = Picture(i.Uv.xy);
    float grain = frac(52.9829189 * frac(dot(floor(screen), float2(0.06711056, 0.00583715))));
    clip(min(color.a - 0.5, i.Uv.z - grain - 0.002));
    return color;
}

float4 PlantPixel(Pixel i, float2 screen : VPOS) : COLOR
{
    float3 color = Leaf(i, screen).rgb * i.Tint * i.Light.rgb;
    return float4(lerp(color, FogColor, i.Light.a), 1);
}

// Alpha is how strongly it glows, for the Glow and Reflections mod.
float4 GlowPixel(Pixel i, float2 screen : VPOS) : COLOR
{
    float4 color = Leaf(i, screen);
    return float4(color.rgb, i.Uv.w * (1 - i.Light.a));
}

technique Plants { pass P { VertexShader = compile vs_3_0 PlantVertex(); PixelShader = compile ps_3_0 PlantPixel(); } }
technique Glow { pass P { VertexShader = compile vs_3_0 PlantVertex(); PixelShader = compile ps_3_0 GlowPixel(); } }
