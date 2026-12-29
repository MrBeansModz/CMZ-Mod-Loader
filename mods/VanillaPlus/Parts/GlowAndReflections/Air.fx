// Soft shading in corners (ambient occlusion) and fog that sun and lamps light up (volumetric fog).
// Both work from the distance of every pixel to the terrain, which the first pass writes down.
// The compiled form is in AirShader.cs. Compile with: tools\compile-shaders.sh

float4x4 View, Projection;
float3 WorldBase;

float2 HalfPixel;               // half a pixel of the picture being drawn, in clip space
float4 Screen;                  // size of the distance picture, and 1 / size
float4 Small;                   // the same for the half-size pictures
float2 Slope;                   // what a pixel at the edge of the screen looks at, one block ahead
float3 Right, Up, Forward;      // of the camera
float2 DepthTerms;              // turns a distance into what the depth buffer holds
float Strength;                 // of the shading or the fog

float ShadeRadius;              // blocks
float FogRange;                 // blocks
float3 FogEye;                  // camera, within one repeat of the volume
float3 FogSize;                 // 1 / blocks in one repeat of the volume
float3 Drift;                   // of the wind
float3 SunLight, SkyLight, LampLight, ToSun;
float Thickness;

texture PictureTexture, DistanceTexture, RoughTexture, VolumeTexture, CloudTexture;
// Air.cs sets how these are read. The game only uses the first few slots, so these are out of its way.
sampler PictureSampler : register(s10) = sampler_state { Texture = <PictureTexture>; };
sampler DistanceSampler : register(s11) = sampler_state { Texture = <DistanceTexture>; };
sampler RoughSampler : register(s12) = sampler_state { Texture = <RoughTexture>; };
sampler3D VolumeSampler : register(s13) = sampler_state { Texture = <VolumeTexture>; };
sampler3D CloudSampler : register(s14) = sampler_state { Texture = <CloudTexture>; };

// ---- distance ----

struct Block { float4 Position : POSITION; float4 Uv : TEXCOORD0; };    // picture, distance, face (+ 8 when it glows)

// The game packs a corner of a block into eight bytes: place and number of the picture, then shading, sky, lamp, and
// side + 16 x corner + 128 if it glows.
Block BlockVertex(float4 place : TEXCOORD0, float4 light : TEXCOORD1)
{
    Block o;
    float glows = step(127.5, light.w), rest = light.w - 128 * glows;
    float corner = floor(rest / 16 + 0.01), side = rest - 16 * corner;
    float2 across = float2(fmod(corner, 2), step(1.5, corner));
    // Eight pictures in a row of the sheet, which is 2048 wide. Half a dot inside, so that the next picture stays out.
    float above = floor((place.w + 0.5) / 8);
    o.Uv.xy = (float2(place.w - above * 8, above) + lerp(1.0 / 512, 511.0 / 512, across)) / 8;
    float4 seen = mul(float4(place.xyz + WorldBase, 1), View);
    o.Uv.z = -seen.z;
    o.Uv.w = side + 8 * glows;
    o.Position = mul(seen, Projection);
    return o;
}

float4 BlockPixel(Block i) : COLOR
{
    clip(tex2Dlod(PictureSampler, float4(i.Uv.xy, 0, 0)).a - 0.75);
    return float4(i.Uv.z, floor(i.Uv.w + 0.5), 0, 1);
}

// ---- whole screen ----

// Clearing a picture can only set values up to 1, so this pass fills in the distance where no terrain is near.
float4 NothingPixel() : COLOR { return float4(72, 15, 0, 1); }

struct Quad { float4 Position : POSITION; float2 Uv : TEXCOORD0; float At : TEXCOORD1; };

Quad QuadVertex(float3 position : POSITION, float2 at : TEXCOORD0)
{
    Quad o;
    o.Position = float4(position.xy + HalfPixel, position.z, 1);
    o.Uv = position.xy * float2(0.5, -0.5) + 0.5;
    o.At = at.x;
    return o;
}

// A pixel of a half-size picture stands for the upper left of its four full pixels.
float2 FullOf(float2 uv) { return uv - 0.5 * Screen.zw; }

float4 DistanceAt(float2 uv) { return tex2Dlod(DistanceSampler, float4(uv, 0, 0)); }

float3 InView(float2 uv, float distance)
{
    return float3((uv.x * 2 - 1) * Slope.x, (1 - uv.y * 2) * Slope.y, -1) * distance;
}

// 16 different values in every 4 x 4 pixels, so that averaging 4 x 4 pixels removes the pattern again.
float Pattern(float2 uv)
{
    float2 p = floor(uv * Small.xy);
    p -= floor(p / 4) * 4;
    return frac((p.x + p.y * 4) * 7 / 16);
}

// ---- soft shading ----

