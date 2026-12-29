// Land beyond the blocks that the game keeps loaded. The light and the fog are the same as on the near blocks (see
// Light.fx of Realistic Blocks), so that nobody sees where one ends and the other begins.
// The compiled form is in FarLandShader.cs. Compile with: tools\compile-shaders.sh
#include "Light.fx"

float4x4 ViewProjection;
float3 Corner;                  // of the region
float3 Eye;
float3 SunLight, AmbientSun, FogColor, ToSun;
float FogScale;                 // less than 1 moves the fog farther away

struct Vertex
{
    float4 Place : POSITION;    // in the region, and the side: 0 to 3 as in the game's BlockFace, 4 = up
    float4 Tint : COLOR0;       // alpha: 1 = land, 0 = water, half = lava and other blocks with a light of their own
};

struct Pixel
{
    float4 Position : POSITION;
    float4 World : TEXCOORD0;   // and the kind
    float3 Color : TEXCOORD1;
    float3 Light : TEXCOORD2;
};

static const float3 Normals[5] = { float3(1, 0, 0), float3(0, 0, -1), float3(-1, 0, 0), float3(0, 0, 1), float3(0, 1, 0) };

Pixel LandVertex(Vertex v)
{
    Pixel o;
    float3 at = v.Place.xyz + Corner;
    if (v.Tint.a < 0.25) at.y -= 0.15;
    o.Position = mul(float4(at, 1), ViewProjection);
    o.World = float4(at, v.Tint.a);
    o.Color = v.Tint.rgb;
    float3 normal = Normals[(int)(v.Place.w + 0.5)];
    o.Light = FromSky(AmbientSun, normal.y) + saturate(dot(normal, ToSun)) * SunLight;
    return o;
}

float4 LandPixel(Pixel i) : COLOR
{
    float3 toEye = Eye - i.World.xyz;
    float distance = length(toEye);
    float3 lit = i.Color * i.Light;
    if (i.World.w < 0.75) lit = i.Color;
    if (i.World.w < 0.25)
    {
        // As in Water.fx of the New Worlds mod, for deep and calm water.
        float shine = 0.02 + 0.98 * pow(saturate(1 - toEye.y / distance - 0.04), 5);
        lit = lerp(float3(0.015, 0.12, 0.18) * saturate(SunLight + AmbientSun * 0.5), FogColor, shine);
    }
    return float4(lerp(lit, FogColor, FogAt(distance * FogScale)), 1);
}

technique Far { pass P { VertexShader = compile vs_3_0 LandVertex(); PixelShader = compile ps_3_0 LandPixel(); } }
