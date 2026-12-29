// What full blocks (DeepBlocks.fx) and slabs, stairs and held blocks (Shapes.fx) have in common: the relief and how a pixel is lit.
// Include Light.fx first.

// The game sets these by name.
float4x4 World, View, Projection;
float3 WorldBase, EyePosition;                  // of the chunk, and the camera
float3 SunLight, TorchLight, FogColor, AmbientSun, SunSpecular, LightDirection;
// It sets these, too, but only its own water needs them.
float WaterLevel, WaterDepth;
float3 EyeWaterConstants, BelowWaterColor;

float Relief;           // how deep the lowest spot is, in block widths

// The game's sheets of 8 x 8 block pictures: color; slopes, gloss and shine; metal and light. The two "MipMap" sheets hold the same at half
// the size and smaller; the alpha of the color one is a sheet of 16 x 16 pictures of shaded corners.
texture DiffuseAlphaTexture, NormalSpecTexture, MetalLightTexture, MipMapSpecularTexture, MipMapDiffuseTexture, HeightTexture;
sampler DiffuseAlphaSampler : register(s0) = sampler_state { Texture = <DiffuseAlphaTexture>; MinFilter = Linear; MagFilter = Linear; MipFilter = None; AddressU = Clamp; AddressV = Clamp; };
sampler MipMapSpecularSampler : register(s1) = sampler_state { Texture = <MipMapSpecularTexture>; MinFilter = Linear; MagFilter = Linear; MipFilter = Linear; AddressU = Clamp; AddressV = Clamp; };
sampler MipMapDiffuseSampler : register(s2) = sampler_state { Texture = <MipMapDiffuseTexture>; MinFilter = Linear; MagFilter = Linear; MipFilter = Linear; AddressU = Clamp; AddressV = Clamp; };
sampler NormalSpecSampler : register(s3) = sampler_state { Texture = <NormalSpecTexture>; MinFilter = Linear; MagFilter = Linear; MipFilter = None; AddressU = Clamp; AddressV = Clamp; };
sampler MetalLightSampler : register(s4) = sampler_state { Texture = <MetalLightTexture>; MinFilter = Linear; MagFilter = Linear; MipFilter = None; AddressU = Clamp; AddressV = Clamp; };
sampler HeightSampler : register(s6) = sampler_state { Texture = <HeightTexture>; MinFilter = Linear; MagFilter = Linear; MipFilter = Linear; AddressU = Clamp; AddressV = Clamp; };

struct Pixel
{
    float4 Position : POSITION;
    float4 Uv : TEXCOORD0;          // spot on the sheet of blocks, spot on the sheet of shaded corners
    float4 Reach : TEXCOORD1;       // sun, sky, lamp, always bright
    float4 Eye : TEXCOORD2;         // to the eye, and the distance for the fog
    float3 Sun : TEXCOORD3;
    float3 Up : TEXCOORD4;          // all directions as seen from the picture: x right, y down, z out of the block
};

// Right in the picture on each side of a block, in the game's order: +x, -z, -x, +z, top, bottom. Down is -y, on top and bottom +z.
static const float3 Rights[6] = { float3(0, 0, -1), float3(-1, 0, 0), float3(0, 0, 1), float3(1, 0, 0), float3(1, 0, 0), float3(-1, 0, 0) };
static const float3 Outs[6] = { float3(1, 0, 0), float3(0, 0, -1), float3(-1, 0, 0), float3(0, 0, 1), float3(0, 1, 0), float3(0, -1, 0) };

// Half a dot inside its cell at every corner, so that the next picture on the sheet stays out.
float2 OnSheet(float number, float2 across, float cells)
{
    float row = floor((number + 0.5) / cells);
    return (float2(number - row * cells, row) + lerp(0.5 * cells / 2048, 1 - 0.5 * cells / 2048, across)) / cells;
}

Pixel Corner(float3 place, float side, float picture, float2 across, float shading, float2 shadingAcross, float open, float lamp, float bright, float3 up)
{
    Pixel o;
    place += WorldBase;
    float4 seen = mul(mul(float4(place, 1), World), View);
    o.Position = mul(seen, Projection);
    o.Uv = float4(OnSheet(picture, across, 8), OnSheet(shading, shadingAcross, 16));

    int s = (int)(side + 0.5);
    float3 right = Rights[s], down = s < 4 ? float3(0, -1, 0) : float3(0, 0, 1);
    float3x3 turn = float3x3(right, down, Outs[s]);
    o.Eye = float4(mul(turn, EyePosition - place), length(seen.xyz));
    o.Sun = mul(turn, LightDirection);
    o.Up = mul(turn, up);
    float sunny = SunReach(open);
    o.Reach = float4(sunny, SkyReach(open), LampReach(lamp, sunny, SunLight), bright);
    return o;
}

// Blocks repeat, so a line of sight that leaves this block's picture comes back in on the other side.
float2 Wrap(float2 p, float inset) { return clamp(frac(p), inset, 1 - inset); }

float HeightAt(float2 tile, float2 p, float lod, float inset) { return tex2Dlod(HeightSampler, float4((tile + Wrap(p, inset)) * 0.125, 0, lod)).a; }

// The smaller copies of a picture, blended smoothly. The pictures lie side by side on one sheet, so this stays half a dot
// inside its own cell; otherwise the edge of a distant block takes on the color of the next picture.
float4 Smaller(sampler sheet, float2 uv, float level, float cells)
{
    level = clamp(level, 0, log2(1024 / cells));
    float inset = exp2(ceil(level)) * 0.5 / 1024;
    float2 cell = floor(uv * cells) / cells;
    return tex2Dlod(sheet, float4(clamp(uv, cell + inset, cell + 1 / cells - inset), 0, level));
}