float4 ShadePixel(Quad i) : COLOR
{
    float2 uv = FullOf(i.Uv);
    float2 here = DistanceAt(uv).xy;
    float open = 1;
    [branch] if (here.x < 50 && here.y < 7.5)
    {
        // The game's order of faces: +X -Z -X +Z +Y -Y
        float f = here.y;
        float3 normal = float3((f < 0.5) - (f > 1.5 && f < 2.5), (f > 3.5 && f < 4.5) - (f > 4.5), (f > 2.5 && f < 3.5) - (f > 0.5 && f < 1.5));
        normal = mul(float4(normal, 0), View).xyz;
        float3 middle = InView(uv, here.x);
        float2 reach = min(0.5 * ShadeRadius / (Slope * here.x), 0.18);
        float turn = Pattern(i.Uv), sum = 0;
        for (int n = 0; n < 12; n++)
        {
            float angle = (turn + n * 0.381966) * 6.283185, r = (n + frac(turn * 5 + 0.03) * 0.9 + 0.1) / 12;
            float2 at = uv + float2(cos(angle), sin(angle)) * r * reach;
            at = (floor(at * Screen.xy) + 0.5) * Screen.zw;
            float3 to = InView(at, DistanceAt(at).x) - middle;
            float square = dot(to, to);
            sum += saturate(1 - square / (ShadeRadius * ShadeRadius)) * max(dot(to, normal) - 0.02 - 0.003 * here.x, 0) / sqrt(square + 0.01);
        }
        open = saturate(1 - sum / 12 * 2.2);
    }
    return float4(open, here.x, here.y, 1);
}

float4 ShadeSmoothPixel(Quad i) : COLOR
{
    float4 middle = tex2Dlod(RoughSampler, float4(i.Uv, 0, 0));
    float sum = 0.001 * middle.x, weight = 0.001;
    for (int y = 0; y < 4; y++)
        for (int x = 0; x < 4; x++)
        {
            float4 s = tex2Dlod(RoughSampler, float4(i.Uv + (float2(x, y) - 1.5 + 0.01) * Small.zw + 0.5 * Small.zw, 0, 0));
            float w = saturate(1 - abs(s.y - middle.y) / (0.3 + 0.06 * middle.y)) * (abs(s.z - middle.z) < 0.5);
            sum += s.x * w;
            weight += w;
        }
    return float4(sum / weight, middle.yzw);
}

float4 ShadeOnPicturePixel(Quad i) : COLOR
{
    float2 here = DistanceAt(i.Uv).xy;
    float2 p = i.Uv * Small.xy - 0.25, corner = floor(p), part = p - corner;
    float sum = 0.0001, weight = 0.0001;
    for (int n = 0; n < 4; n++)
    {
        float2 step2 = float2(n == 1 || n == 3, n > 1);
        float4 s = tex2Dlod(RoughSampler, float4((corner + step2 + 0.5) * Small.zw, 0, 0));
        float2 side = step2 > 0.5 ? part : 1 - part;
        float w = (side.x * side.y + 0.01) * saturate(1.02 - abs(s.y - here.x) / (0.2 + 0.05 * here.x)) * (abs(s.z - here.y) < 0.5);
        sum += s.x * w;
        weight += w;
    }
    float open = lerp(1, sum / weight, Strength * saturate((48 - here.x) / 16));
    return float4(open.xxx, 1);
}

// ---- fog ----

float4 FogPixel(Quad i) : COLOR
{
    float2 uv = FullOf(i.Uv);
    float3 ray = (uv.x * 2 - 1) * Slope.x * Right + (1 - uv.y * 2) * Slope.y * Up + Forward;
    float size = length(ray);
    float far = min(DistanceAt(uv).x, FogRange / size);
    float start = Pattern(i.Uv);

    // Fog throws most light onward: it is brightest when looking towards the sun.
    float toward = saturate(dot(ray, ToSun) / size * 0.5 + 0.5);
    float3 sun = SunLight * (0.35 + 0.35 * pow(toward, 3) + 0.9 * pow(toward, 16));
    float3 light = 0;
    float through = 1;
    for (int n = 0; n < 24; n++)
    {
        float t = (n + start) / 24;
        float3 p = FogEye + ray * (far * t * t);
        float4 air = tex3Dlod(VolumeSampler, float4(p * FogSize, 0));
        float cloud = tex3Dlod(CloudSampler, float4((p + Drift) / 32, 0)).a;
        float cloud2 = tex3Dlod(CloudSampler, float4((p - Drift * 0.6) / 13, 0)).a;
        float amount = Thickness * air.a * (0.25 + 1.5 * saturate(cloud * 1.3 + cloud2 * 0.6 - 0.45));
        float stays = exp(-amount * far * size * 2 * t / 24);
        light += through * (1 - stays) * (sun * air.r + SkyLight * air.g + LampLight * air.b);
        through *= stays;
    }
    return float4(light, 1 - through);
}

