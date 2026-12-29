// The sky of Biome Skies, worked out in high dynamic range from physics-like light: air, haze and lit clouds.
// Everything here is original; there are no photos in it. The compiled form is in BiomeSkiesShader.cs.
//
// Backdrop and Paint draw the whole dome of the sky, without sun, moon and stars, into a square picture, a strip per frame.
// They are two steps because a shader may only have 512 instructions: Backdrop is air, northern lights and smoke,
// and Paint puts the clouds in front.
// Show puts it on the screen, adds sun, moon and stars at full sharpness, and brings the brightness down to what a screen can do.

float4 Corners[4];              // Show: line of sight at the corners of the screen
float3 SunDir, MoonDir, LightDir;
float3 SunPower, MoonPower;     // outside the air
float3 LightColor;              // sun or moon as it arrives at the clouds
float3 AmbientHigh, AmbientLow; // light from the sky on the clouds' tops and undersides
float3 AirColor;                // how strongly the air scatters each color, per km
float3 HazeColor;               // the same for dust and moisture
float3 NightGlow, CloudTint;
float4 Cloud;                   // cover, underside (km), top (km), thickness
float4 Cloud2;                  // raggedness, high streaks, tower shape, storm darkness
float4 Wind;                    // km drifted: low clouds x and z, high clouds x and z
float4 Extra;                   // northern lights, ice halo, hell, time in seconds
float4 Fade;                    // Show: blend of the two pictures, stars, flash, black
float4 ShiftA, ShiftB;          // Show: how far the clouds moved since each picture, in cloud heights; sun disc, moon disc
float3 Grade;                   // last color touch
float Exposure;
float3 StarX, StarY, StarZ;     // the stars turn around the world

texture NoiseTexture, SkyATexture, SkyBTexture;
sampler3D NoiseSampler : register(s0) = sampler_state { Texture = <NoiseTexture>; MinFilter = Linear; MagFilter = Linear; MipFilter = Linear; AddressU = Wrap; AddressV = Wrap; AddressW = Wrap; };
sampler SkyASampler : register(s1) = sampler_state { Texture = <SkyATexture>; MinFilter = Linear; MagFilter = Linear; MipFilter = None; AddressU = Clamp; AddressV = Clamp; };
sampler SkyBSampler : register(s2) = sampler_state { Texture = <SkyBTexture>; MinFilter = Linear; MagFilter = Linear; MipFilter = None; AddressU = Clamp; AddressV = Clamp; };

//CORE
#define PLANET 6360.0
#define EYE 0.3
#define AIRTOP 8.0
#define HAZETOP 1.2
#define AIRSTEPS 12
#define CLOUDSTEPS 96
#define LIGHTSTEPS 5

float4 Noise(float3 p, float lod) { return tex3Dlod(NoiseSampler, float4(p, lod)); }

// The dome as a square: the middle is straight up, the border is the horizon.
float3 DomeToDir(float2 uv)
{
    float2 q = uv * 2.0 - 1.0;
    float2 p = float2(q.x + q.y, q.x - q.y) * 0.5;
    return normalize(float3(p.x, max(1.0 - abs(p.x) - abs(p.y), 0.0), p.y));
}

float2 DirToDome(float3 d)
{
    d.y = max(d.y, 0.0);
    float2 p = d.xz / (abs(d.x) + d.y + abs(d.z));
    return float2(p.x + p.y, p.x - p.y) * 0.5 + 0.5;
}

// How much air light passes through on its way in. The formula turns back up below m = -0.117, so it stops there.
float AirMass(float m) { m = max(m, -0.117); return 1.0 / max(m + 0.025 * exp(-11.0 * m), 0.0015); }