// The slopes in a picture of slopes: right and down from -1 to 1. Out follows from that.
float3 Slopes(float2 stored)
{
    float2 flat2 = stored * 2 - 1;
    return float3(flat2, sqrt(saturate(1 - dot(flat2, flat2))));
}

float4 Paint(Pixel i, uniform bool metal)
{
    // How many dots of the big sheet one pixel covers, as a level: 0 = one dot, 1 = two dots.
    float2 dx = ddx(i.Uv.xy) * 2048, dy = ddy(i.Uv.xy) * 2048;
    float covers = 0.5 * log2(max(max(dot(dx, dx), dot(dy, dy)), 0.0001));
    float small = saturate(covers);

    float3 eye = normalize(i.Eye.xyz), sun = normalize(i.Sun), up = normalize(i.Up);
    float2 tile = floor(i.Uv.xy * 8);
    float2 at = i.Uv.xy * 8 - tile;
    float height = 1, shadow = 1, fade = saturate((26 - i.Eye.w) / 10);
    float lod = clamp(covers, 0, 3), inset = exp2(ceil(lod)) * 0.5 / 256;
    [branch] if (fade > 0)
    {
        float depth = Relief * fade;
        float2 slide = -eye.xy / max(eye.z, 0.3) * depth;       // sideways movement from the surface to the bottom
        float count = ceil(lerp(32, 14, saturate(eye.z)));
        float size = 1 / count, level = 1, last = 1, lastLevel = 1;
        height = HeightAt(tile, at, lod, inset);
        [loop] for (int n = 0; n < 32; n++)
        {
            // No "break" here: the compiler turns it into one that never happens.
            [branch] if (height < level)
            {
                last = height; lastLevel = level;
                level -= size;
                at += slide * size;
                height = HeightAt(tile, at, lod, inset);
            }
        }
        // The surface lies between the last two steps: halve that distance a few times.
        [branch] if (lastLevel > level)
        {
            float2 back = slide * size;
            for (int h = 0; h < 4; h++)
            {
                size *= 0.5; back *= 0.5;
                float inside = height >= level ? 1 : -1;
                level += size * inside;
                at -= back * inside;
                height = HeightAt(tile, at, lod, inset);
            }
        }
        height = level;

        [branch] if (sun.z > 0.02 && i.Reach.x > 0.02 && level < 0.97)
        {
            float2 rise = sun.xy / max(sun.z, 0.25) * depth;
            float cover = 0;
            for (int k = 1; k <= 8; k++)
            {
                float t = (1 - level) * k / 9;
                cover = max(cover, (HeightAt(tile, at + rise * t, lod, inset) - level - t) * (1 - 0.6 * k / 9));
            }
            shadow = 1 - saturate(cover * 7 - 0.15);
        }
        at = Wrap(at, 0.5 / 256);
    }

    float2 uv = (tile + at) * 0.125;

    float4 picture = tex2Dlod(DiffuseAlphaSampler, float4(uv, 0, 0));
    clip(picture.a - 0.6);
    float3 color = picture.rgb;
    float4 surface = 0;
    [branch] if (small < 1) surface = tex2Dlod(NormalSpecSampler, float4(uv, 0, 0));
    [branch] if (small > 0)
    {
        color = lerp(color, Smaller(MipMapDiffuseSampler, uv, covers - 1, 8).rgb, small);
        surface = lerp(surface, Smaller(MipMapSpecularSampler, uv, covers - 1, 8), small);
    }
    float3 normal = normalize(Slopes(surface.xy));
    float gloss = surface.z, strength = surface.w;
    float2 material = metal ? tex2Dlod(MetalLightSampler, float4(uv, 0, 0)).rg : 0;

    float facing = dot(normal, eye);
    float3 lit;
    [branch] if (metal && material.g > 0.004)
    {
        // Only bright panes let the flame through, so lava has none.
        lit = (color * FromInside(TorchLight, facing) + TorchLight * (Flame(at, eye) * smoothstep(0.25, 0.6, color.g))) * material.g;
    }
    else
    {
        // Corners and the bottom of cracks get less light from the sky and lamps. The sun is only softened there.
        float corner = 1 - Smaller(MipMapDiffuseSampler, i.Uv.zw, covers - 3, 16).a;
        float hollow = 1 - 0.68 * fade * saturate(1.05 - height * 1.15) * (Relief > 0);
        float closed = corner * hollow, sunny = i.Reach.x * shadow * lerp(1, closed, 0.6);
        float3 around = lerp(FromSky(AmbientSun, dot(normal, up)) * i.Reach.y, 0.95, i.Reach.w);
        float3 lamp = FromLamp(TorchLight, facing) * i.Reach.z;
        lit = color * ((around + lamp) * closed + SunLight * (saturate(dot(normal, sun)) * sunny));
        // Lamps shine back the way one looks.
        float3 shine = SunSpecular * (Shine(normal, eye, sun, gloss) * sunny) + TorchLight * (Shine(normal, eye, eye, gloss) * i.Reach.z * closed);
        if (metal)
        {
            float3 mirrored = reflect(-eye, normal);
            float3 sky = MirroredSky(dot(mirrored, up), FogColor, AmbientSun, SunLight) * i.Reach.y + lamp * 0.6;
            lit = lerp(lit, color * sky * closed * 1.5, material.r * 0.75);
            shine *= lerp(1, color * 1.6, material.r);
        }
        lit += shine * strength;
    }
    return float4(lerp(lit, FogColor, FogAt(i.Eye.w)), 1);
}
