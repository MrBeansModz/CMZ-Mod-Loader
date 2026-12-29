// Draws the game's blocks with real depth: each pixel looks along the player's line of sight into a height map,
// so cracks have walls and a floor, and sunlight throws shadows into them. Light and fog are in Light.fx.
// The compiled form is in DeepBlocksShader.cs. Compile with: tools\compile-shaders.sh
#include "Light.fx"
#include "Surface.fx"

// The game packs a corner of a block into eight bytes. This order of the bytes is the game's.
struct Vertex
{
    float4 Place : TEXCOORD0;       // corner in the chunk, number of the picture
    float4 Light : TEXCOORD1;       // number of the corner shading, sky (0 to 255), lamp (0 to 255), side + 16 x corner + 128 if always bright
};

Pixel BlockVertex(Vertex v)
{
    float bright = step(127.5, v.Light.w), code = v.Light.w - 128 * bright;
    float corner = floor(code / 16 + 0.01), side = code - 16 * corner;
    float2 across = float2(fmod(corner, 2), step(1.5, corner));
    return Corner(v.Place.xyz, side, v.Place.w, across, v.Light.x, across, v.Light.y / 255, v.Light.z / 255, bright, float3(0, 1, 0));
}

float4 PlainPixel(Pixel i) : COLOR { return Paint(i, false); }
float4 MetalPixel(Pixel i) : COLOR { return Paint(i, true); }

// The game picks technique and pass by number: technique 2 is the one for its land, first the plain blocks, then those with metal or light.
technique Unused0 { pass Plain { VertexShader = compile vs_3_0 BlockVertex(); PixelShader = compile ps_3_0 PlainPixel(); } }
technique Unused1 { pass Plain { VertexShader = compile vs_3_0 BlockVertex(); PixelShader = compile ps_3_0 PlainPixel(); } }
technique Blocks
{
    pass Plain { VertexShader = compile vs_3_0 BlockVertex(); PixelShader = compile ps_3_0 PlainPixel(); }
    pass Metal { VertexShader = compile vs_3_0 BlockVertex(); PixelShader = compile ps_3_0 MetalPixel(); }
}