// Light scattered toward the eye by the air and haze, lit from one direction. SkyLight.cs has the same in C# for the fog.
float3 Air(float3 dir, float3 light, float3 power)
{
    float mu = dot(dir, light);
    float phaseAir = 0.0597 * (1.0 + mu * mu);
    float phaseHaze = 0.035 * pow(abs(1.58 - 1.52 * mu), -1.5) + 0.03;
    float r = PLANET + EYE, b = r * dir.y;
    float far = min(sqrt(b * b + 100.0 * r) - b, 320.0);
    float3 seen = float3(0, 0, 0), total = float3(0, 0, 0);
    float last = 0.0;
    for (int i = 0; i < AIRSTEPS; i++)
    {
        float s = (float(i) + 1.0) / float(AIRSTEPS);
        float t = far * s * s * s;
        float middle = (t + last) * 0.5, size = t - last;
        last = t;
        float h = max(sqrt(r * r + middle * middle + 2.0 * middle * b) - PLANET, 0.0);
        float air = exp(-h / AIRTOP), haze = exp(-h / HAZETOP);
        float3 here = AirColor * air + HazeColor * haze;
        float3 step3 = here * size;
        float up = light.y + (middle * dot(dir.xz, light.xz)) / PLANET + sqrt(2.0 * h / PLANET);
        float2 mass = float2(AirMass(up), AirMass(up + 0.13));
        float3 column = AirColor * air * AIRTOP + HazeColor * haze * HAZETOP * 0.9, ozone = float3(0.0098, 0.0266, 0.0014);
        // Light that bounced around in the upper air still arrives when the sun is already down: the blue hour.
        float3 arriving = exp(-column * mass.x - ozone * min(mass.x, 30.0)), soft = exp(-(column * mass.y + ozone * min(mass.y, 30.0)) * 0.35) * 0.055 * saturate((light.y + 0.16) * 5.5);
        float3 thin = exp(-(total + step3 * 0.5));
        seen += thin * (AirColor * air * (phaseAir * arriving + soft) + HazeColor * haze * 0.95 * (phaseHaze * arriving + soft)) * size;
        total += step3;
    }
    return seen * power;
}

float CloudAt(float3 p, float height, float lod)
{
    float area = Noise(float3(p.x, 0.0, p.z) / 61.0 + float3(0.0, 0.37, 0.0), 0.0).b;
    float cover = saturate(Cloud.x + (area - 0.5) * 1.1 * min(Cloud.x, 1.15 - Cloud.x) * 2.0);
    float shape = Noise(p / float3(13.0, 10.0, 13.0), lod).r;
    float foot = saturate(height * 9.0);
    float tower = lerp(saturate((1.0 - height) * 4.0), pow(abs(saturate(1.0 - height)), 0.65), Cloud2.z);
    float d = saturate((shape * foot * tower - (1.0 - cover)) / max(cover, 0.05));
    [branch] if (d > 0.0)
    {
        float3 q = p + (Noise(p / 5.0, 1.0).gbr - 0.5) * 0.35;
        float fine = Noise(q / 3.7, lod).g * 0.5 + Noise(q / 1.3, lod).g * 0.32 + Noise(q / 0.43, lod).g * 0.18;
        // Wisps hang from the underside, and the tops boil like cauliflower.
        fine = saturate((lerp(fine, 1.0 - fine, saturate(height * 5.0)) - 0.2) * 1.55);
        d = saturate((d - fine * Cloud2.x * (1.0 - d * 0.6)) * 2.6);
    }
    return d;
}

float Lobe(float mu, float g) { return 0.0796 * (1.0 - g * g) * pow(abs(1.0 + g * g - 2.0 * g * mu), -1.5); }

float ToHeight(float b, float r, float height) { return sqrt(max(b * b + (height - EYE) * 2.0 * r, 0.0)) - b; }

float4 PaintBackdrop(float2 uv, float2 pixel)
{
    float3 dir = DomeToDir(uv);
    float3 back = Air(dir, SunDir, SunPower) + Air(dir, MoonDir, MoonPower);
    back += NightGlow * (0.6 + 0.8 * exp(-dir.y * 4.0));
    float3 color = back;
    float clear = 1.0;
    float mu = dot(dir, LightDir);

    // Ice crystals in cold air draw a ring around the sun, 22 degrees out.
    float ring = acos(clamp(mu, -1.0, 1.0)) - 0.384;
    color += LightColor * Extra.y * (0.045 * exp(-ring * ring * (ring < 0.0 ? 9000.0 : 260.0)) + 0.012 * exp(-ring * ring * 30.0));

    // Northern lights: curtains, seen as a stack of thin sheets.
    [branch] if (Extra.x > 0.01)
    {
        float3 glow = float3(0, 0, 0);
        for (int k = 0; k < 28; k++)
        {
            float up = (float(k) + frac(dot(pixel, float2(0.7548, 0.5698)))) / 28.0;
            float2 at = dir.xz / (dir.y + 0.12) * (1.0 + up * 0.9);
            float2 bend = Noise(float3(at.x * 0.07, Extra.w * 0.0011, at.y * 0.07), 1.0).bg - 0.5;
            float line1 = Noise(float3(at.x * 0.045 + bend.x * 0.35, 0.61 + Extra.w * 0.0007, at.y * 0.16 + bend.y * 0.25), 0.0).b;
            float sheet = pow(saturate(1.0 - abs(line1 - 0.5) * 11.0), 3.0);
            float rays = 0.45 + 1.1 * Noise(float3(at.x * 0.9, Extra.w * 0.003, at.y * 0.9), 0.0).b;
            float3 tint = lerp(float3(0.10, 1.0, 0.42), float3(0.62, 0.18, 0.95), saturate(up * 1.5 - 0.25));
            glow += tint * sheet * rays * rays * exp(-up * 2.6) * saturate(up * 9.0);
        }
        color += glow * Extra.x * 0.075 * smoothstep(0.03, 0.3, dir.y);
    }

    // Deep down there is no sky, only smoke over the lava.
    [branch] if (Extra.z > 0.001)
    {
        float2 p = dir.xz / (dir.y + 0.35);
        float2 roll = Noise(float3(p.x * 0.11, Extra.w * 0.004, p.y * 0.11), 0.0).bg - 0.5;
        float smoke = Noise(float3(p.x * 0.17 + roll.x, Extra.w * 0.003, p.y * 0.17 + roll.y), 0.0).r;
        float veins = Noise(float3(p.x * 0.5 + roll.y, Extra.w * 0.006, p.y * 0.5 + roll.x), 0.0).g;
        float low = exp(-dir.y * 3.2);
        float3 fire = float3(1.0, 0.16, 0.025) * (0.12 * low + 1.3 * pow(smoke, 3.0) * (0.25 + veins) * (0.25 + low) * smoothstep(0.0, 0.25, dir.y));
        color = lerp(color, fire, Extra.z);
        clear *= 1.0 - Extra.z;
    }
    return float4(sqrt(saturate(color / 16.0)), clear);
}