float4 FogSmoothPixel(Quad i) : COLOR
{
    float middle = DistanceAt(FullOf(i.Uv)).x;
    float4 sum = tex2Dlod(RoughSampler, float4(i.Uv, 0, 0)) * 0.001;
    float weight = 0.001;
    for (int y = 0; y < 4; y++)
        for (int x = 0; x < 4; x++)
        {
            float2 at = i.Uv + (float2(x, y) - 1) * Small.zw;
            float w = saturate(1.02 - abs(DistanceAt(FullOf(at)).x - middle) / (0.5 + 0.12 * middle));
            sum += tex2Dlod(RoughSampler, float4(at, 0, 0)) * w;
            weight += w;
        }
    return sum / weight;
}

float4 FogAt(float2 uv, float here)
{
    float2 p = uv * Small.xy - 0.25, corner = floor(p), part = p - corner;
    float4 sum = tex2Dlod(RoughSampler, float4(uv, 0, 0)) * 0.0001;
    float weight = 0.0001;
    for (int n = 0; n < 4; n++)
    {
        float2 step2 = float2(n == 1 || n == 3, n > 1);
        float2 at = (corner + step2 + 0.5) * Small.zw;
        float2 side = step2 > 0.5 ? part : 1 - part;
        float w = (side.x * side.y + 0.01) * saturate(1.02 - abs(DistanceAt(FullOf(at)).x - here) / (0.5 + 0.1 * here));
        sum += tex2Dlod(RoughSampler, float4(at, 0, 0)) * w;
        weight += w;
    }
    return sum / weight;
}

// Tiny noise, so that a slow change of brightness does not show as steps.
float Grain(float2 uv) { return (frac(52.9829189 * frac(dot(floor(uv * Screen.xy), float2(0.06711056, 0.00583715)))) - 0.5) / 255; }

float4 FogOnPicturePixel(Quad i) : COLOR
{
    float4 fog = FogAt(i.Uv, DistanceAt(i.Uv).x);
    return float4(fog.rgb + Grain(i.Uv), fog.a);
}

// Passes, with the right depth test, only where something stands in front of the terrain.
struct Marked { float4 Color : COLOR; float Depth : DEPTH; };

Marked MarkPixel(Quad i)
{
    Marked o;
    // The distance picture has no columns that are farther than this in a straight line.
    float reach = 80 / length(InView(i.Uv, 1));
    float distance = max(min(DistanceAt(i.Uv).x, reach) * 0.985 - 0.12, 0.2);
    o.Color = 1;
    o.Depth = saturate(DepthTerms.x + DepthTerms.y / distance);
    return o;
}

// The fog in front of a creature or a thing: the part of the terrain's fog that is closer than it.
float4 FogOnThingsPixel(Quad i) : COLOR
{
    float behind = min(DistanceAt(i.Uv).x, FogRange);
    float4 fog = tex2Dlod(RoughSampler, float4(i.Uv, 0, 0));
    float part = saturate(i.At / max(behind, 0.1));
    return float4(fog.rgb * part * 0.8, 0);
}

technique Air
{
    pass Distance { VertexShader = compile vs_3_0 BlockVertex(); PixelShader = compile ps_3_0 BlockPixel(); }
    pass Shade { VertexShader = compile vs_3_0 QuadVertex(); PixelShader = compile ps_3_0 ShadePixel(); }
    pass ShadeSmooth { VertexShader = compile vs_3_0 QuadVertex(); PixelShader = compile ps_3_0 ShadeSmoothPixel(); }
    pass ShadeOnPicture { VertexShader = compile vs_3_0 QuadVertex(); PixelShader = compile ps_3_0 ShadeOnPicturePixel(); }
    pass Fog { VertexShader = compile vs_3_0 QuadVertex(); PixelShader = compile ps_3_0 FogPixel(); }
    pass FogSmooth { VertexShader = compile vs_3_0 QuadVertex(); PixelShader = compile ps_3_0 FogSmoothPixel(); }
    pass FogOnPicture { VertexShader = compile vs_3_0 QuadVertex(); PixelShader = compile ps_3_0 FogOnPicturePixel(); }
    pass Mark { VertexShader = compile vs_3_0 QuadVertex(); PixelShader = compile ps_3_0 MarkPixel(); }
    pass FogOnThings { VertexShader = compile vs_3_0 QuadVertex(); PixelShader = compile ps_3_0 FogOnThingsPixel(); }
    pass Nothing { VertexShader = compile vs_3_0 QuadVertex(); PixelShader = compile ps_3_0 NothingPixel(); }
}
