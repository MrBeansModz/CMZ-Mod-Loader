// Slabs, stairs and held blocks of the More Blocks mod. The pixels are painted by the same code as full blocks (Surface.fx of Realistic
// Blocks), so that a slab looks like the full block next to it. Only the corners differ: they can stand on half blocks.
// Without Realistic Blocks, Relief is 0 and the pictures stay flat.
// The compiled form is in ShapesShader.cs. Compile with: tools\compile-shaders.sh
#include "Light.fx"
#include "Surface.fx"

float2 HeldLight;       // sky and lamp for a held or dropped block; (1, 1) for the land
float3 Up;              // where the sky is, seen from the block

struct Vertex
{
    float3 Position : TEXCOORD0;
    float4 Picture : TEXCOORD1;             // across and down in halves of a block, picture number, face
    float4 Light : TEXCOORD2;               // corner shading, sky, lamp, across + 3 x down in the shading picture
};

Pixel ShapeVertex(Vertex v)
{
    float shadeDown = floor(v.Light.w / 3 + 0.01);
    return Corner(v.Position, v.Picture.w, v.Picture.z, v.Picture.xy * 0.5, v.Light.x, float2(v.Light.w - shadeDown * 3, shadeDown) * 0.5,
        v.Light.y / 255 * HeldLight.x, v.Light.z / 255 * HeldLight.y, 0, Up);
}

float4 PlainPixel(Pixel i) : COLOR { return Paint(i, false); }

// How far away a shape is and which way it faces, for the corner shading and the fog of Glow and Reflections.
struct Far { float4 Position : POSITION; float2 Spot : TEXCOORD0; };

Far FarVertex(Vertex v)
{
    Far o;
    o.Position = mul(mul(mul(float4(v.Position + WorldBase, 1), World), View), Projection);
    o.Spot = float2(o.Position.w, v.Picture.w);
    return o;
}

float4 FarPixel(Far i) : COLOR { return float4(i.Spot.x, floor(i.Spot.y + 0.5), 0, 1); }

technique Shapes
{
    pass Plain { VertexShader = compile vs_3_0 ShapeVertex(); PixelShader = compile ps_3_0 PlainPixel(); }
    pass Distance { VertexShader = compile vs_3_0 FarVertex(); PixelShader = compile ps_3_0 FarPixel(); }
}