float4 PaintClouds(float2 uv, float2 pixel)
{
    float4 behind = tex2Dlod(SkyASampler, float4(uv, 0, 0));
    float3 dir = DomeToDir(uv), back = behind.rgb * behind.rgb * 16.0, color = back;
    float clear = behind.a, mu = dot(dir, LightDir);
    float r = PLANET + EYE, b = r * dir.y;
    float phase = lerp(Lobe(mu, 0.78) * 0.75, Lobe(mu, -0.18), 0.55) + 0.022;

    // High streaks of ice.
    [branch] if (Cloud2.y > 0.01)
    {
        float t = ToHeight(b, r, 9.0);
        float2 p = dir.xz * t + Wind.zw;
        float2 wave = Noise(float3(p.x / 70.0, 0.2, p.y / 70.0), 4.0).bg - 0.5;
        float2 s = float2(p.x * 0.8 + p.y * 0.6, p.y * 0.8 - p.x * 0.6) + wave * 22.0;
        float lod = clamp(log2(t / 40.0), 0.0, 4.0);
        float streak = Noise(float3(s.x / 95.0, 0.7, s.y / 26.0), lod).b * 0.55 + Noise(float3(s.x / 60.0, 0.3, s.y / 8.0), lod).b * 0.3 + Noise(float3(s.x / 26.0, 0.5, s.y / 2.6), lod).b * 0.15;
        float patch1 = Noise(float3(p.x / 130.0, 0.9, p.y / 130.0), 0.0).b;
        float thin = saturate((streak - 0.60 + Cloud2.y * 0.24) * 2.2) * saturate((patch1 - 0.62 + Cloud2.y * 0.45) * 3.5);
        thin *= exp(-t / 170.0) * 0.75;
        float3 lit = LightColor * (Lobe(mu, 0.7) * 1.3 + 0.075) + AmbientHigh * 0.5;
        color = lerp(color, lit, thin);
        clear *= 1.0 - thin * 0.7;
    }

    // Low clouds, with real thickness: walk through them and gather the light that gets there.
    [branch] if (Cloud.x > 0.02)
    {
        float from = ToHeight(b, r, Cloud.y), to = ToHeight(b, r, Cloud.z);
        to = min(to, from + 18.0);
        float size = (to - from) / float(CLOUDSTEPS);
        float t = from + size * (0.2 + 0.6 * frac(52.9829 * frac(dot(pixel, float2(0.06711, 0.00584)))));
        float3 light = float3(0, 0, 0);
        float through = 1.0, reach = 0.0, weight = 0.0;
        float lod = clamp(log2(from / 7.0), 0.0, 3.0);
        [loop] for (int i = 0; i < CLOUDSTEPS; i++)
        {
            [branch] if (through > 0.01)
            {
                float3 p = dir * t;
                float height = saturate((p.y + EYE + (t * t - p.y * p.y) / (2.0 * PLANET) - Cloud.y) / (Cloud.z - Cloud.y));
                p.xz += Wind.xy;
                float d = CloudAt(p, height, lod);
                [branch] if (d > 0.003)
                {
                    float shade = 0.0, far = 0.07;
                    for (int j = 0; j < LIGHTSTEPS; j++)
                    {
                        float3 q = p + LightDir * far;
                        float up = height + LightDir.y * far / (Cloud.z - Cloud.y);
                        [branch] if (up < 1.0) shade += CloudAt(q, saturate(up), lod + 1.0) * far * 0.9;
                        far *= 1.9;
                    }
                    shade *= Cloud.w;
                    float dense = d * Cloud.w;
                    // Light bounces around inside, so deep parts are darker but not black.
                    float direct = exp(-shade) * phase + exp(-shade * 0.28) * 0.045 + exp(-shade * 0.07) * 0.012;
                    direct *= 1.0 - 0.55 * exp(-dense * 0.45) * saturate(0.6 - mu * 0.4);
                    float3 around = lerp(AmbientLow, AmbientHigh, height * 0.85 + 0.15) * (1.0 - 0.75 * Cloud2.w * (1.0 - height)) * (0.45 + 0.55 * exp(-d * 2.0));
                    float3 lit = (LightColor * direct * 2.0 + around) * CloudTint;
                    float stay = exp(-dense * size);
                    light += lit * through * (1.0 - stay);
                    reach += t * through * (1.0 - stay);
                    weight += through * (1.0 - stay);
                    through *= stay;
                }
            }
            t += size;
        }
        // Far clouds sink into the haze.
        float far2 = reach / max(weight, 0.0001);
        float3 veil = exp(-(AirColor * 1.1 + HazeColor * 0.75) * far2) * smoothstep(0.0, 0.055, dir.y);
        light = light * veil + back * (1.0 - through) * (1.0 - veil);
        color = color * through + light;
        clear *= through;
    }

    return float4(sqrt(saturate(color / 16.0)), clear * smoothstep(0.0, 0.05, dir.y));
}

float2 Moved(float3 dir, float2 shift)
{
    float y = max(dir.y, 0.0);
    return DirToDome(normalize(float3(dir.x + shift.x * y, y, dir.z + shift.y * y)));
}

float3 Stars(float3 d, float size)
{
    float3 a = abs(d);
    float3 q = a.x > a.y && a.x > a.z ? float3(d.yz / a.x, d.x > 0.0 ? 1.0 : 2.0) : a.y > a.z ? float3(d.xz / a.y, d.y > 0.0 ? 3.0 : 4.0) : float3(d.xy / a.z, d.z > 0.0 ? 5.0 : 6.0);
    float3 sum = float3(0, 0, 0);
    float cells = 34.0;
    for (int i = 0; i < 3; i++)
    {
        float2 g = q.xy * cells, cell = floor(g);
        float4 h = frac(sin(float4(dot(cell, float2(127.1, 311.7)), dot(cell, float2(269.5, 183.3)), dot(cell, float2(419.2, 371.9)), dot(cell, float2(83.7, 219.1))) + q.z * 17.0 + float(i) * 5.0) * 43758.5);
        float2 off = (g - cell - 0.2 - 0.6 * h.xy) / (cells * size);
        float bright = pow(h.z, 70.0) * 3.5 + pow(h.z, 9.0) * 0.12;
        sum += lerp(float3(1.0, 0.74, 0.52), float3(0.62, 0.78, 1.0), h.w) * bright * exp(-dot(off, off) * 1.1);
        cells *= 1.9;
    }
    return sum;
}

float4 ShowSky(float3 eye, float2 pixel)
{
    float3 dir = normalize(eye);
    float4 a = tex2Dlod(SkyASampler, float4(Moved(dir, ShiftA.xy), 0, 0)), b = tex2Dlod(SkyBSampler, float4(Moved(dir, ShiftB.xy), 0, 0));
    float4 sky = float4(lerp(a.rgb * a.rgb, b.rgb * b.rgb, Fade.x) * 16.0, lerp(a.a, b.a, Fade.x));
    float3 color = sky.rgb;
    float muSun = dot(dir, SunDir), muMoon = dot(dir, MoonDir);
    float3 lightThere = LightColor;
    float above = smoothstep(-0.004, 0.004, dir.y);

    [branch] if (Fade.y > 0.002 && sky.a > 0.002)
    {
        float3 s = float3(dot(dir, StarX), dot(dir, StarY), dot(dir, StarZ));
        float3 night = Stars(s, 0.0011);
        // The Milky Way: a band of dust and stars too faint to see one by one.
        float across = s.x * 0.55 + s.y * 0.35 - s.z * 0.757;
        float dust = Noise(s * 0.55, 0.0).b, lanes = Noise(s * 0.9 + 0.3, 0.0).r, grain = Noise(s * 3.1, 0.0).g;
        float band = exp(-across * across * 16.0) * saturate(dust * 1.7 - 0.25);
        float dark = smoothstep(0.35, 0.75, lanes) * exp(-across * across * 90.0);
        night += lerp(float3(0.34, 0.40, 0.62), float3(0.80, 0.58, 0.46), exp(-across * across * 60.0) * dust) * band * (1.0 - 0.8 * dark) * (0.55 + 0.9 * grain) * 0.16;
        color += night * Fade.y * sky.a * sky.a * (1.0 - smoothstep(0.99994 - 0.00012, 0.99994, muMoon) * ShiftB.w);
    }

    // The moon: a ball, lit a little from the side, with its dark plains.
    [branch] if (muMoon > 0.9995 && ShiftB.w > 0.0)
    {
        float3 side = normalize(cross(float3(0, 1, 0), MoonDir)), top = cross(MoonDir, side);
        float2 m = float2(dot(dir, side), dot(dir, top)) / 0.0165;
        float rr = dot(m, m);
        float ball = saturate((1.0 - sqrt(rr)) * 24.0);
        float3 n = float3(m, sqrt(saturate(1.0 - rr)));
        float plains = smoothstep(0.42, 0.62, Noise(n * 0.21 + 0.13, 0.0).b);
        float marks = Noise(n * 0.55 + 0.4, 0.0).g;
        float lit = saturate(dot(n, float3(-0.55, 0.28, 0.79)) * 1.5);
        color = lerp(color, color * 0.4 + float3(1.0, 0.97, 0.90) * 1.5 * lit * (1.0 - 0.45 * plains) * (0.72 + 0.5 * marks), ball * ShiftB.w * sky.a * above);
    }
    color += float3(0.75, 0.85, 1.0) * ShiftB.w * sky.a * 0.05 * exp((muMoon - 1.0) * 900.0);

    // The sun, and the glare it leaves in the eye.
    float edge = smoothstep(0.99988, 0.999925, muSun);
    color += SunPower * ShiftA.w * above * lerp(float3(1, 1, 1), lightThere / max(max(lightThere.r, max(lightThere.g, lightThere.b)), 0.001), 0.75)
        * sky.a * (edge * 3.0 + 0.055 * exp((muSun - 1.0) * 2600.0) + 0.012 * exp((muSun - 1.0) * 180.0));

    color = color * Grade * Exposure;
    color = lerp(color, float3(1, 1, 1) * 4.0, Fade.z);
    // Film-like roll-off: bright parts keep their color instead of clipping.
    color = saturate(color * (2.51 * color + 0.03) / (color * (2.43 * color + 0.59) + 0.14));
    color = pow(abs(color), 1.0 / 2.2);
    // A trace of noise hides the steps between the screen's 256 brightness levels.
    color += (frac(52.9829 * frac(dot(pixel, float2(0.06711, 0.00584)))) - 0.5) / 255.0;
    return float4(color * Fade.w, 1);
}
//END

struct Pixel
{
    float4 Position : POSITION;
    float2 Uv : TEXCOORD0;
    float3 Eye : TEXCOORD1;
};

Pixel Corner(float3 position : POSITION, float2 uv : TEXCOORD0)
{
    Pixel o;
    o.Position = float4(position.xy, 1, 1);
    o.Uv = uv;
    o.Eye = lerp(lerp(Corners[0].xyz, Corners[1].xyz, uv.x), lerp(Corners[2].xyz, Corners[3].xyz, uv.x), uv.y);
    return o;
}

float4 BackdropPixel(Pixel i, float2 at : VPOS) : COLOR { return PaintBackdrop(i.Uv, at); }
float4 PaintPixel(Pixel i, float2 at : VPOS) : COLOR { return PaintClouds(i.Uv, at); }
float4 ShowPixel(Pixel i, float2 at : VPOS) : COLOR { return ShowSky(i.Eye, at); }

technique Backdrop { pass P { VertexShader = compile vs_3_0 Corner(); PixelShader = compile ps_3_0 BackdropPixel(); } }
technique Paint { pass P { VertexShader = compile vs_3_0 Corner(); PixelShader = compile ps_3_0 PaintPixel(); } }
technique Show { pass P { VertexShader = compile vs_3_0 Corner(); PixelShader = compile ps_3_0 ShowPixel(); } }
